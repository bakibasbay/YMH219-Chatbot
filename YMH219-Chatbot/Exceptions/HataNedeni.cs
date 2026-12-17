namespace YMH219Chatbot.Exceptions;

/// <summary>Bir <see cref="SohbetHatasi"/>'nın türü; arayüz buna göre farklı uyarı gösterebilir.</summary>
public enum HataNedeni
{
    /// <summary>Boş ya da yalnızca boşluktan oluşan mesaj.</summary>
    BosMesaj,

    /// <summary>Önceki yanıt sürerken yeni bir işlem istendi.</summary>
    GonderimSuruyor,

    /// <summary>Yeniden oluşturulacak bir model yanıtı yok.</summary>
    YanitYok,

    /// <summary>Sohbet ya da ayar dosyası okunamadı veya yazılamadı.</summary>
    DosyaHatasi,

    /// <summary>appsettings.json eksik, bozuk ya da değerleri geçersiz.</summary>
    AyarHatasi,

    /// <summary>Gemini isteği geçersiz buldu (400).</summary>
    GecersizIstek,

    /// <summary>API anahtarı geçersiz ya da erişim reddedildi (400 API_KEY_INVALID, 401, 403).</summary>
    YetkiHatasi,

    /// <summary>Ayarlardaki model bulunamadı (404).</summary>
    ModelBulunamadi,

    /// <summary>İstek sınırı aşıldı (429).</summary>
    KotaAsildi,

    /// <summary>Gemini sunucusunda hata (5xx).</summary>
    SunucuHatasi,

    /// <summary>Sunucuya ulaşılamadı ya da bağlantı koptu.</summary>
    BaglantiHatasi,

    /// <summary>Yanıt belirlenen sürede gelmedi.</summary>
    ZamanAsimi,

    /// <summary>Yanıt çözümlenemedi ya da boş geldi.</summary>
    BozukYanit,

    /// <summary>İstek veya yanıt Gemini'nin güvenlik filtresine takıldı.</summary>
    IcerikEngellendi,

    /// <summary>Beklenmeyen başka bir HTTP durumu.</summary>
    Bilinmeyen
}
