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
- `README.md` altındaki eski lisans satırı Faz 1 kapsamı dışında bırakıldı (Faz 2'de `LICENSE` ile senkronize edilecek).
