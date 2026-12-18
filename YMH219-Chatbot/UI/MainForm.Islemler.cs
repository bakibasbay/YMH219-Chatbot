using System.Globalization;
using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Models;
using YMH219Chatbot.Services;

namespace YMH219Chatbot.UI;

/// <summary>Sohbete ait işlemler: kişilik, ayarlar, dışa aktarma ve geçmişi temizleme.</summary>
public sealed partial class MainForm
{
    /// <summary>Mesaj kutusuna yazılınca sohbeti temizleyen komut.</summary>
    private const string TemizleKomutu = "/temizle";

    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Kişilik penceresini açar; değişirse oturuma kaydeder ve akışa bilgi notu düşer.</summary>
    private void KisilikDegistir()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (oturum is null || GonderimSuruyor)
            return;

        using var pencere = new KisilikForm(oturum.Kisilik);
        if (pencere.ShowDialog(this) != DialogResult.OK || pencere.SecilenKisilik == oturum.Kisilik)
            return;

        oturum.Kisilik = pencere.SecilenKisilik;
        OturumuKaydet(oturum);
        BaslikGuncelle();
        _lstOturumlar.Invalidate();
        _gorunum.NotEkle($"ℹ Kişilik \"{oturum.Kisilik.Ad}\" olarak değiştirildi. Sonraki yanıtlar bu talimata göre üretilecek.", Tema.Mor);
        DurumYaz($"Kişilik: {oturum.Kisilik.Ad}", Tema.SolukMetin);
    }

    /// <summary>Ayarlar penceresini açar; model ve sıcaklığı servise uygular ve kaydeder.</summary>
    private void AyarlariAc()
    {
        if (_servis is null || GonderimSuruyor)
            return;

        using var pencere = new AyarlarForm(_servis);
        if (pencere.ShowDialog(this) != DialogResult.OK)
            return;

        GeminiAyarlari ayarlar = _servis.Ayarlar;
        string eskiModel = ayarlar.Model;
        double eskiSicaklik = ayarlar.Sicaklik;
        try
        {
            ayarlar.Model = pencere.SecilenModel;
            ayarlar.Sicaklik = pencere.SecilenSicaklik;
            _ayarDeposu.Kaydet(ayarlar);
        }
        catch (Exception hata) when (hata is SohbetHatasi or ArgumentException)
        {
            ayarlar.Model = eskiModel;
            ayarlar.Sicaklik = eskiSicaklik;
            HataGoster(hata.Message);
            return;
        }

        DurumCubugunuGuncelle();
        if (ayarlar.Model != eskiModel || ayarlar.Sicaklik != eskiSicaklik)
            _gorunum.NotEkle($"ℹ Ayarlar kaydedildi: model {ayarlar.Model}, sıcaklık {ayarlar.Sicaklik.ToString("0.0", Turkce)}.", Tema.Mor);
        DurumYaz("Ayarlar kaydedildi.", Tema.SolukMetin);
    }

    /// <summary>Seçili sohbeti .txt veya .md olarak kaydettirir.</summary>
    private void DisaAktar()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (oturum is null || GonderimSuruyor || oturum.Mesajlar.Count == 0)
            return;

        using var pencere = new SaveFileDialog
        {
            Title = "Sohbeti dışa aktar",
            Filter = "Metin dosyası (*.txt)|*.txt|Markdown (*.md)|*.md",
            DefaultExt = "txt",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = GuvenliDosyaAdi(oturum.Baslik)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
            return;

        // Uzantı yazılmadıysa seçilen filtre belirler.
        string yol = pencere.FileName;
        if (Path.GetExtension(yol).Length == 0)
            yol += pencere.FilterIndex == 2 ? ".md" : ".txt";
        DisaAktarmaBicimi bicim = DisaAktarici.BicimBelirle(yol);
        try
        {
            DisaAktarici.DosyayaYaz(oturum, yol, bicim);
            DurumYaz($"Sohbet dışa aktarıldı: {Path.GetFileName(yol)}", Tema.SolukMetin);
        }
        catch (SohbetHatasi hata)
        {
            _gorunum.NotEkle("⚠ " + hata.Message, Tema.Kirmizi);
            DurumYaz("Hata: " + hata.Message, Tema.Kirmizi);
        }
    }

    /// <summary>Onay alarak aktif sohbetin geçmişini siler. Onay verilmezse false döner.</summary>
    private bool SohbetiTemizle()
    {
        SohbetOturumu? oturum = AktifOturum;
        if (oturum is null || GonderimSuruyor)
            return false;
        if (oturum.Mesajlar.Count == 0)
        {
            DurumYaz("Sohbet zaten boş.", Tema.SolukMetin);
            return true;
        }

        DialogResult cevap = MessageBox.Show(this,
            $"\"{oturum.Baslik}\" sohbetindeki {oturum.Mesajlar.Count} mesaj silinsin mi?\n" +
            "Asistan önceki konuşmayı artık hatırlamaz. Sohbetin adı ve kişiliği korunur.",
            "Sohbeti temizle", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (cevap != DialogResult.Yes)
        {
            DurumYaz("Temizleme iptal edildi.", Tema.SolukMetin);
            return false;
        }

        if (_servis is not null)
            _servis.GecmisiTemizle();
        else
            oturum.Mesajlar.Clear();

        OturumuKaydet(oturum);
        OturumuGoster();
        _gorunum.NotEkle("ℹ Sohbet geçmişi temizlendi.", Tema.Mor);
        _lstOturumlar.Invalidate();
        DugmeleriGuncelle();
        DurumCubugunuGuncelle();
        DurumYaz("Sohbet temizlendi.", Tema.SolukMetin);
        return true;
    }

    /// <summary>Sohbet başlığından Windows'un kabul ettiği bir dosya adı üretir.</summary>
    private static string GuvenliDosyaAdi(string baslik)
    {
        char[] gecersiz = Path.GetInvalidFileNameChars();
        string ad = new string(baslik.Select(c => gecersiz.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.', '…');
        return ad.Length == 0 ? "sohbet" : ad;
    }
}
