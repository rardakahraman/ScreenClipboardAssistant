---
name: desktop-mimari
description: "Mimar ajanın ScreenClipboardAssistant (.NET 11 WinForms + v3 Clean Architecture) katman sınırlarını, Interop/Shell sağ tık menüsü yapısını, Data/Models sözleşmelerini, WinRT uyumluluğunu ve yerleşik HttpClient tabanlı REST API entegrasyonunu tasarlamasını sağlayan yetenek."
owner: mimar
version: "2.0"
---

## 1. Proje Katman ve Klasör Sorumluluk Matrisi

Mimari kararlarda mevcut WinForms klasör düzenini ve v3 Clean Architecture sınırlarını koru:

| Klasör / Katman | Sorumluluk | Buraya Konmaması Gerekenler |
| :--- | :--- | :--- |
| `ScreenClipboardAssistant.csproj`, `Program.cs` | WinForms TFM (`net11.0-windows10.0.19041.0`), başlangıç akışı, tek-örnek IPC | Uzun iş mantığı, UI olay kodları, harici NuGet |
| `Forms/` | `MainControlForm`, `ResultPopupForm`, `SettingsDialog`, kayan widget | Doğrudan HTTP/SSE, OCR motoru, dosya export veya DB mantığı |
| `UI/` | Tema yardımcıları, özel kontroller, GDI+ çizim bileşenleri, TR/EN UI araçları | API anahtarı okuma, WinRT OCR çağrısı |
| `Services/` | Yerel OCR, Gemini SSE akışı, Gizlilik Kalkanı, sesli komut, `.xlsx`/CSV export, yerleşik `HttpClient` ile v3 API istemcisi | Doğrudan kontrol (`TextBox`, `DataGridView`) manipülasyonu, EF Core / DB erişimi |
| `Models/` | Masaüstü veri modelleri, istemci DTO'ları, enum'lar ve sonuç nesneleri | Arayüz veya dosya sistemi yan etkileri |
| `Data/` | Yerel kullanıcı ayarları, özel prompt şablonları ve atomik JSON kalıcılığı | Hardcode API anahtarı, UI rengi/düzeni |
| `Interop/` | Win32, COM, `winmm.dll` ve WinRT düşük seviye çağrıları | İş kuralları ve UI bileşenleri |
| `Shell/` | Windows sağ tık menüsü entegrasyonu ve kabuk bağlantıları | Zorunlu global klavye kısayolu veya form mantığı |
| `Package/`, `Properties/` | Paket manifesti, sürüm, imza/telif ve derleme ayarları | İzinsiz değişiklik |
| v3 Backend (`Domain`, `Application`, `Infrastructure`, `Api`, `Tests`) | Paylaşımlı iş kuralları, RESTful API, Identity/JWT, EF Core Migrations, xUnit testleri | WinForms veya Win32/WinRT bağımlılığı |

---

## 2. Mimari İlkeler ve Kural Uyumu (`.agents/rules/`)

- **TFM ve WinRT Koruması:** `net11.0-windows10.0.19041.0` hedefi yerel OCR / WinRT bağımlılıkları içindir; eski `net11.0-windows` hedefine düşürme.
- **Sağ Tık Önceliği:** Ana masaüstü giriş akışı `Shell/` + `Package/` tabanlı Windows sağ tık menüsüdür; istenmedikçe global hotkey mimarisi ekleme.
- **İstemci-API Ayrımı ve Sıfır Harici NuGet:** WinForms ve Web/Mobil istemciler veritabanına doğrudan bağlanmaz, yalnızca ASP.NET Core RESTful API ile haberleşir. WinForms projesi harici NuGet eklemeden yerleşik `HttpClient` ve `System.Text.Json` kullanır; EF Core yalnızca Backend `Infrastructure` katmanında bulunur.
- **Geriye Dönük Uyumluluk:** `Data/` ve `Models/` değişikliklerinde mevcut yerel ayar dosyalarının ve özel prompt şablonlarının bozulmamasını sağla.
- **Güvenli Yapılandırma:** Gemini API anahtarı, JWT anahtarı, connection string ve yerel MCP yapılandırma bilgileri kod içine gömülmez; `appsettings.example.json`, User Secrets, ortam değişkenleri ve WinForms DPAPI kullanılır.

---

## 3. Adım Adım Mimari Tasarım Akışı

1. **Mevcut Yapı Taraması:** `.csproj`, `Program.cs` ve yalnızca görevle ilgili katman/klasörleri incele; `bin/` ve `obj/` klasörlerini atla.
2. **Sınır ve Sözleşme Belirleme:** Değişikliğin hangi katmanda, hangi arayüz/metot imzasıyla ve hangi Request/Response DTO veya model tipiyle çalışacağını netleştir.
3. **Kırıcı Etki ve Bağımlılık Kontrolü:** `Package/`, `Properties/`, `Interop/`, `Shell/`, migration veya yeni NuGet paketi etkisi varsa dur ve kullanıcı onayı için `yonetici.md` üzerinden işaretle.
4. **Handoff:** Onaylanan sade taslağı `gelistirici.md` ve gerekiyorsa `tasarimci.md` ajanına devret.

---

## 4. Mimari Karar Şablonu

```markdown
### Mimari Taslak: <Özellik / Değişiklik Adı>

**Etkilenen Katmanlar / Klasörler:** <WinForms / Domain / Application / Infrastructure / Api / Tests>
**TFM ve Paket Etkisi:** Yok / <Kullanıcı onayı gereken NuGet veya Package/Properties değişikliği>
**Sözleşmeler (DTO / Interface / Servis):** <Yeni veya güncellenen tipler ve metot imzaları>
**Geriye Dönük Uyumluluk Notu:** <Yerel ayar, prompt şablonu, sağ tık menüsü veya DB migration etkisi>
**Devredilecek Ajanlar:** `tasarimci.md` / `gelistirici.md`
```
