using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Models;

namespace YMH219Chatbot.Services;

/// <summary>
/// Seçili oturumun geçmişini (<see cref="List{Mesaj}"/>) yönetir ve Gemini'nin
/// streamGenerateContent uç noktasına akışlı (SSE) istek gönderir.
/// </summary>
public sealed class ChatServisi : IChatServisi
{
    private const string ApiAnahtariBasligi = "x-goog-api-key";
    private const string VeriOnEki = "data:";

    private static readonly JsonSerializerOptions JsonAyarlari = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _http;
    private SohbetOturumu? _aktifOturum;
    private int _gonderimSuruyor;
    private bool _kapatildi;

    /// <summary>Servisi verilen ayarlarla oluşturur.</summary>
    public ChatServisi(GeminiAyarlari ayarlar)
    {
        Ayarlar = ayarlar ?? throw new ArgumentNullException(nameof(ayarlar));
        // Akış uzun sürebilir; süre sınırını her istekte kendimiz yönetiyoruz.
        _http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <inheritdoc />
    public GeminiAyarlari Ayarlar { get; }

    /// <inheritdoc />
    public SohbetOturumu? AktifOturum => _aktifOturum;

    /// <inheritdoc />
    public IReadOnlyList<Mesaj> Gecmis =>
        _aktifOturum is null ? Array.Empty<Mesaj>() : _aktifOturum.Mesajlar.AsReadOnly();

    /// <inheritdoc />
    public bool GonderimSuruyor => Volatile.Read(ref _gonderimSuruyor) == 1;

    /// <inheritdoc />
    public void OturumSec(SohbetOturumu oturum)
    {
        ArgumentNullException.ThrowIfNull(oturum);
        if (GonderimSuruyor)
            throw new SohbetHatasi(HataNedeni.GonderimSuruyor, "Yanıt sürerken başka bir sohbete geçilemez.");
        _aktifOturum = oturum;
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<string> GonderAsync(string mesaj, [EnumeratorCancellation] CancellationToken iptal = default)
    {
        ObjectDisposedException.ThrowIf(_kapatildi, this);
        SohbetOturumu oturum = _aktifOturum
            ?? throw new InvalidOperationException("Mesaj göndermeden önce bir sohbet oturumu seçilmelidir.");
        if (string.IsNullOrWhiteSpace(mesaj))
            throw new SohbetHatasi(HataNedeni.BosMesaj, "Boş mesaj gönderilemez. Lütfen bir şeyler yazın.");
        if (Interlocked.Exchange(ref _gonderimSuruyor, 1) == 1)
            throw new SohbetHatasi(HataNedeni.GonderimSuruyor, "Önceki yanıt henüz tamamlanmadı. Bekleyin ya da durdurun.");

        var kullaniciMesaji = new Mesaj(Rol.Kullanici, mesaj.Trim(), DateTime.Now);
        bool basarili = false;
        try
        {
            oturum.Mesajlar.Add(kullaniciMesaji);

            // Süre her veri geldiğinde yeniden başlar: uzun ama akan yanıtlar kesilmez.
            using var zamanAsimi = new CancellationTokenSource(Ayarlar.ZamanAsimi);
            using var birlesik = CancellationTokenSource.CreateLinkedTokenSource(iptal, zamanAsimi.Token);
            CancellationToken token = birlesik.Token;

            using HttpRequestMessage istek = IstekOlustur(oturum);
            using HttpResponseMessage yanit = await KorumaliAsync(
                () => _http.SendAsync(istek, HttpCompletionOption.ResponseHeadersRead, token), iptal).ConfigureAwait(false);
            if (!yanit.IsSuccessStatusCode)
                throw await DurumHatasiOlusturAsync(yanit, token, iptal).ConfigureAwait(false);

            await using Stream akis = await KorumaliAsync(
                () => yanit.Content.ReadAsStreamAsync(token), iptal).ConfigureAwait(false);
            using var okuyucu = new StreamReader(akis, Encoding.UTF8);

            var tamYanit = new StringBuilder();
            var olayVerisi = new StringBuilder();
            string? bitisNedeni = null;

            while (true)
            {
                string? satir = await KorumaliAsync(
                    () => okuyucu.ReadLineAsync(token).AsTask(), iptal).ConfigureAwait(false);
                zamanAsimi.CancelAfter(Ayarlar.ZamanAsimi);

                if (!string.IsNullOrEmpty(satir))
                {
                    // SSE: "data:" satırları birikir, boş satır olayı bitirir; diğer alanlar yok sayılır.
                    if (satir.StartsWith(VeriOnEki, StringComparison.Ordinal))
                    {
                        if (olayVerisi.Length > 0)
                            olayVerisi.Append('\n');
                        olayVerisi.Append(satir.AsSpan(VeriOnEki.Length).TrimStart(' '));
                    }
                    continue;
                }

                if (olayVerisi.Length > 0)
                {
                    (string parca, string? neden) = OlayiCoz(olayVerisi.ToString());
                    olayVerisi.Clear();
                    bitisNedeni = neden ?? bitisNedeni;
                    if (parca.Length > 0)
                    {
                        tamYanit.Append(parca);
                        yield return parca;
                    }
                }

                if (satir is null)
                    break;
            }

            if (tamYanit.Length == 0)
                throw BosYanitHatasi(bitisNedeni);

            oturum.Mesajlar.Add(new Mesaj(Rol.Model, tamYanit.ToString(), DateTime.Now));
            basarili = true;
        }
        finally
        {
            if (!basarili)
                GeriAl(oturum, kullaniciMesaji);
            Volatile.Write(ref _gonderimSuruyor, 0);
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<string> SonYanitiYenidenOlusturAsync([EnumeratorCancellation] CancellationToken iptal = default)
    {
        SohbetOturumu oturum = _aktifOturum
            ?? throw new InvalidOperationException("Önce bir sohbet oturumu seçilmelidir.");
        if (GonderimSuruyor)
            throw new SohbetHatasi(HataNedeni.GonderimSuruyor, "Önceki yanıt henüz tamamlanmadı. Bekleyin ya da durdurun.");

        List<Mesaj> mesajlar = oturum.Mesajlar;
        if (mesajlar.Count < 2 || mesajlar[^1].Rol != Rol.Model || mesajlar[^2].Rol != Rol.Kullanici)
            throw new SohbetHatasi(HataNedeni.YanitYok, "Yeniden oluşturulacak bir yanıt yok.");

        Mesaj eskiSoru = mesajlar[^2];
        Mesaj eskiYanit = mesajlar[^1];
        mesajlar.RemoveRange(mesajlar.Count - 2, 2);
        bool basarili = false;
        try
        {
            await foreach (string parca in GonderAsync(eskiSoru.Metin, iptal).ConfigureAwait(false))
                yield return parca;
            basarili = true;
        }
        finally
        {
            // Yeni yanıt alınamadıysa eski soru-yanıt çifti kaybolmasın.
            if (!basarili)
                mesajlar.AddRange([eskiSoru, eskiYanit]);
        }
    }

    /// <inheritdoc />
    public void GecmisiTemizle()
    {
        SohbetOturumu oturum = _aktifOturum
            ?? throw new InvalidOperationException("Önce bir sohbet oturumu seçilmelidir.");
        if (GonderimSuruyor)
            throw new SohbetHatasi(HataNedeni.GonderimSuruyor, "Yanıt sürerken sohbet temizlenemez.");
        oturum.Mesajlar.Clear();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ModelleriListeleAsync(CancellationToken iptal = default)
    {
        ObjectDisposedException.ThrowIf(_kapatildi, this);
        using var zamanAsimi = new CancellationTokenSource(Ayarlar.ZamanAsimi);
        using var birlesik = CancellationTokenSource.CreateLinkedTokenSource(iptal, zamanAsimi.Token);
        CancellationToken token = birlesik.Token;

        using var istek = new HttpRequestMessage(HttpMethod.Get, $"{Ayarlar.Endpoint}?pageSize=1000");
        istek.Headers.Add(ApiAnahtariBasligi, Ayarlar.ApiKey);
        using HttpResponseMessage yanit = await KorumaliAsync(() => _http.SendAsync(istek, token), iptal).ConfigureAwait(false);
        if (!yanit.IsSuccessStatusCode)
            throw await DurumHatasiOlusturAsync(yanit, token, iptal).ConfigureAwait(false);

        string govde = await KorumaliAsync(() => yanit.Content.ReadAsStringAsync(token), iptal).ConfigureAwait(false);
        return ModelListesiniCoz(govde);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_kapatildi)
            return;
        _kapatildi = true;
        _http.Dispose();
    }

    /// <summary>Geçmişin tamamını Gemini'nin beklediği JSON gövdesine çevirip POST isteği hazırlar.</summary>
    private HttpRequestMessage IstekOlustur(SohbetOturumu oturum)
    {
        string? sistemTalimati = oturum.Kisilik?.SistemTalimati;
        var govde = new
        {
            contents = oturum.Mesajlar.Select(m => new
            {
                role = m.Rol == Rol.Kullanici ? "user" : "model",
                parts = new[] { new { text = m.Metin } }
            }),
            systemInstruction = string.IsNullOrWhiteSpace(sistemTalimati)
                ? null
                : new { parts = new[] { new { text = sistemTalimati } } },
            generationConfig = new { temperature = Ayarlar.Sicaklik }
        };

        string json = JsonSerializer.Serialize(govde, JsonAyarlari);
        var adres = new Uri($"{Ayarlar.Endpoint}/{Uri.EscapeDataString(Ayarlar.Model)}:streamGenerateContent?alt=sse");
        var istek = new HttpRequestMessage(HttpMethod.Post, adres)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        istek.Headers.Add(ApiAnahtariBasligi, Ayarlar.ApiKey);
        istek.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        return istek;
    }

    /// <summary>Tek bir SSE olayının JSON verisinden metin parçasını ve varsa bitiş nedenini çıkarır.</summary>
    private static (string Metin, string? BitisNedeni) OlayiCoz(string veri)
    {
        try
        {
            using JsonDocument belge = JsonDocument.Parse(veri);
            JsonElement kok = belge.RootElement;

            if (kok.TryGetProperty("error", out JsonElement hata))
            {
                string? ayrinti = hata.TryGetProperty("message", out JsonElement m) ? m.GetString() : null;
                int kod = hata.TryGetProperty("code", out JsonElement k) && k.TryGetInt32(out int sayi) ? sayi : 500;
                throw new SohbetHatasi(HataNedeni.SunucuHatasi, "Gemini yanıt verirken bir hata bildirdi. Tekrar deneyin.", kod, ayrinti);
            }

            if (kok.TryGetProperty("promptFeedback", out JsonElement geriBildirim) &&
                geriBildirim.TryGetProperty("blockReason", out _))
                throw new SohbetHatasi(HataNedeni.IcerikEngellendi, "Mesajınız Gemini'nin güvenlik filtresine takıldı. Farklı bir ifadeyle deneyin.");

            var metin = new StringBuilder();
            string? bitisNedeni = null;
            if (kok.TryGetProperty("candidates", out JsonElement adaylar) && adaylar.GetArrayLength() > 0)
            {
                JsonElement aday = adaylar[0];
                if (aday.TryGetProperty("finishReason", out JsonElement neden))
                    bitisNedeni = neden.GetString();

                if (aday.TryGetProperty("content", out JsonElement icerik) &&
                    icerik.TryGetProperty("parts", out JsonElement parcalar))
                {
                    foreach (JsonElement parca in parcalar.EnumerateArray())
                    {
                        // "Düşünme" parçaları kullanıcıya gösterilmez.
                        bool dusunce = parca.TryGetProperty("thought", out JsonElement d) && d.ValueKind == JsonValueKind.True;
                        if (!dusunce && parca.TryGetProperty("text", out JsonElement yazi))
                            metin.Append(yazi.GetString());
                    }
                }
            }

            return (metin.ToString(), bitisNedeni);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // InvalidOperationException: beklenen alan farklı türde geldi (ör. dizi yerine metin).
            throw new SohbetHatasi(HataNedeni.BozukYanit, "Gemini'den gelen yanıt çözümlenemedi (bozuk veri).", ex);
        }
    }

    /// <summary>{"models":[{"name":"models/...","supportedGenerationMethods":[...]}]} yanıtından Gemini model adlarını çıkarır.</summary>
    private static IReadOnlyList<string> ModelListesiniCoz(string govde)
    {
        const string OnEk = "models/";
        try
        {
            using JsonDocument belge = JsonDocument.Parse(govde);
            var adlar = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            if (belge.RootElement.TryGetProperty("models", out JsonElement modeller))
            {
                foreach (JsonElement model in modeller.EnumerateArray())
                {
                    string? ad = model.TryGetProperty("name", out JsonElement n) ? n.GetString() : null;
                    bool metinUretir = model.TryGetProperty("supportedGenerationMethods", out JsonElement yontemler) &&
                                       yontemler.EnumerateArray().Any(y => y.GetString() == "generateContent");
                    if (ad is null || !metinUretir)
                        continue;
                    if (ad.StartsWith(OnEk, StringComparison.Ordinal))
                        ad = ad[OnEk.Length..];
                    if (ad.StartsWith("gemini", StringComparison.OrdinalIgnoreCase) && !SohbetDisiModel(ad))
                        adlar.Add(ad);
                }
            }
            return adlar.ToList();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new SohbetHatasi(HataNedeni.BozukYanit, "Model listesi çözümlenemedi (bozuk veri).", ex);
        }
    }

    /// <summary>Görsel, ses, transkripsiyon gibi sohbet için uygun olmayan modelleri ayıklar.</summary>
    private static bool SohbetDisiModel(string ad) =>
        new[] { "tts", "image", "transcribe", "robotics", "computer-use", "banana" }
            .Any(k => ad.Contains(k, StringComparison.OrdinalIgnoreCase));

    /// <summary>Başarısız HTTP durumunu kullanıcıya uygun Türkçe bir <see cref="SohbetHatasi"/>'na çevirir.</summary>
    private async Task<SohbetHatasi> DurumHatasiOlusturAsync(HttpResponseMessage yanit, CancellationToken token, CancellationToken iptal)
    {
        string govde = string.Empty;
        try
        {
            govde = await yanit.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException ||
                                   (ex is OperationCanceledException && !iptal.IsCancellationRequested))
        {
            // Gövde okunamasa da durum kodu hatayı açıklamaya yeter.
        }

        int kod = (int)yanit.StatusCode;
        string? ayrinti = HataAyrintisiniOku(govde);
        bool anahtarGecersiz = govde.Contains("API_KEY_INVALID", StringComparison.Ordinal) ||
                               govde.Contains("API key not valid", StringComparison.OrdinalIgnoreCase);

        (HataNedeni neden, string mesaj) = kod switch
        {
            400 when anahtarGecersiz => (HataNedeni.YetkiHatasi, "API anahtarı geçersiz. appsettings.json dosyasındaki anahtarı kontrol edin."),
            400 => (HataNedeni.GecersizIstek, "Gemini isteği geçersiz buldu (400). Model adını ve ayarları kontrol edin."),
            401 or 403 => (HataNedeni.YetkiHatasi, $"Gemini erişimi reddetti ({kod}). API anahtarını ve modele erişim izninizi kontrol edin."),
            404 => (HataNedeni.ModelBulunamadi, $"\"{Ayarlar.Model}\" modeli bulunamadı (404). Ayarlardan geçerli bir model seçin."),
            429 => (HataNedeni.KotaAsildi, "İstek sınırı aşıldı (429). Bir süre bekleyip tekrar deneyin."),
            >= 500 => (HataNedeni.SunucuHatasi, $"Gemini sunucusunda geçici bir sorun var ({kod}). Biraz sonra tekrar deneyin."),
            _ => (HataNedeni.Bilinmeyen, $"Gemini beklenmeyen bir yanıt verdi ({kod}).")
        };
        return new SohbetHatasi(neden, mesaj, kod, ayrinti);
    }

    /// <summary>{"error":{"message":"..."}} biçimindeki gövdeden açıklamayı alır; çözülemezse null döner.</summary>
    private static string? HataAyrintisiniOku(string govde)
    {
        if (string.IsNullOrWhiteSpace(govde))
            return null;
        try
        {
            using JsonDocument belge = JsonDocument.Parse(govde);
            JsonElement kok = belge.RootElement;
            if (kok.ValueKind == JsonValueKind.Array && kok.GetArrayLength() > 0)
                kok = kok[0];
            return kok.ValueKind == JsonValueKind.Object &&
                   kok.TryGetProperty("error", out JsonElement hata) &&
                   hata.TryGetProperty("message", out JsonElement mesaj)
                ? mesaj.GetString()
                : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Hiç metin gelmediğinde bitiş nedenine göre uygun hatayı seçer.</summary>
    private static SohbetHatasi BosYanitHatasi(string? bitisNedeni) => bitisNedeni switch
    {
        "SAFETY" or "PROHIBITED_CONTENT" or "BLOCKLIST" or "SPII" or "RECITATION" =>
            new SohbetHatasi(HataNedeni.IcerikEngellendi, "Yanıt Gemini'nin içerik filtresine takıldı. Sorunuzu farklı ifade edin."),
        _ => new SohbetHatasi(HataNedeni.BozukYanit, "Gemini boş bir yanıt döndürdü. Tekrar deneyin.")
    };

    /// <summary>
    /// Ağ çağrısını çalıştırır; kullanıcı iptali dışındaki tüm ağ hatalarını <see cref="SohbetHatasi"/>'na çevirir.
    /// </summary>
    private async Task<T> KorumaliAsync<T>(Func<Task<T>> islem, CancellationToken kullaniciIptali)
    {
        try
        {
            return await islem().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (kullaniciIptali.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            throw new SohbetHatasi(HataNedeni.ZamanAsimi,
                $"Gemini {Ayarlar.ZamanAsimi.TotalSeconds:0} saniye içinde yanıt vermedi. Bağlantınızı kontrol edip tekrar deneyin.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new SohbetHatasi(HataNedeni.BaglantiHatasi,
                "Gemini sunucusuna bağlanılamadı. İnternet bağlantınızı ve ayarlardaki adresi kontrol edin.", ex);
        }
        catch (IOException ex)
        {
            throw new SohbetHatasi(HataNedeni.BaglantiHatasi, "Yanıt alınırken bağlantı koptu. Tekrar deneyin.", ex);
        }
    }

    /// <summary>Gönderim başarısız olunca kullanıcının mesajını geçmişten çıkarır.</summary>
    private static void GeriAl(SohbetOturumu oturum, Mesaj kullaniciMesaji)
    {
        int indeks = oturum.Mesajlar.FindLastIndex(m => ReferenceEquals(m, kullaniciMesaji));
        if (indeks >= 0)
            oturum.Mesajlar.RemoveAt(indeks);
    }
}
