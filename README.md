# Akıllı Ekran ve Pano Asistanı (ScreenClipboardAssistant)

Windows 11 masaüstü ortamı için geliştirilmiş; ekran bölgesi, pano, dosya ve PDF içeriklerini **Google Gemini Multimodal API** ve yerleşik Windows yetenekleriyle anında analiz eden, sıfır harici NuGet bağımlılıklı, hafif bir **.NET 11 WinForms** masaüstü asistanıdır.

---

## Öne Çıkan Özellikler

- **Sekmeli Tek Pencere & Akışlı (SSE) Analiz:** Sabit `Kontrol Paneli` ve 8 adede kadar dinamik analiz sekmesi; Google Gemini `streamGenerateContent` (SSE) akışı, `MINIMAL` thinking modu, ilk veri parçası öncesi geçici `429`/`503` yeniden deneme (`Retry-After` destekli) ve tek tıkla `Yeniden Dene`.
- **Otomatik Gizlilik Kalkanı & OCR Ekran Sansürü:**
  - API anahtarı, token, bağlantı dizesi şifresi, TCKN (mod-10/11), IBAN (mod-97), kredi kartı (Luhn), e-posta ve telefon numaralarını tamamen yerelde, `150 ms` ReDoS korumasıyla algılar ve gönderim öncesi maskeler.
  - Yakalanan ham hassas değerler loglara veya `history.json` dosyasına yazılmaz.
  - Ekran kırpma ekranında yerel `Windows.Media.Ocr` destekli otomatik sansür (`Gizlilik Tara`), önizleme onay şeridi ve manuel blur/işaretleme araçları sunar.
- **Tıkla-Konuş Sesli Komutlar & Akıllı Dosya Bulucu:**
  - Harici kütüphane olmadan `winmm.dll` üzerinden yalnızca bellekte (16 kHz, 16-bit mono PCM WAV) ses kaydı; uyarlanabilir sessizlik algılama (VAD) ve canlı ses seviyesi geri bildirimi.
  - `Seç ve Söyle` ile ekran bölgesi seçip tek adımda sesli yönlendirme.
  - Arka plan indeksleyici olmadan geçmiş, son dışa aktarılanlar, kullanıcı **Klasör Kısayolları** ve bilinen klasörlerde hızlı dosya/klasör bulma; 16 çalıştırılabilir/betik uzantısı için güvenlik engeli (çalıştırılmaz, klasöründe gösterilir).
- **Kod Bloğu Kartları & Tablo → Excel (`.xlsx`) / CSV:**
  - AI yanıtlarındaki kod blokları koyu/açık tema uyumlu kartlarda hafif sözdizimi renklendirmesi ve tek tıkla kopyalama butonuyla gösterilir.
  - Tablo/grafik çıktıları düzenlenebilir ızgarada önizlenir; gerçek **`.xlsx`**, UTF-8 BOM **`.csv`**, **`.md`** ve **`.txt`** olarak dışa aktarılır.
- **Çoklu Görsel Sepeti & 50/50 Yan Yana Karşılaştırma:** 4 görsele kadar karşılaştırma sepeti ve senkronize yakınlaştırma/kaydırma destekli 50/50 görsel kıyaslama penceresi.
- **Çevrimdışı Yerel OCR:** İnternet veya API kotası kullanmadan yerleşik `Windows.Media.Ocr` ile metin çıkarma.
- **Windows 11 Entegrasyonu & Modern Arayüz:** Windows 11 sağ tık menüsü, 5 butonlu radyal yüzen masaüstü asistanı, `Koyu` / `Açık` / `Sistemi Takip Et` temaları (koyu kaydırma çubukları dahil), Türkçe / İngilizce (`TR`/`EN`) dil desteği ve boşta `~%0 CPU` tüketimi.

---

## Teknik Mimari Özeti

- **Hedef Çerçeve:** `.NET 11` (`net11.0-windows10.0.19041.0`) · C# · Windows Forms (`PerMonitorV2` DPI)
- **Harici Bağımlılık:** **0 Harici NuGet Paketi**
- **Yerleşik Windows API'leri:**
  - `DPAPI` (`crypt32.dll`): Gemini API anahtarının yerel şifrelenmesi
  - `Windows.Media.Ocr` (WinRT): Çevrimdışı metin çıkarma ve kırpma alanı gizlilik taraması
  - `winmm.dll`: Bellek içi PCM/WAV mikrofon kaydı ve cihaz seçimi
  - `uxtheme.dll` & `dwmapi.dll`: Koyu/açık kaydırma çubukları ve Windows 11 pencere çerçevesi
- **Veri Dayanıklılığı & Bellek:** `history.json` / `settings.json` için atomik `.tmp` + `Flush(true)` + `.bak` kurtarma (`%LocalAppData%\ScreenClipboardAssistant\`), sınırlı SHA-256 küçük resim LRU önbelleği ve erken ekran tamponu salınımı.

---

## Proje Yapısı

```text
ScreenClipboardAssistant/
├── Data/                              # Atomik JSON (.tmp/.bak) ayar ve geçmiş depoları
├── Forms/                             # Kontrol paneli, sekmeli önizleme, kırpma, ayarlar ve diyaloglar
├── Interop/                           # Win32 / winmm.dll ses kaydı, ekran yakalama ve pano yardımcıları
├── Models/                            # Analiz, geçmiş, ayar ve ses komutu veri modelleri
├── Package/                           # Windows paket / bildirim yapılandırması
├── Properties/                        # Uygulama manifest ve derleme özellikleri
├── Services/                          # Gemini SSE, Gizlilik Kalkanı, yerel OCR, sesli komut ve dosya bulucu
├── Shell/                             # Windows 11 sağ tık menüsü kayıt entegrasyonu
├── UI/                                # Tema motoru, Chrome tarzı sekme çubuğu, kod kartları ve özel kontroller
├── Program.cs                         # Uygulama giriş noktası ve tek-örnek IPC yönlendirmesi
├── ScreenClipboardAssistant.csproj    # .NET 11 WinForms proje dosyası (0 harici NuGet)
├── app.ico                            # Uygulama simgesi
├── .gitignore
└── README.md
```

---

## Kurulum ve Çalıştırma

### Gereksinimler
- Windows 10 (19041+) veya Windows 11
- .NET 11 SDK (Windows Desktop)
- Google AI Studio üzerinden alınmış kişisel bir **Gemini API Anahtarı**

### Derleme ve Çalıştırma
```powershell
dotnet build ScreenClipboardAssistant.csproj
dotnet run --project ScreenClipboardAssistant.csproj
```

### API Anahtarı Yapılandırması
Uygulama hiçbir API anahtarı içermez. Kendi anahtarınızı iki yöntemden biriyle tanımlayabilirsiniz:
1. **Uygulama İçi Ayarlar (Önerilen):** `Ayarlar → Yapay Zekâ & API` ekranına anahtarınızı girip kaydedin (Windows DPAPI ile yerelde şifrelenir).
2. **Ortam Değişkeni:** `GEMINI_API_KEY` ortam değişkenini tanımlayın.

---

© 2026 Recep Arda Kahraman — Tüm hakları saklıdır (All Rights Reserved). Bu depo portföy ve inceleme amaçlı paylaşılmıştır; izinsiz ticari kullanım veya yeniden dağıtım yasaktır.
