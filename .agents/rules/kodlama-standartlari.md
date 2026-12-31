---
name: kodlama-standartlari
description: "ScreenClipboardAssistant (.NET 11 WinForms + v3 Backend) için dil, async/UI thread, IDisposable/GDI+, tema/TR-EN, .xlsx/CSV bütünlüğü, klasör sınırları ve kota disiplini kuralları."
version: "3.0"
---

## 1. Dil ve İsimlendirme Kuralları

- **İletişim Dili:** Kullanıcıyla iletişim Türkçe, net ve özlüdür.
- **Arayüz Metinleri:** Tüm kullanıcı arayüzü metinleri sabit kodlanmaz; mevcut TR/EN yerelleştirme yapısına bağlanır.
- **Kod ve Teknik Yorumlar:** Tüm C# sınıf, metot, özellik, değişken, DTO, endpoint ve teknik yorum isimlendirmeleri İngilizce olur.

---

## 2. Async, UI Thread ve Bellek Güvenliği

- **Bloklamasız I/O:** Gemini SSE akışı, yerel OCR, HTTP API çağrıları ve dosya dışa aktarma işlemleri UI thread'i kilitlememelidir; tümünde `async/await` ve `CancellationToken` kullanılır.
- **Yasak Kalıplar:** `.Result`, `.Wait()` ve olay işleyicisi dışındaki `async void` kullanımı kesinlikle yasaktır.
- **Thread-Safe WinForms Güncellemesi:** Arka plan iş parçacığından WinForms kontrollerine erişirken `IsDisposed` / `Disposing` ve `InvokeRequired` / `BeginInvoke` kontrolü zorunludur.
- **Bellek ve GDI+ Yönetimi:** `Bitmap`, `Graphics`, `Brush`, `Pen`, `Font`, `Stream`, `MemoryStream` ve `HttpResponseMessage` gibi tüm `IDisposable` nesneler `using` ile serbest bırakılır.

---

## 3. Arayüz, Tema, Dil ve Dışa Aktarma Kalitesi

- **Clipping ve Flicker Önleme:** Koyu/açık tema geçişlerinde, yeniden boyutlandırmada ve kaydırmada kırpılma veya titreşim olmaması için çift tamponlama (`DoubleBuffered`), `SuspendLayout()` / `ResumeLayout()` ve esnek yerleşim (`Anchor` / `Dock` / `TableLayoutPanel`) kullanılır.
- **Tema ve Dil Tutarlılığı:** Yeni eklenen her bileşen koyu ve açık temada yeterli kontrastta olmalı; daha uzun Türkçe/İngilizce ifadeler buton veya etiketlerden taşmamalıdır.
- **`.xlsx` ve CSV Bütünlüğü:** Dışa aktarma akışları güvenli ve doğru sırada kapatılır; bozuk `.xlsx` dosyası üretilmesine yol açabilecek eksik kapanış, UTF-8 encoding veya XML/hücre kaçış hataları kontrol edilir.
- **Korunacak Masaüstü Özellikleri:** `MainControlForm`, `ResultPopupForm`, `SettingsDialog`, radyal menülü kayan masaüstü widget'ı, yerel OCR, çoklu görsel karşılaştırma, Gizlilik Kalkanı, sesli komutlar ve tablo çıkarma için `MINIMAL` thinking seviyeli Gemini SSE akışı bozulmadan korunur.

---

## 4. Klasör Sınırları, Dokunulmazlar ve Kota Disiplini

- **`bin/` ve `obj/`:** Derleme çıktılarıdır; ajanlar bu klasörlerde elle değişiklik yapmaz.
- **Onay Kapısı Olan Dosyalar:** `Program.cs`, `ScreenClipboardAssistant.csproj`, `app.ico`, `Package/`, `Properties/` üzerinde kullanıcı onayı olmadan TFM, NuGet paketi, paket manifesti, imza/telif veya ikon değiştirilmez.
- **Kırılgan Katmanlar:** `Interop/` ve `Shell/` (Win32/COM/WinRT ve Windows sağ tık menüsü) yalnızca görev doğrudan gerektiriyorsa düzenlenir.
- **Minimum Ajan (Kota) Disiplini:** Tek bir hata düzeltmesi veya küçük UI ayarı için tüm ajanlar çağrılmaz; yalnızca ilgili uzman ajan görevlendirilir. Geniş çaplı refactor, yeni NuGet paketi veya `dotnet publish` öncesinde kullanıcı onayı alınır.
