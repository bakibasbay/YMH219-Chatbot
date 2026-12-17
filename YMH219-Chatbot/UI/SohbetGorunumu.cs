using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using YMH219Chatbot.Models;

namespace YMH219Chatbot.UI;

/// <summary>
/// Sohbeti "Sen" / "Asistan" başlıklı bir akış olarak gösteren salt okunur RichTextBox.
/// Kod blokları (```) Consolas yazı tipiyle gri zeminde; **kalın**, *italik* ve `satır içi kod` biçimli yazılır.
/// </summary>
internal sealed class SohbetGorunumu : RichTextBox
{
    private const int WmSetRedraw = 0x000B;
    private const int EmReplaceSel = 0x00C2;

    private static readonly Regex SatirIciDesen = new(@"(\*\*[^*\n]+\*\*|`[^`\n]+`|\*[^*\s][^*\n]*\*)", RegexOptions.Compiled);
    private static readonly Regex BaslikDeseni = new(@"^\s{0,3}#{1,6}\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex MaddeDeseni = new(@"^(\s*)[*-]\s+(.*)$", RegexOptions.Compiled);

    private const int CanliKodGenisligi = 50;

    private readonly StringBuilder _canliSatir = new();
    private int _canliBaslangic = -1;
    private int _canliSatirBaslangici;
    private bool _canliKodBlogunda;

    /// <summary>Görünümü koyu tema ile oluşturur.</summary>
    public SohbetGorunumu()
    {
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        BackColor = Tema.Arkaplan;
        ForeColor = Tema.Metin;
        Font = Tema.Yazi;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        HideSelection = true;
        DetectUrls = false;
        TabStop = false;
    }

    /// <summary>Görünümü verilen mesajlarla baştan çizer.</summary>
    public void MesajlariGoster(IEnumerable<Mesaj> mesajlar)
    {
        TopluGuncelle(() =>
        {
            Clear();
            _canliBaslangic = -1;
            foreach (Mesaj mesaj in mesajlar)
            {
                BaslikYaz(mesaj.Rol, mesaj.Zaman);
                BicimliYaz(mesaj.Metin);
                Yaz("\n", Tema.Yazi, Tema.Metin);
            }
        });
        SonaKaydir();
    }

    /// <summary>Tek bir mesajı akışın sonuna biçimli olarak ekler.</summary>
    public void MesajEkle(Mesaj mesaj)
    {
        BaslikYaz(mesaj.Rol, mesaj.Zaman);
        BicimliYaz(mesaj.Metin);
        Yaz("\n", Tema.Yazi, Tema.Metin);
        SonaKaydir();
    }

    /// <summary>"Asistan" başlığını yazar; ardından gelen parçalar <see cref="AkisEkle"/> ile eklenir.</summary>
    public void AsistanBaslat()
    {
        BaslikYaz(Rol.Model, DateTime.Now);
        _canliBaslangic = TextLength;
        _canliSatirBaslangici = TextLength;
        _canliSatir.Clear();
        _canliKodBlogunda = false;
        SonaKaydir();
    }

    /// <summary>
    /// Akan yanıtın bir parçasını ekler. Tamamlanan her satır hemen biçimlendirilir;
    /// yarım satır düz yazılır (kod bloğu içindeyse Consolas ve gri zeminle).
    /// </summary>
    public void AkisEkle(string parca)
    {
        string[] satirlar = parca.Split('\n');
        for (int i = 0; i < satirlar.Length; i++)
        {
            if (i > 0)
                CanliSatiriBitir();
            if (satirlar[i].Length == 0)
                continue;
            _canliSatir.Append(satirlar[i]);
            if (_canliKodBlogunda)
                Yaz(satirlar[i], Tema.KodYazi, Tema.KodMetin, Tema.KodZemin);
            else
                Yaz(satirlar[i], Tema.Yazi, Tema.Metin);
        }
        SonaKaydir();
    }

    /// <summary>Düz yazılmış son satırı silip biçimli haliyle yeniden yazar.</summary>
    private void CanliSatiriBitir()
    {
        string satir = _canliSatir.ToString();
        _canliSatir.Clear();
        SonunuSil(_canliSatirBaslangici);

        if (satir.TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            _canliKodBlogunda = !_canliKodBlogunda;
            string dil = satir.Trim().TrimStart('`').Trim();
            if (_canliKodBlogunda && dil.Length > 0)
                Yaz($" {dil}\n", Tema.KucukYazi, Tema.SolukMetin);
        }
        else if (_canliKodBlogunda)
        {
            Yaz(" " + satir.Replace("\t", "    ").PadRight(CanliKodGenisligi), Tema.KodYazi, Tema.KodMetin, Tema.KodZemin);
            Yaz("\n", Tema.KodYazi, Tema.Metin);
        }
        else
        {
            SatirYaz(satir);
        }
        _canliSatirBaslangici = TextLength;
    }

    /// <summary>Akış bitince düz yazılan yanıtı kod blokları ve vurgularla yeniden biçimlendirir.</summary>
    public void AsistanBitir(string tamYanit)
    {
        if (_canliBaslangic < 0)
            return;
        int baslangic = _canliBaslangic;
        _canliBaslangic = -1;
        TopluGuncelle(() =>
        {
            SonunuSil(baslangic);
            BicimliYaz(tamYanit);
            Yaz("\n", Tema.Yazi, Tema.Metin);
        });
        SonaKaydir();
    }

    /// <summary>Akışa italik bir sistem notu ekler (ör. gri "Yanıt durduruldu", kırmızı hata).</summary>
    public void NotEkle(string not, Color renk)
    {
        Yaz(not + "\n\n", Tema.NotYazi, renk);
        SonaKaydir();
    }

    private void BaslikYaz(Rol rol, DateTime zaman)
    {
        bool kullanici = rol == Rol.Kullanici;
        Yaz(kullanici ? "Sen" : "Asistan", Tema.BaslikYazi, kullanici ? Tema.Mor : Tema.Amber);
        Yaz($"   {zaman:HH:mm}\n", Tema.KucukYazi, Tema.SolukMetin);
    }

    /// <summary>Basit Markdown'ı satır satır yazar: kod blokları, başlıklar, maddeler ve satır içi vurgular.</summary>
    private void BicimliYaz(string metin)
    {
        var kodSatirlari = new List<string>();
        bool kodBlogunda = false;
        string dil = string.Empty;

        foreach (string satir in metin.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'))
        {
            if (satir.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                if (kodBlogunda)
                {
                    KodBloguYaz(kodSatirlari, dil);
                    kodSatirlari.Clear();
                }
                else
                {
                    dil = satir.Trim().TrimStart('`').Trim();
                }
                kodBlogunda = !kodBlogunda;
                continue;
            }

            if (kodBlogunda)
                kodSatirlari.Add(satir);
            else
                SatirYaz(satir);
        }

        if (kodBlogunda)
            KodBloguYaz(kodSatirlari, dil); // Kapanmamış blok da kod olarak gösterilir.
    }

    /// <summary>Kod satırlarını eşit genişliğe tamamlayarak gri zeminli bir blok halinde yazar.</summary>
    private void KodBloguYaz(List<string> satirlar, string dil)
    {
        List<string> temiz = satirlar.Select(s => s.Replace("\t", "    ")).ToList();
        int genislik = Math.Max(temiz.Count == 0 ? 0 : temiz.Max(s => s.Length), 48) + 2;

        if (dil.Length > 0)
            Yaz($" {dil}\n", Tema.KucukYazi, Tema.SolukMetin);
        Yaz(new string(' ', genislik + 1), Tema.KodYazi, Tema.KodMetin, Tema.KodZemin);
        Yaz("\n", Tema.KodYazi, Tema.Metin);
        foreach (string satir in temiz)
        {
            Yaz(" " + satir.PadRight(genislik), Tema.KodYazi, Tema.KodMetin, Tema.KodZemin);
            Yaz("\n", Tema.KodYazi, Tema.Metin);
        }
        Yaz(new string(' ', genislik + 1), Tema.KodYazi, Tema.KodMetin, Tema.KodZemin);
        Yaz("\n", Tema.Yazi, Tema.Metin);
    }

    private void SatirYaz(string satir)
    {
        Match baslik = BaslikDeseni.Match(satir);
        if (baslik.Success)
        {
            Yaz(baslik.Groups[1].Value.Replace("**", string.Empty) + "\n", Tema.KalinYazi, Tema.Metin);
            return;
        }

        Match madde = MaddeDeseni.Match(satir);
        if (madde.Success)
        {
            Yaz(madde.Groups[1].Value + "  •  ", Tema.Yazi, Tema.Amber);
            SatirIciYaz(madde.Groups[2].Value);
        }
        else
        {
            SatirIciYaz(satir);
        }
        Yaz("\n", Tema.Yazi, Tema.Metin);
    }

    /// <summary>**kalın** ve `kod` parçalarını ayırıp her birini kendi biçimiyle yazar.</summary>
    private void SatirIciYaz(string metin)
    {
        foreach (string parca in SatirIciDesen.Split(metin))
        {
            if (parca.Length == 0)
                continue;
            if (parca.Length > 4 && parca.StartsWith("**", StringComparison.Ordinal) && parca.EndsWith("**", StringComparison.Ordinal))
            {
                string ic = parca[2..^2];
                if (ic.Length > 2 && ic[0] == '`' && ic[^1] == '`')
                    Yaz(ic[1..^1], Tema.KodYazi, Tema.Amber, Tema.KodZemin); // **`kod`** → kod
                else
                    Yaz(ic, Tema.KalinYazi, Tema.Metin);
            }
            else if (parca.Length > 2 && parca[0] == '`' && parca[^1] == '`')
                Yaz(parca[1..^1], Tema.KodYazi, Tema.Amber, Tema.KodZemin);
            else if (parca.Length > 2 && parca[0] == '*' && parca[^1] == '*')
                Yaz(parca[1..^1], Tema.ItalikYazi, Tema.Metin);
            else
                Yaz(parca, Tema.Yazi, Tema.Metin);
        }
    }

    /// <summary>Metni sona verilen yazı tipi, renk ve zeminle ekler.</summary>
    private void Yaz(string metin, Font yaziTipi, Color renk, Color? zemin = null)
    {
        if (metin.Length == 0)
            return;
        Select(TextLength, 0);
        SelectionFont = yaziTipi;
        SelectionColor = renk;
        SelectionBackColor = zemin ?? BackColor;
        SelectedText = metin;
    }

    private void SonaKaydir()
    {
        Select(TextLength, 0);
        ScrollToCaret();
    }

    /// <summary>Çok sayıda ekleme yapılırken titremeyi önlemek için çizimi geçici olarak durdurur.</summary>
    private void TopluGuncelle(Action islem)
    {
        if (!IsHandleCreated)
        {
            islem();
            return;
        }
        SendMessage(Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
        try
        {
            islem();
        }
        finally
        {
            SendMessage(Handle, WmSetRedraw, new IntPtr(1), IntPtr.Zero);
            Invalidate();
        }
    }

    /// <summary>
    /// Verilen konumdan sona kadar olan metni siler. Salt okunur kutuda <c>SelectedText = ""</c>
    /// hiçbir şey silmediği için seçim doğrudan EM_REPLACESEL ile boş metinle değiştirilir.
    /// </summary>
    private void SonunuSil(int baslangic)
    {
        if (baslangic >= TextLength)
            return;
        Select(baslangic, TextLength - baslangic);
        SendMessage(Handle, EmReplaceSel, IntPtr.Zero, string.Empty);
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr pencere, int mesaj, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr pencere, int mesaj, IntPtr wParam, string lParam);
}
