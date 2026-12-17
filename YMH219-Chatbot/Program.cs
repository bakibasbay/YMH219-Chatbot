using YMH219Chatbot.Exceptions;
using YMH219Chatbot.Services;
using YMH219Chatbot.UI;

namespace YMH219Chatbot;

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
        try
        {
            GeminiAyarlari ayarlar = GeminiAyarlari.DosyadanYukle();
            ayarDeposu.Uygula(ayarlar); // Ayarlar penceresinde kaydedilen model ve sıcaklık önceliklidir.
            servis = new ChatServisi(ayarlar);
        }
        catch (SohbetHatasi hata)
        {
            ayarHatasi = hata.Message;
        }

        var depo = new OturumDeposu(OturumDeposu.VarsayilanKlasor);
        using (servis)
            Application.Run(new MainForm(servis, depo, ayarDeposu, ayarHatasi));
    }

    private static void BeklenmeyenHataGoster(Exception? hata) =>
        MessageBox.Show(
            "Beklenmeyen bir hata oluştu:\n" + (hata?.Message ?? "Bilinmeyen hata"),
            "YMH219 Chatbot", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
