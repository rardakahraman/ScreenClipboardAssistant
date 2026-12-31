---
name: veritabani-ve-migration
description: "EF Core Code-First Migrations, idempotent Seed Data, kalıcı bulut veritabanı ve yerel WinForms Data/ deposunun geriye dönük uyumluluk kuralları."
version: "3.0"
---

## 1. EF Core Code-First Migrations Kuralları

- **Yalnızca `Infrastructure` Katmanı:** EF Core `DbContext`, entity yapılandırmaları (`IEntityTypeConfiguration<T>`) ve migration dosyaları yalnızca `Infrastructure` projesinde yaşar.
- **Migration Zorunluluğu:** Tüm şema değişiklikleri `dotnet ef migrations add <AnlamliAd>` ile sürüm kontrolüne alınan migration dosyaları üzerinden uygulanır; üretim ortamında `EnsureCreated()` kullanılmaz.
- **Temiz İlişki ve Kısıtlamalar:** String kolonlarda makul `HasMaxLength`, gerekli alanlarda `IsRequired()`, sık sorgulanan alanlarda indeksler (`HasIndex`) ve güvenli `DeleteBehavior` kuralları açıkça tanımlanır.

---

## 2. Seed Data Standartları

- **Idempotent Çalışma:** Başlangıç verisi (Seed Data) servisi uygulama her açıldığında tekrar çalışsa bile çift kayıt oluşturmamalıdır (`AnyAsync` / `RoleExistsAsync` kontrolleri ile).
- **Varsayılan Roller ve Güvenli Başlangıç Hesabı:** `Admin` ve `User` rolleri otomatik oluşturulur. Başlangıç yönetici hesabının parolası koda sabitlenmez; geliştirme veya ilk kurulumda ortam değişkeninden / User Secrets üzerinden okunur.

---

## 3. Kalıcı Bulut Veritabanı ve Yerel Veri Koruması

- **Kalıcı Bulut DB:** Bulut ortamında dosya tabanlı geçici SQLite yerine kalıcı yönetilen veritabanı (örn. PostgreSQL) kullanılır; bağlantı dizesi ortam değişkeninden alınır.
- **Veritabanı Dosyaları Repoya Alınmaz:** Yerel geliştirmede veya testte oluşan `*.db`, `*.sqlite`, `*.sqlite3` dosyaları `.gitignore` ile kaynak kontrolü dışında tutulur.
- **WinForms `Data/` Geriye Dönük Uyumluluğu:** Masaüstü istemcisinin `%LocalAppData%\ScreenClipboardAssistant\` altındaki mevcut atomik JSON (`settings.json`, `history.json`, özel prompt şablonları) yapısı kullanıcı onayı olmadan kırıcı şekilde değiştirilmez.
