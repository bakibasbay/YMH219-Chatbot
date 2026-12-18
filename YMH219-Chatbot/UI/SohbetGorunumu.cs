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
    private const int WmVScroll = 0x0115;
    private const int SbBottom = 7;
    private const int EmReplaceSel = 0x00C2;
    private const int EmGetScrollPos = 0x04DD;
    private const int EmSetScrollPos = 0x04DE;

    /// <summary>Akan parçaların ekrana toplu yazılma aralığı (ms).</summary>
    private const int YazmaAraligi = 60;

    /// <summary>En alta bu kadar piksel yakınken kullanıcı "en altta" sayılır.</summary>
    private const int AltPayi = 30;

    private static readonly Regex SatirIciDesen = new(@"(\*\*[^*\n]+\*\*|`[^`\n]+`|\*[^*\s][^*\n]*\*)", RegexOptions.Compiled);
    private static readonly Regex BaslikDeseni = new(@"^\s{0,3}#{1,6}\s+(.*)$", RegexOptions.Compiled);
    private static readonly Regex MaddeDeseni = new(@"^(\s*)[*-]\s+(.*)$", RegexOptions.Compiled);

    private const int CanliKodGenisligi = 50;

    private readonly System.Windows.Forms.Timer _yazmaZamanlayici = new() { Interval = YazmaAraligi };
    private readonly StringBuilder _bekleyen = new();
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
        _yazmaZamanlayici.Tick += (_, _) => BekleyeniYaz();
    }

    /// <summary>Görünümü verilen mesajlarla baştan çizer.</summary>
    public void MesajlariGoster(IEnumerable<Mesaj> mesajlar)
    {
        AkisiDurdur();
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
        }, sonaGit: true);
    }

    /// <summary>Tek bir mesajı akışın sonuna biçimli olarak ekler.</summary>
    public void MesajEkle(Mesaj mesaj)
    {
        TopluGuncelle(() =>
        {
            BaslikYaz(mesaj.Rol, mesaj.Zaman);
            BicimliYaz(mesaj.Metin);
            Yaz("\n", Tema.Yazi, Tema.Metin);
        }, sonaGit: true);
    }

    /// <summary>"Asistan" başlığını yazar; ardından gelen parçalar <see cref="AkisEkle"/> ile eklenir.</summary>
    public void AsistanBaslat()
    {
        AkisiDurdur();
        TopluGuncelle(() => BaslikYaz(Rol.Model, DateTime.Now), sonaGit: true);
        _canliBaslangic = TextLength;
        _canliSatirBaslangici = TextLength;
        _canliSatir.Clear();
        _canliKodBlogunda = false;
        _yazmaZamanlayici.Start();
    }

    /// <summary>Akan yanıtın bir parçasını sıraya alır; parçalar kısa aralıklarla topluca ekrana yazılır.</summary>
    public void AkisEkle(string parca) => _bekleyen.Append(parca);

    /// <summary>Sıradaki parçaları tek çizimde ekrana yazar.</summary>
    private void BekleyeniYaz()
    {
        if (_bekleyen.Length == 0)
            return;
        string metin = _bekleyen.ToString();
        _bekleyen.Clear();
        TopluGuncelle(() => CanliYaz(metin));
    }

    private void AkisiDurdur()
    {
        _yazmaZamanlayici.Stop();
        _bekleyen.Clear();
    }

    /// <summary>
    /// Metni canlı yanıtın sonuna ekler. Yalnızca tamamlanan satır biçimlendirilir;
    /// yarım satır düz yazılır (kod bloğu içindeyse Consolas ve gri zeminle).
    /// </summary>
    private void CanliYaz(string parca)
    {
        string[] satirlar = parca.Split('\n');
        for (int i = 0; i < satirlar.Length; i++)
        {
            if (i > 0)
                CanliSatiriBitir();
            if (satirlar[i].Length == 0)
                continue;
            bool satirBasi = _canliSatir.Length == 0;
            _canliSatir.Append(satirlar[i]);
            if (_canliKodBlogunda)
                Yaz((satirBasi ? " " : string.Empty) + satirlar[i], Tema.KodYazi, Tema.KodMetin, Tema.KodZemin);
            else
                Yaz(satirlar[i], Tema.Yazi, Tema.Metin);
        }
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
            // Üst ve alt boşluk satırı: yanıt bitince yükseklik değişmesin.
            Yaz(new string(' ', CanliKodGenisligi + 1), Tema.KodYazi, Tema.KodMetin, Tema.KodZemin);
            Yaz("\n", Tema.KodYazi, Tema.Metin);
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
        AkisiDurdur();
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
    }

    /// <summary>Akışa italik bir sistem notu ekler (ör. gri "Yanıt durduruldu", kırmızı hata).</summary>
    public void NotEkle(string not, Color renk)
    {
        TopluGuncelle(() => Yaz(not + "\n\n", Tema.NotYazi, renk), sonaGit: true);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _yazmaZamanlayici.Dispose();
        base.Dispose(disposing);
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

    /// <summary>Kaydırma çubuğu en altta (ya da çok yakınında) mı?</summary>
    private bool EnAltta()
    {
        var bilgi = new KaydirmaBilgisi { Boyut = Marshal.SizeOf<KaydirmaBilgisi>(), Maske = SifTumu };
        return !GetScrollInfo(Handle, SbVert, ref bilgi) || bilgi.Konum + bilgi.Sayfa >= bilgi.EnCok - AltPayi;
    }

    /// <summary>
    /// Değişikliği çizim kapalıyken yapar. Kullanıcı en alttaysa (ya da <paramref name="sonaGit"/> verilmişse)
    /// sona iner; yukarıda eski mesajları okuyorsa kaydırma konumu ve seçimi korunur.
    /// </summary>
    private void TopluGuncelle(Action islem, bool sonaGit = false)
    {
        if (!IsHandleCreated)
        {
            islem();
            return;
        }
        bool altta = sonaGit || EnAltta();
        int secimBaslangici = SelectionStart;
        int secimUzunlugu = SelectionLength;
        Point konum = default;
        SendMessage(Handle, EmGetScrollPos, IntPtr.Zero, ref konum);
        SendMessage(Handle, WmSetRedraw, IntPtr.Zero, IntPtr.Zero);
        try
        {
            islem();
        }
        finally
        {
            if (secimUzunlugu > 0 && !sonaGit)
                Select(secimBaslangici, secimUzunlugu);
            if (altta)
                SendMessage(Handle, WmVScroll, new IntPtr(SbBottom), IntPtr.Zero);
            else
                SendMessage(Handle, EmSetScrollPos, IntPtr.Zero, ref konum);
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

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr pencere, int mesaj, IntPtr wParam, ref Point konum);

    private const int SbVert = 1;
    private const int SifTumu = 0x17;

    [DllImport("user32.dll")]
    private static extern bool GetScrollInfo(IntPtr pencere, int cubuk, ref KaydirmaBilgisi bilgi);

    /// <summary>Win32 SCROLLINFO yapısı.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct KaydirmaBilgisi
    {
        public int Boyut;
        public int Maske;
        public int EnAz;
        public int EnCok;
        public int Sayfa;
        public int Konum;
        public int IzlemeKonumu;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr pencere, int mesaj, IntPtr wParam, string lParam);
}
