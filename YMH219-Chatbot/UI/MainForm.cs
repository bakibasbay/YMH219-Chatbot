using System.ComponentModel;
using YMH219Chatbot.Models;
using YMH219Chatbot.Services;

namespace YMH219Chatbot.UI;

/// <summary>
/// Ana pencere: solda sohbet listesi, sağda sohbet akışı, altta mesaj kutusu ve durum çubuğu.
/// Bu dosya yerleşimi kurar; oturum ve gönderim işleri diğer partial dosyalardadır.
/// </summary>
public sealed partial class MainForm : Form
{
    private const int MaksimumMesajUzunlugu = 8000;

    private readonly IChatServisi? _servis;
    private readonly OturumDeposu _depo;
    private readonly AyarDeposu _ayarDeposu;
    private readonly string? _baslangicHatasi;
    private readonly string? _baslangicUyarisi;
    private readonly BindingList<SohbetOturumu> _oturumlar = new();

    private readonly ListBox _lstOturumlar = new();
    private readonly Button _btnYeni = new();
    private readonly Button _btnAdlandir = new();
    private readonly Button _btnSil = new();
    private readonly Button _btnAyarlar = new();

    private readonly Label _lblBaslik = new();
    private readonly Label _lblKisilik = new();
    private readonly Button _btnKisilik = new();
    private readonly Button _btnDisaAktar = new();
    private readonly Button _btnTemizle = new();
    private readonly SohbetGorunumu _gorunum = new();
    private readonly TextBox _txtMesaj = new();
    private readonly Button _btnGonder = new();
    private readonly Button _btnDurdur = new();
    private readonly Button _btnYeniden = new();
    private readonly Label _lblSayac = new();

    private readonly StatusStrip _durumCubugu = new();
    private readonly ToolStripStatusLabel _lblDurum = new();
    private readonly ToolStripStatusLabel _lblModel = new();
    private readonly ToolStripStatusLabel _lblMesajSayisi = new();

    /// <summary>Pencereyi oluşturur.</summary>
    /// <param name="servis">Sohbet servisi; ayarlar okunamadıysa null (gönderim kapalı kalır).</param>
    /// <param name="depo">Sohbetlerin kaydedildiği depo.</param>
    /// <param name="ayarDeposu">Model ve sıcaklık tercihlerinin kaydedildiği depo.</param>
    /// <param name="baslangicHatasi">Ayarlar okunamadıysa kullanıcıya gösterilecek mesaj.</param>
    /// <param name="baslangicUyarisi">Gönderimi engellemeyen açılış uyarısı (ör. bozuk tercih dosyası).</param>
    public MainForm(IChatServisi? servis, OturumDeposu depo, AyarDeposu ayarDeposu, string? baslangicHatasi, string? baslangicUyarisi)
    {
        _servis = servis;
        _depo = depo ?? throw new ArgumentNullException(nameof(depo));
        _ayarDeposu = ayarDeposu ?? throw new ArgumentNullException(nameof(ayarDeposu));
        _baslangicHatasi = baslangicHatasi;
        _baslangicUyarisi = baslangicUyarisi;

        ArayuzuKur();
        OlaylariBagla();
        DurumYaz("Hazır", Tema.SolukMetin);
        OturumlariYukle();
        if (_baslangicHatasi is not null)
            DurumYaz("Ayarlar okunamadı: mesaj gönderilemez.", Tema.Kirmizi);
        SayaciGuncelle();
    }

    /// <inheritdoc />
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.KoyuBaslikCubugu(this);
    }

    /// <inheritdoc />
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _txtMesaj.Focus();
    }

    /// <summary>Ctrl+Enter mesajı gönderir, Esc akan yanıtı durdurur.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter) && _txtMesaj.Focused)
        {
            _ = MesajGonderAsync();
            return true;
        }
        if (keyData == Keys.Escape && GonderimSuruyor)
        {
            Durdur();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Yanıt akarken kapatılırsa önce akışı durdurur, ardından pencereyi kapatır.</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (GonderimSuruyor)
        {
            _kapatmaIstendi = true;
            Durdur();
            e.Cancel = true;
            return;
        }
        base.OnFormClosing(e);
    }

    private void ArayuzuKur()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "YMH219 Chatbot — Gemini";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1200, 780);
        MinimumSize = new Size(900, 600);
        BackColor = Tema.Arkaplan;
        ForeColor = Tema.Metin;
        Font = Tema.Yazi;

        Panel pnlSag = SagPaneliKur();
        Panel pnlSol = SolPaneliKur();
        DurumCubugunuKur();

        // Yerleşimde son eklenen kenara ilk yerleşir: önce dolgu, sonra sol panel, en son durum çubuğu.
        Controls.Add(pnlSag);
        Controls.Add(pnlSol);
        Controls.Add(_durumCubugu);

        // Veri bağlama, liste forma eklendikten sonra (BindingContext varken) hemen etkin olur.
        _lstOturumlar.DataSource = _oturumlar;
        _lstOturumlar.DisplayMember = nameof(SohbetOturumu.Baslik);
        ResumeLayout(true);
    }

    private Panel SolPaneliKur()
    {
        var panel = new Panel { Dock = DockStyle.Left, Width = 260, BackColor = Tema.Panel, Padding = new Padding(12, 14, 12, 12) };

        var lblSohbetler = new Label
        {
            Text = "SOHBETLER", Dock = DockStyle.Top, Height = 26,
            Font = Tema.KucukKalin, ForeColor = Tema.SolukMetin
        };

        _btnYeni.Name = "btnYeni";
        _btnYeni.Text = "+  Yeni sohbet";
        _btnYeni.Dock = DockStyle.Top;
        _btnYeni.Height = 38;
        Tema.DugmeBicimle(_btnYeni, Tema.Mor, Color.White);

        var bosluk = new Panel { Dock = DockStyle.Top, Height = 10 };

        _lstOturumlar.Name = "lstOturumlar";
        _lstOturumlar.Dock = DockStyle.Fill;
        _lstOturumlar.BorderStyle = BorderStyle.None;
        _lstOturumlar.BackColor = Tema.Panel;
        _lstOturumlar.ForeColor = Tema.Metin;
        _lstOturumlar.DrawMode = DrawMode.OwnerDrawFixed;
        _lstOturumlar.ItemHeight = 48;
        _lstOturumlar.IntegralHeight = false;
        Tema.KoyuKaydirmaCubugu(_lstOturumlar);

        var altDugmeler = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 46, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 8, 0, 0) };
        altDugmeler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        altDugmeler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        _btnAdlandir.Name = "btnAdlandir";
        _btnAdlandir.Text = "Yeniden adlandır";
        _btnAdlandir.Dock = DockStyle.Fill;
        _btnAdlandir.Margin = new Padding(0, 0, 4, 0);
        Tema.DugmeBicimle(_btnAdlandir, Tema.Kenar, Tema.Metin);

        _btnSil.Name = "btnSil";
        _btnSil.Text = "Sil";
        _btnSil.Dock = DockStyle.Fill;
        _btnSil.Margin = new Padding(4, 0, 0, 0);
        Tema.DugmeBicimle(_btnSil, Tema.Kenar, Tema.Kirmizi);

        altDugmeler.Controls.Add(_btnAdlandir, 0, 0);
        altDugmeler.Controls.Add(_btnSil, 1, 0);

        var ayarKutusu = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(0, 8, 0, 0) };
        _btnAyarlar.Name = "btnAyarlar";
        _btnAyarlar.Text = "⚙  Ayarlar (model, sıcaklık)";
        _btnAyarlar.Dock = DockStyle.Fill;
        Tema.DugmeBicimle(_btnAyarlar, Tema.Kenar, Tema.Metin);
        ayarKutusu.Controls.Add(_btnAyarlar);

        panel.Controls.Add(_lstOturumlar);
        panel.Controls.Add(altDugmeler);
        panel.Controls.Add(ayarKutusu);
        panel.Controls.Add(bosluk);
        panel.Controls.Add(_btnYeni);
        panel.Controls.Add(lblSohbetler);
        return panel;
    }

    private Panel SagPaneliKur()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Arkaplan, Padding = new Padding(22, 14, 22, 12) };

        _lblBaslik.Name = "lblBaslik";
        _lblBaslik.Dock = DockStyle.Top;
        _lblBaslik.Height = 32;
        _lblBaslik.Font = Tema.BuyukBaslik;
        _lblBaslik.ForeColor = Tema.Metin;
        _lblBaslik.AutoEllipsis = true;

        _lblKisilik.Name = "lblKisilik";
        _lblKisilik.Dock = DockStyle.Top;
        _lblKisilik.Height = 24;
        _lblKisilik.Font = Tema.KucukYazi;
        _lblKisilik.ForeColor = Tema.SolukMetin;

        // Başlık alanı: solda sohbet adı ve kişilik, sağda sohbete ait işlemler.
        var ustPanel = new Panel { Dock = DockStyle.Top, Height = 58 };
        var basliklar = new Panel { Dock = DockStyle.Fill };
        basliklar.Controls.Add(_lblKisilik);
        basliklar.Controls.Add(_lblBaslik);

        var islemler = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, Width = 414, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, Padding = new Padding(0, 10, 0, 0)
        };
        UstDugmeHazirla(_btnKisilik, "btnKisilik", "Kişiliği değiştir", 140, Tema.Metin);
        UstDugmeHazirla(_btnDisaAktar, "btnDisaAktar", "Dışa aktar", 110, Tema.Metin);
        UstDugmeHazirla(_btnTemizle, "btnTemizle", "Sohbeti temizle", 140, Tema.Amber);
        islemler.Controls.AddRange([_btnKisilik, _btnDisaAktar, _btnTemizle]);

        ustPanel.Controls.Add(basliklar);
        ustPanel.Controls.Add(islemler);

        var cizgi = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Tema.Kenar };

        var gorunumKutusu = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 12, 0, 8) };
        _gorunum.Name = "gorunum";
        _gorunum.Dock = DockStyle.Fill;
        Tema.KoyuKaydirmaCubugu(_gorunum);
        gorunumKutusu.Controls.Add(_gorunum);

        panel.Controls.Add(gorunumKutusu);
        panel.Controls.Add(AltPaneliKur());
        panel.Controls.Add(cizgi);
        panel.Controls.Add(ustPanel);
        return panel;
    }

    private static void UstDugmeHazirla(Button dugme, string ad, string metin, int genislik, Color yazi)
    {
        dugme.Name = ad;
        dugme.Text = metin;
        dugme.Size = new Size(genislik, 34);
        dugme.Margin = new Padding(8, 0, 0, 0);
        Tema.DugmeBicimle(dugme, Tema.Kenar, yazi);
    }

    private Panel AltPaneliKur()
    {
        var panel = new Panel { Dock = DockStyle.Bottom, Height = 160 };

        var girisCercevesi = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Giris, Padding = new Padding(12, 10, 8, 8) };
        _txtMesaj.Name = "txtMesaj";
        _txtMesaj.Dock = DockStyle.Fill;
        _txtMesaj.Multiline = true;
        _txtMesaj.AcceptsReturn = true;
        _txtMesaj.ScrollBars = ScrollBars.Vertical;
        _txtMesaj.BorderStyle = BorderStyle.None;
        _txtMesaj.BackColor = Tema.Giris;
        _txtMesaj.ForeColor = Tema.Metin;
        _txtMesaj.MaxLength = MaksimumMesajUzunlugu;
        _txtMesaj.PlaceholderText = "Mesajınızı yazın…";
        Tema.KoyuKaydirmaCubugu(_txtMesaj);
        girisCercevesi.Controls.Add(_txtMesaj);

        var dugmeler = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, Width = 236, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(12, 0, 0, 0)
        };
        DugmeHazirla(_btnGonder, "btnGonder", "Gönder  (Ctrl+Enter)", Tema.Mor, Color.White);
        DugmeHazirla(_btnDurdur, "btnDurdur", "Durdur  (Esc)", Tema.Kenar, Tema.Amber);
        DugmeHazirla(_btnYeniden, "btnYeniden", "Son yanıtı yeniden oluştur", Tema.Kenar, Tema.Metin);
        dugmeler.Controls.AddRange([_btnGonder, _btnDurdur, _btnYeniden]);

        var altBilgi = new Panel { Dock = DockStyle.Bottom, Height = 24 };
        var lblIpucu = new Label
        {
            Text = "Ctrl+Enter: gönder   ·   Enter: yeni satır   ·   Esc: durdur",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft,
            Font = Tema.KucukYazi, ForeColor = Tema.SolukMetin
        };
        _lblSayac.Name = "lblSayac";
        _lblSayac.Dock = DockStyle.Right;
        _lblSayac.Width = 240;
        _lblSayac.TextAlign = ContentAlignment.BottomRight;
        _lblSayac.Font = Tema.KucukYazi;
        altBilgi.Controls.Add(lblIpucu);
        altBilgi.Controls.Add(_lblSayac);

        panel.Controls.Add(girisCercevesi);
        panel.Controls.Add(dugmeler);
        panel.Controls.Add(altBilgi);
        return panel;
    }

    private static void DugmeHazirla(Button dugme, string ad, string metin, Color zemin, Color yazi)
    {
        dugme.Name = ad;
        dugme.Text = metin;
        dugme.Size = new Size(224, 36);
        dugme.Margin = new Padding(0, 0, 0, 8);
        Tema.DugmeBicimle(dugme, zemin, yazi);
    }

    private void DurumCubugunuKur()
    {
        _durumCubugu.Name = "durumCubugu";
        _durumCubugu.SizingGrip = false;
        _durumCubugu.RenderMode = ToolStripRenderMode.System;
        _durumCubugu.BackColor = Tema.Panel;
        _durumCubugu.ForeColor = Tema.SolukMetin;
        _durumCubugu.Font = Tema.KucukYazi;
        _durumCubugu.Padding = new Padding(12, 2, 12, 2);

        _lblDurum.Name = "lblDurum";
        _lblDurum.Spring = true;
        _lblDurum.TextAlign = ContentAlignment.MiddleLeft;
        _lblModel.Name = "lblModel";
        _lblModel.ForeColor = Tema.Mor;
        _lblMesajSayisi.Name = "lblMesajSayisi";
        _lblMesajSayisi.Margin = new Padding(16, 3, 0, 2);

        _durumCubugu.Items.AddRange([_lblDurum, _lblModel, _lblMesajSayisi]);
    }

    private void OlaylariBagla()
    {
        _lstOturumlar.DrawItem += OturumSatiriniCiz;
        _lstOturumlar.SelectedIndexChanged += (_, _) => OturumSecildi();
        _lstOturumlar.DoubleClick += (_, _) => YenidenAdlandir();
        _btnYeni.Click += (_, _) => YeniOturumEkle();
        _btnAdlandir.Click += (_, _) => YenidenAdlandir();
        _btnSil.Click += (_, _) => OturumuSil();
        _btnAyarlar.Click += (_, _) => AyarlariAc();
        _btnKisilik.Click += (_, _) => KisilikDegistir();
        _btnDisaAktar.Click += (_, _) => DisaAktar();
        _btnTemizle.Click += (_, _) => SohbetiTemizle(onayIste: true);

        _btnGonder.Click += async (_, _) => await MesajGonderAsync();
        _btnDurdur.Click += (_, _) => Durdur();
        _btnYeniden.Click += async (_, _) => await YenidenOlusturAsync();
        _txtMesaj.TextChanged += (_, _) => SayaciGuncelle();
    }

    /// <summary>Karakter sayacını yazar; sınır dolunca mesajın kesildiğini belirtir.</summary>
    private void SayaciGuncelle()
    {
        int uzunluk = _txtMesaj.TextLength;
        bool sinirda = uzunluk >= MaksimumMesajUzunlugu;
        string sayac = $"{uzunluk.ToString("N0", Turkce)} / {MaksimumMesajUzunlugu.ToString("N0", Turkce)}";
        _lblSayac.Text = sinirda ? "Sınır doldu, fazlası alınmaz · " + sayac : sayac;
        _lblSayac.ForeColor = sinirda ? Tema.Kirmizi : uzunluk >= MaksimumMesajUzunlugu * 0.9 ? Tema.Amber : Tema.SolukMetin;
    }

    private void DurumYaz(string metin, Color renk)
    {
        _lblDurum.Text = metin;
        _lblDurum.ForeColor = renk;
    }

    private void DurumCubugunuGuncelle()
    {
        _lblModel.Text = _servis is null
            ? "Model: —"
            : $"Model: {_servis.Ayarlar.Model}  ·  Sıcaklık: {_servis.Ayarlar.Sicaklik.ToString("0.0", Turkce)}";
        int sayi = AktifOturum?.Mesajlar.Count ?? 0;
        _lblMesajSayisi.Text = $"Bu sohbette {sayi} mesaj";
    }
}
