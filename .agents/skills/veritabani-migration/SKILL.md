---
name: veritabani-migration
description: "ScreenClipboardAssistant v3 Infrastructure katmanında EF Core Code-First Migrations, IEntityTypeConfiguration, idempotent Seed Data (Admin/User rolleri) ve kalıcı bulut veritabanı yönetimi yeteneği."
owner: gelistirici
version: "1.0"
---

## 1. Kapsam ve Katman Sınırı

Bu yetenek, yalnızca v3 Backend `Infrastructure` katmanındaki veritabanı tasarımını ve yaşam döngüsünü yönetir (`.agents/rules/veritabani-ve-migration.md`).

- **İstemcide EF Core Yasak:** WinForms (`ScreenClipboardAssistant.csproj`) ve Web/Mobil istemciler EF Core veya veritabanı sürücüsü içermez; mevcut WinForms `Data/` klasöründeki yerel atomik JSON deposu geriye dönük uyumlulukla korunur.
- **Code-First Migrations Zorunlu:** Tüm şema değişiklikleri EF Core Migrations ile izlenir; üretimde `Database.EnsureCreated()` kullanılmaz.

---

## 2. `DbContext`, Konfigürasyon ve Seed Data Standartları

- **Ayrıştırılmış Konfigürasyon:** Entity eşlemeleri `OnModelCreating` içine yığılmaz; her varlık için `IEntityTypeConfiguration<T>` sınıfları oluşturulup `ApplyConfigurationsFromAssembly(...)` ile yüklenir.
- **Kısıtlamalar ve İndeksler:** Metin kolonlarında açık `HasMaxLength`, zorunlu alanlarda `IsRequired()`, yabancı anahtarlarda net `DeleteBehavior` ve sık sorgulanan alanlarda (`UserId`, `CreatedAtUtc` vb.) indeks tanımlanır.
- **Idempotent Seed Data:**
  - `Admin` ve `User` rolleri yoksa oluşturulur (`RoleManager.RoleExistsAsync`).
  - Başlangıç yönetici hesabı yalnızca ortam değişkeni / User Secrets ile sağlanan güvenli parola üzerinden ve hesap henüz yoksa oluşturulur; koda sabit parola gömülmez.
  - Uygulama her yeniden başladığında Seed Data güvenle tekrar çalışabilmelidir.

---

## 3. Kalıcı Bulut Veritabanı ve Standart Komutlar

- **Kalıcı Bulut DB:** Bulut dağıtımında yönetilen kalıcı veritabanı (örn. PostgreSQL) kullanılır; bağlantı dizesi `ConnectionStrings__DefaultConnection` ortam değişkeninden okunur.
- **Git Temizliği:** Yerel geliştirmede veya testte oluşan `*.db`, `*.sqlite`, `*.sqlite3` dosyaları asla commit edilmez (`.gitignore` ile hariç tutulur).

### Standart EF Core CLI Komutları (Faz 2+ Solution Yapısı İçin)
```powershell
# Yeni migration ekleme
dotnet ef migrations add <MigrationAdi> `
  --project src/ScreenClipboardAssistant.Infrastructure `
  --startup-project src/ScreenClipboardAssistant.Api

# Veritabanını güncelleme
dotnet ef database update `
  --project src/ScreenClipboardAssistant.Infrastructure `
  --startup-project src/ScreenClipboardAssistant.Api

# Son uygulanmamış migration'ı geri alma
dotnet ef migrations remove `
  --project src/ScreenClipboardAssistant.Infrastructure `
  --startup-project src/ScreenClipboardAssistant.Api
```

---

## 4. Migration Öncesi Kontrol Listesi

1. Migration dosyası hem `Up()` hem `Down()` metotlarını temiz ve geri alınabilir şekilde üretiyor mu?
2. Kırıcı şema değişikliği (kolon silme/tip değiştirme) varsa veri kaybı riski ve kullanıcı onayı değerlendirildi mi?
3. Connection string veya Seed Data parolası kaynak koda/appsettings'e gömülmemiş mi?
4. Seed Data birden fazla kez çalıştırıldığında hata veya mükerrer kayıt üretmiyor mu?
