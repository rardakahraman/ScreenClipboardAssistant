---
name: mimari-ve-api
description: "ScreenClipboardAssistant v3 Clean Architecture katman sınırları, RESTful API standartları, istemcilerin yalnızca API'ye bağlanma zorunluluğu ve WinForms sıfır harici NuGet prensibi."
version: "3.0"
---

## 1. v3 Clean Architecture Katman Sınırları

Projenin v3 mimarisi aşağıdaki bağımlılık yönünü (Dependency Inversion) izler:

- **`Domain`:** Saf iş varlıkları (Entities), enum'lar ve alan kuralları; hiçbir dış çerçeve veya katmana bağımlı değildir.
- **`Application`:** Kullanım senaryoları (Use Cases), servis arayüzleri, Request/Response DTO'ları ve doğrulama kuralları; yalnızca `Domain` katmanına bağımlıdır.
- **`Infrastructure`:** EF Core `DbContext`, Code-First Migrations, Seed Data, ASP.NET Core Identity, JWT token üretimi ve dış servis adaptörleri; `Application` ve `Domain` katmanlarına bağımlıdır.
- **`Api`:** ASP.NET Core RESTful Web API, controller/endpoint katmanı, DI yapılandırması, CORS, Swagger/OpenAPI ve Global Exception Handling; iş mantığını değil `Application` sözleşmelerini çağırır.
- **`WinForms` (Masaüstü İstemci) & `Mobile/Web` İstemciler:** Yalnızca sunum ve yerel cihaz yeteneklerini (OCR, ekran yakalama, pano, sağ tık menüsü) yönetir.
- **`Tests`:** Birim ve entegrasyon test projesi.

---

## 2. Kırmızı Çizgiler (İstemci ve Bağlantı Mimarisi)

- **Yalnızca REST API Üzerinden Erişim:** Masaüstü (`WinForms`), Web ve Mobil istemciler veritabanına **asla doğrudan bağlanmaz**. EF Core veya veritabanı sürücüsü hiçbir istemci projesine eklenmez; tüm paylaşımlı veri akışı yalnızca ASP.NET Core RESTful API üzerinden yürütülür.
- **WinForms Sıfır Harici NuGet ve Yerleşik `HttpClient` Prensibi:** Mevcut `.NET 11` WinForms masaüstü istemcisi harici NuGet paketi eklemeden sıfır bağımlılık disiplinini korur; v3 REST API ile iletişim kurarken yalnızca .NET yerleşik `System.Net.Http.HttpClient` ve `System.Text.Json` kullanır.
- **TFM ve Sağ Tık Tetikleme Koruması:** WinForms projesi `net11.0-windows10.0.19041.0` hedef çerçevesini (WinRT / yerel OCR uyumluluğu nedeniyle) korur ve eski `net11.0-windows` hedefine düşürülmez. Ana masaüstü tetikleme modeli Windows sağ tık menüsüdür (`Shell/` + `Package/`); zorunlu global klavye kısayolu eklenmez.

---

## 3. RESTful API Tasarım Standartları

- **Kaynak Odaklı ve Sürümlü Rotalar:** Uç noktalar çoğul ve tutarlı kaynak adlarıyla (`/api/v1/prompts`, `/api/v1/history`, `/api/v1/auth/login`) tasarlanır.
- **Doğru HTTP Fiilleri ve Durum Kodları:** `GET` (`200`), `POST` (`201 Created` + `Location`), `PUT`/`PATCH` (`200`/`204`), `DELETE` (`204 No Content`); hatalarda `400`, `401`, `403`, `404`, `409`, `500`.
- **İnce Controller / Endpoint Katmanı:** Controller sınıfları doğrudan `DbContext` kullanmaz; yalnızca `Application` servislerini çağırır ve DTO döner.
- **Sayfalama ve Filtreleme:** Liste dönen uç noktalar sınırsız kayıt döndürmez; sayfalama (`page`, `pageSize`) destekler.
