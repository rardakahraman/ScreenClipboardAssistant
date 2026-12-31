---
name: api-ve-guvenlik
description: "ScreenClipboardAssistant v3 ASP.NET Core RESTful API, ASP.NET Core Identity, JWT Bearer kimlik doğrulama, Admin/User rol yetkilendirme, CORS, Request/Response DTO ve Global Exception Handling uygulama yeteneği."
owner: gelistirici
version: "1.0"
---

## 1. Kapsam ve Mimari Konum

Bu yetenek, v3 Backend'in `Application`, `Infrastructure` ve `Api` katmanlarında güvenli, standartlara uygun RESTful API geliştirme kurallarını tanımlar (`.agents/rules/mimari-ve-api.md`, `.agents/rules/guvenlik-ve-dto.md`, `.agents/rules/hata-yonetimi-ve-test.md`).

- **İstemci Sınırı:** WinForms (yerleşik `HttpClient`, sıfır harici NuGet) ve Web/Mobil istemciler yalnızca bu REST API üzerinden konuşur; veritabanına doğrudan bağlanmaz.
- **Sıfır Entity Sızıntısı:** Hiçbir endpoint `Domain` veya EF Core entity sınıfını doğrudan parametre olarak almaz veya yanıt olarak dönmez; her işlem Request/Response DTO ile yürütülür.

---

## 2. Kimlik Doğrulama (Identity + JWT) ve Roller

| Bileşen | Standart Uygulama |
| :--- | :--- |
| **Kullanıcı & Rol Yönetimi** | ASP.NET Core Identity (`ApplicationUser`, `IdentityRole`) `Infrastructure` katmanında yapılandırılır. |
| **JWT Bearer Token** | `Issuer`, `Audience`, `Key` (en az 256-bit) ve süre ayarları yapılandırmadan (User Secrets / ortam değişkeni) okunur; asla koda gömülmez. |
| **Rol Ayrımı (`Admin` / `User`)** | Tüm korumalı uç noktalar `[Authorize]` ile işaretlenir. Sistem/kullanıcı yönetimi ve genel şablon yönetimi yalnızca `[Authorize(Roles = "Admin")]` ile erişilebilir; `User` rolü yalnızca kendi `UserId` kayıtlarına erişir. |
| **Yapılandırma Şablonu** | Repoda yalnızca sahte yer tutucular içeren `appsettings.example.json` bulunur. |

---

## 3. RESTful Tasarım, CORS ve Global Exception Handling

- **Rota ve Durum Kodları:** Sürümlü çoğul rotalar (`/api/v1/auth/...`, `/api/v1/prompts`, `/api/v1/history`), doğru HTTP fiilleri (`GET`/`POST`/`PUT`/`PATCH`/`DELETE`) ve durum kodları (`200`, `201`, `204`, `400`, `401`, `403`, `404`, `409`).
- **DTO Doğrulama:** İstek DTO'ları DataAnnotations veya FluentValidation ile doğrulanır; geçersiz istekler `400 Bad Request` (`ValidationProblemDetails`) döner.
- **Sıkı CORS Politikası:** Üretimde `AllowAnyOrigin()` kullanılmaz; izin verilen istemci origin'leri `Cors:AllowedOrigins` yapılandırmasından yüklenir.
- **Global Exception Handling:** Merkezi `IExceptionHandler` / middleware tüm yakalanmamış hataları **RFC 7807 `ProblemDetails`** formatında döner; üretimde stack trace veya iç hata mesajı sızdırmaz.

---

## 4. API & Güvenlik Kontrol Listesi

1. Tüm uç noktalar yalnızca Request/Response DTO mu kullanıyor?
2. `User` rolünün başka bir kullanıcının kaydına erişmesi (`IDOR`) engellenmiş mi?
3. `Jwt:Key`, `ConnectionStrings` ve API anahtarları kaynak koddan ve repodan tamamen arındırılmış mı (`appsettings.example.json` mevcut mu)?
4. Global Exception Handler aktif ve üretimde stack trace gizli mi?
5. Kritik uç noktalar (`auth`, rol korumalı işlemler, CRUD) için xUnit birim/entegrasyon testleri yazılmış mı?
