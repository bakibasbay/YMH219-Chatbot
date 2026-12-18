namespace YMH219Chatbot.Exceptions;

/// <summary>
/// Sohbet sırasında oluşan, kullanıcıya gösterilebilecek hata. <see cref="Exception.Message"/> her zaman Türkçedir.
/// </summary>
public sealed class SohbetHatasi : Exception
{
    /// <summary>Hatayı türü, Türkçe mesajı ve varsa Gemini'nin açıklamasıyla oluşturur.</summary>
    public SohbetHatasi(HataNedeni neden, string mesaj, Exception? icHata = null, string? ayrinti = null)
        : base(mesaj, icHata)
    {
        Neden = neden;
        Ayrinti = ayrinti;
    }

    /// <summary>Hatanın türü.</summary>
    public HataNedeni Neden { get; }

    /// <summary>Varsa Gemini'nin kendi (İngilizce) hata açıklaması.</summary>
    public string? Ayrinti { get; }
}
