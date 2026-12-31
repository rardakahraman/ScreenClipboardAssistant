# ScreenClipboardAssistant — Ajan Orkestrasyonu ve v3.0.0 Mimari Rehberi

Bu belge, `ScreenClipboardAssistant` projesinin mevcut `.NET 11` WinForms masaüstü uygulamasını koruyarak **v3.0.0 Clean Architecture** yapısına taşınmasında kullanılan mimari sınırları, derleme/çalıştırma komutlarını ve **1 Yönetici + 4 Uzman Ajan** çalışma düzenini özetler.

---

## 1. Hedeflenen v3.0.0 Clean Architecture Mimarisi

```text
ScreenClipboardAssistant/
├── .agents/                          # Ajanlar (5), yetenekler (7) ve modüler kurallar (5)
├── assets/                           # Görseller, diyagramlar ve ekran görüntüleri
├── docs/                             # Mimari dokümanlar ve geçiş planları
├── src/                              # (Faz 2 Solution geçişi ile)
│   ├── ScreenClipboardAssistant.Domain/         # Saf iş varlıkları, enum'lar ve domain kuralları
│   ├── ScreenClipboardAssistant.Application/    # Use case'ler, servis arayüzleri, Request/Response DTO'ları
│   ├── ScreenClipboardAssistant.Infrastructure/ # EF Core DbContext, Migrations, Seed Data, Identity, JWT
│   ├── ScreenClipboardAssistant.Api/            # ASP.NET Core RESTful API, CORS, Global Exception Handling
│   └── ScreenClipboardAssistant.Desktop/        # Mevcut .NET 11 WinForms (0 harici NuGet, yerleşik HttpClient)
├── clients/                          # (Faz 2+) v3 Web / Mobil istemci
├── tests/                            # (Faz 2+) xUnit birim ve entegrasyon testleri
├── AGENTS.md
├── LICENSE
├── PROMPTS.md
└── README.md
```

### Temel Mimari Kırmızı Çizgiler
- **İstemciler Yalnızca REST API'ye Bağlanır:** WinForms, Web ve Mobil istemciler veritabanına doğrudan bağlanmaz; EF Core yalnızca `Infrastructure` katmanında yer alır.
- **WinForms Koruması:** `net11.0-windows10.0.19041.0` TFM, Windows sağ tık menüsü (`Shell/` + `Package/`), yerel OCR, Gizlilik Kalkanı, sesli komutlar, Gemini SSE (`MINIMAL` thinking), `.xlsx`/CSV dışa aktarma ve **sıfır harici NuGet (yerleşik `HttpClient`)** prensibi korunur.
- **DTO & Güvenlik:** API uç noktaları Entity yerine yalnızca DTO kabul eder/döndürür; anahtar ve connection string hardcode edilmez (`appsettings.example.json` + User Secrets / ortam değişkeni); Global Exception Handling (`ProblemDetails`) kullanılır.

---

## 2. Derleme ve Çalıştırma Komutları

### Mevcut Masaüstü Uygulaması (Faz 1 — Kök Dizin)
```powershell
dotnet build ScreenClipboardAssistant.csproj
dotnet run --project ScreenClipboardAssistant.csproj
```

### Hedeflenen v3 Solution Komutları (Faz 2+)
```powershell
# Tüm solution derleme ve test
dotnet build ScreenClipboardAssistant.sln
dotnet test ScreenClipboardAssistant.sln

# API çalıştırma
dotnet run --project src/ScreenClipboardAssistant.Api

# EF Core Migration ekleme ve uygulama
dotnet ef migrations add <MigrationAdi> --project src/ScreenClipboardAssistant.Infrastructure --startup-project src/ScreenClipboardAssistant.Api
dotnet ef database update --project src/ScreenClipboardAssistant.Infrastructure --startup-project src/ScreenClipboardAssistant.Api
```

> **Bulut Dağıtım Notu:** Masaüstü istemcisi WinRT/yerel OCR nedeniyle `net11.0-windows10.0.19041.0` olarak kalır; Linux tabanlı bulut ortamlarında sorunsuz deploy için Backend projelerinin `net9.0` (veya multi-stage `Dockerfile`) ile paketlenmesi öngörülür.

---

## 3. Ajan Orkestrasyonu (1 Yönetici + 4 Uzman Ajan)

| Rol | Ajan Dosyası | Yetki | Sorumluluk Odağı | Bağlı Yetenekler (`.agents/skills/`) |
| :--- | :--- | :--- | :--- | :--- |
| **Yönetici (Orchestrator)** | `.agents/agents/yonetici.md` | Planlama & Dağıtım | Kapsam analizi, minimum ajan (kota) koruma, onay kapıları ve iş akışı kapanışı | `gorev-planlama` |
| **Mimar** | `.agents/agents/mimar.md` | Tasarım & Sözleşme | WinForms (`Interop`, `Shell`, `Data`, `Models`) + v3 Clean Architecture, REST API, DTO, Identity/JWT, EF Core sınırları | `desktop-mimari`, `api-ve-guvenlik`, `veritabani-migration` |
| **Geliştirici** | `.agents/agents/gelistirici.md` | Uygulama & Test | WinForms servisleri (OCR, Gemini SSE, `.xlsx`/CSV, `HttpClient`) + v3 API, Identity/JWT, Migrations, Seed Data, xUnit testleri | `ozellik-gelistir`, `api-ve-guvenlik`, `veritabani-migration` |
| **Tasarımcı** | `.agents/agents/tasarimci.md` | UI / UX | WinForms `Forms/` ve `UI/` (koyu/açık tema, TR/EN, radyal widget, Stitch MCP uyarlaması) + v3 Web/Mobil ekran tutarlılığı | `winforms-arayuz` |
| **Kod İnceleyici** | `.agents/agents/kod-inceleyici.md` | **Salt Okunur (Read-Only)** | Kural uyumu, `IDisposable`/GDI+, UI thread, `.xlsx`, DTO/JWT/CORS/Global Exception, migration ve gizli bilgi denetimi (`[ONAYLANDI]` / `[DÜZELTME GEREKLİ]`) | `winforms-denetim`, `api-ve-guvenlik`, `veritabani-migration` |

### Proje Kuralları (`.agents/rules/`)
1. `.agents/rules/kodlama-standartlari.md` — Dil, async/UI thread, `IDisposable`/GDI+, tema/TR-EN, `.xlsx`/CSV, dokunulmazlar ve kota disiplini
2. `.agents/rules/mimari-ve-api.md` — v3 Clean Architecture katmanları, yalnızca REST API bağlantısı, WinForms yerleşik `HttpClient` ve REST standartları
3. `.agents/rules/veritabani-ve-migration.md` — EF Core Code-First Migrations, idempotent Seed Data, kalıcı bulut DB ve yerel `Data/` koruması
4. `.agents/rules/guvenlik-ve-dto.md` — Entity yerine DTO, sıfır hardcode sır, `appsettings.example.json`, Identity/JWT, `Admin`/`User` rolleri ve CORS
5. `.agents/rules/hata-yonetimi-ve-test.md` — Global Exception Handling (`ProblemDetails`), istisna/null güvenliği, xUnit testleri ve inceleme kapısı
