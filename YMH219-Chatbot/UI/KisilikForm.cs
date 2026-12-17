using YMH219Chatbot.Models;

namespace YMH219Chatbot.UI;

/// <summary>
/// Oturumun kişiliğini seçtiren pencere: hazır şablonlar ya da serbest metin sistem talimatı.
/// Şablon metni düzenlenirse kişilik "Özel" olarak kaydedilir.
/// </summary>
internal sealed class KisilikForm : Form
{
    private const string OzelSecenek = "Özel (kendi talimatım)";

    private readonly ComboBox _cmbSablon = new();
    private readonly TextBox _txtTalimat = new();
    private readonly Button _btnKaydet = new();
    private bool _guncelleniyor;

    /// <summary>Pencereyi oturumun mevcut kişiliğiyle açar.</summary>
    public KisilikForm(Kisilik mevcut)
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "Kişilik";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(560, 400);
        BackColor = Tema.Arkaplan;
        ForeColor = Tema.Metin;
        Font = Tema.Yazi;

        var lblSablon = new Label { Text = "Hazır şablon", Location = new Point(18, 16), AutoSize = true, ForeColor = Tema.SolukMetin };

        _cmbSablon.Name = "cmbSablon";
        _cmbSablon.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSablon.FlatStyle = FlatStyle.Flat;
        _cmbSablon.BackColor = Tema.Giris;
        _cmbSablon.ForeColor = Tema.Metin;
        _cmbSablon.DrawMode = DrawMode.OwnerDrawFixed; // Açık renkli sistem vurgusu yerine koyu tema.
        _cmbSablon.ItemHeight = 26;
        _cmbSablon.DrawItem += SablonCiz;
        _cmbSablon.SetBounds(18, 46, 524, 30);
        foreach (Kisilik sablon in Kisilik.HazirSablonlar)
            _cmbSablon.Items.Add(sablon.Ad);
        _cmbSablon.Items.Add(OzelSecenek);

        var lblTalimat = new Label
        {
            Text = "Sistem talimatı",
            Location = new Point(18, 90), AutoSize = true, ForeColor = Tema.SolukMetin
        };

        _txtTalimat.Name = "txtTalimat";
        _txtTalimat.Multiline = true;
        _txtTalimat.ScrollBars = ScrollBars.Vertical;
        _txtTalimat.BorderStyle = BorderStyle.FixedSingle;
        _txtTalimat.BackColor = Tema.Giris;
        _txtTalimat.ForeColor = Tema.Metin;
        _txtTalimat.MaxLength = 2000;
        _txtTalimat.SetBounds(18, 118, 524, 180);
        Tema.KoyuKaydirmaCubugu(_txtTalimat);

        var lblIpucu = new Label
        {
            Text = "Talimat yalnızca bu sohbete uygulanır (systemInstruction).\n" +
                   "Şablon metnini değiştirirseniz kişilik \"Özel\" olur.",
            Location = new Point(18, 304), Size = new Size(524, 46), ForeColor = Tema.SolukMetin, Font = Tema.KucukYazi
        };

        _btnKaydet.Name = "btnKaydet";
        _btnKaydet.Text = "Kaydet";
        _btnKaydet.DialogResult = DialogResult.OK;
        _btnKaydet.SetBounds(344, 352, 96, 34);
        Tema.DugmeBicimle(_btnKaydet, Tema.Mor, Color.White);

        var btnIptal = new Button { Name = "btnIptal", Text = "İptal", DialogResult = DialogResult.Cancel };
        btnIptal.SetBounds(446, 352, 96, 34);
        Tema.DugmeBicimle(btnIptal, Tema.Kenar, Tema.Metin);

        Controls.AddRange([lblSablon, _cmbSablon, lblTalimat, _txtTalimat, lblIpucu, _btnKaydet, btnIptal]);
        AcceptButton = null; // Enter talimat kutusunda yeni satır açsın.
        CancelButton = btnIptal;

        MevcutuGoster(mevcut);
        _cmbSablon.SelectedIndexChanged += (_, _) => SablonSecildi();
        _txtTalimat.TextChanged += (_, _) => TalimatDegisti();
        SecilenKisilik = mevcut;
    }

    /// <summary>Kaydet'e basıldığında seçilen kişilik.</summary>
    public Kisilik SecilenKisilik { get; private set; }

    /// <inheritdoc />
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.KoyuBaslikCubugu(this);
    }

    /// <inheritdoc />
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK)
            SecilenKisilik = Olustur();
        base.OnFormClosing(e);
    }

    /// <summary>Şablon listesini koyu zeminde çizer; seçili satır mor tonla vurgulanır.</summary>
    private void SablonCiz(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0)
            return;
        bool vurgulu = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var zemin = new SolidBrush(vurgulu ? Tema.SeciliZemin : Tema.Giris))
            e.Graphics.FillRectangle(zemin, e.Bounds);
        Rectangle alan = e.Bounds with { X = e.Bounds.X + 6, Width = e.Bounds.Width - 6 };
        TextRenderer.DrawText(e.Graphics, _cmbSablon.Items[e.Index] as string ?? string.Empty, _cmbSablon.Font, alan, Tema.Metin,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    private void MevcutuGoster(Kisilik mevcut)
    {
        _guncelleniyor = true;
        int indeks = Kisilik.HazirSablonlar.ToList().IndexOf(mevcut);
        _cmbSablon.SelectedIndex = indeks >= 0 ? indeks : _cmbSablon.Items.Count - 1;
        _txtTalimat.Text = mevcut.SistemTalimati;
        _guncelleniyor = false;
        _btnKaydet.Enabled = _txtTalimat.Text.Trim().Length > 0;
    }

    /// <summary>Şablon seçilince metni doldurur; "Özel" seçilince mevcut metne dokunmaz.</summary>
    private void SablonSecildi()
    {
        if (_guncelleniyor || _cmbSablon.SelectedIndex >= Kisilik.HazirSablonlar.Count)
            return;
        _guncelleniyor = true;
        _txtTalimat.Text = Kisilik.HazirSablonlar[_cmbSablon.SelectedIndex].SistemTalimati;
        _guncelleniyor = false;
        _btnKaydet.Enabled = true;
    }

    /// <summary>Şablon metni elle değiştirilirse seçimi "Özel"e çeker.</summary>
    private void TalimatDegisti()
    {
        _btnKaydet.Enabled = _txtTalimat.Text.Trim().Length > 0;
        if (_guncelleniyor)
            return;
        int indeks = _cmbSablon.SelectedIndex;
        if (indeks >= 0 && indeks < Kisilik.HazirSablonlar.Count &&
            _txtTalimat.Text != Kisilik.HazirSablonlar[indeks].SistemTalimati)
        {
            _guncelleniyor = true;
            _cmbSablon.SelectedIndex = _cmbSablon.Items.Count - 1;
            _guncelleniyor = false;
        }
    }

    private Kisilik Olustur()
    {
        int indeks = _cmbSablon.SelectedIndex;
        if (indeks >= 0 && indeks < Kisilik.HazirSablonlar.Count &&
            _txtTalimat.Text == Kisilik.HazirSablonlar[indeks].SistemTalimati)
            return Kisilik.HazirSablonlar[indeks];
        return Kisilik.Ozel(_txtTalimat.Text);
    }
}
