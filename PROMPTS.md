# PROMPTS.md — Yapay Zekâ Destekli Geliştirme ve Prompt Günlüğü

Bu dosya, `ScreenClipboardAssistant` projesinin **v3.0.0** geliştirme sürecinde kullanılan kritik promptları, slash komutlarını, üretilen çıktıları ve yapılan manuel müdahale/düzeltmeleri kayıt altına alır.

---

## Kullanılan Slash Komutları ve Manuel Müdahaleler Özeti

| Slash Komutu | Kullanım Amacı ve Fazlar |
| :--- | :--- |
| `/plan` | Faz 1 (v3.0.0 yönetişim, `.agents/` standartlaştırma ve Clean Architecture geçiş planı) ile Faz 2 (Core Backend, EF Core Migrations, Identity/JWT ve xUnit testleri) öncesinde adım adım mimari plan üretip insan onayı almak için kullanıldı. |
| `/teamwork` | Faz 2 Backend kurulumu ve WinForms Obsidian tema eşitlemesi aşamalarında ayrık dosya sahipliğine sahip çoklu uzman ajan (`mimar`, `tasarimci`, `gelistirici`, `kod-inceleyici`) orkestrasyonu için kullanıldı. |
| `/grill-me` | `feat/v3-fullstack` dalını `main` ile birleştirmeden önce güvenlik (CORS, JWT, DPAPI, `PrivacyGuardService`), mimari hijyen, Render cold-start uç durumları ve teslim dokümantasyonunu sorgulamak için kullanıldı. |

### Öne Çıkan Manuel Müdahaleler ve İnsan Kararları
- **Kapsam ve Kota Koruması (Faz 3A):** İlk `/teamwork` oturumu ara onay sırasında `Waiting for subagent` kilidinde kaldığı için proje dosyaları değiştirilmeden kapatıldı ve tek seferlik doğrudan oturumla tamamlandı; WinForms bulut gönderimi otomatik yerine yalnızca manuel butonla sınırlandırıldı ve geçici `GATE_RESULT.md` kök dizinde bırakılmadı.
- **Regex Sınır Hatası Tespiti (Faz 3C–3D):** Canlı Neon PostgreSQL seed verisi incelenirken `PrivacyGuardService` içindeki iki gerçek regex sınır hatası (IBAN ve e-posta eşleşmesi) yakalanıp düzeltildi ve birim testlerle sabitlendi.
- **Görüntü Düzeyinde Maskeleme & Onboarding Düzeltmeleri (Faz 3F–3I):** Veritabanındaki ham `[REDACTED: TYPE]` değerini bozmadan Web arayüzünde `tr` için `[GİZLENDİ: ...]` gösterimi, onboarding spotlight'ta tüm ekranı bulanıklaştıran `backdrop-filter` yerine `box-shadow` kesik spotlight geçişi ve tek sayfalık listede sayfalama çubuğunun gizlenmesi kullanıcı geri bildirimiyle uygulandı.
- **WinForms Scroll Smearing & Canlı URL Varsayılanı (Faz 3K–3M):** Canlı Render URL'sinin WinForms varsayılan sunucu adresi yapılması, `Sesli Komutlar` kart kırpılmasının giderilmesi ve `Genel Bakış` kaydırma izinin (scroll smearing) `Bitmap` önbellekleme + `DoubleBuffered` ile çözülmesi gerçek masaüstü testi sonrası eklendi.

---

## Kayıt Şablonu

```markdown
### [Tarih] — <Faz / Görev Başlığı>

#### Kritik Promptlar
- <Kullanılan ana prompt özeti veya tam metni>

#### Kullanılan Slash Command'lar
- <örn. /plan, /grill-me, /compact>

#### Çıktı Özeti
- <Oluşturulan/güncellenen dosyalar ve doğrulama sonucu>

#### Manuel Müdahaleler / Düzeltmeler
- <Ajan çıktısına yapılan insan müdahalesi, onay kararı veya düzeltme notu>
```

---

## Kayıtlar

### [2026-12-31] — v3.0.0 Faz 1: Yönetişim, `.agents/` Standartlaştırma ve Solution Geçiş Planı

#### Kritik Promptlar
```text
/plan
ScreenClipboardAssistant projesini v3.0.0 sürümüne taşımak için Faz 1 hazırlıklarını yapacağız. Önce planı çıkar ve onayımdan sonra uygula; bu fazda mevcut C# uygulama kodlarının çalışan mantığına dokunma.

Mevcut durum:
- Kök dizinde doğrudan .NET 11 WinForms projesi (ScreenClipboardAssistant.csproj) ve Data, Forms, Interop, Models, Package, Properties, Services, Shell, UI klasörleri var.
- Eski .antigravity klasörünü dersteki standart olan .agents/ adına taşıdım (eğer hâlâ .antigravity olarak duruyorsa önce .agents/ olarak yeniden adlandır).
- .agents/agents/ altında 5 ajan (yonetici, mimar, gelistirici, tasarimci, kod-inceleyici) ve .agents/skills/ altında 5 SKILL.md (desktop-mimari, gorev-planlama, ozellik-gelistir, winforms-arayuz, winforms-denetim) bulunuyor.

Faz 1 kapsamı:
1. Gizlilik temizliği ve .gitignore güncellemesi:
   - .agents/ içindeki tüm dosyalarda eski ".antigravity" referanslarını ".agents" olarak güncelle.
   - Kişisel bilgisayar yollarını (örn. C:\Users\...) ve yerel mcp_config referanslarını kontrol et, varsa genel/temiz ifadelere dönüştür.
   - .gitignore dosyasından .antigravity/ veya .agents/ engelini kaldır (GitHub'da görünmesi gerekiyor). *.db, *.sqlite, *.sqlite3 satırlarını ekle; bin/, obj/, .vs/, node_modules/ hariç kalmaya devam etsin.
2. Ajan standartları (.agents/agents/):
   - 5 ajan dosyasının en üstünde --- YAML bloğunda en az name ve description alanları olduğunu doğrula.
   - kod-inceleyici.md ajanını açıkça salt okunur (read-only) denetim/inceleme rolü olarak işaretle.
   - Açıklamaları mevcut WinForms yapısını koruyacak şekilde v3 hedefleriyle (Clean Architecture, ASP.NET Core RESTful API, Identity/JWT, Admin/User rolleri, EF Core Migrations, DTO, test ve mobil/web istemci) uyumlu hale getir.
3. Skill standartları (.agents/skills/):
   - Mevcut 5 SKILL.md dosyasının YAML bloğunu (name, description) doğrula ve v3 kapsamına göre hafifçe güncelle.
   - Buna ek olarak v3 ihtiyaçları için 2 yeni skill daha oluştur (toplam 7 skill):
     - .agents/skills/api-ve-guvenlik/SKILL.md (RESTful API, Identity, JWT, Admin/User rolleri, CORS, DTO)
     - .agents/skills/veritabani-migration/SKILL.md (EF Core Code-First Migrations, Seed Data, kalıcı bulut DB)
   - Tüm skill dosyalarında --- YAML bloğunda en az name ve description alanları olsun.
4. Rule dosyalarını bölme (.agents/rules/):
   - Mevcut tekil .agents/rules.md içindeki geçerli kuralları kaybetmeden .agents/rules/ klasörü altında en az 5 ayrı .md dosyasına böl ve aktarım bitince eski tekil .agents/rules.md dosyasını sil:
     1) kodlama-standartlari.md
     2) mimari-ve-api.md
     3) veritabani-ve-migration.md
     4) guvenlik-ve-dto.md
     5) hata-yonetimi-ve-test.md
   - Kırmızı çizgileri net yaz: entity yerine DTO döndürme, koda anahtar/connection string gömmeme, istemcilerin DB'ye değil yalnızca REST API'ye bağlanması, Global Exception Handling, appsettings.example.json kullanımı ve WinForms katmanında harici NuGet olmadan yerleşik HttpClient prensibi.
5. Kök dizin dosyaları (.agents/ DIŞINDA, doğrudan proje kökünde):
   - AGENTS.md: v3 Clean Architecture mimarisini (Domain, Application, Infrastructure, Api, WinForms, Mobile/Web, Tests), derleme/çalıştırma komutlarını ve 1 yönetici + 4 uzman ajan orkestrasyonunu özetle.
   - LICENSE: Standart MIT lisansı (2026 Recep Arda Kahraman).
   - PROMPTS.md: Yönergeye uygun başlık iskeleti (Kritik Promptlar, Kullanılan Slash Command'lar, Çıktı Özeti, Manuel Müdahaleler/Düzeltmeler) ve bu Faz 1 promptu için ilk örnek kayıt taslağı.
   - assets/ ve docs/ klasörlerini oluştur (Git'in takip edebilmesi için boşsa içlerine .gitkeep koy).
6. v3 Solution geçiş planı:
   - Mevcut WinForms kodlarını bozmadan ScreenClipboardAssistant.sln altına alacak şekilde Faz 2 için adım adım dosya taşıma ve proje ekleme planını öner (bulut deploy uyumlu .NET sürümü veya Dockerfile notuyla birlikte).

Onay bekliyorum.
```

#### Kullanılan Slash Command'lar
- `/plan` — Uygulama öncesinde ayrıntılı teknik planın (`implementation_plan.md`) hazırlanması ve kullanıcı onayına sunulması.

#### Çıktı Özeti
- `.gitignore` güncellendi (`.antigravity/` engeli kaldırıldı; `node_modules/`, `*.db`, `*.sqlite`, `*.sqlite3` ve yerel ayar dosyaları eklendi).
- `.agents/rules/` altında 5 kural dosyası (`kodlama-standartlari.md`, `mimari-ve-api.md`, `veritabani-ve-migration.md`, `guvenlik-ve-dto.md`, `hata-yonetimi-ve-test.md`) oluşturuldu; eski `.agents/rules.md` silindi.
- `.agents/agents/` altındaki 5 ajan v3 uyumlu güncellendi (`kod-inceleyici.md` salt okunur olarak işaretlendi).
- `.agents/skills/` altındaki 5 mevcut skill güncellendi ve 2 yeni skill (`api-ve-guvenlik`, `veritabani-migration`) eklendi.
- Proje kökünde `AGENTS.md`, `LICENSE`, `PROMPTS.md`, `assets/.gitkeep`, `docs/.gitkeep` oluşturuldu.
- Mevcut C# uygulama kodlarına dokunulmadı; `dotnet build ScreenClipboardAssistant.csproj` temiz doğrulandı.

#### Manuel Müdahaleler / Düzeltmeler
- Kullanıcı, `.antigravity/` klasörünü Faz 1 öncesinde elle `.agents/` adına taşıdı ve `/plan` çıktısını inceleyip onayladıktan sonra uygulama başlatıldı.
- `README.md` altındaki eski lisans satırı Faz 1 kapsamı dışında bırakıldı (Faz 4'te `LICENSE` ile senkronize edilecek).
- Faz 1 promptu özet yerine birebir metniyle güncellendi.

---

### [2026-12-31] — v3.0.0 Faz 2: Clean Architecture Backend, API, Identity/JWT ve Birim Testler

#### Kritik Promptlar
```text
/teamwork 
ScreenClipboardAssistant v3.0.0 için Faz 2'yi (Clean Architecture Backend, RESTful API, Identity/JWT, EF Core Migrations, Seed Data, Swagger ve xUnit testleri) kuracağız. .agents/rules/ altındaki tüm kurallara ve .agents/agents/ orkestrasyonuna uy. Önce kısa bir özet plan çıkar, ardından onayımla uygula.

Kritik sınırlar:
- Mevcut .NET 11 WinForms projesi (ScreenClipboardAssistant.csproj) KÖK DİZİNDE kalacak; hiçbir klasörünü (Data/, Forms/, Interop/, Models/, Package/, Properties/, Services/, Shell/, UI/) taşıma ve çalışan C# kodlarına dokunma.
- Yalnızca, kök dizindeki SDK-style ScreenClipboardAssistant.csproj dosyasının yeni açılacak src/, tests/ ve web/ klasörlerindeki dosyaları yanlışlıkla derlememesi için <DefaultItemExcludes>$(DefaultItemExcludes);src/**;tests/**;web/**</DefaultItemExcludes> (ve gerekirse Compile/EmbeddedResource/None Remove) ekle.
- Bu fazda WinForms'a API bağlantısı EKLEME ve Web arayüzünü YAPMA (onlar Faz 3'te).

Yapılacaklar:
1. Solution ve Proje İskeleti (.NET 9 / net9.0):
   - Kök dizinde ScreenClipboardAssistant.sln oluştur ve mevcut ScreenClipboardAssistant.csproj dosyasını ekle.
   - src/ altında net9.0 hedefleyen 4 proje oluştur:
     - ScreenClipboardAssistant.Domain (classlib — sıfır dış bağımlılık)
     - ScreenClipboardAssistant.Application (classlib → Domain)
     - ScreenClipboardAssistant.Infrastructure (classlib → Application, Domain)
     - ScreenClipboardAssistant.Api (webapi → Application, Infrastructure)
   - tests/ altında net9.0 hedefleyen 1 test projesi oluştur:
     - ScreenClipboardAssistant.Tests (xunit → Application, Domain, gerekirse Api)
   - Tüm projeleri ScreenClipboardAssistant.sln dosyasına ekle.

2. Domain ve Veritabanı (EF Core Code-First + Seed Data):
   - Entity'ler:
     - ApplicationUser (IdentityUser'dan türetilsin; DisplayName, CreatedAt)
     - CaptureRecord (Id, UserId, Title, SourceType, RedactedOcrText, PromptUsed, AnalysisResult, CreatedAt)
     - CaptureImage (Id, CaptureRecordId, FileName, ContentType, SizeBytes, ImageData byte[])
     - PromptTemplate (Id, UserId nullable [null = global şablon], Title, PromptText, CreatedAt)
   - Repository / Generic Repository deseni (IRepository<T> + Repository<T>) ve DI kayıtları.
   - IEntityTypeConfiguration<T> sınıfları ve AppDbContext (IdentityDbContext<ApplicationUser>).
   - Bu fazda yerel ortamda ekstra kurulum gerektirmeden hemen çalışması için EF Core SQLite (Microsoft.EntityFrameworkCore.Sqlite) yapılandır (.db dosyası .gitignore'da hariç tutuluyor). Faz 3'te bulut PostgreSQL'e (Npgsql) geçişi kolaylaştırmak için veritabanı kaydını Infrastructure DI metodunda temiz ayır.
   - İlk EF Core Code-First Migration'ı oluştur (InitialCreate) ve migration dosyalarının repoda yer aldığını doğrula (dotnet-ef kurulu değilse yerel tool manifest ile kur).
   - İdempotent Seed Data sınıfı yaz: Admin ve User rollerini, en az 1 Admin, 1 User hesabını, 3 global PromptTemplate ve 3 örnek CaptureRecord kaydını oluştursun. Varsayılan şifreler ve bilgiler yapılandırmadan (appsettings / ortam değişkeni) okunsun; kodda gerçek sır olmasın.

3. Application Katmanı (DTO, Doğrulama, Gizlilik Kalkanı):
   - Request/Response DTO'ları (entity'ler asla API'den doğrudan dönmeyecek veya alınmayacak).
   - Data Annotations veya FluentValidation ile giriş doğrulamaları.
   - Mevcut WinForms'daki Services/ klasörünü salt okunur inceleyerek, ortak IPrivacyGuardService / PrivacyGuardService (TCKN, IBAN, e-posta, telefon, API anahtarı maskeleme) servisini Application katmanına ekle.
   - IGeminiAnalysisService arayüzü ve Infrastructure içinde HttpClient kullanan implementasyonu (Gemini API anahtarı yalnızca yapılandırmadan/ortam değişkeninden okunsun; anahtar tanımlı değilse uygulama çökmesin, kontrollü bir uyarı/hata dönsün).

4. API Katmanı (Identity, JWT, Roller, Swagger, CORS, Hata Yönetimi):
   - ASP.NET Core Identity + JWT Bearer kimlik doğrulama.
   - Global Exception Handling (IExceptionHandler veya middleware) ile RFC 7807 ProblemDetails yanıtı; üretimde stack trace sızmasın.
   - CORS: AllowedOrigins yapılandırmadan (appsettings / env) okunsun; üretimde AllowAnyOrigin() kullanılmasın.
   - Swashbuckle.AspNetCore ile Swagger/OpenAPI UI ekle (JWT Bearer "Authorize" butonu dahil). Canlı yayında da hocanın test edebilmesi için Swagger'ı sadece Development'ta değil, yapılandırmadaki "Swagger:Enabled": true bayrağına göre aç.
   - /api/v1/ altında RESTful controller'lar:
     - AuthController: POST register, POST login, POST logout, GET me ([Authorize])
     - CapturesController ([Authorize]): GET (sayfalamalı/filtreli, sadece kullanıcının kendi kayıtları), GET {id}, GET {id}/image, POST (metin/görsel + PrivacyGuard maskeleme + isteğe bağlı Gemini analizi), DELETE {id}
     - PromptTemplatesController ([Authorize]): GET (global + kişisel), POST (kişisel), DELETE {id} (kendi şablonu)
     - AdminController ([Authorize(Roles = "Admin")]): GET stats (toplam kullanıcı, kayıt, şablon sayısı), GET/POST/DELETE global prompt templates
   - Kök dizine veya Api klasörüne yalnızca sahte yer tutucular içeren appsettings.example.json ekle (ConnectionStrings, Jwt, Gemini, Cors, SeedAdmin, SeedUser, Swagger). Gerçek anahtar/şifre yazma.
   - Api klasörüne veya kök dizine mcr.microsoft.com/dotnet/sdk:9.0 ve mcr.microsoft.com/dotnet/aspnet:9.0 tabanlı multi-stage Dockerfile ekle.

5. Birim Testler (ScreenClipboardAssistant.Tests):
   - xUnit ile en az 4-5 anlamlı birim test yaz (PrivacyGuardService maskeleme testleri, DTO doğrulama testleri ve temel servis/yetkilendirme iş kuralları).

6. Doğrulama:
   - dotnet build ScreenClipboardAssistant.sln (WinForms dahil tüm projeler 0 hata ile derlenmeli).
   - dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj (tüm testler geçmeli).
   - Uygulamanın başlangıçta migration/seed çalıştırabildiğini ve gizli anahtar sızıntısı olmadığını doğrula.
   - .agents/agents/kod-inceleyici.md rolüyle hızlı bir salt okunur denetim özeti paylaş.
```

#### Kullanılan Slash Command'lar
- `/teamwork` — Faz 2 Clean Architecture backend, RESTful API, migration/seed, Dockerfile ve xUnit testlerinin çoklu ajan ekibi tarafından mülakat ve onay sonrası uçtan uca geliştirilip doğrulanması.

#### Çıktı Özeti
- **Solution & Projeler:** Kök dizinde `ScreenClipboardAssistant.sln` oluşturuldu; mevcut `.NET 11` `ScreenClipboardAssistant.csproj` (`<DefaultItemExcludes>` güncellemesiyle, hiçbir WinForms kodu/klasörü taşınmadan) ve 5 `net9.0` projesi (`Domain`, `Application`, `Infrastructure`, `Api`, `Tests`) eklendi.
- **Domain, Veritabanı & Seed:** `ApplicationUser`, `CaptureRecord`, `CaptureImage`, `PromptTemplate` varlıkları, `IRepository<T>` / `Repository<T>`, `IEntityTypeConfiguration<T>`, `AppDbContext`, Faz 3 PostgreSQL geçişine hazır izole SQLite DI kaydı, `InitialCreate` EF Core migration'ı ve yapılandırma tabanlı idempotent `DatabaseSeeder` (`Admin`/`User` rolleri, hesaplar, 3 global şablon, 3 örnek kayıt) oluşturuldu.
- **Application & Servisler:** DataAnnotations doğrulamalı Request/Response DTO'ları (entity sızıntısı olmadan), ortak `IPrivacyGuardService` / `PrivacyGuardService` ve `HttpClient` tabanlı `IGeminiAnalysisService` / `GeminiAnalysisService` eklendi.
- **API, Güvenlik & Container:** ASP.NET Core Identity + JWT Bearer, `Cors:AllowedOrigins`, RFC 7807 `ProblemDetails` dönen `GlobalExceptionHandler`, `Swagger:Enabled` ile kontrollü JWT Authorize destekli Swagger UI, `/api/v1/` controller'ları (`Auth`, `Captures`, `PromptTemplates`, `Admin`), yer tutuculu `appsettings.example.json` ve `net9.0` multi-stage `Dockerfile` eklendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln --no-incremental` tüm 6 projede **0 uyarı / 0 hata**; `dotnet test` **74/74 geçti**; `.agents/agents/kod-inceleyici.md` salt okunur denetimi **`[ONAYLANDI]`** verdi.

#### Manuel Müdahaleler / Düzeltmeler
- `/teamwork` öncesi mülakatta şu kararlar verildi: görev istemi onayıyla ekibin ara onay beklemeden Faz 2'yi uçtan uca uygulaması; `POST /api/v1/captures` isteğinde Gemini API anahtarı tanımlı değilse kaydın `PrivacyGuard` maskelemesiyle saklanıp çökmeden kontrollü uyarı dönülmesi; ek araç/komut kısıtlaması konmaması; doğrulama için yalnızca depo içi kurallar, servisler ve standart derleme/test/denetim akışının kullanılması.
- Yerel ortamda `docker` CLI bulunmadığı için `Dockerfile` derlemesi Faz 3 bulut yayınına bırakıldı.
- `git status -s` kontrolünde `GATE_RESULT.md` dosyasının repoda oluşturulmadığı (IDE'nin dahili doğrulama raporu olduğu) doğrulandı.

---

### 2026-12-31 — Faz 3A: PostgreSQL/Bulut Deploy Uyumluluğu, WinForms Yerleşik HttpClient Entegrasyonu ve Mobil Uyumlu Web Arayüzü

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 için Faz 3A'yı (PostgreSQL/bulut deploy uyumluluğu, WinForms yerleşik HttpClient API entegrasyonu ve mobil uyumlu hafif Web arayüzü) .agents/rules/ altındaki tüm kurallara ve .agents/agents/ standartlarına uyarak doğrudan uygula.

ÖNEMLİ — KESİNLİKLE ARA ONAY İÇİN DURMA VE /teamwork ALT AJAN KOORDİNATÖRÜ BAŞLATMA:
Önceki plan ve tasarım kararları kullanıcı tarafından zaten verilmiş ve onaylanmıştır. Plan özeti sunup tekrar onay beklemeden doğrudan uçtan uca uygula, derle, test et ve sonucu raporla (yalnızca terminal komutları için IDE'nin kendi standart iznini isteyebilirsin).

Önceden Onaylanan Kararlar:
- `src/ScreenClipboardAssistant.Infrastructure/ScreenClipboardAssistant.Infrastructure.csproj` (`net9.0`) içine `Npgsql.EntityFrameworkCore.PostgreSQL` (9.0.x) eklenmesi onaylıdır.
- PostgreSQL ve SQLite için provider'a özel EF Core migration yapısı ve PostgreSQL `InitialCreate` migration setinin üretilmesi onaylıdır.
- WinForms bulut gönderim akışı YALNIZCA manuel "Son/Mevcut Kaydı Buluta Gönder" butonu olacaktır (otomatik buluta gönderme seçeneği eklenmeyecek).
- Doğrulama için yerel `dotnet build`, `dotnet test`, API/Web statik kontrolleri ve salt okunur `kod-inceleyici.md` denetimi yeterlidir (harici canlı PostgreSQL ortamı yok).
- `GATE_RESULT.md` dosyasını proje kök dizinine YAZMA (doğrulama özetini yalnızca yanıtında paylaş veya gerekirse `docs/` içine kaydet).

Kritik Sınırlar:
- Mevcut .NET 11 WinForms projesi (`ScreenClipboardAssistant.csproj`) KÖK DİZİNDE kalacak; TFM (`net11.0-windows10.0.19041.0`) değişmeyecek ve hiçbir klasörü (`Data/`, `Forms/`, `Interop/`, `Models/`, `Package/`, `Properties/`, `Services/`, `Shell/`, `UI/`) taşınmayacak.
- WinForms projesine HİÇBİR harici NuGet paketi ekleme; yalnızca yerleşik `System.Net.Http.HttpClient`, `System.Text.Json` ve mevcut DPAPI güvenli saklama yapısını kullan.
- Mevcut yerel `%LocalAppData%` deposu, sağ tık menüsü (`Shell/` + `Package/`), yerel OCR, Gizlilik Kalkanı, sesli komutlar, `.xlsx`/CSV export ve Gemini SSE özellikleri çevrimdışı modda birebir çalışmaya devam etsin. Kullanıcı giriş yapmamışsa veya API erişilemezse uygulama asla çökmesin ve ek uyarı çıkarmasın.
- `EnsureCreated()` KULLANMA. API'de entity yerine yalnızca DTO kullan; hiçbir gerçek şifre, token veya API anahtarı hardcode etme.

Yapılacaklar:

1. PostgreSQL Desteği ve Bulut Deploy Uyumluluğu (Infrastructure + Api + Dockerfile):
   - `Infrastructure` katmanına `net9.0` uyumlu `Npgsql.EntityFrameworkCore.PostgreSQL` (9.0.x) ekle.
   - `Database:Provider` değerine göre ("Sqlite" varsayılan, "PostgreSql" bulut) sağlayıcıyı seç.
   - Bulut sağlayıcılardan (Render/Neon/Supabase) `postgres://` veya `postgresql://` URI formatında gelen connection string'i `Infrastructure` DI içinde otomatik olarak `SSL Mode=Require` destekli Npgsql anahtar-değer formatına çevir.
   - SQLite için mevcut migration'ları koru; PostgreSQL'de tip/annotation çakışması olmaması için provider'a özel ayrı migration seti (örn. `Migrations/Sqlite` ve `Migrations/PostgreSql`) veya ayrı DbContext/tasarım zamanı fabrikası ile PostgreSQL için `InitialCreate` migration'ını üret. `Database:SkipMigrateOnStartup` false iken seçili sağlayıcının migration'ları ve idempotent `DatabaseSeeder` başlangıçta çalışsın.
   - `Api` katmanına anonim erişimli (Auth gerektirmeyen) `GET /health` ucu ekle (200 OK ve basit JSON durum dönsün).
   - `Program.cs` veya `Dockerfile` içinde `PORT` ortam değişkenini destekle (`PORT` tanımlıysa `http://0.0.0.0:$PORT` dinlesin, yoksa mevcut varsayılan/8080 korunsun).
   - `appsettings.example.json` dosyasını gerekirse yalnızca yer tutucu PostgreSQL/örnek notlarla güncelle.

2. WinForms İstemcisi — İsteğe Bağlı Bulut Senkronizasyonu (Yerleşik HttpClient):
   - Mevcut `Services/`, `Forms/`, `Models/`, koyu/açık tema ve TR/EN yerelleştirme yapısına uy.
   - `Services/` altına yerleşik `HttpClient` kullanan hafif bir API/senkronizasyon servisi ekle (`login`, `register`, `logout`, `GET me`, `POST captures`, `GET captures`, `GET prompt-templates`). Tüm çağrılar `async/await` + `CancellationToken` ile olsun (`.Result`, `.Wait()` ve olay dışı `async void` yok). UI güncellemelerinde `IsDisposed`/`Disposing` + `InvokeRequired`/`BeginInvoke` kontrolü yap.
   - JWT erişim token'ını mevcut DPAPI mekanizmasıyla güvenli sakla (düz metin `settings.json` içine yazma). 401/süresi dolmuş token durumunda oturumu temizleyip kullanıcıyı nazikçe bilgilendir.
   - `Forms/SettingsDialog.cs` içine (veya küçük, sade bir "Bulut Hesabı / Senkronizasyon" bölümüne) şunları ekle:
     - API Sunucu Adresi (Base URL) alanı ve bağlantıyı test et (`/health`) butonu
     - E-posta / Şifre ile Giriş Yap, Kayıt Ol ve Çıkış Yap butonları + aktif kullanıcı/rol göstergesi
     - Yalnızca manuel "Son/Mevcut Kaydı Buluta Gönder" butonu
     - "Bulut Kayıtlarını / Şablonlarını Yenile" akışı

3. Hafif, Mobil Uyumlu Web Arayüzü (`web/`):
   - Kök dizindeki `web/` klasöründe derleme adımı gerektirmeyen (GitHub Pages veya Vercel'de doğrudan yayınlanabilen), sıfır build aracı ve `node_modules` olmadan saf HTML5 + CSS3 + ES6 JavaScript bir istemci oluştur.
   - Minimalist, varsayılan olarak koyu tema (siyah/koyu gri ağırlıklı, yüksek kontrastlı) ve açık tema geçiş anahtarlı, Türkçe arayüzlü; 375px–390px mobil ekranlardan geniş masaüstüne kadar sıfır yatay taşmalı ve dokunmaya uygun butonlarla tam responsive olsun.
   - Ana ekrana ekleme için temel `manifest.webmanifest` ve uygun mobil `viewport` meta etiketlerini ekle.
   - `web/config.js` içinde `API_BASE_URL` tanımla (varsayılan `http://localhost:5000`; canlı yayında tek satırda güncellenebilir) ve giriş ekranında/ayarlarda isteğe bağlı geçici URL değiştirme imkânı sun.
   - Tek sayfa içinde temiz geçişlerle şu görünümleri ekle:
     - Giriş / Kayıt (`POST /api/v1/auth/login`, `POST /api/v1/auth/register`; `ProblemDetails` ve doğrulama hatalarını anlaşılır göster).
     - Kayıtlarım (`GET /api/v1/captures` sayfalamalı/filtreli listeleme, `redactedOcrText`, `promptUsed`, `analysisResult`, `analysisWarning` ve silme butonlu detay modalı; görsel varsa `GET /api/v1/captures/{id}/image` ucunu `fetch` + Bearer token ile çekip Blob URL olarak göster ve modal kapanınca `URL.revokeObjectURL` ile temizle).
     - Yeni Kayıt (başlık, kaynak türü, sunucu tarafı PrivacyGuard maskeleme notlu OCR metni, kayıtlı şablon seçimi veya özel prompt, `runGeminiAnalysis` anahtarı, isteğe bağlı Base64 görsel yükleme ve dönen `analysisWarning` uyarısının belirgin gösterimi).
     - Prompt Şablonları (`GET /api/v1/prompt-templates`, kişisel şablon ekleme ve kendi şablonunu silme).
     - Admin Paneli (yalnızca kullanıcının rollerinde `Admin` varsa görünür: `GET /api/v1/admin/stats` özet kartları ve global prompt şablonlarını listeleme/ekleme/silme).
   - API bağlantısı veya CORS hatasında anlaşılır Türkçe hata mesajı göster; kullanıcı metinlerini DOM'a basarken XSS'e karşı `textContent` kullan.

4. Testler, Salt Okunur Denetim ve `PROMPTS.md`:
   - `ScreenClipboardAssistant.Tests` projesine en azından PostgreSQL URI-to-Npgsql connection string dönüştürücü ve `Database:Provider` seçim/doğrulama birim testlerini ekle.
   - `dotnet build ScreenClipboardAssistant.sln` (WinForms dahil tüm 6 proje 0 hata ile derlenmeli).
   - `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj` (mevcut + yeni tüm testler geçmeli).
   - `.agents/agents/kod-inceleyici.md` rolüyle salt okunur denetim özeti paylaş (WinForms'ta sıfır yeni NuGet, entity sızıntısı yok, `EnsureCreated()` yok, hardcode sır yok, XSS/async güvenliği tamam).
   - Kök dizindeki `PROMPTS.md` dosyasının en altına `2026-12-31` tarihiyle Faz 3A kaydını ekle:
     - `#### Kritik Promptlar` bölümünde bu promptu ÖZETLEME; gönderdiğim metnin birebir tam hâlini `text` kod bloğu içine yaz.
     - `#### Kullanılan Slash Command'lar` bölümünde bu fazda doğrudan oturum kullanıldığını belirt.
     - `#### Manuel Müdahaleler / Düzeltmeler` bölümüne: (1) ilk Faz 3A `/teamwork` oturumunun ara onay sırasında `Waiting for subagent` kilidinde kaldığı için proje dosyaları değişmeden kapatılıp tek seferlik doğrudan oturumla tamamlandığını, (2) WinForms bulut gönderiminin yalnızca manuel buton olarak sınırlandırıldığını ve (3) `GATE_RESULT.md` dosyasının kök dizinde bırakılmadığını ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; önceden onaylanan kararlarla tek seferlik doğrudan oturum üzerinden uçtan uca geliştirme ve doğrulama yapıldı.

#### Çıktı Özeti
- **PostgreSQL & Bulut Deploy:** `ScreenClipboardAssistant.Infrastructure.csproj` içine `Npgsql.EntityFrameworkCore.PostgreSQL` `9.0.4` eklendi; `DatabaseConfigurationHelper` (provider seçimi + `postgres://`/`postgresql://` URI → `SSL Mode=Require` destekli Npgsql dönüştürücü), `PostgreSqlAppDbContext`, `PostgreSqlDesignTimeDbContextFactory` ve `Persistence/Migrations/PostgreSql/` altında PostgreSQL `InitialCreate` migration seti üretildi. `Program.cs` içine `PORT` ortam değişkeni desteği ve anonim `GET /health` ucu, `Dockerfile` ve `appsettings.example.json` içine yer tutuculu PostgreSQL/provider ayarları eklendi.
- **WinForms Yerleşik `HttpClient` Bulut Senkronizasyonu:** Sıfır harici NuGet kuralı korunarak `Services/CloudSyncService.cs`, `Data/SettingsStore.cs` (DPAPI şifreli JWT token saklama/temizleme), `Models/AnalysisModels.cs` (`AppSettings` bulut alanları), `Services/LocalizationService.cs` (TR/EN) ve `Forms/SettingsDialog.cs` ("Bulut Hesabı ve Senkronizasyon" kartı — Base URL + `/health` testi, Giriş/Kayıt/Çıkış, aktif kullanıcı/rol, yalnızca manuel "Son Kaydı Buluta Gönder" ve "Bulut Kayıtlarını / Şablonlarını Yenile") eklendi.
- **Mobil Uyumlu Hafif Web Arayüzü (`web/`):** Sıfır build aracı ve `node_modules` olmadan `web/index.html`, `web/styles.css`, `web/config.js`, `web/app.js` ve `web/manifest.webmanifest` oluşturuldu; koyu/açık tema, 375px+ responsive düzen, `textContent` XSS koruması, Blob URL + `URL.revokeObjectURL` görsel önizleme, Giriş/Kayıt, Kayıtlarım, Yeni Kayıt, Prompt Şablonları ve Admin Paneli eklendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` tüm 6 projede **0 uyarı / 0 hata**; `dotnet test` **94/94 geçti** (74 mevcut + 20 yeni PostgreSQL/health testi); `.agents/agents/kod-inceleyici.md` salt okunur denetimi **`[ONAYLANDI]`** verdi.

#### Manuel Müdahaleler / Düzeltmeler
- İlk Faz 3A `/teamwork` oturumu ara onay sırasında `Waiting for subagent` kilidinde kaldığı için proje dosyaları değişmeden kapatılıp tek seferlik doğrudan oturumla tamamlandı.
- WinForms bulut gönderim akışı yalnızca manuel "Son Kaydı Buluta Gönder" butonu olarak sınırlandırıldı (otomatik buluta gönderme eklenmedi).
- `GATE_RESULT.md` dosyası proje kök dizininde bırakılmadı; doğrulama özeti yalnızca yanıt içinde paylaşıldı.

---

### 2027-01-01 — Faz 3C — Web Görsel İyileştirme, TR/EN Dil Desteği ve Seed Düzeltmesi

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 için Faz 3C (Web arayüzü görsel zenginleştirme, TR/EN dil desteği, gerçek uygulama simgesi ve DatabaseSeeder düzeltmesi) değişikliklerini .agents/rules/ kurallarına uyarak doğrudan uygula.

ÖNEMLİ — ARA ONAY İÇİN DURMA VE /teamwork BAŞLATMA:
Doğrudan uygula, derle, test et ve sonucu raporla (yalnızca terminal komutları için standart izin isteyebilirsin).

Kritik Sınırlar:
- `web/` klasörü sıfır build aracı ve sıfır `node_modules` (saf HTML5/CSS3/ES6) olarak kalacak; harici CDN ikon/CSS kütüphanesi ekleme.
- `web/` içinde `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA; tüm dinamik metinleri `textContent` ve güvenli DOM düğümleriyle oluştur.
- WinForms projesine (`ScreenClipboardAssistant.csproj`) yeni NuGet ekleme ve `EnsureCreated()` kullanma.
- Yeni EF Core migration üretmeden, mevcut veritabanı şemasını koruyarak ilerle.

Yapılacaklar:

1. Gerçek Uygulama Simgesi (`web/`):
   - Proje deposundaki `assets/`, `Package/` veya `Properties/` altındaki mevcut uygulama simgesini (en net PNG/ICO) bul ve `web/` klasörüne kopyala (Vercel Root Directory `web` olduğu için `../assets/...` göreceli yolu çalışmaz).
   - Header'daki düz mavi "SCA" kutusunu bu gerçek simgeyle değiştir.
   - `web/index.html` içine favicon ve Apple touch icon bağlantılarını ekle; `web/manifest.webmanifest` ikon listesini bu yeni dosya yoluna göre güncelle.

2. Türkçe / İngilizce (TR | EN) Dil Desteği (`web/`):
   - Header'da tema değiştirme butonunun hemen yanına koyu/açık tema uyumlu, sade bir `TR | EN` dil geçiş düğmesi ekle.
   - Tüm arayüz metinlerini (başlıklar, sekmeler, butonlar, form etiketleri, placeholder'lar, rozetler, durum/hata mesajları, boş durum metinleri, modal başlıkları ve giriş/kayıt ekranı) kapsayan düzenli bir sözlük yapısı ekle (örn. `web/i18n.js` veya `web/app.js` içinde).
   - Varsayılan dil `tr` olsun, kullanıcı seçimi `localStorage` içinde saklansın ve sayfa yenilenmeden tüm görünüm (ve `document.documentElement.lang`) anında güncellensin.

3. Görsel Zenginleştirme (`web/styles.css`, `web/index.html`, `web/app.js`):
   - Saf siyah / koyu gri ağırlıklı minimalist ve yüksek kontrastlı estetiği koru (abartılı neon veya renk karmaşası yapma); açık temanın da aynı özenle dengeli kalmasını sağla.
   - Görsel hiyerarşi ve derinlik ekle: üst bölümde çok hafif bir ortam ışıması, daha rafine kart kenarlıkları, yumuşak hover vurguları, dengeli boşluklar ve daha keskin tipografi hiyerarşisi.
   - Sekmelere (`Kayıtlarım`, `Yeni Kayıt`, `Prompt Şablonları`, `Admin Paneli`), temel butonlara (yenile, ara, filtrele, tema, dil, çıkış, kopyala, sil, detay aç) ve boş durumlara harici kütüphane olmadan hafif, satır içi (inline) SVG ikonlar ekle.
   - Rozetleri (`Global`, `Kişisel`, `FileText`, `ClipboardText`, `ScreenSnip`, `AI Analizi Var`) yumuşak yarı saydam arka planlı ve ince kenarlıklı modern hap (pill) tasarımına geçir.
   - Kart özetlerinde ve detay modalında geçen `[REDACTED: ...]` etiketlerini `innerHTML` kullanmadan (metni parçalayıp `document.createTextNode` ve `span` düğümleri üreterek) hafif vurgulu monospace etiketler olarak göster.
   - Header veya alt bilgi alanına API bağlantı durumunu gösteren küçük ve sade bir durum göstergesi ekle.
   - `%100` yakınlaştırmada masaüstünde ferah, `375px–390px` mobil ekranlarda sıfır yatay taşmalı responsive düzeni koru.

4. Başlangıç Verileri (DatabaseSeeder) ve Şablon Dili:
   - `DatabaseSeeder` içindeki 3 yerleşik global prompt şablonunu ("Explain Error or Code Snippet", "Extract Structured Table", "Summarize & Extract Key Points") doğal Türkçe başlık ve prompt metinleriyle güncelle.
   - Canlı Neon PostgreSQL veritabanı zaten seed edildiği için `DatabaseSeeder` idempotent kalacak şekilde, `IsGlobal == true` olan ve eski İngilizce başlıklarla birebir eşleşen mevcut kayıtlar varsa başlangıçta bunları yeni Türkçe hâlleriyle güncelle (yeni kopya oluşturma).
   - `Vendor Payment Summary` örnek kaydındaki açık `TR330006100519786457841326` IBAN'ını ve `ops@example.org` adresini `PrivacyGuard` üzerinden maskele; veritabanında bu kayıt hâlâ maskesiz duruyorsa başlangıçta bir kez `RedactedOcrText` alanını maskeli hâliyle güncelle.
   - Web tarafında yalnızca bu 3 yerleşik global şablon için hafif bir istemci çeviri eşlemesi ekle: kullanıcı dili `EN` yaptığında bu 3 varsayılan şablon İngilizce görünsün, kullanıcıların kendi eklediği şablonlar ise yazıldığı dilde kalsın.

5. Doğrulama ve `PROMPTS.md`:
   - Eski İngilizce şablon başlıklarını veya `Vendor Payment Summary` maskesiz metnini kontrol eden mevcut birim/entegrasyon testi varsa güncelle.
   - `dotnet build ScreenClipboardAssistant.sln` (6/6 proje 0 hata) ve `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj` çalıştır; tüm testlerin geçtiğini doğrula.
   - `PROMPTS.md` sonuna `2027-01-01` tarihiyle "Faz 3C — Web Görsel İyileştirme, TR/EN Dil Desteği ve Seed Düzeltmesi" kaydını, gönderdiğim bu promptun birebir tam hâliyle ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden uçtan uca geliştirme, hata giderme ve doğrulama yapıldı.

#### Çıktı Özeti
- **Gerçek Uygulama Simgesi (`web/`):** Kök dizindeki `app.ico` dosyası `web/app.ico` olarak kopyalandı ve 256x256 `web/app-icon.png` üretildi. Header'daki "SCA" kutusu gerçek simgeyle değiştirildi; favicon, Apple touch icon ve `web/manifest.webmanifest` ikon listesi güncellendi.
- **TR | EN Dil Desteği (`web/i18n.js`, `web/app.js`, `web/index.html`):** Header'a `TR | EN` dil geçiş düğmesi ve eksiksiz TR/EN sözlüğü eklendi (`localStorage` kalıcı, `document.documentElement.lang` ve tüm görünüm anlık güncellenir). Yalnızca 3 yerleşik global şablon için istemci tarafı EN eşlemesi eklendi; kullanıcı şablonları yazıldığı dilde bırakıldı.
- **Görsel Zenginleştirme (`web/styles.css`, `web/index.html`, `web/app.js`):** Saf siyah/koyu gri minimalist koyu tema ve dengeli açık tema, üst bölümde hafif ortam ışıması, rafine kart kenarlıkları/hover vurguları, satır içi (inline) SVG ikonlar, yarı saydam pill rozetler, `document.createTextNode` + `span.redacted-chip` ile güvenli `[REDACTED: ...]` vurguları, detay modalında kopyala butonları ve header'da canlı API bağlantı durum göstergesi eklendi (`innerHTML` kullanımı: 0).
- **DatabaseSeeder ve PrivacyGuard Düzeltmesi:** `DatabaseSeeder` içindeki 3 yerleşik global şablon Türkçeye geçirildi ve canlı DB'deki eski İngilizce başlıkları çift kayıt oluşturmadan güncelleyen idempotent yapı eklendi. `Vendor Payment Summary` kaydındaki IBAN/e-posta maskelemesini engelleyen iki gerçek regex hatası (`PrivacyGuardService` içindeki greedy IBAN eşleşmesi ve cümle sonu noktalı e-posta negatif lookahead hatası) düzeltildi; mevcut DB'de maskesiz kalmış `Vendor Payment Summary` kaydını başlangıçta bir kez maskeleyen idempotent güncelleme eklendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` tüm 6 projede **0 uyarı / 0 hata**; `dotnet test` **96/96 geçti**; statik kontroller (`innerHTML`, `EnsureCreated`, WinForms NuGet) **0 ihlal** ile doğrulandı.

#### Manuel Müdahaleler / Düzeltmeler
- `DatabaseSeeder` entegrasyon testi sırasında `PrivacyGuardService` içindeki iki gerçek regex sınır hatası yakalandı: (1) boşluklu/boşluksuz IBAN regex'inin cümle ortasında takip eden kelimeleri yutması ve (2) e-posta regex'inin cümle sonu noktasını (`.`) negatif lookahead ile reddetmesi. İki regex de düzeltilerek hem birim hem entegrasyon testleriyle doğrulandı.

---

### 2027-01-01 — Faz 3D — Örnek Kayıt Yerelleştirme, Masaüstü Yerleşim ve Görsel Doku İyileştirmesi

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 için Faz 3D (örnek kayıtların ve kaynak rozetlerinin TR/EN yerelleştirmesi, arama kutusu ikon çakışmasının giderilmesi ve masaüstü yerleşim + görsel doku iyileştirmesi) değişikliklerini .agents/rules/ kurallarına uyarak doğrudan uygula.

ÖNEMLİ — ARA ONAY İÇİN DURMA VE /teamwork BAŞLATMA:
Doğrudan uygula, derle, test et ve sonucu raporla (yalnızca terminal komutları için standart izin isteyebilirsin).

Kritik Sınırlar:
- `web/` klasörü sıfır build aracı, sıfır `node_modules` ve harici CDN olmadan saf HTML5/CSS3/ES6 kalacak.
- `web/` içinde `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA; tüm dinamik içerikleri `textContent` ve güvenli DOM düğümleriyle oluştur.
- `web/config.js` içindeki mevcut canlı Render URL'sine dokunma.
- WinForms projesine (`ScreenClipboardAssistant.csproj`) yeni NuGet ekleme, `EnsureCreated()` kullanma ve yeni EF Core migration üretme.

Yapılacaklar:

1. Örnek Kayıtların Türkçeleştirilmesi ve Idempotent Güncelleme (`DatabaseSeeder.cs`):
   - `DatabaseSeeder` içindeki 3 başlangıç kaydının (`Vendor Payment Summary`, `API Configuration Diagnostic`, `Sprint Planning Action Items`) başlık, OCR metni (maskeli hâliyle `PrivacyGuard` üzerinden), `PromptUsed` ve `AnalysisResult` alanlarını doğal Türkçe içeriklerle güncelle (ör. `Tedarikçi Ödeme Özeti`, `API Yapılandırma Tanılaması`, `Sprint Planlama Aksiyon Maddeleri`).
   - Canlı Neon PostgreSQL veritabanı zaten seed edildiği için `DatabaseSeeder` idempotent kalacak şekilde, eski İngilizce başlıklarla birebir eşleşen mevcut başlangıç kayıtları varsa yeni kopya oluşturmadan bunları Türkçe hâlleriyle güncelle ve `RedactedOcrText` alanlarının `PrivacyGuard` ile maskeli kalmasını sağla.
   - `SeedAdmin` ve `SeedUser` için görünen adlar ("System Administrator" vb.) varsa bunları da Türkçe varsayılana uyumlu hâle getir (veya mevcut seed kaydını idempotent güncelle).

2. Web İstemcisinde Eksik TR/EN Çevirileri (`web/i18n.js`, `web/app.js`):
   - Kaynak türü rozetlerini ve `Kaynak Türü` filtre dropdown seçeneklerini aktif dile göre yerelleştir:
     - `FileText`: TR `Dosya Metni` / EN `File Text`
     - `ClipboardText`: TR `Pano Metni` / EN `Clipboard Text`
     - `ScreenSnip`: TR `Ekran Kesiti` / EN `Screen Snip`
   - Yalnızca 3 yerleşik başlangıç kaydı için (`Tedarikçi Ödeme Özeti`, `API Yapılandırma Tanılaması`, `Sprint Planlama Aksiyon Maddeleri` — ve varsa eski İngilizce karşılıkları) tıpkı yerleşik şablonlarda olduğu gibi hafif bir istemci tarafı TR/EN görünüm eşlemesi ekle. Kullanıcı dili `EN` yaptığında bu 3 örnek kayıt (başlık, özet, prompt, analiz) İngilizce görünsün; kullanıcıların kendi eklediği kayıtlar ise yazıldığı dilde kalsın.
   - Header'daki `TR | en` dil düğmesinde her iki kodu da büyük harfle (`TR | EN`) göster; aktif dili belirgin vurguyla, pasif dili daha düşük opaklıkla ayır. Rol etiketini (`Admin` / `User`) de aktif dile göre yerelleştir.

3. Arama Kutusu İkon Çakışması ve Küçük UI Düzeltmeleri (`web/styles.css`):
   - **Ara** giriş kutusundaki büyüteç SVG ikonunun yer tutucu metnin (`Başlık, OCR metni veya analiz...`) üzerine binmesini düzelt; input için yeterli `padding-left` (ikonun genişliğine göre yaklaşık `2.4rem`–`2.6rem`) ve dikey ortalama (`top: 50%; transform: translateY(-50%); pointer-events: none;`) uygula.

4. Masaüstü Yerleşim Genişletme ve Tasarım Diline Uygun Kenar Görselleri (`web/index.html`, `web/styles.css`, `web/app.js`):
   - Header'ın iç kapsayıcısı ile ana çalışma alanını aynı `max-width: 1440px` (`width: min(1440px, 95vw)`) çizgisine hizala; içerik geniş ekranda dar bir orta şeride sıkışmasın.
   - **Giriş yapılmış masaüstü düzeni (`>= 1080px`):**
     - Üstteki 4 sekmeyi (`Kayıtlarım`, `Yeni Kayıt`, `Prompt Şablonları`, `Admin Paneli`) sol tarafta sabit genişlikli (`240px`), ince kenarlıklı şık bir **yan menüye (sidebar)** taşı.
     - Yan menünün altına yalnızca mevcut API yanıtından gelen gerçek verilerle beslenen (sahte sayı/grafik olmadan) sade bir **Hızlı Özet** kartı (Toplam Kayıt, AI Analizli Kayıt, Maskeli Etiket veya Aktif Görünüm bilgisi) ve açılır `API Bağlantı Ayarı` bölümünü yerleştir.
     - Ana içerik alanındaki kart ızgarasını geniş masaüstünde (`>= 1320px`) **3 sütun**, orta ekranda (`768px–1319px`) **2 sütun**, mobilde **1 sütun** olacak şekilde ayarla.
     - `1080px` altında (tablet ve `375px–390px` mobil) yan menü otomatik olarak tekrar temiz yatay sekme çubuğuna dönüşsün; sıfır yatay taşma korunsun.
   - **Masaüstü arka plan ve dış kenar atmosferi (saf CSS, `pointer-events: none`, `aria-hidden="true"`, mobilde gizli):**
     - Saf siyah/koyu gri arka plan (ve dengeli açık tema) üzerine `mask-image: radial-gradient(...)` ile kenarlara doğru yumuşakça sönen çok düşük opaklıklı bir **hassas nokta ızgarası (dot-grid)** ekle.
     - Sol ve sağ dış kenarlara çok hafif, dikkat dağıtmayan ortam ışıması (sol kenarda uygulama ikonundan gelen koyu mavi, sağ kenarda `[REDACTED]` rozetleriyle uyumlu çok soluk kehribar/indigo; opaklık `%4–%8` aralığında) ekle.
     - Geniş ekranlarda (`>= 1280px`) dış çalışma alanı sınırlarında çok ince `1px` dikey kılavuz çizgileri ve ekran kesiti alma (snipping) kimliğini yansıtan zarif, minimal köşe vizör işaretleri (`┌ ┐ └ ┘`) ekle; içerik okunabilirliğini asla azaltmasın.
     - Giriş ekranında da aynı arka plan atmosferini ve hafif bir merkez derinliğini koru.

5. Doğrulama ve `PROMPTS.md`:
   - Eski İngilizce örnek kayıt başlıklarını/metinlerini kontrol eden mevcut birim veya entegrasyon testi varsa güncelle; `PrivacyGuard` maskeleme ve idempotent seed dönüşüm testlerinin geçtiğinden emin ol.
   - `dotnet build ScreenClipboardAssistant.sln` (6/6 proje, 0 hata) ve `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj` çalıştır.
   - `PROMPTS.md` sonuna `2027-01-01` tarihiyle "Faz 3D — Örnek Kayıt Yerelleştirme, Masaüstü Yerleşim ve Görsel Doku İyileştirmesi" kaydını, gönderdiğim bu promptun birebir tam hâliyle ekle (özetleme). Ayrıca `PrivacyGuardService` içindeki iki gerçek regex sınır hatasının Faz 3C sırasında canlı seed verisi incelenirken yakalanıp testle sabitlendiğini manuel müdahaleler/notlar kısmında kısaca belirt.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden uçtan uca geliştirme ve doğrulama yapıldı.

#### Çıktı Özeti
- **DatabaseSeeder Örnek Kayıt ve Kullanıcı Yerelleştirmesi:** 3 başlangıç kaydı (`Tedarikçi Ödeme Özeti`, `API Yapılandırma Tanılaması`, `Sprint Planlama Aksiyon Maddeleri`) ve varsayılan `SeedAdmin`/`SeedUser` görünen adları (`Sistem Yöneticisi`, `Standart Kullanıcı`) Türkçeleştirildi; canlı Neon PostgreSQL veritabanındaki eski İngilizce kayıtları çift kayıt oluşturmadan güncelleyen ve `PrivacyGuard` maskelemesini garanti eden idempotent akış eklendi.
- **Web TR/EN Çeviri Tamamlama (`web/i18n.js`, `web/app.js`):** Kaynak türü rozetleri ve filtre seçenekleri (`Dosya Metni` / `File Text`, `Pano Metni` / `Clipboard Text`, `Ekran Kesiti` / `Screen Snip` vb.), rol etiketleri (`Yönetici`/`Admin`, `Kullanıcı`/`User`), 3 yerleşik başlangıç kaydı için istemci tarafı TR/EN görünüm eşlemesi ve büyük harfli `TR | EN` vurgulu dil geçişi eklendi.
- **Arama Kutusu İkon Düzeltmesi & Geniş Masaüstü Sidebar (`web/styles.css`, `web/index.html`, `web/app.js`):** Arama kutusundaki büyüteç ikonunun yer tutucu metne binme sorunu kural sırası ve `padding-left: 2.55rem` + dikey ortalama ile çözüldü. Header ve çalışma alanı `min(1440px, 95vw)` hizasına genişletildi; `>= 1080px` ekranlarda `240px` sol yan menü + gerçek API verisiyle beslenen **Hızlı Özet** kartı + açılır `API Bağlantı Ayarı`, `>= 1320px` 3 sütun / `768px–1319px` 2 sütun / mobil 1 sütun kart ızgarası eklendi.
- **Masaüstü Atmosfer & Görsel Doku:** `pointer-events: none`, `aria-hidden="true"` ve mobilde gizli saf CSS katmanlarıyla radyal sönümlü nokta ızgarası (`dot-grid`), sol mavi / sağ kehribar çok hafif kenar ışımaları (`%4–%8`) ve `>= 1280px` ekranlarda `1px` dikey kılavuzlar + minimal köşe vizör işaretleri (`┌ ┐ └ ┘`) eklendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` tüm 6 projede **0 uyarı / 0 hata**; `dotnet test` **96/96 geçti**; statik kontroller (`innerHTML`, `EnsureCreated`, WinForms NuGet) **0 ihlal** verdi.

#### Manuel Müdahaleler / Düzeltmeler
- Faz 3C sırasında canlı seed verisi incelenirken yakalanan `PrivacyGuardService` içindeki iki gerçek regex sınır hatası (cümle ortasında IBAN greedy eşleşmesi ve cümle sonu noktalı e-posta negatif lookahead hatası) düzeltilip birim ve entegrasyon testleriyle sabitlendi; Faz 3D'de yeni Türkçe başlangıç kayıtlarının tamamı da bu koruma ve idempotent seed dönüşüm testi altında doğrulandı.
- `web/styles.css` içinde genel `input[type="search"]` kuralının `.input-with-icon input` sol dolgusunu ezdiği tespit edilerek kural sırası ve özgüllüğü düzeltildi.

---

### 2027-01-01 — Faz 3E — İmleç Işıltısı, Mikro-Etkileşimler ve Web UI Cilası

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 için Faz 3E (Web arayüzüne masaüstü uygulamasıyla uyumlu imleç ışıltısı/iz efekti, mikro-etkileşimler ve küçük görsel cilalar) değişikliklerini .agents/rules/ kurallarına uyarak doğrudan uygula.

ÖNEMLİ — ARA ONAY İÇİN DURMA VE /teamwork BAŞLATMA:
Doğrudan uygula ve sonucu raporla (yalnızca terminal komutları için standart izin isteyebilirsin).

Kritik Sınırlar:
- YALNIZCA `web/` klasörü ve `PROMPTS.md` güncellenecek; backend (`src/`), testler (`tests/`), WinForms (`ScreenClipboardAssistant.csproj`, `UI/`, `Forms/`) ve `web/config.js` dosyalarına DOKUNMA.
- `web/` klasörü sıfır build aracı, sıfır `node_modules` ve harici CDN olmadan saf HTML5/CSS3/ES6 kalacak.
- `web/` içinde `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA; tüm dinamik içerikleri ve toast/SVG öğelerini güvenli DOM düğümleriyle ve `textContent` ile oluştur.

Yapılacaklar:

1. Masaüstü Uygulamasıyla Uyumlu İmleç Işıltısı ve İz Efekti (`web/styles.css`, `web/app.js`, `web/index.html`):
   - Önce `UI/` veya `Forms/` altındaki WinForms kodlarına kısaca göz atıp masaüstü uygulamasındaki imleç ışıltısı/glow efektinin renk tonunu ve yumuşaklığını referans al (kodları değiştirme).
   - Yalnızca fare/ince işaretçi destekleyen cihazlarda (`@media (hover: hover) and (pointer: fine)`) ve `prefers-reduced-motion: no-preference` koşulunda çalışan, `pointer-events: none` ve `aria-hidden="true"` üç uyumlu katman ekle:
     a. **Arka plan ışıltısı (spotlight):** İmleç hareket ettikçe `--mx` ve `--my` CSS değişkenlerini `requestAnimationFrame` (veya hafif `lerp` yumuşatması) ile güncelleyerek saf siyah arka plandaki nokta ızgarasını imlecin çevresinde çok hafif ve akıcı biçimde aydınlat (koyu temada çok soluk mavi/indigo, açık temada çok hafif gölge/mavi; abartılı neon yapma).
     b. **Yumuşak imleç izi (trail):** İmleç hızla hareket ettiğinde arkasından çok ince, hafifçe gecikerek takip eden ve durduğunda/pencereden çıkınca yumuşakça sönen minimal bir ışıltı halesi ekle (ağır DOM üretme; en fazla sabit 1–2 `transform: translate3d(...)` katmanı veya hafif bir `<canvas>` ile 60fps koru).
     c. **Kart kenarı parlaması (Fluent Reveal):** Kayıt kartları, şablon kartları ve yan menü kutularının üzerine gelindiğinde, o kartın içindeki göreceli imleç konumuna (`--cx`, `--cy`) göre kenarlıkta ve yüzeyde çok zarif bir ışık yansıması oluşsun.

2. Mikro-Etkileşimler ve Kullanılabilirlik (`web/index.html`, `web/styles.css`, `web/app.js`, `web/i18n.js`):
   - **Hızlı Kopyala butonu:** Her kayıt kartında `Detayı Aç` butonunun yanına küçük, yalnızca ikonlu (tooltip/`aria-label` destekli) bir "Metni Kopyala" butonu ekle; tıklandığında `navigator.clipboard.writeText` ile kartın maskeli OCR metnini kopyalasın.
   - **Toast bildirimi:** Sağ altta (mobilde alt ortada) kopyalama, kayıt ekleme, silme ve ayar güncelleme işlemlerinde yumuşakça belirip `2.5s` sonra kaybolan, `role="status"` ve `aria-live="polite"` destekli minimalist bir toast sistemi ekle (`web/i18n.js` içinde TR/EN metinleriyle).
   - **Klavye kısayolu (`/`):** Arama kutusunun sağ içine küçük, soluk bir `/` tuş ipucu (`<kbd>`) yerleştir. Kullanıcı bir `<input>` veya `<textarea>` içinde değilken `/` tuşuna basarsa arama kutusuna odaklansın; arama kutusundayken `Escape` basarsa odak çıksın/temizlensin.
   - **Sakin animasyonlar:** `API Çevrimiçi` yeşil noktasına yavaş bir pulse halkası; kart listesi ve görünüm geçişlerine hafif `fade-up` (kart başına `30–40ms` kademeli gecikme); `[REDACTED: ...]` etiketlerine ince hover vurgusu ekle.

3. Küçük Görsel Cilalar (`web/styles.css`, `web/index.html`, `web/i18n.js`):
   - Sol yan menüdeki `API Bağlantı Ayarı` (`<details>`) kutusunun üst kısmında görünen fazladan boşluk/üst çizgiyi temizle; kutu dikeyde dengeli ve diğer yan menü kartlarıyla uyumlu dursun.
   - Çalışma alanının en altına (`min-height` ile alt kenara oturan, kayıt çoksa doğal olarak aşağı itilen) çok sade, tek satırlık bir alt bilgi (footer) ekle (TR/EN destekli; ör. solda `ScreenClipboardAssistant v3.0.0 · Gizlilik Kalkanı`, sağda `Arama için /`).
   - Tüm yeni öğelerin hem koyu hem açık temada, hem de `375px–390px` mobil ekranlarda sıfır yatay taşmayla temiz göründüğünü doğrula.

4. Doğrulama ve `PROMPTS.md`:
   - `web/` içinde `innerHTML`, `outerHTML`, `document.write`, `eval(` olmadığını ve `web/config.js` dosyasının değişmediğini doğrula.
   - `PROMPTS.md` sonuna `2027-01-01` tarihiyle "Faz 3E — İmleç Işıltısı, Mikro-Etkileşimler ve Web UI Cilası" kaydını, gönderdiğim bu promptun birebir tam hâliyle ekle (özetleme).
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden yalnızca `web/` ve `PROMPTS.md` güncellendi.

#### Çıktı Özeti
- **Masaüstü Uyumlu İmleç Işıltısı, İz ve Fluent Reveal:** `UI/CursorTrailManager.cs` içindeki `#3B82F6` / `#2563EB` renk tonu ve düşük opaklık (`<= 0.11`) referans alınarak yalnızca `@media (hover: hover) and (pointer: fine)` + `prefers-reduced-motion: no-preference` altında çalışan nokta ızgarası spotlight (`--mx`, `--my`), 2 sabit `translate3d` katmanlı `lerp` imleç izi (durunca ~280ms sonra sönüp `rAF` durdurur) ve kartlarda göreceli (`--cx`, `--cy`) Fluent Reveal kenar/yüzey parlaması eklendi.
- **Mikro-Etkileşimler:** Her kayıt kartında ikonlu **Hızlı Kopyala** butonu, sağ altta (mobilde alt ortada) `2.5s` ömürlü `role="status"` / `aria-live="polite"` toast bildirim sistemi, arama kutusunda `/` klavye kısayolu + `Escape` temizleme/çıkış, `API Çevrimiçi` yeşil noktasında sakin pulse halkası, kartlarda kademeli `fade-up` (`35ms`) ve `[REDACTED: ...]` hover vurgusu eklendi.
- **Görsel Cilalar:** Sol yan menüdeki `API Bağlantı Ayarı` (`<details>`) üst çizgi/boşluk hizası düzeltildi ve çalışma alanı altına TR/EN destekli tek satırlık sade footer eklendi.
- **Doğrulama:** `web/` içinde `innerHTML`/`outerHTML`/`document.write`/`eval(` **0 eşleşme**; `web/config.js`, backend, testler ve WinForms dosyalarının değişmediği `git status -s` ile doğrulandı.

#### Manuel Müdahaleler / Düzeltmeler
- `web/styles.css` içinde `.api-override-box` genel kuralının `.sidebar-api-details` üst çizgisini ezmesi daha özgül `.sidebar-api-card .api-override-box.sidebar-api-details` seçicisiyle giderildi.

---

### 2027-01-01 — Faz 3F — Merge Öncesi Son Denetim (`/grill-me`) ve v3.0.0 Teslim Cilası

#### Kritik Promptlar
```text
/grill-me  ScreenClipboardAssistant v3.0.0 projesini `feat/v3-fullstack` dalından `main` dalına birleştirmeden ve teslim etmeden önce uçtan uca sorgula.

Şu anki durum:
- Backend (.NET 9 API + Infrastructure + Application + Domain): Neon PostgreSQL + Render Docker üzerinde canlı (`https://screenclipboardassistant.onrender.com`).
- WinForms (.NET 11, kök dizinde, 0 harici NuGet): Yerleşik `HttpClient` + DPAPI ile isteğe bağlı manuel bulut senkronizasyonu eklendi.
- Web (`web/`, saf HTML5/CSS3/ES6, 0 build/node_modules): Vercel üzerinde canlı (`https://screenclipboardassistant.vercel.app`), TR/EN, koyu/açık tema, imleç ışıltısı ve `textContent` XSS koruması tamam.
- Derleme/test: 6/6 proje 0 hata, 96/96 test geçiyor.

Odaklanmanı istediğim alanlar:
1. Güvenlik ve gizlilik: CORS, JWT, DPAPI, `PrivacyGuardService` (IBAN/e-posta/telefon/API anahtarı), `EnsureCreated()` yasağı, hardcode sır veya DB dosyası sızıntısı.
2. Mimari ve teslim hijyeni: `ScreenClipboardAssistant.csproj` kök dizinde ve 0 NuGet mı, `main`'e merge sonrası Render/Vercel'de kırılacak bir yol/ayar var mı, gereksiz/artık dosya duruyor mu?
3. Hata/uç durumlar: API uyurken (Render cold start 50sn) WinForms veya Web donuyor/çöküyor mu, 401/süresi dolmuş token akışı temiz mi?
4. Dokümantasyon: `README.md` ve `PROMPTS.md` değerlendirme/sunum için neleri eksik bırakıyor?

Şimdilik kod dosyalarında değişiklik YAPMA; yalnızca bulguları öncelik sırasına göre (Kritik / Orta / Düşük) listele ve kısa, net karar soruları sor.
```

#### Kullanılan Slash Command'lar
- `/grill-me` — `feat/v3-fullstack` → `main` birleştirmesi öncesi güvenlik, teslim hijyeni, Render cold start uç durumları ve dokümantasyon eksiklerini sorgulayıp karar ağacıyla son cila kapsamını netleştirme.

#### Çıktı Özeti
- **WinForms `PrivacyGuardService` Senkronizasyonu:** Faz 3C'de API tarafında giderilen IBAN (cümle ortası greedy eşleşme) ve e-posta (cümle sonu nokta negatif lookahead) regex sınır hataları WinForms `Services/PrivacyGuardService.cs` içine de birebir uygulandı.
- **Render Cold Start (~50sn) Dayanıklılığı:** WinForms `Services/CloudSyncService.cs` `HttpClient` zaman aşımı `25sn` → `65sn` olarak güncellendi; Web istemcisinde (`web/app.js`, `web/i18n.js`) ilk `/health` kontrolü 4,5 saniyeyi aşarsa header durum göstergesinde TR/EN `"API uyanıyor (~30-50sn)"` / `"Waking API (~30-50s)"` bilgilendirmesi eklendi.
- **Sürüm, Hijyen ve v3.0.0 `README.md`:** Kullanıcı onayıyla `ScreenClipboardAssistant.csproj` sürümü `3.0.0` yapıldı (TFM `net11.0-windows10.0.19041.0` ve 0 NuGet korundu), çalışma dizinindeki yerel `screenclipboard.db` / `screenclipboard.dev.db` artıkları temizlendi ve `README.md` canlı Render/Vercel linkleri, Mermaid mimari diyagramı, kurulum/test komutları ve ortam değişkenleriyle v3.0.0 seviyesine güncellendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` **6/6 proje, 0 uyarı / 0 hata**; `dotnet test` **96/96 geçti**; statik güvenlik ve git hijyen kontrolleri temiz tamamlandı.

#### Manuel Müdahaleler / Düzeltmeler
- `/grill-me` oturumunda tüm son cila maddeleri (WinForms `PrivacyGuardService` senkronu, 65sn cold-start timeout + Web uyanma göstergesi, canlı linkli v3.0.0 `README.md`, `<Version>3.0.0</Version>` ve yerel `*.db` temizliği) onaylandı; git commit, `main`'e merge ve push işlemleri kullanıcı kontrolüne bırakıldı.

---

### 2027-01-01 — Faz 3G — Ürün Dili Sadeleştirme, 2 Kolonlu Giriş Ekranı, Dosya Dropzone ve Web + WinForms Hakkında/İletişim Senkronizasyonu

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 için web arayüzünün dil/tasarım bütünlüğünü yükseltme, ilk bakışta anlaşılırlığı artırma ve Web + WinForms "Hakkında / İletişim" alanlarını senkronize etme güncellemesini .agents/rules/ kurallarına uyarak doğrudan uygula.

ÖNEMLİ — ARA ONAY İÇİN DURMA VE /teamwork BAŞLATMA:
Doğrudan uygula, derle, test et ve sonucu raporla (yalnızca terminal komutları için standart izin isteyebilirsin).

Kritik Sınırlar:
- `web/` klasörü sıfır build aracı, sıfır `node_modules` ve harici CDN olmadan saf HTML5/CSS3/ES6 kalacak.
- `web/` içinde `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA; tüm dinamik içerikleri `textContent` ve güvenli DOM düğümleriyle oluştur.
- `web/config.js` içindeki canlı Render URL'sine dokunma.
- Mevcut TR/EN `GİZLENDİ` / `REDACTED` maskeleme görünümünü, imleç ışıltısını ve koyu/açık tema desteğini koru.
- Backend API sözleşmesini bozma, yeni EF Core migration üretme, WinForms projesine (`ScreenClipboardAssistant.csproj`) yeni NuGet ekleme.

Yapılacaklar:

1. Arayüz Dilinin Sadeleştirilmesi (Jargon Temizliği — `web/i18n.js`, `web/index.html`, `web/app.js`):
   - Son kullanıcıya görünen tüm ham API/kod alan adlarını kaldır ve yerine doğal, sade, akıcı TR/EN ifadeler yaz:
     - `Sunucuda Gemini AI analizi çalıştır (runGeminiAnalysis)` → `Kaydederken yapay zekâ ile analiz et` / `Analyze with AI on save`
     - `Maskelenmiş OCR Metni (redactedOcrText)` → `Maskelenmiş Metin` / `Redacted Text`
     - `Kullanılan Prompt (promptUsed)` → `Analiz Talimatı` / `Analysis Prompt`
     - `AI Analiz Sonucu (analysisResult)` → `Yapay Zekâ Analizi` / `AI Analysis`
     - Diğer sekme, form, modal ve butonlardaki benzer teknik parantezleri ve sert ifadeleri de aynı ürün diline göre sadeleştir.
   - Her ana sekmenin (`Kayıtlarım`, `Yeni Kayıt`, `Prompt Şablonları`, `Admin Paneli`) üstüne yalnızca 1 kısa satırlık, düşük kontrastlı açıklayıcı başlık alt metni ekle (kalabalık yapmadan kullanıcıya o ekranda ne yapacağını hemen hissettirsin).

2. Minimal ve Anlaşılır Giriş Ekranı (`web/index.html`, `web/styles.css`, `web/i18n.js`):
   - Giriş ekranını sade bir tasarım diliyle (masaüstünde ferah iki kolonlu dengeli düzen, mobilde tek kolon) yeniden konumlandır:
     - Sol tarafta (veya mobilde üstte): uygulama simgesi, net ve kısa bir ana değer önerisi (TR/EN) ve en fazla 3 tek satırlık zarif özellik maddesi (ör. OCR ile anlık yakalama, otomatik gizlilik maskelemesi, masaüstü–web senkronizasyonu).
     - Sağ tarafta: mevcut giriş/kayıt kartı.
   - `API Sunucu Adresi` ayarını kartın altında varsayılan olarak kapalı, çok sade bir metin bağlantısı/açılır alan olarak tut ki standart kullanıcının dikkatini dağıtmasın.

3. Görsel Bütünlük ve Ham Bileşenlerin Düzenlenmesi (`web/styles.css`, `web/index.html`, `web/app.js`):
   - `Yeni Kayıt` ekranındaki varsayılan beyaz tarayıcı `Dosya Seç` input'unu gizleyip yerine koyu/açık temayla uyumlu, ince kesikli veya mat kenarlıklı, ikonlu şık bir dosya seçme/sürükle-bırak alanı (dropzone) yap; seçilen dosya adını ve kaldırma seçeneğini temiz göster.
   - Kart içi boşluklar, tipografi hiyerarşisi (başlık/gövde/yardımcı metin kontrastı), input focus halkaları ve buton ağırlıkları arasında tutarlılık sağla; saf siyah / koyu gri ve dengeli açık tema çizgisini koru.
   - `375px–390px` mobil ve geniş masaüstü ekranlarda sıfır yatay taşmayı doğrula.

4. Hakkında / İletişim Alanı (Web + WinForms Senkronizasyonu):
   - Önce depodaki mevcut WinForms dosyalarını (`Forms/`, `UI/`, `MainForm`, `About*`, `Settings*`) ve `README.md` dosyasını inceleyerek şu anki sürüm, geliştirici, GitHub deposu ve iletişim/bağlantı bilgilerini tespit et (gerçek olmayan e-posta/link uydurma; eksik bilgi varsa yalnızca mevcut doğrulanmış depo/geliştirici bilgilerini kullan).
   - **Web (`web/`):** Hem giriş ekranının alt bilgisinden hem de giriş sonrası alt bilgiden/yan menüden ulaşılabilen sade `Hakkında` ve `İletişim` bağlantıları ekle. Tıklandığında mevcut modal veya görünüm stiliyle uyumlu, TR/EN destekli bir pencere/görünüm açılsın (uygulama sürümü `v3.0.0`, kısa açıklama, gizlilik yaklaşımı, geliştirici adı, GitHub deposu ve hata/geri bildirim bağlantısı).
   - **WinForms:** Masaüstü uygulamasındaki mevcut Hakkında / İletişim (veya Ayarlar içindeki ilgili) bölümü Web'deki bilgilerle birebir güncel ve tutarlı hâle getir (`v3.0.0`, geliştirici, GitHub deposu, kısa açıklama). Mevcut WinForms görsel dilini ve düzenini koru.

5. Doğrulama ve `PROMPTS.md`:
   - `dotnet build ScreenClipboardAssistant.sln` (0 hata) ve `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj` çalıştır.
   - `web/` içinde `innerHTML`, `outerHTML`, `document.write`, `eval(` olmadığını doğrula.
   - `PROMPTS.md` sonuna güncel tarihle bu adımı ve gönderdiğim promptun birebir tam hâlini ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden uygulandı ve doğrulandı.

#### Çıktı Özeti
- **Jargon Temizliği & Sekme Alt Başlıkları (`web/i18n.js`, `web/index.html`):** Tüm ham alan adları (`runGeminiAnalysis`, `redactedOcrText`, `promptUsed`, `analysisResult`, `/health Test`, `API Base URL`) doğal TR/EN ürün diline çevrildi; her ana sekmenin üstüne 1 satırlık düşük kontrastlı açıklayıcı alt metin eklendi.
- **2 Kolonlu Minimal Giriş Ekranı & Tema Uyumlu Dropzone (`web/index.html`, `web/styles.css`, `web/app.js`):** Masaüstünde 2 kolonlu değer önerisi + 3 özellik maddesi ve sadeleştirilmiş gelişmiş sunucu bağlantısı alanı; `Yeni Kayıt` ekranında koyu/açık tema uyumlu tıklama ve sürükle-bırak destekli dosya seçici (dropzone) ve tek tıkla kaldırma butonu eklendi.
- **Web + WinForms Hakkında / İletişim Senkronizasyonu:** Doğrulanmış depo/geliştirici bilgileriyle (`v3.0.0`, `Recep Arda KAHRAMAN`, `https://github.com/rardakahraman/ScreenClipboardAssistant`, Issues ve canlı Web linki) Web alt bilgisine TR/EN `Hakkında` / `İletişim` modalı; WinForms `SettingsDialog` Hakkında sekmesine, `LocalizationService` ve `AppSystemInfoService` içine aynı güncel `v3.0.0` bilgileri ve GitHub/Geri Bildirim/Web bağlantıları eklendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` **6/6 proje, 0 uyarı / 0 hata**; `dotnet test` **96/96 geçti**; `web/` XSS kontrolü **0 eşleşme**.

#### Manuel Müdahaleler / Düzeltmeler
- Hiçbir uydurma e-posta veya harici bağlantı eklenmedi; iletişim ve geri bildirim için yalnızca `git remote -v` ile doğrulanan resmi GitHub deposu ve Issues sayfası kullanıldı.

---

### 2027-01-01 — Faz 3H — Web İlk Giriş Öğretici Turu (Onboarding) ve TR/EN Sıkça Sorulan Sorular (SSS)

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 web arayüzüne (`web/`) ilk girişte gösterilen atlanabilir kısa bir öğretici tur (onboarding) ve TR/EN destekli Sıkça Sorulan Sorular (SSS) bölümü ekle. .agents/rules/ kurallarına uyarak doğrudan uygula.
Kritik Sınırlar:
- YALNIZCA `web/` klasörü ve `PROMPTS.md` güncellenecek; backend (`src/`), testler (`tests/`), WinForms ve `web/config.js` dosyalarına DOKUNMA.
- `web/` klasörü sıfır build aracı, sıfır `node_modules` ve harici CDN olmadan saf HTML5/CSS3/ES6 kalacak.
- `web/` içinde `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA; tüm dinamik içerikleri `textContent` ve güvenli DOM düğümleriyle oluştur.
- Mevcut koyu/açık tema, imleç ışıltısı ve `TR | EN` dil geçişiyle tam uyumlu olsun; `375px–390px` mobilde sıfır yatay taşma korunsun.

Yapılacaklar:

1. Atlanabilir İlk Giriş Turu (Onboarding — `web/index.html`, `web/styles.css`, `web/app.js`, `web/i18n.js`):
   - Kullanıcı başarılı giriş yaptıktan sonra yalnızca `localStorage` içinde `sca_tour_completed` kaydı yoksa otomatik açılsın (giriş ekranında görünmesin).
   - Tam olarak 4 kısa, net adımdan oluşan sade bir spotlight/kart turu olsun (hedef öğeyi hafifçe vurgulayarak veya mobilde temiz bir merkez kartı olarak):
     1. **Kayıtlarım:** Buluta gönderdiğin tüm ekran kesiti ve pano kayıtları burada toplanır; `/` tuşuyla anında arayabilirsin.
     2. **Yeni Kayıt:** Metin veya görsel ekleyebilir, istersen kaydederken yapay zekâ analizi çalıştırabilirsin.
     3. **Otomatik Gizlilik:** IBAN, telefon, e-posta ve API anahtarları kaydedilmeden önce sunucuda otomatik maskelenir.
     4. **Hızlı Araçlar:** Üst çubuktan dili (`TR | EN`) ve temayı değiştirebilir, kartlardan tek tıkla kopyalama yapabilirsin.
   - Kart üzerinde adım göstergesi (`1 / 4`), **Geri**, **İleri / Bitir** ve her adımda görünür **Atla** düğmesi bulunsun; `Escape` tuşu veya `Atla` / `Bitir` tıklandığında `sca_tour_completed` kaydedilsin.
   - Alt bilgideki (footer) veya Yardım/SSS modalındaki sade bir **Turu Tekrar Göster** bağlantısıyla kullanıcı istediğinde turu yeniden başlatabilsin.

2. Sıkça Sorulan Sorular (SSS — `web/index.html`, `web/styles.css`, `web/i18n.js`):
   - Hem giriş ekranının hem de giriş sonrası alt bilginin (footer) mevcut `Hakkında` / `İletişim` bağlantılarının yanına `SSS` (EN: `FAQ`) bağlantısı ekle.
   - Tıklandığında mevcut modal stiliyle uyumlu bir pencerede saf HTML `<details>` / `<summary>` akordeon yapısıyla en fazla 5–6 net, gerçek soru-cevap listelensin (TR ve EN eksiksiz):
     1. *Verilerim ve hassas bilgilerim nasıl korunuyor?* (`PrivacyGuard` otomatik maskeleme, `[GİZLENDİ]` / `[REDACTED]` mantığı.)
     2. *İlk açılışta veya girişte neden bazen 30–50 saniye bekliyorum?* (Ücretsiz sunucu uyku modu / cold start.)
     3. *Kayıtlarım otomatik olarak yapay zekâya gönderiliyor mu?* (Hayır, yalnızca kullanıcı açıkça seçtiğinde.)
     4. *Windows masaüstü uygulamasıyla nasıl eşleştiririm?* (Ayarlar → Bulut Hesabı üzerinden sunucu adresi ve giriş bilgisiyle manuel gönderim.)
     5. *Kendi sunucu adresimi kullanabilir miyim?* (Giriş ekranındaki veya yan menüdeki API Bağlantı Ayarı.)
     6. *Kayıtlarımı nasıl silebilirim?* (İlgili kaydın detay penceresindeki silme işlemi.)

3. Doğrulama ve `PROMPTS.md`:
   - `web/` içinde `innerHTML`, `outerHTML`, `document.write`, `eval(` olmadığını ve `web/config.js` dosyasının değişmediğini doğrula.
   - `PROMPTS.md` sonuna güncel tarihle bu adımı ve gönderdiğim promptun birebir tam hâlini ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden yalnızca `web/` ve `PROMPTS.md` güncellendi.

#### Çıktı Özeti
- **4 Adımlı Atlanabilir İlk Giriş Turu (`web/index.html`, `web/styles.css`, `web/app.js`, `web/i18n.js`):** Başarılı giriş sonrasında `localStorage.sca_tour_completed` yoksa otomatik başlayan; `Kayıtlarım`, `Yeni Kayıt`, `Otomatik Gizlilik` ve `Hızlı Araçlar` adımlarını masaüstünde hedef öğe vurgusuyla (`.tour-highlight`), mobilde temiz kart olarak sunan; `1 / 4` sayacı, `Geri`, `İleri / Bitir`, `Atla` ve `Escape` destekli onboarding turu eklendi. Alt bilgi ve SSS modalından **Turu Tekrar Göster** ile istenildiği zaman yeniden başlatılabilir.
- **TR/EN Sıkça Sorulan Sorular (`SSS` / `FAQ`):** Alt bilgiye `Hakkında` / `İletişim` yanına `SSS` bağlantısı ve mevcut modal stiliyle uyumlu, saf HTML `<details>` / `<summary>` akordeonlu 6 gerçek soru-cevap eklendi.
- **Doğrulama:** `web/` XSS kontrolü (`innerHTML`/`outerHTML`/`document.write`/`eval(`) **0 eşleşme**; `web/config.js`, backend, testler ve WinForms dosyalarının değişmediği doğrulandı.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.

---

### 2027-01-01 — Faz 3I — Öğretici Tur (Onboarding) Gerçek Kesik Spotlight ve Kart Konumlandırma Düzeltmesi

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 web arayüzündeki öğretici tur (onboarding) spotlight/blur sorununu düzelt.
Doğrudan uygula ve sonucu raporla.
Sorun:
Mevcut tur katmanındaki `backdrop-filter: blur(...)` tüm ekranı kapladığı için vurgulanan hedef öğe de (`Yeni Kayıt`, `Hızlı Özet` vb.) bulanık kalıyor ve okunmuyor.

Kritik Sınırlar:
- YALNIZCA `web/` klasörü (`web/styles.css`, `web/app.js`, gerekirse `web/index.html`) ve `PROMPTS.md` güncellenecek; backend, testler, WinForms ve `web/config.js` dosyalarına DOKUNMA.
- `web/` içinde `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA.
- Koyu/açık tema, `TR | EN` ve mobil (`375px–390px`) uyumu korunsun.

Yapılacaklar:

1. Gerçek Kesik Spotlight (Blur Kaldırma — `web/styles.css`, `web/app.js`):
   - Tur arka plan katmanındaki (overlay/backdrop) tüm `backdrop-filter` / `filter: blur(...)` kurallarını kaldır; bu katman yalnızca arka plana tıklamayı engelleyen tamamen şeffaf (`background: transparent`) bir engelleyici olarak kalsın.
   - Hedef öğeyi çevreleyen sabit konumlu (`position: fixed; pointer-events: none;`) bir spotlight çerçevesi kullan ve karartmayı bu çerçevenin kendisine `box-shadow: 0 0 0 9999px rgba(0, 0, 0, 0.72)` (açık temada `rgba(15, 23, 42, 0.55)`) vererek uygula. Böylece çerçevenin içi %100 şeffaf ve net kalır, yalnızca çevresi kararır (parent `z-index` veya `overflow` stacking context'lerinden etkilenmez).
   - Çerçeveye hedef öğenin `getBoundingClientRect()` değerlerinden 6–8px padding ekleyerek ince bir vurgu kenarlığı (`1.5px solid #3B82F6`) ve hafif bir `transition` ver; hedef öğe ekran dışındaysa `scrollIntoView({ behavior: 'smooth', block: 'nearest' })` ile görünür alana getir ve `resize` / `scroll` olaylarında konumu güncelle.
   - `z-index` sırasını netleştir: şeffaf tıklama engelleyici < spotlight çerçevesi < tur açıklama kartı (tur kartı ve butonları her zaman en üstte ve tıklanabilir olsun).

2. Tur Kartı Konumlandırması (`web/app.js`, `web/styles.css`):
   - Masaüstünde (`>= 768px`) tur açıklama kartını ekranın ortasına sabitlemek yerine, vurgulanan öğenin yanına (sol menü öğeleriyse sağına, üst çubuktaysa altına) viewport dışına taşmayacak şekilde (clamp ile) yerleştir; mobilde (`< 768px`) mevcut alt/orta konumunda kalsın.
   - Hedef öğe ekranda yoksa (ör. gizli/eksikse) spotlight çerçevesini gizleyip tur kartını ekranın ortasında göster.

3. Doğrulama ve `PROMPTS.md`:
   - `web/` içinde `innerHTML`, `outerHTML`, `document.write`, `eval(` olmadığını ve `web/config.js` dosyasının değişmediğini doğrula.
   - `PROMPTS.md` sonuna güncel tarihle bu düzeltme adımını ve gönderdiğim promptun birebir tam hâlini ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden yalnızca `web/` ve `PROMPTS.md` güncellendi.

#### Çıktı Özeti
- **Gerçek Kesik Spotlight (`web/index.html`, `web/styles.css`, `web/app.js`):** Tur katmanındaki `backdrop-filter: blur(...)` kaldırıldı; `#tourBackdrop` tamamen şeffaf tıklama engelleyicisine dönüştürüldü. `position: fixed; pointer-events: none;` `#tourSpotlight` çerçevesi `getBoundingClientRect()` + `7px` dolgu, `1.5px solid #3b82f6` kenarlık ve `box-shadow: 0 0 0 9999px var(--tour-scrim)` (koyu: `rgba(0, 0, 0, 0.72)`, açık: `rgba(15, 23, 42, 0.55)`) ile hedef öğenin içini %100 net bırakıp çevresini karartacak şekilde uygulandı (`z-index`: `55 < 56 < 57`).
- **Akıllı Kart Konumlandırma:** Masaüstünde (`>= 768px`) tur kartı vurgulanan öğenin yanına (üst çubuktaysa altına, yan menüdeyse sağına) viewport clamp ile yerleşir; `resize` ve `scroll` olaylarında konumu güncellenir. Mobilde (`< 768px`) alt/orta konumda, hedef yoksa ekran ortasında açılır.
- **Doğrulama:** `web/` XSS kontrolü **0 eşleşme**; `web/config.js`, backend, testler ve WinForms dosyalarına dokunulmadı.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.

---

### 2027-01-01 — Faz 3J — Sayfalama Çubuğu Görünürlük ve Hizalama Düzeltmesi

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 web arayüzündeki (`web/`) sayfalama (pagination) çubuğunun yerleşimini ve görünürlüğünü düzelt.
Kritik Sınırlar:
- YALNIZCA `web/styles.css`, `web/app.js` ve `PROMPTS.md` güncellenecek; `web/config.js`, backend ve WinForms dosyalarına DOKUNMA.
- `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA.

Yapılacaklar:
1. Tek sayfa varsa gizle (`web/app.js`): `totalPages <= 1` olduğunda sayfalama çubuğunu (`hidden` / `display: none`) tamamen gizle (zaten sol menüdeki Hızlı Özet kartında toplam kayıt sayısı görünüyor).
2. Çoklu sayfada hizalama (`web/styles.css`): `totalPages > 1` olduğunda çubuğu ortada havada bırakmak yerine ana içerik alanının altına (`margin-top: auto; padding-top: 1.5rem;`) yasla ve `display: flex; justify-content: space-between; align-items: center;` ile solda `Sayfa X / Y (Toplam N)` bilgisini, sağda `Önceki` ve `Sonraki` butonlarını sade, ince kenarlıklı (üstten hafif ayırıcı çizgili veya sade) bir satır olarak hizala. Mobilde (`< 640px`) dengeli biçimde alt alta veya ortalı dursun.
3. `PROMPTS.md` sonuna güncel tarihle bu adımı ve promptun birebir tam hâlini ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden yalnızca `web/styles.css`, `web/app.js` ve `PROMPTS.md` güncellendi.

#### Çıktı Özeti
- `web/app.js`: `renderCaptures` içinde `totalPages <= 1` olduğunda `#capturesPagination` çubuğu gizlenecek şekilde güncellendi.
- `web/styles.css`: Çoklu sayfada çubuk `margin-top: auto; padding-top: 1.5rem; border-top: 1px solid var(--border);` ile içerik alanının altına yaslandı; CSS flex `order` ile solda `Sayfa X / Y (Toplam N)`, sağda `Önceki` / `Sonraki` butonları hizalandı; `< 640px` mobilde ortalı/dengeli düzen eklendi.
- Doğrulama: `web/` XSS kontrolü **0 eşleşme**; yalnızca `web/styles.css`, `web/app.js` ve `PROMPTS.md` değişti.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.

---

### 2027-01-01 — Faz 3K — WinForms Ana Kontrol Paneli Sol Kenar Çubuğu (Sidebar), Görünür Dot-Grid ve Vektör Mod İkonları

#### Kritik Promptlar
```text
ScreenClipboardAssistant WinForms masaüstü uygulamasının ana kontrol panelini (MainControlForm), web istemcisindeki (`web/index.html`, `web/styles.css`) minimalist **sol kenar çubuğu (sidebar) + ferah çalışma alanı** düzenine geçirerek tasarım bütünlüğünü sağla.

Kritik Sınırlar:
- YALNIZCA WinForms arayüz dosyaları (`UI/`, `Forms/`) ve `PROMPTS.md` güncellenecek; `src/`, `web/`, `tests/` ve `ScreenClipboardAssistant.csproj` dosyalarına DOKUNMA.
- `ScreenClipboardAssistant.csproj` dosyasına KESİNLİKLE yeni NuGet (`PackageReference`) ekleme; tüm ikonlar, kartlar ve çizimler saf .NET / GDI+ (`GraphicsPath`, `Pen`, `Brush`) ile yapılacak.
- Mevcut tüm işlevleri koru: üstteki sekme şeridi (`ChromeTabStrip` — yeni analiz sonuç sekmeleri ve `+`), Windows 11 sağ tık menüsü, OCR/ekran yakalama, pano/dosya analizi, çoklu görsel karşılaştırma, `.xlsx`/CSV dışa aktarma, yüzen widget, DPAPI/bulut senkronizasyonu, `CursorTrailManager`, TR/EN yerelleştirme ve koyu/açık tema geçişi.

Yapılacaklar:

1. Sol Kenar Çubuğu (Sidebar) + Sağ Çalışma Alanı Düzeni (`Forms/MainControlForm.cs`):
   - `Kontrol Paneli` sekmesinin içini web'deki gibi iki sütunlu yapıya böl:
     - **Sol Sidebar (sabit ~240px, koyu temada `#090B10`, sağında `1px #1E232D` ayırıcı):**
       - Üstte uygulama simgesi, başlık ve model/durum rozeti (`Win11 Menü Aktif`).
       - Ortada sade, web tarzı dikey navigasyon butonları (aktif öğede mavi vurgu `#2563EB` / `#3B82F6`):
         1. `Genel Bakış` (Hızlı Başlat + 4 Analiz Modu)
         2. `Prompt Şablonları` (Özel Prompt Şablonları + `+ Şablon Ekle`)
         3. `Sesli Komutlar` (`Mikrofonla Dene`, `Klasör Kısayolları` ve örnek komutlar)
       - Altta web'deki `Hızlı Özet` benzeri kompakt bir durum/aksiyon alanı (toplam şablon sayısı vb.) ve en altta sade `Simgeyi Gizle` ile `Ayarlar` butonları.
     - **Sağ Ana Alan (ferah, `Padding` dengeli):**
       - Üstte ince, tek satırlık başlık çubuğu: aktif görünümün başlığı + 1 kısa açıklama satırı (solda), `TR/EN` ve `Koyu/Açık` tema butonları (sağda).
       - `Genel Bakış` görünümünde: üstte sade bir `Hızlı Başlat` şeridi (`Ekran Bölgesi Seç` birincil mavi, `Pano İçeriğini Analiz Et` ve `Dosya Seç` ikincil), altında 2×2 ızgara hâlinde 4 Analiz Modu kartı (eski 4 katlı dikey yığın kalkacak, ekran çok daha ferah ve modern görünecek).
       - `Prompt Şablonları` ve `Sesli Komutlar` görünümlerinde ilgili paneller aynı ferah kart düzeniyle sağ alanda gösterilecek.

2. Arka Plan Atmosferi ve Köşe Işımasını Görünür Yap:
   - Önceki turda eklenen `DrawDashboardAtmosphere` çizimi opak alt panellerin altında kaldığı veya opaklığı çok düşük olduğu için görünmüyor.
   - Sağ ana alanın arka planında (`DoubleBuffered = true`) **gerçekten seçilebilen ama göz yormayan** bir 24px dot-grid (koyu temada yaklaşık `alpha 18–26`) ve sol üstte yumuşak mavi / sağ altta çok hafif kehribar-mavi radyal ışıma çiz; üstündeki `TableLayoutPanel` / taşıyıcı panellerin `BackColor = Color.Transparent` olduğundan emin ol ki desen kartların arasından görünsün (scroll flicker/smear olmamasına dikkat et).

3. Analiz Modu Kartlarına Minimalist Vektör İkonlar ve Gerçek Glow:
   - 4 analiz modu kartının sol üstüne, dış görsel kullanmadan saf GDI+ (`GraphicsPath` / `SmoothingMode.AntiAlias`) ile 20×20px minimalist, ince çizgili ikonlar ekle (ör. Hata/Kod: `</>`, Tablo/Grafik: ızgara/tablo, Akademik/Çeviri: belge/satırlar, Serbest Soru-Cevap: konuşma/yıldız) ve bunları yumuşak renkli küçük bir yuvarlatılmış rozet (`32×32px`) içine yerleştir.
   - Seçili (`Varsayılan`) kartta `1.5px #3B82F6` kenarlık, üst kenarda hafif mavi parlama (linear gradient glow) ve belirgin ama zarif `Varsayılan` rozeti kullan; diğer kartlarda `1px #1E232D` (hover'da `#2E3748` + hafif yüzey aydınlanması).
   - Minimum pencere boyutunda (`1000×680` ve üzeri) metin/buton kırpılması ve gereksiz yatay kaydırma çubuğu oluşmamasını sağla.

4. Doğrulama ve `PROMPTS.md`:
   - `dotnet build ScreenClipboardAssistant.sln` (0 hata) ve `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build` çalıştır.
   - `ScreenClipboardAssistant.csproj` içinde `PackageReference` olmadığını doğrula.
   - `PROMPTS.md` sonuna güncel tarihle bu adımı ve promptun birebir tam hâlini ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden `UI/`, `Forms/MainControlForm.cs` ve `PROMPTS.md` güncellendi.

#### Çıktı Özeti
- **Sol Kenar Çubuğu (`240px`) + Sağ Çalışma Alanı (`Forms/MainControlForm.cs`, `UI/SidebarNavButton.cs`):** `Kontrol Paneli` sekmesi web istemcisiyle birebir uyumlu 2 sütunlu düzene geçirildi (`#090B10` sidebar + `1px` ayırıcı; üstte logo/durum/model, ortada `Genel Bakış` / `Prompt Şablonları` / `Sesli Komutlar` dikey navigasyonu, altta canlı `Hızlı Özet` kartı + `Simgeyi Gizle` / `Ayarlar` butonları; sağda ince başlık çubuğu + `TR/EN` + `Koyu/Açık` tema ve şeffaf taşıyıcılı çalışma alanı).
- **Görünür Dot-Grid & Köşe Işıması (`UI/UiTheme.cs`):** `DrawDashboardAtmosphere` koyu temada `alpha 24` `24px` dot-grid, sol üst yumuşak mavi (`alpha 26`) ve sağ alt kehribar-mavi radyal ışıma ile görünür hâle getirildi; tüm görünüm taşıyıcıları `BackColor = Color.Transparent` olarak bağlandı.
- **Vektör Mod İkonları & Seçili Kart Glow (`UI/ModeIconBadge.cs`, `UI/UiTheme.cs`, `Forms/MainControlForm.cs`):** 4 analiz modu kartının sol üstüne `32×32px` yuvarlatılmış rozet içinde `20×20px` saf GDI+ vektör ikonlar (`</>`, tablo ızgarası, belge satırları, konuşma balonu/parıltı) eklendi; seçili kartta `1.5px #3B82F6` kenarlık ve üst mavi linear gradient glow güçlendirildi; minimum boyut `1000×680` olarak ayarlandı.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` **6/6 proje, 0 uyarı / 0 hata**; `dotnet test` **96/96 geçti**; `ScreenClipboardAssistant.csproj` içinde `PackageReference` **0**.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.

---

### 2027-01-01 — Faz 3L — Sesli Komutlar Kırpılma Düzeltmesi, `Bulut & Web` Paneli ve v3.0.0 Hakkında Yenilikleri

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 WinForms masaüstü uygulamasında `Sesli Komutlar` kartındaki yerleşim kırpılmasını düzelt, `Bulut & Web` erişimini ana arayüzde görünür yap ve `Hakkında` bölümünü v3.0.0 yenilikleriyle güncelle.
Kritik Sınırlar:
- YALNIZCA WinForms dosyaları (`UI/`, `Forms/`), gerekiyorsa `Services/LocalizationService.cs` / `Services/AppSystemInfoService.cs` ve `PROMPTS.md` güncellenecek; `src/`, `web/`, `tests/` ve `ScreenClipboardAssistant.csproj` dosyalarına DOKUNMA.
- `ScreenClipboardAssistant.csproj` dosyasına KESİNLİKLE yeni NuGet (`PackageReference`) ekleme; yeni ikonlar saf GDI+ (`GraphicsPath`, `Pen`) ile çizilecek.
- Mevcut tüm işlevleri, TR/EN yerelleştirmeyi ve koyu/açık tema desteğini koru. Gerçek olmayan e-posta/link uydurma.

Yapılacaklar:

1. `Sesli Komutlar` (ve `Prompt Şablonları`) Kırpılma Düzeltmesi (`Forms/MainControlForm.cs`):
   - `Sesli Komutlar ve Akıllı Dosya Bulucu` kartında alt satıra taşan örnek komut chip'inin (`"Projeler klasörünü aç"`) alttan kesilmesini gider: kartın ve içindeki `FlowLayoutPanel` / `TableLayoutPanel` yapısının sabit yüksekliğini kaldırıp genişliğe göre dinamik büyüyen (`AutoSize = true`, `AutoSizeMode = GrowAndShrink`, resize olduğunda `MaximumSize` / genişlik güncellemesiyle) yapıya geçir.
   - Aynı kartın üst satırındaki açıklama metninin (`Konuşarak son Excel/geçmiş kayıtlarını açın...`) `Mikrofonla Dene` butonunun önünde kesilmesini gider: metin alanının alt satıra sarmasını (`AutoSize` + uygun `MaximumSize` / `Dock = Fill`) sağla veya butonları/açıklamayı çakışmayacak şekilde hizala.
   - `Prompt Şablonları` kartında da çok sayıda şablon eklendiğinde aynı kırpılmanın yaşanmadığından emin ol.

2. `Bulut & Web` Paneli ve Görünürlük (`Forms/MainControlForm.cs`, `Services/LocalizationService.cs`):
   - Sol kenar çubuğuna (`Sesli Komutlar` altına) 4. navigasyon öğesi olarak saf GDI+ bulut/küre ikonlu **`Bulut & Web`** (EN: `Cloud & Web`) butonunu ekle.
   - Sağ ana alanda açılan `Bulut & Web` görünümünde mevcut kart tasarımına uyumlu iki sade kart göster (TR/EN):
     1. **Web İstemcisi:** Kayıtlara tarayıcıdan erişim ve otomatik gizlilik maskelemesi hakkında 1–2 cümlelik kısa açıklama + **`Web İstemcisini Aç`** birincil butonu (`https://screenclipboardassistant.vercel.app` adresini `UseShellExecute = true` ile açar).
     2. **Bulut Senkronizasyonu:** Mevcut bulut/ayar servisinden okunan sunucu adresi ve bağlantı/oturum durumu (`Bağlı` / `Yapılandırılmadı`), mevcut gönderim işlevini çağıran **`Son Kaydı Buluta Gönder`** butonu ve **`Bulut Ayarlarını Yönet`** ikincil butonu (`SettingsDialog` içindeki Bulut Hesabı bölümünü açar).
   - Sol alttaki **`Hızlı Özet`** kartına 1 satırlık **`Bulut`** durumu (`Bağlı` / `Kapalı` veya `Yok`) ekle; tıklandığında kullanıcıyı doğrudan `Bulut & Web` görünümüne geçirsin.

3. `Hakkında` Bölümünü v3.0.0 ve Yeniliklerle Güncelle (`Forms/SettingsDialog.cs`, `Services/LocalizationService.cs`, `Services/AppSystemInfoService.cs`):
   - Mevcut `Hakkında` (About) sekmesini/alanını `v3.0.0` sürümüne ve canlı web istemcisi (`https://screenclipboardassistant.vercel.app`) bağlantısına göre güncelle (mevcut doğrulanmış geliştirici ve GitHub depo bilgilerini koru).
   - Aynı alana sade, okunaklı ve TR/EN destekli bir **`v2 → v3 Yenilikler`** (EN: `What's New in v3.0`) bölümü ekle (yalnızca gerçekten uygulanan özellikleri listele):
     - Full-stack Bulut & Web İstemcisi entegrasyonu (.NET 9 API, PostgreSQL ve Vercel Web)
     - `PrivacyGuard` otomatik gizlilik maskelemesi (IBAN, telefon, e-posta, API anahtarı)
     - DPAPI ve JWT tabanlı güvenli masaüstü–bulut senkronizasyonu
     - Web ile uyumlu yeni Obsidian koyu / yüksek kontrastlı açık tema ve sol kenar çubuğu düzeni
     - Analiz modu kartları için saf GDI+ vektör ikonlar ve yenilenen şablon/sesli komut bileşenleri
     - Genişletilmiş TR/EN dil desteği ve geliştirilmiş arayüz bütünlüğü
   - İçeriğin `SettingsDialog` penceresinde taşmadan (gerekirse dikey kaydırma ile) temiz görünmesini sağla.

4. Doğrulama ve `PROMPTS.md`:
   - `dotnet build ScreenClipboardAssistant.sln` (0 hata) ve `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build` çalıştır.
   - `ScreenClipboardAssistant.csproj` içinde `PackageReference` olmadığını doğrula.
   - `PROMPTS.md` sonuna güncel tarihle bu adımı ve promptun birebir tam hâlini ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden uygulandı ve doğrulandı.

#### Çıktı Özeti
- **`Sesli Komutlar` & `Prompt Şablonları` Kırpılma Düzeltmesi (`Forms/MainControlForm.cs`):** Başlık ve açıklama üst satıra tam genişlikte, aksiyon butonları alt satıra taşındı; `_voiceExamplesFlow` ve `_templatesFlow` için `UpdateResponsiveWrapWidths()` içinde dinamik `MaximumSize` genişliği bağlanarak çok satırlı chip'lerin alttan kesilmesi giderildi.
- **`Bulut & Web` Paneli (`UI/SidebarNavButton.cs`, `Forms/MainControlForm.cs`, `Services/LocalizationService.cs`):** Sol kenar çubuğuna saf GDI+ küre ikonlu 4. öğe (`Bulut & Web` / `Cloud & Web`), sağ alana **Web İstemcisi** (`https://screenclipboardassistant.vercel.app`) + **Bulut Senkronizasyonu** (sunucu, oturum rozeti, `Son Kaydı Buluta Gönder`, `Bulut Ayarlarını Yönet`) kartları ve sol alt `Hızlı Özet` kartına tıklanabilir `Bulut` durum satırı eklendi.
- **`Hakkında` Bölümü v3.0.0 Yenilikleri (`Services/LocalizationService.cs`):** `v2 → v3 Yenilikler` / `What's New in v3.0` başlığı altında 6+1 gerçek v3.0.0 yeniliği TR/EN olarak güncellendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` **6/6 proje, 0 uyarı / 0 hata**; `dotnet test` **96/96 geçti**; `ScreenClipboardAssistant.csproj` içinde `PackageReference` **0**.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.

---

### 2027-01-01 — Faz 3M — WinForms Kaydırma Çiftlenme/İz (Scroll Smearing) Düzeltmesi ve Atmosfer Önbellekleme

#### Kritik Promptlar
```text
ScreenClipboardAssistant WinForms uygulamasında `Genel Bakış` sayfasını aşağı/yukarı kaydırırken `Son Analiz Geçmişi` kartında oluşan anlık çiftlenme/iz bırakma (scroll smearing/ghosting) sorununu gider.
Kritik Sınırlar:
- YALNIZCA `UI/`, `Forms/` ve `PROMPTS.md` güncellenecek; `src/`, `web/`, `tests/` ve `ScreenClipboardAssistant.csproj` dosyalarına DOKUNMA.
- Yeni NuGet (`PackageReference`) ekleme; `CursorTrailManager`, dot-grid/ışıma, açık/koyu tema ve mevcut tüm işlevleri koru.

Yapılacaklar:

1. Kaydırma Panelinde Tam Yeniden Çizim (`DashboardScrollPanel` / `Forms/MainControlForm.cs`):
   - `OnScroll` ve `OnMouseWheel` (gerekirse `WndProc` içinde `WM_VSCROLL` / `WM_MOUSEWHEEL`) sırasında `ScrollWindowEx` kaynaklı piksel izini önlemek için kaydırma tamamlandığında `Invalidate(true)` ve `Update()` çağırarak görünür alanı temiz biçimde yeniden çizdir.
   - `TableLayoutPanel` ve geçmiş kartı içindeki tüm taşıyıcı paneller ile geçmiş tablosunda (`DataGridView` / `ListView`) `DoubleBuffered = true` (gerekirse reflection veya alt sınıf ile) etkinleştir.

2. Arka Plan Atmosferini Önbellekle (`UI/UiTheme.cs` / `DashboardScrollPanel`):
   - Kaydırma sırasında her karede dot-grid ve radyal ışıma yeniden hesaplanıp kasma yapmaması için `DrawDashboardAtmosphere` çizimini panelin istemci boyutuna uygun bir `Bitmap` içinde önbellekle; yalnızca boyut değiştiğinde (`Resize`) veya tema değiştiğinde yeniden üret ve `Dispose` ile temizle.
   - `Son Analiz Geçmişi` kartının içindeki opak olması gereken panellerin `BackColor` değerini `Color.Transparent` yerine doğrudan kart yüzey rengi (`UiTheme` kart arka planı) olarak tut.

3. Doğrulama ve `PROMPTS.md`:
   - `dotnet build ScreenClipboardAssistant.sln` (0 hata) ve `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build` çalıştır.
   - `PROMPTS.md` sonuna güncel tarihle bu adımı ve promptun birebir tam hâlini ekle.
```

#### Kullanılan Slash Command'lar
- Bu fazda slash command kullanılmadı; doğrudan oturum üzerinden `Forms/MainControlForm.cs` ve `PROMPTS.md` güncellendi.

#### Çıktı Özeti
- **`DashboardScrollPanel` Önbellekli Atmosfer & Temiz Kaydırma (`Forms/MainControlForm.cs`):** `DrawDashboardAtmosphere` çizimi panel istemci boyutuna uygun `Bitmap` (`Format32bppPArgb`) içinde önbelleklendi (yalnızca boyut veya tema değişiminde yeniden üretilir ve `Dispose` ile serbest bırakılır). `OnScroll`, `OnMouseWheel` ve `WndProc` (`WM_VSCROLL`/`WM_HSCROLL`/`WM_MOUSEWHEEL`) sonrasında `Invalidate(true)` + `Update()` ile `ScrollWindowEx` piksel izi giderildi.
- **`Son Analiz Geçmişi` Kartı `DoubleBuffered` & Opak Yüzey:** `card`, `layout`, `header`, `gridFrame` (`UiTheme.MarkCardBg`) ve `_historyGrid` (`DataGridView`) üzerinde `CursorTrailManager.EnableDoubleBuffering` ile `DoubleBuffered = true` etkinleştirildi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` **6/6 proje, 0 uyarı / 0 hata**; `dotnet test` **96/96 geçti**.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.

---

### 2027-01-01 — Faz 4: WinForms Masaüstü Tema Eşitleme (Obsidian/Web Parity) ve GDI+ Cilası

#### Kritik Promptlar
```text
Mevcut canlı ScreenClipboardAssistant WinForms masaüstü uygulamasının koyu/açık tema tasarım dilini, canlı web istemcisindeki (`web/styles.css`) keskin, derin ve minimalist tasarımla eşitle. Her ajan (tasarımcı/mimar/geliştirici/inceleyici) kendi adımını tamamladığında ne yaptığını kısa ve net bir şekilde raporlasın.

Integrity mode: demo
The team must NOT: Çekirdek işlevsellik için hazır kütüphane veya çerçeve kullanmak

Referans tasarım: `web/styles.css`

## Requirements

### R1. Renk Paletinin Web ile Eşitlenmesi ve Açık Tema Hiyerarşisi
`web/styles.css` içindeki koyu tema renk değişkenleri ve WinForms'taki mevcut tema/renk yöneticisi (`ThemeManager` vb.) incelenerek soluk lacivert/gri (`slate`) tonlar terk edilir ve derin obsidian / saf siyah palete geçilir:
- Ana arka plan: `#050608` – `#07080B`
- Kart/panel yüzeyi: `#0D0F14` – `#101319`
- Üst çubuk / sekme şeridi: `#080A0E`
- İnce kenarlıklar (hairline): `#1E232D` (hover/aktif: `#2E3748`)
- Birincil vurgu (mavi): `#2563EB` / `#3B82F6`
- İkincil metinler: `#8B95A5` – `#9CA3AF`; ana başlıklar: net beyaz (`#F3F4F6`).
Açık temada da benzer şekilde temiz, keskin kontrastlı ve modern bir yüzey hiyerarşisi sağlanır. Tema paleti değişiklikleri paylaşılan tema yöneticisi üzerinden tüm WinForms formlarına yansıtılır; aşağıdaki özel görsel cila öğeleri ana kontrol paneline uygulanır.

### R2. Arka Plan Atmosferi ve Derinlik (Flicker Olmadan)
Ana kontrol paneli (Dashboard) arka planının `OnPaint` çizimine (`DoubleBuffered = true` kullanarak) web'deki gibi çok düşük opaklıklı, göz yormayan bir nokta ızgarası (dot-grid) ve sol üstte çok soluk mavi / sağ altta çok soluk kehribar-mavi radyal kenar ışıması eklenir; metin okunabilirliği bozulmaz ve flicker oluşmaz.

### R3. Ana Panel Buton, Kart, Chip ve CursorTrailManager Cilası
- İkincil butonlar (`Dosya Seç`, `Pano İçeriğini Analiz Et`, `Simgeyi Gizle`, `Koyu`, `Ayarlar`, `+ Şablon Ekle`, `Klasör Kısayolları`): kalın mat gri dolgu yerine koyu yüzey (`#12161F`), ince `1px` net kenarlık (`#242B38`), daha keskin/zarif `8px` köşe yuvarlatma ve üzerine gelindiğinde kenarlık + hafif yüzey aydınlanması uygulanır.
- Analiz modu kartları: yüzeyler `#0D0F14` yapılır, `1px` keskin kenarlık ve hafif hover geçişi eklenir; seçili (`Varsayılan`) kartta `#3B82F6` ince kenarlık ve çok hafif iç/üst parlama (glow) kullanılır; kart altındaki `Çıktı: ...` metinlerinin rengi rafine ve tutarlı tutulur.
- Özel Prompt Şablonları & Sesli Komut chip'leri: yanlarındaki sert kırmızı `×` kutuları kaldırılıp chip'in kendi içinde, normalde soluk gri, üzerine gelindiğinde yumuşak kırmızıya dönen zarif kapatma düğmelerine dönüştürülür.
- Mevcut `CursorTrailManager`: yeni derin siyah arka planda ışıltının temiz ve akıcı görünmesi sağlanır (gerekirse opaklık çok hafif ince ayarlanır).

### R4. Kritik Sınırlar ve Mevcut İşlevlerin Korunması
- YALNIZCA WinForms arayüz/tema dosyaları (`UI/`, `Forms/`, tema/renk yöneticisi vb.) ve `PROMPTS.md` güncellenir; backend (`src/`), `web/` ve `web/config.js` dosyalarına DOKUNULMAZ.
- `ScreenClipboardAssistant.csproj` dosyasına KESİNLİKLE yeni NuGet paketi (`PackageReference`) eklenmez; tüm görsel iyileştirmeler saf .NET / GDI+ ile yapılır.
- Mevcut tüm işlevler (sekme yapısı, OCR/ekran yakalama, bulut senkronizasyonu, DPAPI, `CursorTrailManager`, TR/EN yerelleştirme) ve mevcut açık tema desteği korunur.

### R5. PROMPTS.md Güncellemesi
`PROMPTS.md` dosyasının sonuna güncel tarihle bu adım ve promptun birebir tam hâli eklenir.

## Verification Resources
- Referans stil dosyası: `web/styles.css`
- Test projesi: `tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj`

## Acceptance Criteria

### Derleme, Test ve Sınır Kontrolleri
- [ ] `dotnet build ScreenClipboardAssistant.sln` komutu 0 hata ile tamamlanır.
- [ ] `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build` komutu tüm testleri başarıyla geçer.
- [ ] `ScreenClipboardAssistant.csproj` dosyasında hiçbir `PackageReference` yer almaz.
- [ ] `src/`, `web/` ve `web/config.js` dosyalarında hiçbir değişiklik yapılmaz (`git diff` ile doğrulanır).
- [ ] `PROMPTS.md` sonuna güncel tarihle bu adım ve promptun birebir tam hâli eklenmiş olur.

### Bağımsız İnceleyici Görsel & GDI+ Rubric Denetimi
- [ ] Koyu tema token'ları `web/styles.css` ile eşleşir: ana arka plan `#050608`–`#07080B`, kart/panel `#0D0F14`–`#101319`, üst çubuk/sekme `#080A0E`, kenarlıklar `#1E232D` (hover/aktif `#2E3748`), birincil vurgu `#2563EB`/`#3B82F6`, ikincil metin `#8B95A5`–`#9CA3AF`, başlık `#F3F4F6`; paylaşılan tema yöneticisi üzerinden tüm WinForms formlarına yansıtılır.
- [ ] Açık tema desteği korunur ve açık temada yüksek kontrastlı, temiz yüzey hiyerarşisi sağlanır; mevcut TR/EN yerelleştirme ve sekme/OCR/bulut/DPAPI işlevleri bozulmaz.
- [ ] Ana kontrol panelinde `DoubleBuffered = true` ayarlıdır ve `OnPaint` içinde düşük opaklıklı dot-grid ile sol üst soluk mavi / sağ alt soluk kehribar-mavi radyal kenar ışıması yer alır.
- [ ] Belirtilen ikincil butonlar `#12161F` dolgu, `1px` `#242B38` kenarlık, `8px` köşe yuvarlatma ve hover'da kenarlık/yüzey aydınlanması kullanır; analiz modu kartları `#0D0F14` yüzey, `1px` kenarlık, hover geçişi, seçili kartta `#3B82F6` kenarlık + hafif glow ve rafine `Çıktı: ...` metin rengi içerir.
- [ ] Özel Prompt Şablonları ve Sesli Komut chip'lerinde ayrı sert kırmızı `×` kutusu yoktur; chip içinde normalde soluk gri, hover'da yumuşak kırmızıya dönen kapatma düğmesi bulunur.
- [ ] `CursorTrailManager` derin siyah arka plana uygun opaklık/akıcılıkta çalışır ve GDI+ kaynakları sızıntı bırakmadan yönetilir (`IDisposable`).
```

#### Kullanılan Slash Command'lar
- `/teamwork` — Çoklu uzman ajan orkestrasyonu ile Milestone 1 (`UI/` paylaşılan tema tokenları, GDI+ atmosfer çizicisi, özel kontroller ve `CursorTrailManager`) ve Milestone 2 (`Forms/` ana kontrol paneli, ikincil formlar ve `PROMPTS.md`) ayrık dosya sahipliğiyle uygulandı.

#### Çıktı Özeti
- **Tema Paleti (`UI/UiTheme.cs`, `UI/*.cs`, `Forms/*.cs`):** `web/styles.css` ile uyumlu derin obsidian koyu palet (`#07080B` arka plan, `#080A0E` sekme şeridi, `#0D0F14` kart yüzeyi, `#131720` hover, `#1E232D` / `#2E3748` kenarlıklar, `#3B82F6` / `#2563EB` birincil vurgu, `#F3F4F6` / `#9CA3AF` / `#8B95A5` metinler) ve yüksek kontrastlı açık tema hiyerarşisi uygulandı; tüm ikincil form ve özel kontrollerdeki eski slate hexleri temizlendi.
- **Dashboard Atmosferi ve Flicker Önleme (`UI/UiTheme.cs`, `Forms/MainControlForm.cs`):** `MainControlForm` (`DoubleBuffered = true` + `OnPaint`) ve `DashboardScrollPanel` üzerinde `UiTheme.DrawDashboardAtmosphere` ile 24px düşük opaklıklı dot-grid ve sol üst soluk mavi / sağ alt soluk kehribar-mavi radyal kenar ışıması çizildi; kaydırma izi/titremesi olmaması için `AutoScrollPosition` değişimlerinde saydam ara kaplar ve `WS_CLIPCHILDREN` korumalı `RoundedCardPanel` kartları `invalidateChildren: false` ile yenilendi.
- **Kontroller, Kartlar ve Chip'ler (`UI/RoundedButton.cs`, `UI/ThemeSelectorButton.cs`, `UI/FlagIconRenderer.cs`, `UI/ClosableChipButton.cs`, `Forms/MainControlForm.cs`):** Tüm ikincil butonlar `#12161F` dolgu, `1px` `#242B38` kenarlık ve `8px` köşe yuvarlatmaya güncellendi; analiz modu kartlarında `#0D0F14` yüzey, hover geçişi, seçili kartta `#3B82F6` kenarlık + üst iç parlama ve tutarlı `Çıktı:` metin rengi sağlandı; özel şablon ve aktif şablon chip'lerindeki ayrı kırmızı `×` kutuları kaldırılıp tümleşik `ClosableChipButton` (normalde soluk gri, hover'da yumuşak kırmızı `×`) kullanıldı.
- **`CursorTrailManager` Cilası (`UI/CursorTrailManager.cs`):** `IDisposable` yaşam döngüsü, `Application.ApplicationExit` temizliği, `ThemeSelectorButton` ve `ClosableChipButton` hariç tutma ve derin siyah/açık arka planlara uygun düşük opaklık ayarları uygulandı.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` (0 uyarı / 0 hata), `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build` (96/96 geçti) ve sınır kontrolleri doğrulandı.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.

---

### [2027-01-01] — v3.0.0 Teslim Öncesi Uçtan Uca Denetim, Swagger Production, ER Diyagramı ve Dokümantasyon Tamamlama

#### Kritik Promptlar
```text
ScreenClipboardAssistant v3.0.0 deposunu aşağıdaki ders ödevi yönergesine göre uçtan uca denetle ve eksik olan tüm dosya, belge, şablon ve yapılandırmaları doğrudan tamamla. Çalışan özellikleri (WinForms, Web, API) bozma; yalnızca eksikleri gider.

ÖNEMLİ — ARA ONAY İÇİN DURMA VE /teamwork BAŞLATMA:
Doğrudan denetle, eksikleri uygula, derle/test et ve sonunda net bir "Tamamlandı / Kullanıcının Manuel Yapması Gerekenler" raporu ver.

Kritik Sınırlar:
- `web/config.js` içindeki canlı API adresini bozma.
- `ScreenClipboardAssistant.csproj` dosyasına KESİNLİKLE yeni NuGet paketi (`PackageReference`) ekleme.
- `web/` içinde `innerHTML`, `outerHTML`, `document.write` veya `eval(` KULLANMA.
- Koda veya dokümanlara gerçek şifre, API anahtarı veya canlı veritabanı bağlantı dizesi YAZMA; varsa temizle ve yalnızca şablon (`appsettings.example.json` / `.env.example`) kullan.

Denetlenecek ve Tamamlanacaklar:

1. Proje Standartları ve Güvenlik:
   - Mimari (Clean / N-Tier, Repository/Generic Repository, DI), DTO kullanımı, giriş doğrulama, Global Exception Handling, Code-First Migrations ve Seed Data (en az 1 Admin, 1 User + demo kayıtlar) durumunu hızlıca doğrula; eksik veya kırık bir yer varsa raporla/düzelt.
   - API projesinde Swagger/OpenAPI'nin canlı ortamda (Production / Render) erişilebilir olduğunu kontrol et (yalnızca `IsDevelopment()` içinde kalmışsa Production'da da açılmasını sağla ki canlı Swagger linki çalışsın).
   - Yerel ayarlar için `appsettings.example.json` (ve gerekiyorsa `.env.example`) şablonunun mevcut ve eksiksiz olduğunu doğrula.
   - Tüm depoda unutulmuş gerçek API anahtarı, JWT secret veya connection string taraması yap.

2. Ajan, Skill ve Rule Standartları:
   - Kök dizinde `AGENTS.md` (1 adet) bulunduğunu doğrula; yoksa oluştur. İçinde mimari özet, derleme/çalıştırma komutları ve çoklu ajan orkestrasyon işleyişi yer alsın.
   - `.agents/` yapısını kontrol et:
     - En az **1 yönetici (orkestratör) + 3 uzman ajan** (mümkünse biri salt okunur inceleyici).
     - En az **5 Skill (`SKILL.md`)**.
     - En az **5 Rule (`.md`)**.
   - Her ajan ve skill dosyasının en üstündeki YAML başlık bloğunda (`---`) en az `name` ve `description` alanlarının bulunduğunu doğrula; eksik dosya veya eksik YAML varsa projeye özgü özgün isimlerle tamamla.

3. `README.md`, `docs/`, `assets/` ve Hijyen:
   - Kök dizinde **MIT `LICENSE`** dosyası yoksa oluştur.
   - `.gitignore` dosyasının `bin/`, `obj/`, `.vs/`, `node_modules/`, `*.db`, `*.sqlite` ve geçici dosyaları kapsadığını doğrula.
   - `assets/` ve `docs/` klasörlerini oluştur/düzenle. `docs/er-diagram.md` içine mevcut EF Core entity'lerine dayalı temiz bir **Mermaid ER diyagramı** ekle.
   - `README.md` dosyasını baştan sona güncelle:
     - **En üstte (ilk satırlarda):** Tıklanabilir **Canlı Demo (Frontend)** (`https://screenclipboardassistant.vercel.app`) ve **Canlı API / Swagger** (`web/config.js` içindeki Render URL'si + `/swagger`) bağlantıları yer alsın.
     - Proje özeti, temel özellikler (v3.0.0 yenilikleri dahil), mimari açıklama ve `docs/er-diagram.md` bağlantısı/diyagramı.
     - Kullanılan teknolojiler ve AI araçları.
     - Yerel kurulum ve çalıştırma adımları (API, Web, WinForms + `appsettings.example.json` notu).
     - Masaüstü (Web + WinForms) ve mobil ekran görüntüleri için `assets/` altını gösteren yer tutucu başlıklar (mevcut görseller varsa onları bağla).
     - 60–90 saniyelik demo video bağlantısı için belirgin bir yer tutucu (`[Demo Videosu Eklenecek - YouTube Liste Dışı / Google Drive]`).
     - 2–3 cümlelik sade, dürüst **Yapay Zeka Kullanım Beyanı**.

4. `PROMPTS.md` Denetimi:
   - Dosyada en az 3–5 kritik promptun birebir metni, çıktı özetleri ve manuel müdahaleler/düzeltmeler bulunduğunu doğrula.
   - Kullanılan **en az 3 farklı Antigravity slash command** (`/plan`, `/teamwork`, `/agent`, `/btw` vb. — gerçekten kullanılanlar) açıkça listelenmiş olsun; dağınıksa en üste kısa bir "Kullanılan Slash Komutları ve Manuel Müdahaleler Özeti" tablosu/bölümü ekle.
   - Dosyanın sonuna güncel tarihle bu denetim adımını ve gönderdiğim promptun birebir tam hâlini ekle.

5. Doğrulama:
   - `dotnet build ScreenClipboardAssistant.sln` (0 hata) ve `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build` çalıştır.
   - `ScreenClipboardAssistant.csproj` içinde `PackageReference` olmadığını doğrula.
   - Son raporda: hangi maddelerin tamamlandığını, hangi 3–4 şeyin benim tarafımdan (ekran görüntüsü, video, canlı Swagger testi, Teams `.txt`) yapılması gerektiğini madde madde özetle.
```

#### Kullanılan Slash Command'lar
- Doğrudan oturum (önceden onaylı teslim denetimi ve eksik tamamlama; `/teamwork` başlatılmadı).

#### Çıktı Özeti
- **Swagger Production Desteği (`src/ScreenClipboardAssistant.Api/Program.cs`, `appsettings.json`, `appsettings.example.json`):** `Swagger:Enabled` ayarı varsayılan `true` (`GetValue<bool?>("Swagger:Enabled") ?? true`) olacak şekilde güncellendi; böylece Render Production ortamında `/swagger` ucu doğrudan erişilebilir hâle gelirken testlerdeki `false` geçersiz kılması korundu.
- **Şablon ve Gizli Bilgi Hijyeni (`.env.example`):** Kök dizine yalnızca yer tutucular içeren `.env.example` eklendi; `src/`, `Services/`, `Forms/` ve `web/` genelinde gerçek şifre, API anahtarı veya bağlantı dizesi sızıntısı olmadığı doğrulandı.
- **Ajan/Skill/Rule & Lisans Denetimi:** Kök `AGENTS.md`, `LICENSE` (MIT), `.gitignore`, 5 ajan (1 yönetici + 4 uzman, 1 salt okunur), 7 `SKILL.md` ve 5 kural `.md` dosyasının tamamının YAML `name` + `description` başlıklarıyla eksiksiz olduğu doğrulandı.
- **ER Diyagramı ve Dokümantasyon (`docs/er-diagram.md`, `README.md`, `PROMPTS.md`):** EF Core varlıklarına dayalı Mermaid ER diyagramı oluşturuldu; `README.md` en üstte canlı Vercel/Render Swagger bağlantıları, demo video yer tutucusu, `assets/` ekran görüntüsü yer tutucuları, kurulum adımları ve Yapay Zeka Kullanım Beyanı ile güncellendi; `PROMPTS.md` başına Slash Komutları ve Manuel Müdahaleler Özeti eklendi.
- **Doğrulama:** `dotnet build ScreenClipboardAssistant.sln` (0 hata), `dotnet test tests/ScreenClipboardAssistant.Tests/ScreenClipboardAssistant.Tests.csproj --no-build` (96/96 geçti), `ScreenClipboardAssistant.csproj` içinde 0 `PackageReference` ve `web/` içinde 0 XSS riskli desen doğrulandı.

#### Manuel Müdahaleler / Düzeltmeler
- Yok.
