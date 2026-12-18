# YMH219-Chatbot

**Muhammed Baki Başbay — 250541016**
Nesne Tabanlı Programlama (YMH 219) ek ödevi

Google Gemini ile konuşan bir Windows Forms sohbet uygulaması. Yanıtlar üretildikçe ekrana akar, birden çok sohbet ayrı ayrı saklanır ve her sohbetin kendi kişiliği olabilir.

![Yanıt akarken ana ekran](screenshots/01-akisli-yanit.png)

## Kullanılan teknolojiler

- C# 12, .NET 8 (`net8.0-windows`), Windows Forms
- Gemini REST API
- `HttpClient` (HTTP istekleri) ve `System.Text.Json` (JSON)
- **Ek NuGet paketi yok.** Kullanılan her şey .NET ile birlikte gelir.

## Model tercihi

Varsayılan model **`gemini-3.5-flash-lite`**. Gemini'nin OpenAI uyumlu adresi yerine **kendi API'si** kullanılır:

```
POST {Endpoint}/{Model}:streamGenerateContent?alt=sse
x-goog-api-key: <anahtar>
```

Neden bu tercih:

- **Akışlı yanıt:** Yanıtın tamamı beklenmez, parçalar geldikçe yazılır. Uzun yanıtlarda kullanıcı boş ekrana bakmaz ve isterse yarıda durdurabilir.
- **Kendi API'si:** `systemInstruction` (kişilik) ve `generationConfig.temperature` (sıcaklık) alanları doğrudan kullanılır.
- **Hızlı model:** Flash-Lite kısa sürede yanıt verir. Başka bir model Ayarlar penceresinden seçilebilir.

## Kurulum ve çalıştırma

Gerekenler: Windows 10/11, [.NET 8 SDK](https://dotnet.microsoft.com/download) veya daha yenisi ve bir Gemini API anahtarı ([Google AI Studio](https://aistudio.google.com/apikey)).

1. Depoyu indirin:

   ```powershell
   git clone https://github.com/bakibasbay/YMH219-Chatbot.git
   cd YMH219-Chatbot
   ```

2. Örnek ayar dosyasını kopyalayın:

   ```powershell
   Copy-Item appsettings.ornek.json appsettings.json
   ```

3. `appsettings.json` içindeki `BURAYA_GEMINI_API_ANAHTARINIZI_YAZIN` yazısının yerine kendi anahtarınızı koyun.

4. Çalıştırın:

   ```powershell
   dotnet run --project YMH219-Chatbot
   ```

   Visual Studio ile `YMH219-Chatbot.sln` açılıp F5 ile de çalıştırılabilir.

`appsettings.json` derleme sırasında programın yanına kopyalanır; dosyayı değiştirdikten sonra yeniden derleyin. Bu dosya `.gitignore` içindedir, anahtar depoya girmez.

| Ayar | Açıklama |
|---|---|
| `ApiKey` | Gemini API anahtarı |
| `Model` | Başlangıç modeli |
| `Endpoint` | Gemini adresi |
| `TimeoutSeconds` | Veri gelmeden beklenecek en uzun süre (5–600 sn) |

## Temel özellikler

- Mesaj gönderme (düğme veya **Ctrl+Enter**) ve yanıtı akış halinde görme
- Geçmişin her istekte gönderilmesiyle **bağlamın korunması**
- Akan yanıtı durdurma (**Esc**) ve son yanıtı yeniden oluşturma
- Kod blokları, başlıklar, maddeler, kalın ve italik yazı için biçimlendirme
- Durum çubuğu (durum, model, sıcaklık, mesaj sayısı) ve karakter sayacı

## İsteğe bağlı geliştirmeler

- **Çoklu sohbet:** Yeni sohbet, yeniden adlandırma ve silme. Her sohbetin geçmişi ayrıdır.
- **Kaydetme ve yükleme:** Sohbetler her yanıttan sonra `%AppData%\YMH219-Chatbot\sohbetler` klasörüne JSON olarak yazılır, açılışta yüklenir.
- **Sistem talimatı (kişilik):** Genel asistan, Kod mentoru, Kısa ve öz asistan, Tarih anlatıcısı ya da kullanıcının kendi talimatı.
- **Model ve sıcaklık seçimi:** Model listesi Gemini'den alınır, seçim sonraki açılışlarda da geçerlidir.
- **Geçmişi temizleme:** "Sohbeti temizle" düğmesi veya `/temizle` komutu.
- **Dışa aktarma:** Sohbeti `.txt` ya da `.md` dosyası olarak kaydetme.

## Kodun yapısı

```
YMH219-Chatbot/
├── Models/       Mesaj, Rol, Kisilik, SohbetOturumu
├── Services/     IChatServisi, ChatServisi, GeminiAyarlari,
│                 OturumDeposu, AyarDeposu, DisaAktarici
├── Exceptions/   SohbetHatasi, HataNedeni
├── UI/           MainForm, SohbetGorunumu, KisilikForm,
│                 AyarlarForm, YenidenAdlandirForm, Tema
└── Program.cs
```

**Bir mesajın yolu:** `MainForm` → `IChatServisi.GonderAsync` → Gemini → parçalar → `SohbetGorunumu` → `OturumDeposu`

- **`ChatServisi`** sohbet mantığının tamamını kapsar: geçmişi yönetir, JSON gövdesini kurar, isteği gönderir ve akışı okur. Arayüz HTTP ve JSON ayrıntılarını bilmez, yalnızca `IChatServisi` arayüzünü kullanır.
- **`List<Mesaj>`** her `SohbetOturumu` içinde geçmişi tutar. Gemini önceki mesajları hatırlamadığı için liste her istekte baştan gönderilir; bağlam böyle korunur.
- **`async/await`** sayesinde ağ beklenirken pencere donmaz. Durdur düğmesi `CancellationToken` ile isteği iptal eder.
- **`IAsyncEnumerable<string>`** yanıtı parça parça döndürür. Servis SSE satırlarını (`data: {...}`) okuyup metni `yield return` ile verir, arayüz `await foreach` ile ekrana yazar.

### Hata yönetimi

Ağ, zaman aşımı, HTTP ve JSON hataları serviste yakalanıp Türkçe mesajlı **`SohbetHatasi`** nesnesine çevrilir; türünü `HataNedeni` belirtir. Arayüz bunu sohbet akışında kırmızı not ve durum çubuğunda uyarı olarak gösterir.

| Durum | Sonuç |
|---|---|
| `appsettings.json` yok, bozuk ya da anahtar girilmemiş | Uygulama açılır, ne yapılacağı yazılır, gönderme kapalı kalır |
| Yanlış anahtar, olmayan model, kota, sunucu hatası | Nedeni açıklayan kırmızı not |
| İnternet yok veya zaman aşımı | Kırmızı not; yazılan mesaj kutuya geri konur |
| Boş mesaj, art arda gönderme | Gönderilmez |
| Bozuk sohbet dosyası | Atlanır ve adı bildirilir, diğer sohbetler açılır |

Başarısız ya da durdurulan mesaj geçmişten geri alınır, böylece sonraki isteklerin bağlamı bozulmaz.

## Ekran görüntüleri

**Sohbet listesi ve kod bloğu**

![Sohbet listesi ve kod bloğu](screenshots/02-sohbet-listesi-kod-blogu.png)

**Kişilik penceresi**

![Kişilik penceresi](screenshots/03-kisilik.png)

**Ayarlar penceresi**

![Ayarlar penceresi](screenshots/04-ayarlar.png)

**Hata notu (sunucuya ulaşılamadığında)**

![Hata notu](screenshots/05-hata-notu.png)

## Bilinen sınırlamalar

- Yalnızca Windows'ta çalışır ve internet bağlantısı ister.
- Yalnızca metin desteklenir; resim, dosya ve ses gönderilemez.
- Markdown'ın temel kısmı biçimlendirilir. Tablolar ve bağlantılar düz metin olarak görünür.
- Geçmişin tamamı her istekte gönderilir. Çok uzun sohbetlerde istek büyür; "Sohbeti temizle" ya da yeni sohbet kullanılabilir.
- Gemini yoğun olduğunda yanıtı yarıda kesebilir. Otomatik yeniden deneme yoktur, mesajı tekrar göndermek gerekir.
- Bir mesaj en fazla 8.000 karakter olabilir.
- Sohbetler bilgisayarda şifrelenmeden saklanır.

---

Muhammed Baki Başbay — 250541016
