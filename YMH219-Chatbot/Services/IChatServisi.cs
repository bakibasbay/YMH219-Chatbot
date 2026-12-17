using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Models;

namespace YMH219Chatbot.Services;

/// <summary>
/// Arayüzün sohbet için kullandığı tek kapı. HTTP ve JSON ayrıntıları bu sözleşmenin arkasında kalır.
/// </summary>
public interface IChatServisi : IDisposable
{
    /// <summary>Model, sıcaklık ve bağlantı ayarları.</summary>
    GeminiAyarlari Ayarlar { get; }

    /// <summary>Mesajların gönderildiği oturum; henüz seçilmediyse null.</summary>
    SohbetOturumu? AktifOturum { get; }

    /// <summary>Aktif oturumun mesaj geçmişi (salt okunur görünüm).</summary>
    IReadOnlyList<Mesaj> Gecmis { get; }

    /// <summary>Bir yanıt şu anda akıyorsa true.</summary>
    bool GonderimSuruyor { get; }

    /// <summary>Sonraki mesajların gideceği oturumu seçer. Yanıt sürerken çağrılamaz.</summary>
    void OturumSec(SohbetOturumu oturum);

    /// <summary>
    /// Mesajı geçmişe ekleyip Gemini'ye gönderir ve yanıt parçalarını geldikçe verir.
    /// Akış tamamlanınca yanıt geçmişe eklenir; hata ya da iptalde kullanıcının mesajı geçmişten geri alınır.
    /// </summary>
    /// <exception cref="SohbetHatasi">Boş mesaj, ağ, zaman aşımı, HTTP ya da bozuk yanıt hatası.</exception>
    /// <exception cref="OperationCanceledException">Kullanıcı gönderimi durdurdu.</exception>
    IAsyncEnumerable<string> GonderAsync(string mesaj, CancellationToken iptal = default);

    /// <summary>
    /// Son soruyu yeniden gönderir ve yeni yanıtı akış halinde verir.
    /// Başarısız olur ya da durdurulursa önceki soru-yanıt çifti geri yüklenir.
    /// </summary>
    /// <exception cref="SohbetHatasi">Yeniden oluşturulacak yanıt yoksa ya da gönderim başarısız olursa.</exception>
    /// <exception cref="OperationCanceledException">Kullanıcı gönderimi durdurdu.</exception>
    IAsyncEnumerable<string> SonYanitiYenidenOlusturAsync(CancellationToken iptal = default);

    /// <summary>Aktif oturumun tüm mesajlarını siler; asistan önceki bağlamı artık görmez.</summary>
    /// <exception cref="SohbetHatasi">Yanıt sürerken çağrılırsa.</exception>
    void GecmisiTemizle();

    /// <summary>Anahtarın erişebildiği, metin üretebilen Gemini modellerinin adlarını getirir.</summary>
    /// <exception cref="SohbetHatasi">Ağ, yetki ya da bozuk yanıt hatası.</exception>
    Task<IReadOnlyList<string>> ModelleriListeleAsync(CancellationToken iptal = default);
}
