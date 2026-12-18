using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Models;

namespace YMH219Chatbot.UI;

/// <summary>Mesaj gönderme, yanıtı kelime kelime akıtma, durdurma ve son yanıtı yeniden oluşturma.</summary>
public sealed partial class MainForm
{
    /// <summary>Ekrana yazılan kelimeler arasındaki bekleme; yanıtın akarak görünmesini sağlar.</summary>
    private static readonly TimeSpan KelimeAraligi = TimeSpan.FromMilliseconds(18);
    private static readonly Regex KelimeDeseni = new(@"\S+\s*|\s+", RegexOptions.Compiled);

    private CancellationTokenSource? _iptalKaynagi;
    private bool _kapatmaIstendi;

    private bool GonderimSuruyor => _iptalKaynagi is not null;

    /// <summary>Kutudaki mesajı gönderir; /temizle komutunu ve boş mesajı burada ayırır.</summary>
    private async Task MesajGonderAsync()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (_servis is null || oturum is null || GonderimSuruyor)
            return;

        string metin = _txtMesaj.Text;
        if (metin.Trim().Equals(TemizleKomutu, StringComparison.OrdinalIgnoreCase))
        {
            if (SohbetiTemizle())
                _txtMesaj.Clear();
            _txtMesaj.Focus();
            return;
        }
        if (string.IsNullOrWhiteSpace(metin))
        {
            DurumYaz("Boş mesaj gönderilemez.", Tema.Amber);
            _txtMesaj.Focus();
            return;
        }

        bool ilkMesaj = oturum.Mesajlar.Count == 0;
        _txtMesaj.Clear();
        if (ilkMesaj)
            _gorunum.MesajlariGoster([]); // Karşılama notunu kaldır.
        _gorunum.MesajEkle(new Mesaj(Rol.Kullanici, metin.Trim(), DateTime.Now));

        bool tamamlandi = await YanitiAkitAsync(iptal => _servis.GonderAsync(metin, iptal), yenidenOlusturma: false);
        if (tamamlandi && ilkMesaj)
            BasligiOtomatikBelirle(oturum, metin);
        else if (!tamamlandi && _txtMesaj.TextLength == 0)
            _txtMesaj.Text = metin; // Gönderilemeyen mesaj kaybolmasın.

        if (!IsDisposed)
            _txtMesaj.Focus();
    }

    /// <summary>Son soruya yeni bir yanıt ister.</summary>
    private async Task YenidenOlusturAsync()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (_servis is null || oturum is null || GonderimSuruyor ||
            oturum.Mesajlar.Count < 2 || oturum.Mesajlar[^1].Rol != Rol.Model)
            return;

        // Eski yanıtı ekrandan kaldır; soru yerinde kalır, yeni yanıt altına akar.
        _gorunum.MesajlariGoster(oturum.Mesajlar.Take(oturum.Mesajlar.Count - 1));
        await YanitiAkitAsync(iptal => _servis.SonYanitiYenidenOlusturAsync(iptal), yenidenOlusturma: true);
    }

    /// <summary>Akan yanıtı iptal eder.</summary>
    private void Durdur()
    {
        if (_iptalKaynagi is { IsCancellationRequested: false } kaynak)
        {
            DurumYaz("Durduruluyor…", Tema.SolukMetin);
            kaynak.Cancel();
        }
    }

    /// <summary>
    /// Servisin verdiği parçaları kelime kelime ekrana yazar. Arayüz iş parçacığı beklemez,
    /// pencere donmaz. Tamamlanırsa true, durdurulur ya da hata olursa false döner.
    /// </summary>
    private async Task<bool> YanitiAkitAsync(Func<CancellationToken, IAsyncEnumerable<string>> akisOlustur, bool yenidenOlusturma)
    {
        using var iptalKaynagi = new CancellationTokenSource();
        _iptalKaynagi = iptalKaynagi;
        DugmeleriGuncelle();
        DurumYaz("Asistan düşünüyor…", Tema.Amber);
        _gorunum.AsistanBaslat();

        var tamYanit = new StringBuilder();
        var sure = Stopwatch.StartNew();
        try
        {
            await foreach (string parca in akisOlustur(iptalKaynagi.Token))
            {
                if (tamYanit.Length == 0)
                {
                    DurumYaz("Asistan yazıyor…", Tema.Amber);
                    DurumCubugunuGuncelle(); // Gönderilen mesaj artık geçmişte.
                }
                foreach (Match kelime in KelimeDeseni.Matches(parca))
                {
                    _gorunum.AkisEkle(kelime.Value);
                    tamYanit.Append(kelime.Value);
                    await Task.Delay(KelimeAraligi, iptalKaynagi.Token);
                }
            }

            _gorunum.AsistanBitir(tamYanit.ToString());
            DurumYaz($"Yanıt tamamlandı ({sure.Elapsed.TotalSeconds:0.0} sn).", Tema.SolukMetin);
            if (AktifOturum is { } oturum)
                OturumuKaydet(oturum); // Başarısız gönderimde geçmiş değişmediği için kayda gerek yok.
            return true;
        }
        catch (OperationCanceledException)
        {
            // Durdurmak hata değildir: geçmiş servis tarafından eski haline döndü, ekran da ona uyar.
            OturumuGoster();
            _gorunum.NotEkle(yenidenOlusturma
                ? "Yanıt durduruldu. Önceki yanıt korundu."
                : "Yanıt durduruldu. Mesajınız yeniden gönderebilmeniz için kutuya geri kondu.", Tema.SolukMetin);
            DurumYaz("Yanıt durduruldu.", Tema.SolukMetin);
            return false;
        }
        catch (SohbetHatasi hata)
        {
            // Bu iki durumda nedeni yalnızca Gemini'nin kendi açıklaması gösterir.
            bool ayrintiGerekli = hata.Neden is HataNedeni.GecersizIstek or HataNedeni.Bilinmeyen;
            HataGoster(ayrintiGerekli && hata.Ayrinti is not null ? $"{hata.Message} Ayrıntı: {hata.Ayrinti}" : hata.Message);
            return false;
        }
        catch (Exception hata) when (hata is InvalidOperationException or HttpRequestException or IOException)
        {
            HataGoster("Beklenmeyen bir hata oluştu: " + hata.Message);
            return false;
        }
        finally
        {
            _iptalKaynagi = null;
            if (!IsDisposed)
            {
                DugmeleriGuncelle();
                DurumCubugunuGuncelle();
                _lstOturumlar.Invalidate();
            }
            if (_kapatmaIstendi)
                BeginInvoke(Close);
        }
    }

    /// <summary>Ekranı geçmişe göre yeniler, akışa kırmızı bir sistem notu düşer ve durum çubuğunu uyarır.</summary>
    private void HataGoster(string mesaj)
    {
        OturumuGoster();
        _gorunum.NotEkle("⚠ " + mesaj, Tema.Kirmizi);
        DurumYaz("Hata: " + mesaj, Tema.Kirmizi);
    }

    /// <summary>Gönderim sürerken düğmeleri, listeyi ve mesaj kutusunu kilitler; bitince açar.</summary>
    private void DugmeleriGuncelle()
    {
        bool suruyor = GonderimSuruyor;
        bool hazir = _servis is not null && !suruyor;
        SohbetOturumu? oturum = AktifOturum;

        _btnGonder.Enabled = hazir;
        _btnDurdur.Enabled = suruyor;
        _btnYeniden.Enabled = hazir && oturum is { Mesajlar.Count: >= 2 } && oturum.Mesajlar[^1].Rol == Rol.Model;
        _txtMesaj.ReadOnly = suruyor;
        _lstOturumlar.Enabled = !suruyor;
        _btnYeni.Enabled = !suruyor;
        _btnAdlandir.Enabled = !suruyor;
        _btnSil.Enabled = !suruyor;
        _btnAyarlar.Enabled = hazir;
        _btnKisilik.Enabled = !suruyor && oturum is not null;
        _btnDisaAktar.Enabled = !suruyor && oturum is { Mesajlar.Count: > 0 };
        _btnTemizle.Enabled = !suruyor && oturum is { Mesajlar.Count: > 0 };
    }
}
