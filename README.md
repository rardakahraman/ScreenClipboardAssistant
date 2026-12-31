# ScreenClipboardAssistant v3.0.0 — Akıllı Ekran, Pano ve Bulut Asistanı

**ScreenClipboardAssistant v3.0.0**, sıfır harici NuGet bağımlılıklı **.NET 11 WinForms** masaüstü asistanını koruyarak **Clean Architecture (.NET 9 ASP.NET Core RESTful API)**, **Neon PostgreSQL**, **ASP.NET Core Identity + JWT Bearer (RBAC)** ve derleme gerektirmeyen mobil uyumlu **Web istemcisi (`web/`)** ile tam yığın (full-stack) bulut senkronizasyon mimarisine taşır.

---

## Canlı Ortamlar (Live Demo)

| Bileşen | Platform | Canlı Adres |
| :--- | :--- | :--- |
| **Web İstemcisi (TR/EN, Koyu/Açık Tema)** | Vercel (Static `web/`) | https://screenclipboardassistant.vercel.app |
| **RESTful API (.NET 9 Docker)** | Render + Neon PostgreSQL | https://screenclipboardassistant.onrender.com |
| **Sağlık Kontrolü (Anonim)** | Render | https://screenclipboardassistant.onrender.com/health |

> **Cold Start Notu:** Render ücretsiz katmanda uzun süre istek almayan API örneği ilk açılışta ~30–50 saniye içinde uyanır. Web arayüzündeki durum göstergesi ve WinForms `HttpClient` zaman aşımı (`65 sn`) bu açılış süresini tolere edecek şekilde yapılandırılmıştır.

---

## v3.0.0 Mimari Özeti

```mermaid
flowchart LR
    WF[".NET 11 WinForms\n(0 NuGet · Yerleşik HttpClient · DPAPI)"] -->|HTTPS + JWT| API
    WEB["Mobil Uyumlu Web UI\n(web/ · Saf HTML5/CSS3/ES6)"] -->|HTTPS + JWT| API
    API["ASP.NET Core Web API (.NET 9)\nDTO · RBAC · CORS · ProblemDetails"] --> APP["Application\nUse Cases · PrivacyGuard · DTO"]
    APP --> DOM["Domain\nSaf Varlıklar ve Kurallar"]
    API --> INF["Infrastructure\nEF Core · Identity · JWT · Migrations"]
    INF --> DB[("PostgreSQL (Neon)\nveya SQLite (Yerel)")]
    API -.->|Opsiyonel AI Analiz| GEM["Google Gemini API"]
```

### Temel Mimari İlkeler
- **İstemciler Yalnızca REST API'ye Bağlanır:** WinForms ve Web istemcileri veritabanına doğrudan bağlanmaz; EF Core yalnızca `Infrastructure` katmanında yaşar.
- **WinForms Sıfır Harici NuGet ve Çevrimdışı Öncelik:** Kök dizindeki `ScreenClipboardAssistant.csproj` (`net11.0-windows10.0.19041.0`) hiçbir harici NuGet paketi içermez. Kullanıcı bulut hesabına giriş yapmamışsa uygulama `%LocalAppData%\ScreenClipboardAssistant\` üzerinde %100 çevrimdışı çalışmaya devam eder; buluta gönderim yalnızca manuel **"Son Kaydı Buluta Gönder"** butonuyla yapılır.
- **Gizlilik Kalkanı (`PrivacyGuardService`):** API anahtarları (`AIza...`, `sk-...`, `ghp_...`, `AKIA...`, JWT), parolalar, TCKN (mod-10/11), IBAN (mod-97), kredi kartı (Luhn), e-posta ve telefon numaraları `150 ms` ReDoS korumasıyla hem masaüstünde hem sunucu tarafında otomatik olarak `[REDACTED: ...]` etiketleriyle maskelenir.
- **Güvenlik ve Temiz Veri Sözleşmesi:** Tüm API uç noktaları Entity yerine Request/Response DTO döner; `Admin` / `User` rol ayrımı (`[Authorize(Roles = "Admin")]`), sıkı CORS (`Cors:AllowedOrigins`), RFC 7807 `ProblemDetails` global hata yönetimi, Windows DPAPI token/anahtar şifrelemesi ve provider'a özel EF Core Code-First Migrations (`Sqlite` + `PostgreSql`, `EnsureCreated()` olmadan) kullanılır.

---

## Öne Çıkan Özellikler

### 1. Masaüstü İstemcisi (`.NET 11 WinForms` — Kök Dizin)
- **Windows 11 Sağ Tık Menüsü & Radyal Yüzen Widget:** Ekran kesiti, pano, dosya ve PDF içeriklerini tek tıkla yakalama.
- **Akışlı (SSE) Gemini Analizi:** `MINIMAL` thinking modu, kod bloğu kartları, düzenlenebilir tablo önizlemesi ve gerçek **`.xlsx`** / UTF-8 BOM **`.csv`** dışa aktarma.
- **Çevrimdışı Yerel OCR & Gizlilik Kalkanı:** `Windows.Media.Ocr` ile kırpma ekranında otomatik hassas veri sansürü, sesli komutlar (`winmm.dll`) ve çoklu görsel 50/50 karşılaştırma.
- **İsteğe Bağlı Bulut Senkronizasyonu:** `Ayarlar → Yapay Zekâ & API` altındaki Bulut Hesabı kartından `/health` testi, Giriş/Kayıt/Çıkış, DPAPI ile şifreli JWT saklama, manuel son kaydı buluta gönderme ve bulut kayıt/şablon yenileme.

### 2. Backend & Bulut Altyapısı (`src/` — `.NET 9`)
- **Kimlik Doğrulama & Roller:** `POST /api/v1/auth/register`, `POST /api/v1/auth/login`, `POST /api/v1/auth/logout`, `GET /api/v1/auth/me`.
- **Kayıt Yönetimi:** `GET /api/v1/captures` (sayfalama, arama, kaynak filtresi), `GET /api/v1/captures/{id}`, `GET /api/v1/captures/{id}/image`, `POST /api/v1/captures` (JSON + Base64 görsel + opsiyonel Gemini analizi), `POST /api/v1/captures/upload` (`multipart/form-data`), `DELETE /api/v1/captures/{id}`.
- **Prompt Şablonları & Admin:** `GET/POST/DELETE /api/v1/prompt-templates` (kişisel + global erişim), `GET /api/v1/admin/stats`, `GET/POST/DELETE /api/v1/admin/prompt-templates` (yalnızca `Admin`).
- **Bulut Deploy & Otomatik Seed:** `PORT` ortam değişkeni desteği, `postgres://`/`postgresql://` URI → `SSL Mode=Require` Npgsql dönüştürücü, multi-stage `Dockerfile` ve idempotent `DatabaseSeeder` (roller, yapılandırılmış hesaplar, 3 Türkçe global şablon ve maskeli 3 örnek kayıt).

### 3. Mobil Uyumlu Web İstemcisi (`web/` — Saf HTML5/CSS3/ES6)
- Sıfır build aracı, sıfır `node_modules` ve harici CDN olmadan GitHub Pages / Vercel'de doğrudan yayınlanabilir (`manifest.webmanifest` + uygulama simgesi dahil).
- **TR | EN** anlık dil geçişi, varsayılan koyu tema + dengeli açık tema, geniş masaüstü yan menüsü (`>= 1080px`) + `375px` mobil responsive düzen.
- Masaüstü uygulamasıyla uyumlu imleç ışıltısı/iz efekti, Fluent Reveal kart parlaması, `[REDACTED: ...]` monospace etiket vurgusu, kartlarda hızlı kopyala, minimalist toast bildirimleri, `/` arama kısayolu ve `textContent` tabanlı XSS koruması (`innerHTML` yok).

---

## Proje Yapısı

```text
ScreenClipboardAssistant/
├── .agents/                                   # 1 Yönetici + 4 Uzman Ajan, yetenekler ve kurallar
├── Data/ Forms/ Interop/ Models/ Package/     # .NET 11 WinForms masaüstü istemcisi (kök dizinde)
├── Properties/ Services/ Shell/ UI/
├── src/
│   ├── ScreenClipboardAssistant.Domain/       # Saf iş varlıkları ve enum'lar
│   ├── ScreenClipboardAssistant.Application/  # Servisler, DTO'lar, PrivacyGuardService
│   ├── ScreenClipboardAssistant.Infrastructure/ # EF Core, SQLite & PostgreSQL Migrations, Seed, Identity, JWT
│   └── ScreenClipboardAssistant.Api/          # ASP.NET Core REST API, CORS, GlobalExceptionHandler, /health
├── web/                                       # Sıfır build araçlı mobil uyumlu Web istemcisi
├── tests/
│   └── ScreenClipboardAssistant.Tests/        # 96 xUnit birim ve entegrasyon testi
├── Dockerfile                                 # .NET 9 multi-stage bulut konteyneri
├── ScreenClipboardAssistant.csproj            # .NET 11 WinForms (0 harici NuGet)
├── ScreenClipboardAssistant.sln               # 6 projeli tam solution
├── AGENTS.md                                  # Mimari ve ajan orkestrasyon rehberi
├── PROMPTS.md                                 # Faz bazlı yapay zekâ geliştirme ve denetim günlüğü
└── README.md
```

---

## Kurulum, Derleme ve Test

### Gereksinimler
- **Backend / Testler:** .NET 9 SDK
- **Masaüstü WinForms İstemcisi:** Windows 10 (19041+) / Windows 11 + .NET 11 SDK (Windows Desktop)

### Tüm Solution'ı Derleme ve Test Etme
```powershell
# 6 projeyi birden derle (WinForms + Domain + Application + Infrastructure + Api + Tests)
dotnet build ScreenClipboardAssistant.sln

# Tüm birim ve entegrasyon testlerini çalıştır (96/96)
dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj
```

### API'yi Yerelde Çalıştırma
Gerçek gizli anahtarlar depoda tutulmaz. `src/ScreenClipboardAssistant.Api/appsettings.example.json` şablonunu referans alarak `.NET User Secrets` veya ortam değişkenleriyle en azından `Jwt:Key` (≥ 32 bayt), `SeedAdmin` ve `SeedUser` değerlerini tanımlayın:

```powershell
dotnet user-secrets --project src/ScreenClipboardAssistant.Api set "Jwt:Key" "<en-az-32-karakter-guclu-anahtar>"
dotnet run --project src/ScreenClipboardAssistant.Api
```

### Masaüstü İstemcisini Çalıştırma
```powershell
dotnet run --project ScreenClipboardAssistant.csproj
```

### Bulut Ortam Değişkenleri (Render / Docker + Neon PostgreSQL)
- `Database__Provider=PostgreSql`
- `ConnectionStrings__DefaultConnection=postgresql://...` (`SSL Mode=Require` otomatik uygulanır)
- `Jwt__Issuer`, `Jwt__Audience`, `Jwt__Key`
- `Cors__AllowedOrigins__0=https://screenclipboardassistant.vercel.app`
- `SeedAdmin__Email`, `SeedAdmin__Password`, `SeedUser__Email`, `SeedUser__Password`
- *(Opsiyonel)* `Gemini__ApiKey`

---

## Yapay Zekâ Destekli Geliştirme Süreci

Bu proje `.agents/` altındaki 5 uzman ajan rolü (Yönetici, Mimar, Geliştirici, Tasarımcı, Salt Okunur Kod İnceleyici) ve modüler kural seti doğrultusunda fazlar hâlinde geliştirilmiştir. Tüm fazların tam prompt kayıtları, alınan mimari kararlar ve manuel müdahaleler [PROMPTS.md](PROMPTS.md) dosyasında belgelenmiştir.

---

© 2026–2027 Recep Arda Kahraman — Tüm hakları saklıdır (All Rights Reserved). Bu depo portföy ve değerlendirme amaçlı paylaşılmıştır.
