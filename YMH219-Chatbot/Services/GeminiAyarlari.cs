using System.Globalization;
using System.Text.Json;
using YMH219Chatbot.Exceptions;

namespace YMH219Chatbot.Services;

/// <summary>Gemini bağlantı ayarları. appsettings.json içindeki "Gemini" bölümünden okunur.</summary>
public sealed class GeminiAyarlari
{
    /// <summary>Ayar dosyasının adı (uygulama klasöründe aranır).</summary>
    public const string DosyaAdi = "appsettings.json";

    private const string VarsayilanEndpoint = "https://generativelanguage.googleapis.com/v1beta/models";
    private const int VarsayilanZamanAsimiSaniye = 60;
    private const double VarsayilanSicaklik = 0.7;

    private string _model = string.Empty;
    private double _sicaklik;

    /// <summary>Ayarları doğrudan değerlerle oluşturur; geçersiz değerde <see cref="ArgumentException"/> fırlatır.</summary>
    public GeminiAyarlari(string apiKey, string endpoint, string model, TimeSpan zamanAsimi, double sicaklik = VarsayilanSicaklik)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException("API anahtarı boş olamaz.");
        if (apiKey.Trim().Any(c => c is <= ' ' or > '~'))
            throw new ArgumentException("API anahtarı boşluk, satır sonu ya da Türkçe harf içeremez. Anahtarı yeniden kopyalayın.");
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? adres) ||
            (adres.Scheme != Uri.UriSchemeHttps && adres.Scheme != Uri.UriSchemeHttp))
            throw new ArgumentException("Endpoint geçerli bir http/https adresi olmalıdır.");
        if (zamanAsimi <= TimeSpan.Zero)
            throw new ArgumentException("Zaman aşımı sıfırdan büyük olmalıdır.");

        ApiKey = apiKey.Trim();
        Endpoint = endpoint.Trim().TrimEnd('/');
        ZamanAsimi = zamanAsimi;
        Model = model;
        Sicaklik = sicaklik;
    }

    /// <summary>x-goog-api-key başlığında gönderilen anahtar. Hiçbir yerde gösterilmez.</summary>
    public string ApiKey { get; }

    /// <summary>Model adresinin kökü (ör. .../v1beta/models).</summary>
    public string Endpoint { get; }

    /// <summary>Yanıt gelmeden geçebilecek en uzun süre.</summary>
    public TimeSpan ZamanAsimi { get; }

    /// <summary>Kullanılan Gemini modeli; ayarlar penceresinden değiştirilebilir.</summary>
    public string Model
    {
        get => _model;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Model adı boş olamaz.");
            _model = value.Trim();
        }
    }

    /// <summary>Yanıtların yaratıcılığı (0 = tutarlı, 2 = en yaratıcı).</summary>
    public double Sicaklik
    {
        get => _sicaklik;
        set
        {
            if (value is not (>= 0 and <= 2))
                throw new ArgumentException("Sıcaklık 0 ile 2 arasında olmalıdır.");
            _sicaklik = value;
        }
    }

    /// <summary>
    /// Ayarları JSON dosyasından okur. Dosya yoksa, bozuksa ya da anahtar girilmemişse
    /// <see cref="HataNedeni.AyarHatasi"/> nedenli <see cref="SohbetHatasi"/> fırlatır.
    /// </summary>
    /// <param name="dosyaYolu">Boş bırakılırsa uygulama klasöründeki appsettings.json okunur.</param>
    public static GeminiAyarlari DosyadanYukle(string? dosyaYolu = null)
    {
        dosyaYolu ??= Path.Combine(AppContext.BaseDirectory, DosyaAdi);
        if (!File.Exists(dosyaYolu))
            throw AyarHatasi($"{DosyaAdi} bulunamadı. appsettings.ornek.json dosyasını {DosyaAdi} adıyla kopyalayıp Gemini API anahtarınızı yazın.");

        try
        {
            var secenekler = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            using JsonDocument belge = JsonDocument.Parse(File.ReadAllText(dosyaYolu), secenekler);

            if (belge.RootElement.ValueKind != JsonValueKind.Object ||
                !belge.RootElement.TryGetProperty("Gemini", out JsonElement bolum) ||
                bolum.ValueKind != JsonValueKind.Object)
                throw AyarHatasi($"{DosyaAdi} içinde \"Gemini\" bölümü yok.");

            string apiKey = MetinOku(bolum, "ApiKey");
            if (apiKey.Length == 0 || apiKey.StartsWith("BURAYA", StringComparison.OrdinalIgnoreCase))
                throw AyarHatasi($"API anahtarı girilmemiş. {DosyaAdi} dosyasındaki Gemini:ApiKey değerini doldurun.");

            string model = MetinOku(bolum, "Model");
            if (model.Length == 0)
                throw AyarHatasi($"Model adı girilmemiş. {DosyaAdi} dosyasındaki Gemini:Model değerini doldurun.");

            string endpoint = MetinOku(bolum, "Endpoint");
            double saniye = SayiOku(bolum, "TimeoutSeconds", VarsayilanZamanAsimiSaniye);
            if (saniye is not (>= 5 and <= 600))
                throw AyarHatasi("TimeoutSeconds 5 ile 600 saniye arasında olmalıdır.");
            double sicaklik = SayiOku(bolum, "Temperature", VarsayilanSicaklik);

            return new GeminiAyarlari(
                apiKey,
                endpoint.Length == 0 ? VarsayilanEndpoint : endpoint,
                model,
                TimeSpan.FromSeconds(saniye),
                sicaklik);
        }
        catch (JsonException ex)
        {
            throw AyarHatasi($"{DosyaAdi} geçerli bir JSON dosyası değil.", ex);
        }
        catch (ArgumentException ex)
        {
            throw AyarHatasi($"{DosyaAdi} içinde geçersiz değer: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw AyarHatasi($"{DosyaAdi} okunamadı.", ex);
        }
    }

    private static string MetinOku(JsonElement bolum, string ad) =>
        bolum.TryGetProperty(ad, out JsonElement deger) && deger.ValueKind == JsonValueKind.String
            ? deger.GetString()!.Trim()
            : string.Empty;

    /// <summary>Sayıyı hem JSON sayısı hem de metin ("60") olarak kabul eder.</summary>
    private static double SayiOku(JsonElement bolum, string ad, double varsayilan)
    {
        if (!bolum.TryGetProperty(ad, out JsonElement deger))
            return varsayilan;
        if (deger.ValueKind == JsonValueKind.Number)
            return deger.GetDouble();
        if (deger.ValueKind == JsonValueKind.String &&
            double.TryParse(deger.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double sonuc))
            return sonuc;
        throw AyarHatasi($"{DosyaAdi} içindeki Gemini:{ad} değeri sayı olmalıdır.");
    }

    private static SohbetHatasi AyarHatasi(string mesaj, Exception? icHata = null) =>
        new(HataNedeni.AyarHatasi, mesaj, icHata);
}
