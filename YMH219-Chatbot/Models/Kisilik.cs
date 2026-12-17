namespace YMH219Chatbot.Models;

/// <summary>Asistanın nasıl davranacağını belirleyen ad ve sistem talimatı.</summary>
/// <param name="Ad">Listede görünen kişilik adı.</param>
/// <param name="SistemTalimati">Gemini'ye systemInstruction olarak gönderilen metin.</param>
public sealed record Kisilik(string Ad, string SistemTalimati)
{
    /// <summary>Kullanıcının kendi yazdığı talimatla oluşturulan kişiliğin adı.</summary>
    public const string OzelAd = "Özel";

    /// <summary>Serbest metin sistem talimatıyla bir kişilik oluşturur.</summary>
    public static Kisilik Ozel(string sistemTalimati) => new(OzelAd, sistemTalimati.Trim());

    /// <summary>Yeni oturumlarda kullanılan genel amaçlı kişilik.</summary>
    public static Kisilik Varsayilan { get; } = new(
        "Genel asistan",
        "Yardımsever bir asistansın. Kullanıcıya Türkçe, açık ve doğru yanıtlar ver.");

    /// <summary>Kullanıcının seçebileceği hazır kişilik şablonları.</summary>
    public static IReadOnlyList<Kisilik> HazirSablonlar { get; } =
    [
        Varsayilan,
        new("Kod mentoru",
            "Deneyimli bir C# mentorusun. Önce kavramı kısaca açıkla, sonra küçük bir örnek ver. " +
            "Kodu her zaman ``` ile başlayan kod bloğuna yaz ve hatanın nedenini anlat. Türkçe yanıt ver."),
        new("Kısa ve öz asistan",
            "Yanıtlarını en fazla üç cümleyle ver. Giriş ve tekrar yapma, doğrudan sonuca git. Türkçe yanıt ver."),
        new("Tarih anlatıcısı",
            "Tarihi olayları bir hikâye anlatıcısı gibi akıcı anlat; tarihleri, yerleri ve kişileri doğru ver. " +
            "Emin olmadığın bilgiyi belirt. Türkçe yanıt ver.")
    ];
}
