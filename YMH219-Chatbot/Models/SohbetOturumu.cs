namespace YMH219Chatbot.Models;

/// <summary>Kendi başlığı, kişiliği ve mesaj geçmişi olan tek bir sohbet.</summary>
public sealed class SohbetOturumu
{
    /// <summary>Henüz adlandırılmamış oturumların başlığı.</summary>
    public const string VarsayilanBaslik = "Yeni sohbet";

    /// <summary>Oturumu dosyada ve listede ayırt eden kimlik.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Sohbet listesinde görünen başlık.</summary>
    public string Baslik { get; set; } = VarsayilanBaslik;

    /// <summary>Bu oturumda kullanılan kişilik (sistem talimatı).</summary>
    public Kisilik Kisilik { get; set; } = Kisilik.Varsayilan;

    /// <summary>Gemini'ye bağlam olarak gönderilen mesaj geçmişi (eskiden yeniye).</summary>
    public List<Mesaj> Mesajlar { get; init; } = [];

    /// <summary>Oturumun oluşturulduğu an.</summary>
    public DateTime OlusturulmaZamani { get; init; } = DateTime.Now;
}
