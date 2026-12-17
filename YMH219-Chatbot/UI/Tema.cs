using System.Runtime.InteropServices;

namespace YMH219Chatbot.UI;

/// <summary>Koyu temanın renkleri, yazı tipleri ve kontrolleri temaya uyduran yardımcılar.</summary>
internal static class Tema
{
    public static readonly Color Arkaplan = Renk("#1E1F26");
    public static readonly Color Panel = Renk("#262833");
    public static readonly Color Giris = Renk("#2B2D3A");
    public static readonly Color Kenar = Renk("#3A3D4D");
    public static readonly Color SeciliZemin = Renk("#352F4D");
    public static readonly Color PasifZemin = Renk("#34364A");
    public static readonly Color Metin = Renk("#E5E7EB");
    public static readonly Color SolukMetin = Renk("#9CA3AF");
    public static readonly Color Mor = Renk("#8B5CF6");
    public static readonly Color Amber = Renk("#F59E0B");
    public static readonly Color Kirmizi = Renk("#F87171");
    public static readonly Color KodZemin = Renk("#2F3140");
    public static readonly Color KodMetin = Renk("#E2E8F0");

    public static readonly Font Yazi = new("Segoe UI", 10.5f);
    public static readonly Font KalinYazi = new("Segoe UI", 10.5f, FontStyle.Bold);
    public static readonly Font ItalikYazi = new("Segoe UI", 10.5f, FontStyle.Italic);
    public static readonly Font BaslikYazi = new("Segoe UI Semibold", 10.5f);
    public static readonly Font BuyukBaslik = new("Segoe UI Semibold", 14f);
    public static readonly Font KucukYazi = new("Segoe UI", 8.5f);
    public static readonly Font KucukKalin = new("Segoe UI Semibold", 8.5f);
    public static readonly Font NotYazi = new("Segoe UI", 9.5f, FontStyle.Italic);
    public static readonly Font KodYazi = new("Consolas", 10f);

    /// <summary>Düğmeyi düz (flat) ve renkli yapar; pasifken soluk zemine geçer.</summary>
    public static void DugmeBicimle(Button dugme, Color zemin, Color yazi)
    {
        dugme.FlatStyle = FlatStyle.Flat;
        dugme.FlatAppearance.BorderSize = 0;
        dugme.FlatAppearance.MouseOverBackColor = ControlPaint.Light(zemin, 0.15f);
        dugme.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(zemin, 0.05f);
        dugme.BackColor = zemin;
        dugme.ForeColor = yazi;
        dugme.Font = BaslikYazi;
        dugme.Cursor = Cursors.Hand;
        dugme.UseVisualStyleBackColor = false;
        dugme.EnabledChanged += (_, _) => dugme.BackColor = dugme.Enabled ? zemin : PasifZemin;
    }

    /// <summary>Pencerenin başlık çubuğunu koyu yapar (Windows 10 20H1 ve sonrası).</summary>
    public static void KoyuBaslikCubugu(Form form)
    {
        int acik = 1;
        _ = DwmSetWindowAttribute(form.Handle, DwmaKoyuMod, ref acik, sizeof(int));
    }

    /// <summary>Kontrolün kaydırma çubuklarını koyu Windows temasıyla çizdirir.</summary>
    public static void KoyuKaydirmaCubugu(Control kontrol)
    {
        if (kontrol.IsHandleCreated)
            _ = SetWindowTheme(kontrol.Handle, "DarkMode_Explorer", null);
        kontrol.HandleCreated += (_, _) => SetWindowTheme(kontrol.Handle, "DarkMode_Explorer", null);
    }

    private const int DwmaKoyuMod = 20;

    private static Color Renk(string hex) => ColorTranslator.FromHtml(hex);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr pencere, int ozellik, ref int deger, int boyut);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr pencere, string? uygulama, string? kimlikler);
}
