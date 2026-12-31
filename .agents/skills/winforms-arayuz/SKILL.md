---
name: winforms-arayuz
description: "Tasarımcı ajanın ScreenClipboardAssistant WinForms ekranlarını (MainControlForm, ResultPopupForm, SettingsDialog, kayan widget), koyu/açık temayı, TR/EN düzenini, Stitch MCP uyarlamalarını ve v3 Web/Mobil istemci arayüz tutarlılığını yönetmesini sağlayan yetenek."
owner: tasarimci
version: "2.0"
---

## 1. Kapsam ve Ekran Envanteri

Birincil çalışma alanın `Forms/` ve `UI/` klasörleri ile v3 Web/Mobil istemci arayüz katmanıdır:

| Bileşen | Odak Alanı | Kritik UX Kuralı |
| :--- | :--- | :--- |
| `MainControlForm` | Ana kontrol paneli ve mod seçimleri | Esnek düzen, kırpılmasız kontroller, anlaşılır durum göstergesi |
| `ResultPopupForm` | SSE akış sonucu, düzenlenebilir tablo önizleme, dışa aktarma tetikleri | Akış sırasında donmayan kaydırma, rahat yatay/dikey tablo görünümü, iptal butonu |
| `SettingsDialog` | Tema, TR/EN dil, API anahtarı / v3 hesap bağlantısı, özel prompt şablonları | Gizli anahtar ve parola alanlarının maskelenmesi, etiket taşması olmaması |
| Kayan Widget / Radyal Menü | Açılıp kapatılabilir ve gizlenebilir masaüstü erişimi | Masaüstünü kapatmayan kompakt boyut, görünür gizleme/kapatma yolu |
| `UI/` Yardımcıları | Merkezi koyu/açık tema, özel GDI+ çizim ve stil sınıfları | Çift tamponlama (`DoubleBuffered`) ve tutarlı renk paleti |
| v3 Web / Mobil Ekranlar | Giriş/Kayıt (JWT), geçmiş ve prompt senkronizasyonu, `Admin`/`User` görünümü | Duyarlı tasarım, tema/dil tutarlılığı, açık yüklenme/hata/yetki durumları |

---

## 2. Tasarım, Stitch MCP ve Regresyon Önleme Kuralları (`.agents/rules/`)

- **Stitch MCP Uyarlaması:** Stitch MCP ile üretilen ekran taslaklarını web CSS alışkanlıklarıyla doğrudan kopyalamak yerine WinForms yerleşim mekanikleriyle (`Anchor`, `Dock`, `TableLayoutPanel`, `FlowLayoutPanel`, `AutoScaleMode` / DPI) uyarla.
- **Kırpılma ve Titreşim (Clipping & Flicker) Önleme:** Düzen kırpılması ve scrollbar/tema geçiş titreşimlerini önlemek için `SuspendLayout()` / `ResumeLayout()`, `DoubleBuffered` ve gerçekçi `MinimumSize` / `Padding` değerleri tanımla.
- **Koyu / Açık Tema Tutarlılığı:** Sabit renk kodlarını form içine dağıtma; merkezi tema yardımcısını kullan ve yeni her buton, etiket, giriş alanı ile tablo hücresinin iki temada da yeterli kontrastta olmasını kontrol et.
- **TR / EN Dil Uyumu:** Ekrana yeni metin eklerken doğrudan sabit metin gömmek yerine mevcut TR/EN dil yapısına bağla; daha uzun Türkçe veya İngilizce ifadelerin butonlardan ve sekmelerden taşmadığını doğrula.
- **Katman ve GDI+ Disiplini:** UI olaylarına ağ/OCR/export/DB iş mantığı yazma; özel çizimde (`OnPaint` vb.) oluşturulan `Pen`, `Brush`, `Font` nesnelerini `using` ile serbest bırak.

---

## 3. Adım Adım Arayüz Uygulama Akışı

1. **Mevcut Ekran İncelemesi:** Değişecek ekranın `Forms/` ve `UI/` (veya v3 istemci) içindeki mevcut bileşenlerini, tema/dil mekanizmasını ve DPI ayarlarını kontrol et.
2. **Yerleşim ve Durum Planı:** Yükleniyor (SSE/OCR/API akışı), boş veri, hata mesajı, yetkisiz erişim ve iptal durumlarını hem koyu hem açık temada ve TR/EN metinlerle planla.
3. **Minimal Uygulama:** Yalnızca görev kapsamındaki form veya ortak `UI/` bileşenini güncelle; `Services/`, `Interop/`, `Shell/`, `Package/` ve Backend katmanlarına dokunma.
4. **Görsel ve Regresyon Kontrolü:** Yeniden boyutlandırma, scrollbar hareketi, tema değiştirme ve kayan widget gizleme/açma adımlarını kontrol listesi olarak `kod-inceleyici.md` denetimine ilet.

---

## 4. Arayüz Planı Şablonu

```markdown
### Arayüz Planı: <Form / Bileşen Adı>

**Dosyalar:** <Forms/ ve UI/ veya v3 istemci dosyaları>
**Düzen ve Flicker Önlemi:** <Anchor/Dock/TableLayoutPanel + DoubleBuffered/SuspendLayout notu>
**Tema ve Dil Kontrolü:** Koyu Tema | Açık Tema | TR Metin | EN Metin
**Durumlar:** Akış/Loading | Boş | Hata | İptal
**Stitch MCP Referansı:** Var (<ekran adı>) / Yok
```
