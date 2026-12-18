using System.Text.Json;
using YMH219Chatbot.Exceptions;

namespace YMH219Chatbot.Services;

/// <summary>
/// Kullanıcının Ayarlar penceresinde seçtiği model ve sıcaklığı saklar.
/// API anahtarı burada tutulmaz; o yalnızca appsettings.json'dadır.
/// </summary>
public sealed class AyarDeposu
{
    /// <summary>Depoyu verilen dosya yoluyla oluşturur.</summary>
    public AyarDeposu(string dosyaYolu)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dosyaYolu);
        DosyaYolu = dosyaYolu;
    }

    /// <summary>%AppData%\YMH219-Chatbot\ayarlar.json</summary>
    public static string VarsayilanDosya => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YMH219-Chatbot", "ayarlar.json");

    /// <summary>Tercihlerin saklandığı dosya.</summary>
    public string DosyaYolu { get; }

    /// <summary>
    /// Kayıtlı model ve sıcaklığı ayarlara uygular. Dosya bozuksa ayarlara dokunmaz ve false döner;
    /// dosyanın hiç olmaması hata değildir.
    /// </summary>
    public bool Uygula(GeminiAyarlari ayarlar)
    {
        ArgumentNullException.ThrowIfNull(ayarlar);
        if (!File.Exists(DosyaYolu))
            return true;
        try
        {
            using JsonDocument belge = JsonDocument.Parse(File.ReadAllText(DosyaYolu));
            JsonElement kok = belge.RootElement;
            if (kok.ValueKind != JsonValueKind.Object)
                return false;

            if (kok.TryGetProperty("Model", out JsonElement model) && model.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(model.GetString()))
                ayarlar.Model = model.GetString()!;
            if (kok.TryGetProperty("Sicaklik", out JsonElement sicaklik) && sicaklik.ValueKind == JsonValueKind.Number &&
                sicaklik.GetDouble() is >= 0 and <= 1)
                ayarlar.Sicaklik = sicaklik.GetDouble();
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Ayarlardaki model ve sıcaklığı dosyaya yazar.</summary>
    public void Kaydet(GeminiAyarlari ayarlar)
    {
        ArgumentNullException.ThrowIfNull(ayarlar);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DosyaYolu)!);
            string json = JsonSerializer.Serialize(new { ayarlar.Model, ayarlar.Sicaklik },
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(DosyaYolu, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SohbetHatasi(HataNedeni.DosyaHatasi, "Ayarlar kaydedilemedi.", ex);
        }
    }
}
