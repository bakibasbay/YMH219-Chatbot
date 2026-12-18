using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Models;
using YMH219Chatbot.Services;

namespace YMH219Chatbot.UI;

/// <summary>Sohbet listesi: yeni, sil, yeniden adlandır, seçim ve listenin çizimi.</summary>
public sealed partial class MainForm
{
    private const int OtomatikBaslikUzunlugu = 32;

    /// <summary>Listede seçili sohbet.</summary>
    private SohbetOturumu? AktifOturum => _lstOturumlar.SelectedItem as SohbetOturumu;

    /// <summary>Kayıtlı sohbetleri yükler; bozuk dosyaları atlayıp akışa ve durum çubuğuna yazar.</summary>
    private void OturumlariYukle()
    {
        OturumYuklemeSonucu? sonuc = null;
        string? yuklemeHatasi = null;
        try
        {
            sonuc = _depo.TumunuYukle();
        }
        catch (SohbetHatasi hata)
        {
            yuklemeHatasi = hata.Message;
        }

        foreach (SohbetOturumu oturum in sonuc?.Oturumlar ?? [])
            _oturumlar.Add(oturum);

        if (_oturumlar.Count == 0)
        {
            YeniOturumEkle();
        }
        else
        {
            _lstOturumlar.SelectedIndex = 0;
            OturumSecildi();
            DurumYaz($"{_oturumlar.Count} kayıtlı sohbet yüklendi.", Tema.SolukMetin);
        }

        if (yuklemeHatasi is not null)
        {
            _gorunum.NotEkle("⚠ " + yuklemeHatasi, Tema.Kirmizi);
            DurumYaz(yuklemeHatasi, Tema.Kirmizi);
        }
        else if (sonuc is { BozukDosyalar.Count: > 0 })
        {
            string uyari = $"{sonuc.BozukDosyalar.Count} sohbet dosyası bozuk olduğu için okunamadı ve atlandı: " +
                           string.Join(", ", sonuc.BozukDosyalar);
            _gorunum.NotEkle("⚠ " + uyari, Tema.Amber);
            DurumYaz(uyari, Tema.Amber);
        }

        if (_baslangicUyarisi is not null)
        {
            _gorunum.NotEkle("⚠ " + _baslangicUyarisi, Tema.Amber);
            DurumYaz(_baslangicUyarisi, Tema.Amber);
        }
    }

    /// <summary>Oturumu diske yazar; yazılamazsa uyarır ama uygulamayı durdurmaz.</summary>
    private void OturumuKaydet(SohbetOturumu oturum)
    {
        try
        {
            _depo.Kaydet(oturum);
        }
        catch (SohbetHatasi hata)
        {
            _gorunum.NotEkle("⚠ " + hata.Message, Tema.Kirmizi);
            DurumYaz(hata.Message, Tema.Kirmizi);
        }
    }

    /// <summary>Listenin başına boş bir sohbet ekleyip seçer.</summary>
    private void YeniOturumEkle()
    {
        _oturumlar.Insert(0, new SohbetOturumu());
        _lstOturumlar.SelectedIndex = 0;
        OturumSecildi(); // İndeks zaten 0 ise SelectedIndexChanged tetiklenmez.
        _txtMesaj.Focus();
    }

    /// <summary>Seçilen sohbeti servise bildirir ve ekranı ona göre yeniler.</summary>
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

    /// <summary>Onay alarak seçili sohbeti listeden ve diskten siler.</summary>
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

        try
        {
            _depo.Sil(oturum.Id);
        }
        catch (SohbetHatasi hata)
        {
            DurumYaz(hata.Message, Tema.Kirmizi);
            return;
        }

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

    /// <summary>Seçili sohbete yeni ad verdirir.</summary>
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
        OturumuKaydet(oturum);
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
