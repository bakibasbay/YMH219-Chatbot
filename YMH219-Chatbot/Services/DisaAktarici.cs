using System.Globalization;
using System.Text;
using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Models;

namespace YMH219Chatbot.Services;

/// <summary>Bir sohbeti okunabilir .txt ya da .md dosyasına dönüştürür.</summary>
public static class DisaAktarici
{
    private const string ZamanBicimi = "dd.MM.yyyy HH:mm";

    /// <summary>Dosya uzantısına göre biçim seçer (.md → Markdown, diğerleri → düz metin).</summary>
    public static DisaAktarmaBicimi BicimBelirle(string dosyaYolu) =>
        Path.GetExtension(dosyaYolu).Equals(".md", StringComparison.OrdinalIgnoreCase)
            ? DisaAktarmaBicimi.Markdown
            : DisaAktarmaBicimi.Metin;

    /// <summary>Sohbetin dışa aktarılmış metnini üretir.</summary>
    public static string Olustur(SohbetOturumu oturum, DisaAktarmaBicimi bicim, DateTime? simdi = null)
    {
        ArgumentNullException.ThrowIfNull(oturum);
        string tarih = Zaman(simdi ?? DateTime.Now);
        return bicim == DisaAktarmaBicimi.Markdown ? MarkdownOlustur(oturum, tarih) : MetinOlustur(oturum, tarih);
    }

    /// <summary>Sohbeti dosyaya yazar (Not Defteri Türkçe karakterleri doğru göstersin diye UTF-8 BOM ile).</summary>
    public static void DosyayaYaz(SohbetOturumu oturum, string dosyaYolu, DisaAktarmaBicimi bicim)
    {
        try
        {
            File.WriteAllText(dosyaYolu, Olustur(oturum, bicim), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SohbetHatasi(HataNedeni.DosyaHatasi, "Sohbet dışa aktarılamadı: dosya yazılamadı.", ex);
        }
    }

    private static string MetinOlustur(SohbetOturumu oturum, string tarih)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"YMH219 Chatbot — {oturum.Baslik}");
        sb.AppendLine($"Kişilik: {oturum.Kisilik.Ad}");
        sb.AppendLine($"Dışa aktarılma: {tarih}");
        sb.AppendLine($"Mesaj sayısı: {oturum.Mesajlar.Count}");
        sb.AppendLine(new string('=', 60));
        foreach (Mesaj mesaj in oturum.Mesajlar)
        {
            sb.AppendLine();
            sb.AppendLine($"[{Zaman(mesaj.Zaman)}] {RolAdi(mesaj.Rol)}:");
            sb.AppendLine(mesaj.Metin.TrimEnd());
        }
        return sb.ToString();
    }

    private static string MarkdownOlustur(SohbetOturumu oturum, string tarih)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {oturum.Baslik}");
        sb.AppendLine();
        sb.AppendLine($"- **Kişilik:** {oturum.Kisilik.Ad}");
        sb.AppendLine($"- **Dışa aktarılma:** {tarih}");
        sb.AppendLine($"- **Mesaj sayısı:** {oturum.Mesajlar.Count}");
        if (!string.IsNullOrWhiteSpace(oturum.Kisilik.SistemTalimati))
        {
            sb.AppendLine();
            sb.AppendLine($"> **Sistem talimatı:** {oturum.Kisilik.SistemTalimati.ReplaceLineEndings(" ")}");
        }
        foreach (Mesaj mesaj in oturum.Mesajlar)
        {
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine($"### {RolAdi(mesaj.Rol)} — {Zaman(mesaj.Zaman)}");
            sb.AppendLine();
            sb.AppendLine(mesaj.Metin.TrimEnd());
        }
        return sb.ToString();
    }

    private static string RolAdi(Rol rol) => rol == Rol.Kullanici ? "Sen" : "Asistan";

    private static string Zaman(DateTime zaman) => zaman.ToString(ZamanBicimi, CultureInfo.InvariantCulture);
}
