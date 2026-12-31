---
name: guvenlik-ve-dto
description: "Entity yerine DTO döndürme, sıfır hardcode sır, appsettings.example.json şablonu, ASP.NET Core Identity/JWT, Admin-User rolleri, CORS ve Gizlilik Kalkanı güvenlik kuralları."
version: "3.0"
---

## 1. Kırmızı Çizgiler (DTO ve Veri İzolasyonu)

- **Entity Yerine Yalnızca DTO:** API uç noktaları hiçbir koşulda `Domain` veya EF Core entity sınıflarını doğrudan parametre olarak kabul etmez ve yanıt olarak döndürmez. Tüm veri alışverişi açık Request ve Response DTO'ları üzerinden yapılır (over-posting, döngüsel referans ve hassas alan sızıntısını önlemek için).
- **Kullanıcı Veri İzolasyonu:** Standart `User` rolündeki bir kullanıcı yalnızca kendi kayıtlarını (`UserId` eşleşmesi) okuyabilir, güncelleyebilir veya silebilir; başka kullanıcılara ait kayıtlara erişemez.

---

## 2. Sır Yönetimi ve Yapılandırma Güvenliği

- **Hardcode Kesinlikle Yasak:** Gemini API anahtarı, JWT signing key, veritabanı connection string, SMTP/bulut kimlik bilgileri ve yerel MCP yapılandırma değerleri kaynak koda gömülmez ve loglara yazılmaz.
- **`appsettings.example.json` Zorunluluğu:** Depoda yalnızca yer tutucu (placeholder) değerler içeren `appsettings.example.json` şablonu bulunur. Gerçek connection string ve JWT anahtarları yerel geliştirmede `.NET User Secrets` veya ortam değişkenleriyle, üretimde bulut ortam değişkenleriyle sağlanır.
- **WinForms Yerel Gizlilik:** Masaüstü istemcisinde kullanıcı Gemini API anahtarı Windows DPAPI ile yerelde şifrelenir; Gizlilik Kalkanı tarafından maskelenen ham hassas değerler (TCKN, IBAN, kredi kartı, token) loglara veya geçmiş dosyalarına yazılmaz.
- **Kaynak Kontrolü Temizliği:** `.env`, `*.secret*`, yerel gizli ayar dosyaları, yerel veritabanı dosyaları (`*.db`, `*.sqlite`, `*.sqlite3`) ve yerel MCP yapılandırmaları `.gitignore` ile kaynak kontrolü dışında tutulur.

---

## 3. Kimlik Doğrulama, Roller ve CORS

- **ASP.NET Core Identity + JWT Bearer:** Kullanıcı kaydı, parola hash'leme ve rol yönetimi ASP.NET Core Identity üzerinden yürütülür; oturumlar imzalı JWT Bearer token ile doğrulanır.
- **Admin ve User Rol Ayrımı:** Yetkilendirme `[Authorize]` ve `[Authorize(Roles = "Admin")]` nitelikleriyle açıkça uygulanır. Yönetim uç noktaları (kullanıcı/sistem yönetimi, genel şablonlar vb.) yalnızca `Admin` rolüne açıktır.
- **Sıkı CORS Politikası:** API'de üretim ortamı için `AllowAnyOrigin()` kullanılmaz; yalnızca izin verilen Web/Mobil istemci origin'leri yapılandırmadan okunarak tanımlanır.
