# PROMPTS.md — Yapay Zekâ Destekli Geliştirme ve Prompt Günlüğü

Bu dosya, `ScreenClipboardAssistant` projesinin **v3.0.0** geliştirme sürecinde kullanılan kritik promptları, slash komutlarını, üretilen çıktıları ve yapılan manuel müdahale/düzeltmeleri kayıt altına alır.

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
