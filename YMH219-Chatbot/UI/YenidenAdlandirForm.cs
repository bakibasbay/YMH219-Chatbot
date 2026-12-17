namespace YMH219Chatbot.UI;

/// <summary>Seçili sohbete yeni bir ad vermek için küçük koyu temalı pencere.</summary>
internal sealed class YenidenAdlandirForm : Form
{
    private const int MaksimumUzunluk = 60;

    private readonly TextBox _txtAd = new();
    private readonly Button _btnTamam = new();

    /// <summary>Kutuyu mevcut başlıkla doldurarak pencereyi oluşturur.</summary>
    public YenidenAdlandirForm(string mevcutAd)
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "Sohbeti yeniden adlandır";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(400, 140);
        BackColor = Tema.Arkaplan;
        ForeColor = Tema.Metin;
        Font = Tema.Yazi;

        var lblAd = new Label { Text = "Yeni ad:", Location = new Point(16, 16), AutoSize = true, ForeColor = Tema.SolukMetin };

        _txtAd.Name = "txtAd";
        _txtAd.Location = new Point(16, 42);
        _txtAd.Width = 368;
        _txtAd.MaxLength = MaksimumUzunluk;
        _txtAd.BorderStyle = BorderStyle.FixedSingle;
        _txtAd.BackColor = Tema.Giris;
        _txtAd.ForeColor = Tema.Metin;
        _txtAd.Text = mevcutAd;
        _txtAd.TextChanged += (_, _) => _btnTamam.Enabled = YeniAd.Length > 0;

        _btnTamam.Name = "btnTamam";
        _btnTamam.Text = "Kaydet";
        _btnTamam.DialogResult = DialogResult.OK;
        _btnTamam.SetBounds(196, 90, 92, 34);
        Tema.DugmeBicimle(_btnTamam, Tema.Mor, Color.White);

        var btnIptal = new Button { Name = "btnIptal", Text = "İptal", DialogResult = DialogResult.Cancel };
        btnIptal.SetBounds(292, 90, 92, 34);
        Tema.DugmeBicimle(btnIptal, Tema.Kenar, Tema.Metin);

        Controls.AddRange([lblAd, _txtAd, _btnTamam, btnIptal]);
        AcceptButton = _btnTamam;
        CancelButton = btnIptal;
        Shown += (_, _) => _txtAd.SelectAll();
    }

    /// <summary>Kullanıcının girdiği ad (baştaki ve sondaki boşluklar atılmış).</summary>
    public string YeniAd => _txtAd.Text.Trim();

    /// <inheritdoc />
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.KoyuBaslikCubugu(this);
    }
}
