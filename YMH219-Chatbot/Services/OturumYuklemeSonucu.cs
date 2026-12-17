using YMH219Chatbot.Models;

namespace YMH219Chatbot.Services;

/// <summary>Diskten yükleme sonucu: okunabilen oturumlar ve atlanan bozuk dosyaların adları.</summary>
/// <param name="Oturumlar">Son etkinliğe göre yeniden eskiye sıralı oturumlar.</param>
/// <param name="BozukDosyalar">Okunamayıp atlanan dosyaların adları (yol olmadan).</param>
public sealed record OturumYuklemeSonucu(IReadOnlyList<SohbetOturumu> Oturumlar, IReadOnlyList<string> BozukDosyalar);
