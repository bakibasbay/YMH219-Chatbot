using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Services;
using YMH219Chatbot.UI;

namespace YMH219Chatbot;

/// <summary>Uygulamanın giriş noktası: servisleri kurar ve ana pencereyi açar.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Yakalanmayan bir hata uygulamayı kapatmasın, kullanıcıya gösterilsin.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => BeklenmeyenHataGoster(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => BeklenmeyenHataGoster(e.ExceptionObject as Exception);

        ApplicationConfiguration.Initialize();

        // Ayarlar okunamazsa uygulama yine açılır; sorun sohbet ekranında gösterilir.
        var ayarDeposu = new AyarDeposu(AyarDeposu.VarsayilanDosya);
        IChatServisi? servis = null;
        string? ayarHatasi = null;
        string? tercihUyarisi = null;
        try
        {
            GeminiAyarlari ayarlar = GeminiAyarlari.DosyadanYukle();
            // Ayarlar penceresinde kaydedilen model ve sıcaklık önceliklidir.
            if (!ayarDeposu.Uygula(ayarlar))
                tercihUyarisi = "Kayıtlı model ve sıcaklık okunamadı (ayarlar.json bozuk); appsettings.json değerleri kullanılıyor.";
            servis = new ChatServisi(ayarlar);
        }
        catch (SohbetHatasi hata)
        {
            ayarHatasi = hata.Message;
        }

        var depo = new OturumDeposu(OturumDeposu.VarsayilanKlasor);
        using (servis)
            Application.Run(new MainForm(servis, depo, ayarDeposu, ayarHatasi, tercihUyarisi));
    }

    private static void BeklenmeyenHataGoster(Exception? hata) =>
        MessageBox.Show(
            "Beklenmeyen bir hata oluştu:\n" + (hata?.Message ?? "Bilinmeyen hata"),
            "YMH219 Chatbot", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
