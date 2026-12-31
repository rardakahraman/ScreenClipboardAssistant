---
name: ozellik-gelistir
description: "Geliştirici ajanın ScreenClipboardAssistant için .NET 11 WinForms C# kodlarını (yerel OCR, MINIMAL thinking Gemini SSE, çoklu görsel karşılaştırma, .xlsx/CSV export, yerleşik HttpClient) ve v3 Backend/Test kodlarını .agents/rules/ kurallarına uyumlu yazmasını sağlayan yetenek."
owner: gelistirici
version: "2.0"
---

## 1. Genel Geliştirme Standartları (`.agents/rules/`)

- **Dil ve Hedef:** WinForms için `net11.0-windows10.0.19041.0` (sıfır harici NuGet), v3 Backend/Tests için tanımlı .NET hedefiyle modern C# kullan; tüm sınıf, metot, değişken ve teknik yorumlar İngilizce olsun.
- **UI Thread ve Async Güvenliği:** Ağ, OCR, API çağrıları ve dosya işlemlerinde `async/await` ve `CancellationToken` kullan. `.Result`, `.Wait()` ve olay dışı `async void` yasaktır.
- **Thread-Safe Kontrol Erişimi:** Arka plan iş parçacığından WinForms kontrollerini güncellerken `IsDisposed` / `Disposing` ve `InvokeRequired` / `BeginInvoke` kullan.
- **Bellek ve GDI+ Yönetimi:** `Bitmap`, `Graphics`, `Pen`, `Brush`, `Font`, `Stream`, `MemoryStream` ve `HttpResponseMessage` gibi tüm `IDisposable` nesneleri `using` ile serbest bırak.
- **Hata Yönetimi ve Null Güvenliği:** `throw ex;` ve boş `catch` yazma (stack trace korumak için `throw;`). Nullable kontrollerinde `!` operatörü yerine açık null kontrolleri (`ArgumentNullException.ThrowIfNull`, `is null`) kullan.
- **Güvenlik ve Kapsam:** API anahtarı, JWT secret, connection string ve özel prompt şablonlarını hardcode etme; log/hata mesajlarına gizli bilgi yazma. Yalnızca görevin gerektirdiği metot ve dosyalara dokun.

---

## 2. Modül Bazlı Kritik Kurallar

| Modül | Korunacak Davranış ve Dikkat Noktası |
| :--- | :--- |
| **Yerel OCR (`Services/`, `Interop/`)** | WinRT / Windows SDK bağımlılığını koru; `SoftwareBitmap`/akış kaynaklarını işlem sonunda temizle ve iptal token'ını ilet. |
| **Gemini SSE Akışı (`Services/`)** | Tablo çıkarma isteklerinde `MINIMAL` thinking seviyesini koru; akış parçalarını UI'yi kilitlemeden ilet, zaman aşımı ve kullanıcı iptalini (`OperationCanceledException`) zarifçe yönet. |
| **Çoklu Görsel Karşılaştırma** | Her görseli işlendikten sonra `using` ile serbest bırak; aşırı bellek kullanımına ve donmaya karşı asenkron işleyişi koru. |
| **`.xlsx` ve CSV Dışa Aktarma** | Dosya bozulmasını önlemek için stream/writer nesnelerini doğru sırayla kapat (`using`), XML/hücre kaçış karakterlerini ve UTF-8 encoding'i doğrula; kilitli dosya hatasında kullanıcıya anlaşılır mesaj dön. |
| **Pano ve Sağ Tık Entegrasyonu (`Shell/`)** | Pano erişiminde boş/desteklenmeyen veri tiplerini güvenle ele al; sağ tık menüsü tetikleme argümanlarını bozma. |
| **WinForms → v3 API İstemcisi (`Services/`)** | Harici NuGet eklemeden yerleşik `HttpClient` ve `System.Text.Json` kullan; JWT Bearer başlığını güvenli ilet ve zaman aşımı/ağ hatalarını zarifçe yönet. |
| **v3 Backend & Test (`Application`, `Infrastructure`, `Api`, `Tests`)** | Entity yerine DTO, Global Exception Handling (`ProblemDetails`), EF Core Migrations ve izole xUnit testleri uygula. |

---

## 3. Adım Adım Geliştirme Akışı

1. **Sözleşme Doğrulama:** `mimar.md` tarafından belirlenen dosya yolu, DTO/model tipi ve `tasarimci.md` UI beklentisini kontrol et.
2. **Minimal Kod Değişikliği:** Önce mevcut metotları ve yardımcıları yeniden kullan; çalışan ilgisiz formlara veya `Package/` / `Properties/` klasörlerine dokunma.
3. **Derleme ve Edge-Case Kontrolü:** Değişikliğin temiz derlendiğini (`dotnet build`) ve varsa testlerin (`dotnet test`) geçtiğini doğrula; iptal, boş pano, yetkisiz erişim (`401`/`403`), kilitli çıktı yolu ve geçersiz API yanıtı senaryolarını ele al.
4. **Teslim:** Değişen dosyaları ve kısa etki özetini salt okunur `kod-inceleyici.md` denetimine ilet.

---

## 4. Güvenli Async ve Thread-Safe UI İskeleti

```csharp
public async Task ProcessImageAsync(
    Bitmap sourceImage,
    Action<string> onChunkReceived,
    CancellationToken cancellationToken)
{
    ArgumentNullException.ThrowIfNull(sourceImage);
    ArgumentNullException.ThrowIfNull(onChunkReceived);

    using var memoryStream = new MemoryStream();
    sourceImage.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
    memoryStream.Position = 0;

    // Call OCR or Gemini SSE stream with cancellationToken
    await Task.Yield();
    cancellationToken.ThrowIfCancellationRequested();

    // Example callback dispatch inside a WinForms Form:
    // if (!IsDisposed && !Disposing && InvokeRequired)
    //     BeginInvoke(() => onChunkReceived(chunk));
}
```
