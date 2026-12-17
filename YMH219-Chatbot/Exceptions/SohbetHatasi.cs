namespace YMH219Chatbot.Exceptions;

/// <summary>
/// Sohbet sırasında oluşan, kullanıcıya gösterilebilecek hata. <see cref="Exception.Message"/> her zaman Türkçedir.
/// </summary>
public sealed class SohbetHatasi : Exception
{
    /// <summary>HTTP durum kodu olmayan hatalar için.</summary>
    public SohbetHatasi(HataNedeni neden, string mesaj, Exception? icHata = null)
        : base(mesaj, icHata)
    {
        Neden = neden;
    }

    /// <summary>Gemini'nin hata durum koduyla döndüğü durumlar için.</summary>
    public SohbetHatasi(HataNedeni neden, string mesaj, int durumKodu, string? ayrinti)
        : base(mesaj)
    {
        Neden = neden;
        DurumKodu = durumKodu;
        Ayrinti = ayrinti;
    }

    /// <summary>Hatanın türü.</summary>
    public HataNedeni Neden { get; }

    /// <summary>Varsa HTTP durum kodu (ör. 429).</summary>
    public int? DurumKodu { get; }

    /// <summary>Varsa Gemini'nin kendi (İngilizce) hata açıklaması.</summary>
    public string? Ayrinti { get; }
}
