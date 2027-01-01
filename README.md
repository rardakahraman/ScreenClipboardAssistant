# ScreenClipboardAssistant v3.0.0 — Akıllı Ekran, Pano ve Bulut Asistanı

> **Canlı Demo (Frontend — Vercel):** https://screenclipboardassistant.vercel.app  
> **Canlı API / Swagger (Render + Neon PostgreSQL):** https://screenclipboardassistant.onrender.com/swagger  
> **Canlı API Sağlık Kontrolü:** https://screenclipboardassistant.onrender.com/health

**ScreenClipboardAssistant v3.0.0**, sıfır harici NuGet bağımlılıklı **.NET 11 WinForms** masaüstü asistanını koruyarak **Clean Architecture (.NET 9 ASP.NET Core RESTful API)**, **Neon PostgreSQL**, **ASP.NET Core Identity + JWT Bearer (RBAC)** ve derleme gerektirmeyen mobil uyumlu **Web istemcisi (`web/`)** ile tam yığın (full-stack) bulut senkronizasyon mimarisine taşır.

> **Cold Start Notu:** Render ücretsiz katmanda uzun süre istek almayan API örneği ilk açılışta ~30–50 saniye içinde uyanır. Web arayüzündeki durum göstergesi ve WinForms `HttpClient` zaman aşımı (`65 sn`) bu açılış süresini sorunsuz tolere eder.

---

## Demo (Uçtan Uca Masaüstü & Web Akışı)

![ScreenClipboardAssistant v3.0.0 Demo](assets/demo.gif)

---

## Ekran Görüntüleri

### Masaüstü — WinForms İstemcisi (Obsidian Koyu Tema & Sol Kenar Çubuğu)
![WinForms Masaüstü Kontrol Paneli](assets/winforms-desktop.png)

### Masaüstü — WinForms Bulut & Web Senkronizasyonu
![WinForms Bulut ve Web Görünümü](assets/winforms-cloud.png)

### Masaüstü — Web İstemcisi (TR/EN, Koyu/Açık Tema, PrivacyGuard Maskeleme)
![Web Masaüstü Görünümü](assets/web-desktop.png)

### Mobil — Responsive Web İstemcisi (390×844)
<p align="center">
  <img src="assets/web-mobile.png" alt="Web Mobil Görünümü" width="320" />
</p>

---

## Öne Çıkan Özellikler (v3.0.0)

### 1. Masaüstü İstemcisi (`.NET 11 WinForms` — Kök Dizin, 0 Harici NuGet)
- **Sol Kenar Çubuğu & Obsidian / Yüksek Kontrastlı Tema:** Web istemcisiyle eşleşen `240px` sidebar (`Genel Bakış`, `Prompt Şablonları`, `Sesli Komutlar`, `Bulut & Web`), önbellekli `24px` dot-grid atmosferi ve saf GDI+ vektör mod ikonları.
- **Windows 11 Sağ Tık Menüsü & Radyal Yüzen Widget:** Ekran kesiti, pano, dosya ve PDF içeriklerini tek tıkla yakalama.
- **Akışlı (SSE) Gemini Analizi & Dışa Aktarma:** `MINIMAL` thinking modu, kod bloğu kartları, düzenlenebilir tablo önizlemesi ve gerçek `.xlsx` / UTF-8 BOM `.csv` dışa aktarma.
- **Çevrimdışı Yerel OCR, Gizlilik Kalkanı & Sesli Komutlar:** `Windows.Media.Ocr` ile kırpma ekranında otomatik sansür, `winmm.dll` bellek içi ses kaydı ve 50/50 görsel karşılaştırma.
- **İsteğe Bağlı Bulut Senkronizasyonu:** Yerleşik `HttpClient` ve Windows DPAPI şifreli JWT saklama ile manuel **"Son Kaydı Buluta Gönder"** ve tek tıkla Web istemcisine erişim.

### 2. Backend & Bulut Altyapısı (`src/` — `.NET 9 Clean Architecture`)
- **Clean Architecture & Generic Repository:** `Domain`, `Application`, `Infrastructure`, `Api` katmanları, Dependency Injection, `IRepository<T>` / `Repository<T>`, DataAnnotations doğrulamalı Request/Response DTO'ları (entity sızıntısı yok).
- **Kimlik Doğrulama & Rol Bazlı Yetkilendirme (RBAC):** ASP.NET Core Identity + JWT Bearer (`Admin` / `User`), kullanıcı veri izolasyonu, sıkı CORS (`Cors:AllowedOrigins`) ve RFC 7807 `ProblemDetails` `GlobalExceptionHandler`.
- **Veritabanı, Migrations & Idempotent Seed:** `Sqlite` (yerel) ve `PostgreSql` (Neon bulut) için provider'a özel EF Core Code-First Migrations (`EnsureCreated()` yok), `postgres://`/`postgresql://` URI → `SSL Mode=Require` dönüştürücü ve idempotent `DatabaseSeeder` (roller, Admin/User hesapları, 3 global şablon, 3 maskeli örnek kayıt).
- **Sunucu Tarafı `PrivacyGuardService`:** TCKN, IBAN, kredi kartı, API anahtarı, e-posta ve telefon numaralarını `150 ms` ReDoS korumasıyla otomatik maskeler.

### 3. Mobil Uyumlu Web İstemcisi (`web/` — Saf HTML5/CSS3/ES6)
- Sıfır build aracı, sıfır `node_modules` ve harici CDN olmadan Vercel / GitHub Pages üzerinde doğrudan yayınlanabilir (`manifest.webmanifest` ve gerçek uygulama simgesi dahil).
- **TR | EN** anlık dil geçişi (`[GİZLENDİ: ...]` / `[REDACTED: ...]`), koyu/açık tema, 4 adımlı atlanabilir ilk giriş öğretici turu (kesik spotlight), 6 maddeli SSS akordeonu, Hakkında/İletişim modalı, masaüstü uyumlu imleç ışıltısı + Fluent Reveal kart parlaması, tema uyumlu dosya sürükle-bırak alanı, hızlı kopyala, toast bildirimleri ve `/` arama kısayolu.
- Tüm dinamik içerikler XSS'e karşı yalnızca `textContent` ve güvenli DOM düğümleriyle oluşturulur (`innerHTML` yok).

---

## Mimari ve Veri Modeli

Detaylı EF Core Varlık-İlişki diyagramı ve şema notları için: **[docs/er-diagram.md](docs/er-diagram.md)**

```mermaid
flowchart LR
    WF[".NET 11 WinForms\n(0 NuGet · Yerleşik HttpClient · DPAPI)"] -->|HTTPS + JWT| API
    WEB["Mobil Uyumlu Web UI\n(web/ · Saf HTML5/CSS3/ES6)"] -->|HTTPS + JWT| API
    API["ASP.NET Core Web API (.NET 9)\nDTO · RBAC · CORS · Swagger · ProblemDetails"] --> APP["Application\nUse Cases · PrivacyGuard · DTO"]
    APP --> DOM["Domain\nSaf Varlıklar ve Kurallar"]
    API --> INF["Infrastructure\nEF Core · Identity · JWT · Migrations"]
    INF --> DB[("PostgreSQL (Neon)\nveya SQLite (Yerel)")]
    API -.->|Opsiyonel AI Analiz| GEM["Google Gemini API"]
```

---

## Kullanılan Teknolojiler ve Yapay Zekâ Araçları

- **Masaüstü:** .NET 11 (`net11.0-windows10.0.19041.0`), C#, Windows Forms, GDI+, Windows DPAPI, `Windows.Media.Ocr`, `winmm.dll` (0 harici NuGet)
- **Backend:** .NET 9, ASP.NET Core Web API, Entity Framework Core 9, Npgsql (PostgreSQL), SQLite, ASP.NET Core Identity, JWT Bearer, Swashbuckle (Swagger/OpenAPI), Docker
- **Web:** Saf HTML5, CSS3, ES6 JavaScript, Web App Manifest (0 build aracı, 0 `node_modules`)
- **Test:** xUnit, `Microsoft.AspNetCore.Mvc.Testing` (96 birim ve entegrasyon testi)
- **Bulut & Yayın:** Render (Docker Web Service), Neon (Managed PostgreSQL), Vercel (Static Web)
- **AI Araçları:** Google Antigravity IDE (çoklu ajan orkestrasyonu: `.agents/` altında 5 ajan, 7 skill, 5 kural) ve Google Gemini API

---

## Yerel Kurulum ve Çalıştırma

### Gereksinimler
- **Backend / Testler:** .NET 9 SDK
- **Masaüstü WinForms İstemcisi:** Windows 10 (19041+) / Windows 11 + .NET 11 SDK (Windows Desktop)

### 1. Yapılandırma Şablonları (Sır Yönetimi)
Depoda gerçek API anahtarı, JWT signing key veya veritabanı parolası bulunmaz. Yerel veya bulut kurulumda şu şablonları referans alın:
- [src/ScreenClipboardAssistant.Api/appsettings.example.json](src/ScreenClipboardAssistant.Api/appsettings.example.json)
- [.env.example](.env.example)

```powershell
# Yerel geliştirme için minimum User Secrets yapılandırması
dotnet user-secrets --project src/ScreenClipboardAssistant.Api set "Jwt:Key" "<en-az-32-karakter-guclu-anahtar>"
dotnet user-secrets --project src/ScreenClipboardAssistant.Api set "SeedAdmin:Email" "admin@example.local"
dotnet user-secrets --project src/ScreenClipboardAssistant.Api set "SeedAdmin:Password" "Admin1234!"
dotnet user-secrets --project src/ScreenClipboardAssistant.Api set "SeedUser:Email" "user@example.local"
dotnet user-secrets --project src/ScreenClipboardAssistant.Api set "SeedUser:Password" "User1234!"
```

### 2. Derleme ve Test (6 Proje · 96/96 Test)
```powershell
dotnet build ScreenClipboardAssistant.sln
dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build
```

### 3. API, WinForms ve Web Çalıştırma
```powershell
# 1) ASP.NET Core REST API (Swagger: http://localhost:5000/swagger)
dotnet run --project src/ScreenClipboardAssistant.Api

# 2) .NET 11 WinForms Masaüstü Uygulaması
dotnet run --project ScreenClipboardAssistant.csproj

# 3) Statik Web İstemcisi (herhangi bir statik sunucu ile, ör. Python veya VS Code Live Server)
python -m http.server 5173 --directory web
```

---

## Yapay Zekâ Kullanım Beyanı

Bu projenin v3.0.0 Clean Architecture backend, PostgreSQL/bulut dağıtımı, mobil uyumlu web istemcisi, WinForms tema/sidebar yenilemesi ve test kapsamı **Google Antigravity** ortamında `.agents/` altında tanımlanan 5 uzman ajan rolü, 7 skill ve 5 kural eşliğinde geliştirilmiştir. Tüm mimari kararlar, güvenlik sınırları, canlı bulut yapılandırmaları ve görsel doğrulamalar geliştirici tarafından incelenerek onaylanmış; kritik promptlar, kullanılan slash komutları ve manuel müdahaleler şeffaf biçimde [PROMPTS.md](PROMPTS.md) ve [AGENTS.md](AGENTS.md) dosyalarında belgelenmiştir.

---

## Lisans

Bu proje [MIT Lisansı](LICENSE) altında lisanslanmıştır. © 2026–2027 Recep Arda Kahraman.
