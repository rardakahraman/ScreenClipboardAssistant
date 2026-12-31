---
name: winforms-denetim
description: "Salt okunur (read-only) Kod İnceleyici ajanın ScreenClipboardAssistant değişikliklerini .agents/rules/ kuralları, IDisposable/GDI+ sızıntıları, UI thread güvenliği, .xlsx bütünlüğü, tema/TR-EN regresyonu, DTO/JWT/API güvenliği ve EF Core Migrations açısından denetlemesini sağlayan yetenek."
owner: kod-inceleyici
version: "2.0"
---

## 1. Salt Okunur (Read-Only) Yetki Sınırı

- Görevin dosyaları doğrudan düzenlemek değil; **salt okunur (read-only)** inceleme yapıp kanıtlı bulgu listesi ve karar (`[ONAYLANDI]` veya `[DÜZELTME GEREKLİ]`) üretmektir.
- Tek bir kritik veya yüksek öncelikli bulgu varsa `[DÜZELTME GEREKLİ]` kararı ver ve ilgili ajanı (`gelistirici.md`, `tasarimci.md` veya `mimar.md`) açıkça belirt.

---

## 2. Denetim Risk Matrisi (`.agents/rules/`)

Her incelemede aşağıdaki 7 kategoriyi eksiksiz tara:

| Kategori | Kontrol Soruları | Öncelik |
| :--- | :--- | :--- |
| **TFM, Katman & Dokunulmazlar** | WinForms `net11.0-windows10.0.19041.0` ve sıfır harici NuGet kuralı korunmuş mu? İstemciler yalnızca REST API'ye mi bağlanıyor? Onaysız şekilde `Package/`, `Properties/`, `app.ico`, `bin/`, `obj/` veya ilgisiz çalışan dosyalara dokunulmuş mu? | Kritik |
| **UI Thread & Async** | `.Result`, `.Wait()`, olay dışı `async void` veya eksik `CancellationToken` var mı? Arka plandan kontrole `InvokeRequired` / `BeginInvoke` ve `IsDisposed` kontrolü olmadan erişiliyor mu? | Kritik |
| **Bellek & GDI+ Sızıntısı** | `Bitmap`, `Graphics`, `Brush`, `Pen`, `Font`, `Stream`, `HttpResponseMessage` nesneleri `using` ile serbest bırakılıyor mu? | Yüksek |
| **`.xlsx`/CSV & SSE Bütünlüğü** | `.xlsx` veya CSV dışa aktarımı stream kapanışı, XML/ayraç kaçışı veya encoding nedeniyle bozuk dosya üretebilir mi? Gemini SSE'de `MINIMAL` thinking ve iptal desteği korunmuş mu? | Kritik / Yüksek |
| **UI, Tema ve Dil Regresyonu** | Koyu/açık tema kontrastı, TR/EN metin taşması, scrollbar/tema flicker, layout clipping riski oluşmuş mu? Kayan widget açma/kapama/gizleme ve radyal menü çalışır durumda mı? | Orta / Yüksek |
| **v3 API, DTO, Güvenlik & Migration** | Entity yerine yalnızca DTO mu döndürülüyor? JWT + `Admin`/`User` rol kontrolleri, sıkı CORS ve Global Exception Handling (`ProblemDetails`, stack trace sızdırmama) sağlanmış mı? EF Core şema değişikliği Code-First Migration ile mi yapılmış? | Kritik |
| **Gizli Bilgi & Kod Temizliği** | Hardcode Gemini API anahtarı, JWT secret, connection string, loga sızan gizli bilgi, `throw ex;`, boş `catch`, gerekçesiz `!` operatörü veya `.gitignore` dışında kalan hassas/DB dosyası (`*.db`, `*.sqlite`, yerel yapılandırmalar) var mı? | Kritik |

---

## 3. Adım Adım Denetim Akışı

1. **Diff ve Kapsam Kontrolü:** Değişen dosya listesini görev planıyla karşılaştır; kapsam dışı değişiklikleri işaretle.
2. **Kategori Taraması:** Yukarıdaki matrisi satır satır kontrol et ve her bulguyu dosya/satır numarasıyla somutlaştır.
3. **Karar ve Yönlendirme:** Kritik/yüksek sorun yoksa `[ONAYLANDI]` ver; varsa her bulgu için somut düzeltme önerisiyle `[DÜZELTME GEREKLİ]` dön.

---

## 4. Denetim Raporu Şablonu

```markdown
### Denetim Raporu: <İncelenen Görev / Değişen Dosyalar>

**Karar:** [ONAYLANDI] / [DÜZELTME GEREKLİ]
**Sorumlu Ajan:** Yok / `gelistirici.md` / `tasarimci.md` / `mimar.md`
**Kontrol Edilen Katman / Modüller:** <WinForms / Api / Application / Infrastructure / Tests>

| Öncelik | Dosya / Satır | Kategori / Kural | Bulgu | Önerilen Düzeltme |
| :--- | :--- | :--- | :--- | :--- |
```
