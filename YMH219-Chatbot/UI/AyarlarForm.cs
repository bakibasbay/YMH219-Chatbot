using System.Globalization;
using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Services;

namespace YMH219Chatbot.UI;

/// <summary>
/// Model ve sıcaklık (0–1) seçtiren pencere. Model listesi açılışta Gemini'den alınır;
/// alınamazsa model adı elle yazılabilir.
/// </summary>
internal sealed class AyarlarForm : Form
{
    private readonly IChatServisi _servis;
    private readonly CancellationTokenSource _iptal = new();

    private readonly ComboBox _cmbModel = new();
    private readonly Label _lblModelDurumu = new();
    private readonly TrackBar _trkSicaklik = new();
    private readonly Label _lblSicaklikDegeri = new();
    private readonly Button _btnKaydet = new();

    /// <summary>Pencereyi servisin mevcut ayarlarıyla açar.</summary>
    public AyarlarForm(IChatServisi servis)
    {
        _servis = servis;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "Ayarlar";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(500, 380);
        BackColor = Tema.Arkaplan;
        ForeColor = Tema.Metin;
        Font = Tema.Yazi;

        var lblModel = new Label { Text = "Model", Location = new Point(18, 16), AutoSize = true, Font = Tema.BaslikYazi };

        _cmbModel.Name = "cmbModel";
        _cmbModel.DropDownStyle = ComboBoxStyle.DropDown;
        _cmbModel.FlatStyle = FlatStyle.Flat;
        _cmbModel.BackColor = Tema.Giris;
        _cmbModel.ForeColor = Tema.Metin;
        _cmbModel.MaxDropDownItems = 14;
        _cmbModel.SetBounds(18, 42, 464, 30);
        _cmbModel.Text = servis.Ayarlar.Model;
        _cmbModel.TextChanged += (_, _) => _btnKaydet.Enabled = SecilenModel.Length > 0;

        _lblModelDurumu.Name = "lblModelDurumu";
        _lblModelDurumu.Text = "Modeller Gemini'den alınıyor…";
        _lblModelDurumu.SetBounds(18, 76, 464, 20);
        _lblModelDurumu.Font = Tema.KucukYazi;
        _lblModelDurumu.ForeColor = Tema.SolukMetin;

        var lblSicaklik = new Label { Text = "Sıcaklık (temperature)", Location = new Point(18, 116), AutoSize = true, Font = Tema.BaslikYazi };
        _lblSicaklikDegeri.Name = "lblSicaklikDegeri";
        _lblSicaklikDegeri.SetBounds(402, 116, 80, 24);
        _lblSicaklikDegeri.TextAlign = ContentAlignment.TopRight;
        _lblSicaklikDegeri.Font = Tema.BaslikYazi;
        _lblSicaklikDegeri.ForeColor = Tema.Amber;

        _trkSicaklik.Name = "trkSicaklik";
        _trkSicaklik.Minimum = 0;
        _trkSicaklik.Maximum = 10;
        _trkSicaklik.TickFrequency = 1;
        _trkSicaklik.LargeChange = 2;
        _trkSicaklik.BackColor = Tema.Arkaplan;
        _trkSicaklik.SetBounds(12, 144, 476, 45);
        _trkSicaklik.Value = (int)Math.Round(Math.Clamp(servis.Ayarlar.Sicaklik, 0, 1) * 10);
        _trkSicaklik.ValueChanged += (_, _) => SicaklikYaz();

        var lblTutarli = new Label { Text = "0 — tutarlı, benzer yanıtlar", Font = Tema.KucukYazi, ForeColor = Tema.SolukMetin };
        lblTutarli.SetBounds(18, 204, 232, 20);
        var lblYaratici = new Label
        {
            Text = "1 — yaratıcı, çeşitli yanıtlar", Font = Tema.KucukYazi, ForeColor = Tema.SolukMetin,
            TextAlign = ContentAlignment.TopRight
        };
        lblYaratici.SetBounds(250, 204, 232, 20);

        var lblBilgi = new Label
        {
            Text = "Model ve sıcaklık kaydedilir, sonraki açılışlarda da geçerlidir.\n" +
                   "API anahtarı yalnızca appsettings.json'da tutulur, burada gösterilmez.",
            Font = Tema.KucukYazi, ForeColor = Tema.SolukMetin
        };
        lblBilgi.SetBounds(18, 246, 464, 64);

        _btnKaydet.Name = "btnKaydet";
        _btnKaydet.Text = "Kaydet";
        _btnKaydet.DialogResult = DialogResult.OK;
        _btnKaydet.SetBounds(284, 330, 96, 34);
        Tema.DugmeBicimle(_btnKaydet, Tema.Mor, Color.White);

        var btnIptal = new Button { Name = "btnIptal", Text = "İptal", DialogResult = DialogResult.Cancel };
        btnIptal.SetBounds(386, 330, 96, 34);
        Tema.DugmeBicimle(btnIptal, Tema.Kenar, Tema.Metin);

        Controls.AddRange([lblModel, _cmbModel, _lblModelDurumu, lblSicaklik, _lblSicaklikDegeri, _trkSicaklik, lblTutarli, lblYaratici, lblBilgi, _btnKaydet, btnIptal]);
        AcceptButton = _btnKaydet;
        CancelButton = btnIptal;
        SicaklikYaz();
    }

    /// <summary>Seçilen ya da elle yazılan model adı.</summary>
    public string SecilenModel => _cmbModel.Text.Trim();

    /// <summary>Seçilen sıcaklık (0,0–1,0).</summary>
    public double SecilenSicaklik => _trkSicaklik.Value / 10.0;

    /// <inheritdoc />
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Tema.KoyuBaslikCubugu(this);
    }

    /// <summary>Pencere açılınca model listesini arka planda getirir; arayüz beklemez.</summary>
    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            IReadOnlyList<string> modeller = await _servis.ModelleriListeleAsync(_iptal.Token);
            if (IsDisposed)
                return;
            string secili = _cmbModel.Text;
            _cmbModel.BeginUpdate();
            _cmbModel.Items.Clear();
            foreach (string model in modeller)
                _cmbModel.Items.Add(model);
            _cmbModel.EndUpdate();
            _cmbModel.Text = secili;
            _lblModelDurumu.Text = $"Anahtarınızın erişebildiği {modeller.Count} sohbet modeli listelendi.";
        }
        catch (OperationCanceledException)
        {
            // Pencere kapatıldı.
        }
        catch (SohbetHatasi hata)
        {
            if (IsDisposed)
                return;
            _lblModelDurumu.Text = "Model listesi alınamadı: " + hata.Message + " Model adını elle yazabilirsiniz.";
            _lblModelDurumu.ForeColor = Tema.Kirmizi;
        }
    }

    /// <inheritdoc />
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _iptal.Cancel();
        _iptal.Dispose();
        base.OnFormClosed(e);
    }

    private void SicaklikYaz() =>
        _lblSicaklikDegeri.Text = SecilenSicaklik.ToString("0.0", CultureInfo.GetCultureInfo("tr-TR"));
}
