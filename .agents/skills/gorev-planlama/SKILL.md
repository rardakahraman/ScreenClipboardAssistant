---
name: gorev-planlama
description: "Yönetici ajanın ScreenClipboardAssistant (WinForms + v3 Clean Architecture API/Mobil-Web) taleplerini analiz edip kapsamı ve model kotasını koruyarak doğru uzman alt ajana görev dağıtmasını sağlayan planlama yeteneği."
owner: yonetici
version: "2.0"
---

## 1. Alt Ajan ve Klasör Yönlendirme Matrisi

Görev dağıtırken aşağıdaki uzmanlık ve katman sınırlarını esas al:

| Ajan Dosyası | Bağlı Yetenekler | İlgili Klasör / Katmanlar | Ne Zaman Görevlendirilir? |
| :--- | :--- | :--- | :--- |
| `mimar.md` | `desktop-mimari`, `api-ve-guvenlik`, `veritabani-migration` | WinForms (`ScreenClipboardAssistant.csproj`, `Program.cs`, `Interop/`, `Shell/`, `Package/`, `Properties/`, `Data/`, `Models/`) ve v3 Clean Architecture (`Domain`, `Application`, `Infrastructure`, `Api`) | Mimari sınırlar, WinRT/sağ tık uyumluluğu, REST API/DTO/JWT/EF Core tasarımı veya paketleme kararları gerektiğinde. |
| `tasarimci.md` | `winforms-arayuz` | `Forms/`, `UI/` ve v3 Web/Mobil istemci arayüzleri | `MainControlForm`, `ResultPopupForm`, `SettingsDialog`, radyal menülü kayan widget, koyu/açık tema, TR/EN düzeni, Stitch MCP uyarlamaları ve v3 istemci ekranlarında. |
| `gelistirici.md` | `ozellik-gelistir`, `api-ve-guvenlik`, `veritabani-migration` | WinForms (`Services/`, `Data/`, `Models/`, `Interop/`, `Shell/`) ve v3 (`Domain`, `Application`, `Infrastructure`, `Api`, `Tests`) | Yerel OCR, Gemini SSE (`MINIMAL` thinking), çoklu görsel karşılaştırma, `.xlsx`/CSV export, yerleşik `HttpClient`, ASP.NET Core API, Identity/JWT, EF Core Migrations ve test kodlanırken. |
| `kod-inceleyici.md` | `winforms-denetim`, `api-ve-guvenlik`, `veritabani-migration` | Salt okunur (değişen tüm dosyalar ve `.gitignore`) | Özellik geliştirme veya çok dosyalı değişiklik sonrası regresyon, bellek/thread güvenliği, DTO/JWT/DB denetimi ve `.xlsx` bütünlüğü incelemesinde. |

---

## 2. Kota ve Regresyon Koruma Kuralları

- **Minimum Ajan İlkesi:** Tek bir hizalama, metin düzeltmesi veya tek metotluk hata için tüm alt ajanları birden çağırma; yalnızca doğrudan ilgili ajanı görevlendir.
- **Dokunulmaz Dosyalar:** `bin/` ve `obj/` klasörlerinde elle değişiklik yaptırma. Kullanıcı onayı olmadan `ScreenClipboardAssistant.csproj` (TFM veya NuGet), `Package/`, `Properties/`, `app.ico` veya yerel gizli yapılandırma dosyaları üzerinde düzenleme planlama.
- **TFM ve Tetikleme Koruması:** WinForms hedef çerçevesini (`net11.0-windows10.0.19041.0`) eski sürüme düşürme; ana tetikleme modeli olan Windows sağ tık menüsü yerine zorunlu global klavye kısayolu ekletme.
- **Açık Onay Kapısı:** Yeni NuGet paketi, TFM değişikliği, geniş çaplı refactor, kırıcı veri/migration değişikliği veya `dotnet publish` öncesinde kullanıcıdan açık onay al.

---

## 3. Adım Adım Görev Planlama Akışı

1. **Analiz ve Kapsam Kontrolü (YAGNI):**
   - İsteği netleştir; hangi mevcut WinForms modülünün veya v3 katmanının etkileneceğini çıkar.
   - Belirsizlik varsa alt ajanlara iş vermeden önce kullanıcıya kısa ve net sorular sor.

2. **Minimum Ajan Seçimi ve Sıralama:**
   - Küçük düzeltme: doğrudan ilgili tek ajan (+ gerekiyorsa `kod-inceleyici.md`).
   - Yeni özellik: genellikle `mimar.md` → `tasarimci.md` (UI varsa) → `gelistirici.md` → `kod-inceleyici.md`.

3. **Kural Hatırlatmalarını Göreve Ekleme (`.agents/rules/`):**
   - **Async / UI Thread & Bellek:** `async/await`, `CancellationToken`, `InvokeRequired`/`BeginInvoke`, `IDisposable`/`using`; `.Result`, `.Wait()` ve olay dışı `async void` yasak.
   - **v3 Mimari & Güvenlik:** İstemciler yalnızca REST API'ye bağlanır; Entity yerine DTO; hardcode anahtar/connection string yasak (`appsettings.example.json`); Global Exception Handling (`ProblemDetails`).
   - **UI & Dışa Aktarma:** Koyu/açık tema ve TR/EN uyumu, clipping/flicker önleme, `.xlsx`/CSV bütünlüğü.

4. **Çıktı Toplama ve Kapanış:**
   - Özellik veya çok dosyalı değişikliklerde salt okunur `kod-inceleyici.md` raporundan `[ONAYLANDI]` gelmeden görevi tamamlanmış sayma.
   - `[DÜZELTME GEREKLİ]` kararı çıkarsa bulguları ilgili ajana geri yönlendir.

---

## 4. Görev Planı Şablonu

```markdown
### Görev Planı: <Görev Başlığı>

**Kapsam:** <1-2 cümlelik özet>
**Korunacak Modüller / Dokunulmazlar:** <Etkilenmemesi gereken formlar, katmanlar ve klasörler>
**Kullanıcı Onayı Gereken İşlem:** Yok / <NuGet, TFM, Package, Migration, publish vb.>
**Kural Kontrol Noktaları:** `.agents/rules/` içinden bu görevde kritik olan maddeler

| Sıra | Alt Ajan | Hedef Klasör / Dosya | Görev Tanımı | Beklenen Çıktı |
| :--- | :--- | :--- | :--- | :--- |
```
