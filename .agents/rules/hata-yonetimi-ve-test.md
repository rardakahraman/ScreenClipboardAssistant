---
name: hata-yonetimi-ve-test
description: "API Global Exception Handling (ProblemDetails), C# istisna ve null güvenliği standartları, birim/entegrasyon test kuralları ve kod inceleme onay kapısı."
version: "3.0"
---

## 1. Global Exception Handling (API)

- **Merkezi Hata Yönetimi:** ASP.NET Core API katmanında tüm beklenmeyen istisnalar merkezi bir `IExceptionHandler` veya Global Exception Middleware ile yakalanır ve standart **RFC 7807 `ProblemDetails`** JSON formatında döndürülür.
- **Bilgi Sızdırmama:** Üretim (`Production`) ortamında istemciye stack trace, SQL hatası, dosya yolu veya iç istisna mesajı asla döndürülmez; yalnızca anlamlı bir hata başlığı, durum kodu ve izleme kimliği (`traceId`) iletilir. Detaylı hata yalnızca sunucu tarafında yapılandırılmış log'a (gizli bilgiler hariç) yazılır.

---

## 2. C# İstisna ve Null Güvenliği

- **`throw ex;` Yasak:** Bir istisnayı yeniden fırlatırken stack trace'i korumak için her zaman `throw;` kullanılır.
- **Boş `catch` Yasak:** Hatalar sessizce yutulmaz; ya anlamlı şekilde ele alınır, ya iptal (`OperationCanceledException`) ayrıştırılarak yönetilir, ya da loglanıp üst katmana iletilir.
- **Açık Null Kontrolleri:** Nullable uyarılarını susturmak için gerekçesiz null-forgiving (`!`) operatörü kullanılmaz; `ArgumentNullException.ThrowIfNull(...)` veya açık `is null` kontrolleri tercih edilir.

---

## 3. Test ve Kalite Kapısı

- **Birim ve Entegrasyon Testleri (`Tests/`):** v3 `Application` kullanım senaryoları, DTO doğrulama kuralları, rol bazlı yetkilendirme (`Admin`/`User`) ve kritik API uç noktaları için otomatik xUnit testleri yazılır.
- **İzole Test Verisi:** Testler gerçek üretim veritabanına bağlanmaz; bellek içi veya izole test konteyneri/geçici test veritabanı kullanır ve her test bağımsız çalışır.
- **Mevcut WinForms Regresyon Kontrolü:** Yapılan her değişiklik sonrası `dotnet build` temiz geçmelidir; mevcut masaüstü özellikleri (yerel OCR, Gemini SSE, `.xlsx`/CSV export, koyu/açık tema, TR/EN, kayan widget) regresyona uğramamalıdır.
- **Kod İnceleyici Kapısı:** Özellik geliştirme veya çok dosyalı değişikliklerde salt okunur `kod-inceleyici` ajanından `[ONAYLANDI]` raporu alınmadan görev tamamlanmış sayılmaz.
