using YMH219Chatbot.Models;

namespace YMH219Chatbot.UI;

/// <summary>Sohbet listesi: yeni, sil, yeniden adlandır, seçim ve listenin çizimi.</summary>
public sealed partial class MainForm
{
    private const int OtomatikBaslikUzunlugu = 32;

    private SohbetOturumu? AktifOturum => _lstOturumlar.SelectedItem as SohbetOturumu;

    private void YeniOturumEkle()
    {
        _oturumlar.Insert(0, new SohbetOturumu());
        _lstOturumlar.SelectedIndex = 0;
        OturumSecildi(); // İndeks zaten 0 ise SelectedIndexChanged tetiklenmez.
        _txtMesaj.Focus();
    }

    private void OturumSecildi()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (oturum is null || GonderimSuruyor)
            return;
        _servis?.OturumSec(oturum);
        BaslikGuncelle();
        OturumuGoster();
        DugmeleriGuncelle();
        DurumCubugunuGuncelle();
    }

    /// <summary>Aktif oturumu geçmişinden baştan çizer; boşsa karşılama notu ekler.</summary>
    private void OturumuGoster()
    {
        SohbetOturumu? oturum = AktifOturum;
        _gorunum.MesajlariGoster(oturum?.Mesajlar ?? []);
        if (oturum is { Mesajlar.Count: 0 })
            _gorunum.NotEkle("Yeni bir sohbet. Mesajınızı aşağıya yazıp Ctrl+Enter ile gönderin.", Tema.SolukMetin);
        if (_baslangicHatasi is not null)
            _gorunum.NotEkle("⚠ " + _baslangicHatasi, Tema.Kirmizi);
    }

    private void OturumuSil()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (oturum is null || GonderimSuruyor)
            return;

        DialogResult cevap = MessageBox.Show(this,
            $"\"{oturum.Baslik}\" sohbeti silinsin mi?\nBu işlem geri alınamaz.",
            "Sohbeti sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (cevap != DialogResult.Yes)
            return;

        int indeks = _oturumlar.IndexOf(oturum);
        _oturumlar.Remove(oturum);
        if (_oturumlar.Count == 0)
        {
            YeniOturumEkle();
            return;
        }
        _lstOturumlar.SelectedIndex = Math.Min(indeks, _oturumlar.Count - 1);
        OturumSecildi();
        DurumYaz("Sohbet silindi.", Tema.SolukMetin);
    }

    private void YenidenAdlandir()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (oturum is null || GonderimSuruyor)
            return;

        using var pencere = new YenidenAdlandirForm(oturum.Baslik);
        if (pencere.ShowDialog(this) != DialogResult.OK || pencere.YeniAd.Length == 0)
            return;
        BaslikDegistir(oturum, pencere.YeniAd);
    }

    /// <summary>Adı hiç değiştirilmemiş oturuma ilk mesajdan kısa bir başlık verir.</summary>
    private void BasligiOtomatikBelirle(SohbetOturumu oturum, string ilkMesaj)
    {
        if (oturum.Baslik != SohbetOturumu.VarsayilanBaslik)
            return;
        string tekSatir = string.Join(' ', ilkMesaj.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        BaslikDegistir(oturum, tekSatir.Length <= OtomatikBaslikUzunlugu
            ? tekSatir
            : tekSatir[..OtomatikBaslikUzunlugu].TrimEnd() + "…");
    }

    private void BaslikDegistir(SohbetOturumu oturum, string yeniBaslik)
    {
        oturum.Baslik = yeniBaslik;
        int indeks = _oturumlar.IndexOf(oturum);
        if (indeks >= 0)
            _oturumlar.ResetItem(indeks);
        BaslikGuncelle();
    }

    private void BaslikGuncelle()
    {
        SohbetOturumu? oturum = AktifOturum;
        _lblBaslik.Text = oturum?.Baslik ?? string.Empty;
        _lblKisilik.Text = oturum is null ? string.Empty : $"Kişilik: {oturum.Kisilik.Ad}";
    }

    /// <summary>Listedeki her sohbeti başlık + mesaj sayısı olarak, seçiliyi mor şeritle çizer.</summary>
    private void OturumSatiriniCiz(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _oturumlar.Count)
            return;
        SohbetOturumu oturum = _oturumlar[e.Index];
        bool secili = (e.State & DrawItemState.Selected) != 0;
        Rectangle alan = e.Bounds;

        using (var zemin = new SolidBrush(secili ? Tema.SeciliZemin : Tema.Panel))
            e.Graphics.FillRectangle(zemin, alan);
        if (secili)
        {
            using var serit = new SolidBrush(Tema.Mor);
            e.Graphics.FillRectangle(serit, alan.Left, alan.Top + 6, 3, alan.Height - 12);
        }

        var baslikAlani = new Rectangle(alan.Left + 12, alan.Top + 5, alan.Width - 18, 22);
        var altAlan = new Rectangle(alan.Left + 12, alan.Top + 26, alan.Width - 18, 18);
        const TextFormatFlags bicim = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                      TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(e.Graphics, oturum.Baslik, Tema.Yazi, baslikAlani, secili ? Color.White : Tema.Metin, bicim);
        TextRenderer.DrawText(e.Graphics, $"{oturum.Mesajlar.Count} mesaj · {oturum.Kisilik.Ad}",
            Tema.KucukYazi, altAlan, Tema.SolukMetin, bicim);
    }
}
