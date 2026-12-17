using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Models;

namespace YMH219Chatbot.Services;

/// <summary>
/// Sohbet oturumlarını her biri ayrı bir JSON dosyası ({Id}.json) olacak şekilde saklar ve yükler.
/// Bozuk dosyalar uygulamayı durdurmaz; atlanır ve adları bildirilir.
/// </summary>
public sealed class OturumDeposu
{
    private const string Uzanti = ".json";

    private static readonly JsonSerializerOptions JsonAyarlari = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Türkçe karakterler dosyada okunur kalsın.
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    /// <summary>Depoyu verilen klasörle oluşturur (klasör ilk kayıtta açılır).</summary>
    public OturumDeposu(string klasor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(klasor);
        Klasor = klasor;
    }

    /// <summary>%AppData%\YMH219-Chatbot\sohbetler</summary>
    public static string VarsayilanKlasor => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YMH219-Chatbot", "sohbetler");

    /// <summary>Oturum dosyalarının bulunduğu klasör.</summary>
    public string Klasor { get; }

    /// <summary>Klasördeki tüm oturumları okur; okunamayan dosyaları atlayıp listeler.</summary>
    public OturumYuklemeSonucu TumunuYukle()
    {
        var oturumlar = new List<SohbetOturumu>();
        var bozukDosyalar = new List<string>();
        if (!Directory.Exists(Klasor))
            return new OturumYuklemeSonucu(oturumlar, bozukDosyalar);

        string[] dosyalar;
        try
        {
            dosyalar = Directory.GetFiles(Klasor, "*" + Uzanti);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SohbetHatasi(HataNedeni.DosyaHatasi, "Kayıtlı sohbetlerin klasörü okunamadı.", ex);
        }

        var gorulenler = new HashSet<Guid>();
        foreach (string dosya in dosyalar.Order(StringComparer.OrdinalIgnoreCase))
        {
            SohbetOturumu? oturum = DosyadanOku(dosya);
            if (oturum is null || !gorulenler.Add(oturum.Id))
                bozukDosyalar.Add(Path.GetFileName(dosya));
            else
                oturumlar.Add(oturum);
        }

        oturumlar.Sort((a, b) => SonEtkinlik(b).CompareTo(SonEtkinlik(a)));
        return new OturumYuklemeSonucu(oturumlar, bozukDosyalar);
    }

    /// <summary>Oturumu önce geçici dosyaya yazar, sonra asıl dosyanın yerine koyar (yarım kayıt kalmaz).</summary>
    public void Kaydet(SohbetOturumu oturum)
    {
        ArgumentNullException.ThrowIfNull(oturum);
        string hedef = DosyaYolu(oturum.Id);
        string gecici = hedef + ".tmp";
        try
        {
            Directory.CreateDirectory(Klasor);
            File.WriteAllText(gecici, JsonSerializer.Serialize(oturum, JsonAyarlari));
            File.Move(gecici, hedef, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SohbetHatasi(HataNedeni.DosyaHatasi, $"\"{oturum.Baslik}\" sohbeti kaydedilemedi.", ex);
        }
    }

    /// <summary>Oturumun dosyasını siler; dosya yoksa bir şey yapmaz.</summary>
    public void Sil(Guid id)
    {
        try
        {
            File.Delete(DosyaYolu(id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SohbetHatasi(HataNedeni.DosyaHatasi, "Sohbet dosyası silinemedi.", ex);
        }
    }

    /// <summary>Tek dosyayı okuyup doğrular; okunamaz ya da eksikse null döner.</summary>
    private static SohbetOturumu? DosyadanOku(string dosya)
    {
        try
        {
            SohbetOturumu? oturum = JsonSerializer.Deserialize<SohbetOturumu>(File.ReadAllText(dosya), JsonAyarlari);
            if (oturum is null || oturum.Id == Guid.Empty || oturum.Mesajlar is null || string.IsNullOrWhiteSpace(oturum.Baslik))
                return null;
            if (oturum.Mesajlar.Any(m => m is null || m.Metin is null || !Enum.IsDefined(m.Rol)))
                return null;
            if (oturum.Kisilik is null || string.IsNullOrWhiteSpace(oturum.Kisilik.Ad) || oturum.Kisilik.SistemTalimati is null)
                oturum.Kisilik = Kisilik.Varsayilan;
            return oturum;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    private string DosyaYolu(Guid id) => Path.Combine(Klasor, id.ToString("N") + Uzanti);

    private static DateTime SonEtkinlik(SohbetOturumu oturum) =>
        oturum.Mesajlar.Count > 0 ? oturum.Mesajlar[^1].Zaman : oturum.OlusturulmaZamani;
}
