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
}
