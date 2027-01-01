using ScreenClipboardAssistant.Data;

namespace ScreenClipboardAssistant.Services;

/// <summary>
/// Türkçe ("tr") ve İngilizce ("en") arasında yeniden başlatmaya gerek kalmadan
/// anlık arayüz metin değişimi sağlayan sıfır bağımlılıklı yerelleştirme servisi.
/// </summary>
public static class LocalizationService
{
    public static string CurrentLanguage { get; private set; } = "tr";

    public static bool IsEnglish => CurrentLanguage.Equals("en", StringComparison.OrdinalIgnoreCase);

    public static event Action? LanguageChanged;

    private static readonly Dictionary<string, (string Tr, string En)> Strings = new(StringComparer.Ordinal)
    {
        // App & Header
        ["AppTitle"] = ("Akıllı Ekran ve Pano Asistanı", "Smart Screen & Clipboard Assistant"),
        ["MainWindowTitle"] = ("Ana Kontrol Paneli — Akıllı Ekran ve Pano Asistanı", "Main Control Panel — Smart Screen & Clipboard Assistant"),
        ["MainSubtitle"] = ("Windows 11 Sağ Tık Asistanı", "Windows 11 Context Menu Assistant"),
        ["Win11MenuActive"] = ("Win11 Menü Aktif", "Win11 Menu Active"),
        ["Win11MenuInactive"] = ("Menü Kurulu Değil", "Menu Not Installed"),
        ["HideWidgetShort"] = ("Simgeyi Gizle", "Hide Widget"),
        ["ShowWidgetShort"] = ("Simgeyi Göster", "Show Widget"),
        ["HideWidgetFull"] = ("Yüzen Simgeyi Gizle", "Hide Floating Widget"),
        ["ShowWidgetFull"] = ("Yüzen Simgeyi Göster", "Show Floating Widget"),
        ["HideWidgetRadialTooltip"] = ("Simgeyi Gizle (Sistem tepsisinden tekrar açılabilir)", "Hide Floating Icon (Re-open from system tray)"),
        ["DarkTheme"] = ("🌙 Koyu Tema", "🌙 Dark Theme"),
        ["LightTheme"] = ("☀️ Açık Tema", "☀️ Light Theme"),
        ["SettingsBtn"] = ("⚙️ Ayarlar", "⚙️ Settings"),

        // Quick Actions
        ["QuickLaunchTitle"] = ("Hızlı Başlat", "Quick Launch"),
        ["QuickLaunchSub"] = ("Ekrandan bölge seçin, panodaki metin/görseli veya bir dosyayı anında analiz edin.", "Capture a screen region, analyze clipboard content, or pick a file instantly."),
        ["SelectFile"] = ("Dosya Seç", "Select File"),
        ["AnalyzeClipboard"] = ("Pano İçeriğini Analiz Et", "Analyze Clipboard"),
        ["SelectScreenRegion"] = ("Ekran Bölgesi Seç", "Capture Screen Region"),
        ["OpenControlPanel"] = ("Ana Kontrol Panelini Aç", "Open Control Panel"),
        ["ControlPanelShort"] = ("Kontrol Paneli", "Control Panel"),
        ["BackToPanel"] = ("← Kontrol Paneli", "← Control Panel"),

        // Modes
        ["DefaultModesTitle"] = ("Varsayılan Analiz Modları", "Default Analysis Modes"),
        ["DefaultModesHint"] = ("Varsayılan seçmek için bir karta tıklayın", "Click a card to set the default mode"),
        ["DefaultBadge"] = ("Varsayılan", "Default"),
        ["Mode_Error_Name"] = ("Hata ve Kod Çözümleyici", "Error & Code Debugger"),
        ["Mode_Error_Short"] = ("Hata kodu, yığın izi ve kod çözümlemesi + kopyalanabilir düzeltme", "Stack trace & code diagnostics + copyable fix"),
        ["Mode_Error_Desc"] = ("Hata ekran görüntüsü, panodaki kod veya .cs/.log dosyasındaki yığın izini çözümler.", "Analyzes error screenshots, clipboard code, or .cs/.log stack traces."),
        ["Mode_Error_Out"] = ("Çıktı: Sade Türkçe açıklama + kopyalanabilir düzeltme kodu", "Output: Clear root-cause explanation + copyable code fix"),

        ["Mode_Table_Name"] = ("Tablo ve Grafik Veri Çıkarıcı", "Table & Chart Extractor"),
        ["Mode_Table_Short"] = ("Görsel/metin tablolarını JSON ve biçimlendirilmiş Excel (.xlsx) çıktısına dönüştürür", "Converts visual/text tables to JSON and formatted Excel (.xlsx)"),
        ["Mode_Table_Desc"] = ("Fatura, ders programı veya istatistik görsellerini Structured JSON ile ayrıştırır.", "Parses invoices, schedules, or charts via Structured JSON schema."),
        ["Mode_Table_Out"] = ("Çıktı: Düzenlenebilir önizleme tablosu + gerçek Excel .xlsx", "Output: Editable preview table + native Excel .xlsx"),

        ["Mode_Academic_Name"] = ("Akademik Özet ve Teknik Çeviri", "Academic Summary & Translation"),
        ["Mode_Academic_Short"] = ("Teknik terimleri koruyarak çeviri + maddeler halinde özet", "Context-preserving translation + bullet summary"),
        ["Mode_Academic_Desc"] = ("Yabancı makale veya dokümantasyon kesitlerini teknik terimleri koruyarak özetler.", "Translates and summarizes papers/docs while preserving technical terms."),
        ["Mode_Academic_Out"] = ("Çıktı: Bağlamsal çeviri + maddeli özet notlar", "Output: Contextual translation + bulleted key takeaways"),

        ["Mode_QA_Name"] = ("Serbest Soru-Cevap (Özel İstem)", "Freeform Q&A (Custom Prompt)"),
        ["Mode_QA_Short"] = ("İçerik bağlamında kendi yazdığınız özel soruyu yanıtlar", "Answers any custom question grounded in the captured content"),
        ["Mode_QA_Desc"] = ("Herhangi bir ekran görüntüsü, pano metni veya dosya üzerinde özel soruları yanıtlar.", "Answers custom prompts on any screenshot, clipboard text, or file."),
        ["Mode_QA_Out"] = ("Çıktı: Bağlama özel yapılandırılmış yanıt", "Output: Context-aware structured response"),

        // History
        ["HistoryTitle"] = ("Son Analiz Geçmişi (history.json)", "Recent Analysis History (history.json)"),
        ["HistoryCountSuffix"] = ("kayıt · SHA-256 Önbellek", "records · SHA-256 Cache"),
        ["ColDate"] = ("Tarih", "Date"),
        ["ColMode"] = ("Analiz Modu", "Analysis Mode"),
        ["ColSource"] = ("Kaynak", "Source"),
        ["ColPreview"] = ("Girdi Özeti", "Input Summary"),
        ["ColHash"] = ("SHA-256", "SHA-256"),
        ["OpenSelected"] = ("Seçili Sonucu Aç", "Open Selected"),
        ["Refresh"] = ("Yenile", "Refresh"),
        ["DeleteSelected"] = ("Seçili Kaydı Sil", "Delete Selected"),
        ["ClearHistory"] = ("Tüm Geçmişi Temizle", "Clear All History"),
        ["ClearHistoryConfirm"] = ("Tüm geçmiş ve SHA-256 önbellek kayıtları silinsin mi?", "Delete all history and SHA-256 cache entries?"),
        ["ConfirmTitle"] = ("Onay", "Confirmation"),

        // Tray
        ["TraySnip"] = ("Ekran Bölgesi Analiz Et", "Capture Screen Region"),
        ["TrayClip"] = ("Pano İçeriğini Analiz Et", "Analyze Clipboard"),
        ["TrayFile"] = ("Dosya Seç ve Analiz Et", "Select File & Analyze"),
        ["TrayOpenPanel"] = ("Kontrol Panelini Aç", "Open Control Panel"),
        ["TraySettings"] = ("Ayarlar", "Settings"),
        ["TrayExit"] = ("Çıkış", "Exit"),
        ["TrayMinimizedTitle"] = ("AI Asistan Arka Planda Hazır", "AI Assistant Running in Background"),
        ["TrayMinimizedBody"] = ("Sağ tık menüsü ve yüzen simge için sistem tepsisinde çalışmaya devam ediyor.", "Running in the system tray for context menu and floating widget commands."),

        // ResultPopupForm
        ["PopupWindowTitle"] = ("Oluşturulan İçerik Önizleme — Akıllı Ekran ve Pano Asistanı", "Generated Content Preview — Smart Screen & Clipboard Assistant"),
        ["PopupHeaderTitle"] = ("Oluşturulan İçerik Önizleme", "Generated Content Preview"),
        ["PopupHeaderSubSuffix"] = ("Analiz Çıktısı", "Analysis Output"),
        ["TabCodeText"] = ("Kod / Metin Çıktısı", "Code / Text Output"),
        ["TabTableCsv"] = ("Tablo → CSV Önizleme", "Table → Excel Preview"),
        ["CropBtn"] = ("✂️ Kırp", "✂️ Crop"),
        ["AnalyzeBtn"] = ("Analiz Et", "Analyze"),
        ["CancelBtn"] = ("İptal", "Cancel"),
        ["CustomPromptPlaceholder"] = ("İsteğe bağlı özel soru veya ek analiz talimatı...", "Optional custom question or extra instruction..."),
        ["OutputWaitingTitle"] = ("Analiz Çıktısı", "Analysis Output"),
        ["OutputWaitingSub"] = ("Önizlemeyi kontrol edip 'Analiz Et' düğmesine basın; sonuç bu geniş alanda görüntülenecektir.", "Review the preview and click 'Analyze'; results will appear in this expanded area."),
        ["PreviewReadyBadge"] = ("Önizleme Hazır", "Preview Ready"),
        ["FollowUpLabel"] = ("Takip Sorusu Sor", "Ask a Follow-up Question"),
        ["FollowUpTableLabel"] = ("Tabloyu AI ile Düzenle veya Soru Sor", "Edit Table with AI or Ask a Question"),
        ["FollowUpPlaceholder"] = ("Örn: Bu yapıyı C# .NET 11 sınıf iskeleti olarak özetle veya KDV hesapla...", "e.g., Summarize as C# .NET 11 skeleton or explain step by step..."),
        ["FollowUpTablePlaceholder"] = ("Örn: Cuma 14:00 arasına Seçmeli Ders ekle, boş sütunları sil veya unvanları kısalt...", "e.g., Add Elective Course on Friday 14:00, remove empty columns, or shorten titles..."),
        ["UpdateTableAiBtn"] = ("✨ Tabloyu Güncelle", "✨ Update Table"),
        ["ReplyBtn"] = ("Yanıtla", "Reply"),
        ["ReanalyzeBtn"] = ("Yeniden Analiz", "Re-analyze"),
        ["CopyCodeBtn"] = ("Düzeltme Kodunu Kopyala", "Copy Code Fix"),
        ["CopyAllBtn"] = ("Panoya Kopyala", "Copy to Clipboard"),
        ["CopiedBtn"] = ("Panoya Kopyalandı", "Copied!"),
        ["ExportExcelBtn"] = ("📊 Excel Olarak Kaydet (.xlsx)", "📊 Save as Excel (.xlsx)"),
        ["ExportCsvBtn"] = ("📄 CSV Olarak Kaydet (.csv)", "📄 Save as CSV (.csv)"),
        ["AddRowBtn"] = ("+ Satır Ekle", "+ Add Row"),
        ["DelRowBtn"] = ("- Satır Sil", "- Delete Row"),
        ["AddColBtn"] = ("+ Sütun Ekle", "+ Add Column"),
        ["RenameColBtn"] = ("Başlık Düzenle", "Rename Header"),
        ["ResetTableBtn"] = ("↺ İlk Hâline Sıfırla", "↺ Reset Table"),
        ["TableEditHint"] = ("Çift tık / F2: düzenle · Shift+Enter: alt satır", "Double-click / F2: edit · Shift+Enter: new line"),
        ["FooterReady"] = ("history.json yerel önbellek hazır", "history.json local cache ready"),
        ["StreamingResponse"] = ("Yanıt akıyor...", "Streaming response..."),
        ["StreamingCancelledPartial"] = ("Akış iptal edildi (gelen kısım korundu)", "Stream cancelled (partial response kept)"),

        // Modern Chat UI (ResultPopupForm & ChatConversationPanel)
        ["ChatAssistantName"] = ("Akıllı Ekran Asistanı", "Smart Screen Assistant"),
        ["ChatInputPlaceholder"] = ("Akıllı Ekran Asistanı'na takip sorusu yazın...", "Ask Smart Screen Assistant a follow-up question..."),
        ["ChatSendBtn"] = ("Gönder", "Send"),
        ["ChatCopyReplyBtn"] = ("Yanıtı Kopyala", "Copy Reply"),
        ["ChatSaveReplyBtn"] = ("Kaydet (.md / .txt)", "Save (.md / .txt)"),
        ["ChatCodeCopyBtn"] = ("Kopyala", "Copy"),
        ["ChatCodeCopiedBtn"] = ("✓ Kopyalandı", "✓ Copied"),
        ["ChatEmptyHint"] = ("Önizlemeyi kontrol edip 'Analiz Et' düğmesine basın; Akıllı Ekran Asistanı ile sohbet burada başlayacaktır.", "Review the preview and click 'Analyze'; your chat with Smart Screen Assistant will begin here."),

        // SettingsDialog
        ["SettingsWindowTitle"] = ("Sistem Ayarları — Akıllı Ekran ve Pano Asistanı", "System Settings — Smart Screen & Clipboard Assistant"),
        ["SettingsHeaderTitle"] = ("⚙️ Sistem Ayarları", "⚙️ System Settings"),
        ["SettingsHeaderSub"] = ("Windows 11 sağ tık entegrasyonu, Gemini API anahtarı, başlangıç ve görünüm tercihleri", "Windows 11 context menu, Gemini API key, startup, and appearance preferences"),
        ["CardContextMenuTitle"] = ("Windows 11 Sağ Tık Bağlam Menüsü", "Windows 11 Context Menu"),
        ["AddMenuBtn"] = ("Sağ Tık Menüsüne Ekle", "Add to Context Menu"),
        ["RemoveMenuBtn"] = ("Menü Kaydını Kaldır", "Remove Context Menu"),
        ["CardApiTitle"] = ("Gemini API ve Çıktı Tercihleri", "Gemini API & Output Preferences"),
        ["ApiKeyLabel"] = ("Gemini API Anahtarı", "Gemini API Key"),
        ["ApiKeyHelpTooltip"] = ("Gemini API anahtarı nasıl alınır?", "How to get a Gemini API key?"),
        ["ShowBtn"] = ("Göster", "Show"),
        ["HideBtn"] = ("Gizle", "Hide"),
        ["ApiKeyHint"] = ("Öncelikle GEMINI_API_KEY ortam değişkeninden, yoksa Windows DPAPI şifreli yerel settings.json dosyasından okunur.", "Read first from GEMINI_API_KEY environment variable, otherwise from DPAPI-encrypted local settings.json."),
        ["ModelLabel"] = ("Gemini Model Adı (Otomatik yedek: gemini-3.5-flash-lite → gemini-3.8-flash → gemini-3.5-flash)", "Gemini Model Name (Auto-fallback: gemini-3.5-flash-lite → gemini-3.8-flash → gemini-3.5-flash)"),
        ["RefreshModelsBtn"] = ("↻ Yenile", "↻ Refresh"),
        ["RefreshingModelsMsg"] = ("API üzerinden güncel Gemini modelleri sorgulanıyor...", "Fetching active Gemini models from API..."),
        ["ThinkingLevelLabel"] = ("Düşünce Düzeyi (Thinking Level)", "Thinking Level"),
        ["ThinkingAuto"] = ("Otomatik (Model Varsayılanı)", "Auto (Model Default)"),
        ["ThinkingMinimal"] = ("Minimal (En Hızlı Yanıt)", "Minimal (Fastest Response)"),
        ["ThinkingLow"] = ("Düşük (Low)", "Low"),
        ["ThinkingMedium"] = ("Orta (Medium)", "Medium"),
        ["ThinkingHigh"] = ("Yüksek (Derin Akıl Yürütme)", "High (Deep Reasoning)"),
        ["CsvDelimiterLabel"] = ("CSV Sütun Ayırıcı", "CSV Column Delimiter"),
        ["CsvSemi"] = ("Noktalı Virgül ( ; ) — Türkçe Excel", "Semicolon ( ; ) — European/TR Excel"),
        ["CsvComma"] = ("Virgül ( , ) — Uluslararası Standart", "Comma ( , ) — International Standard"),
        ["PreviewConfirmCheck"] = ("Analiz öncesinde önizleme ve mod onayı göster (Hassas veri koruması)", "Show preview & mode confirmation before sending (Privacy guard)"),

        ["CardStartupTitle"] = ("Sistem ve Başlangıç Seçenekleri", "System & Startup Options"),
        ["StartWithWindowsCheck"] = ("Windows ile Otomatik Başlat (Sistem tepsisi ve yüzen simge modunda başlar)", "Start Automatically with Windows (Starts in system tray & floating widget mode)"),
        ["MinimizeToTrayCheck"] = ("Pencere kapatıldığında sistem tepsisinde çalışmaya devam et", "Keep running in system tray when window is closed"),
        ["OpenDataFolderBtn"] = ("📁 Veri Klasörünü Aç", "📁 Open Data Folder"),
        ["ResetUiSettingsBtn"] = ("↺ Görünüm Ayarlarını Sıfırla", "↺ Reset UI Settings"),
        ["ResetUiConfirm"] = ("API anahtarınız ve geçmişiniz korunarak görünüm ve davranış ayarları varsayılana döndürülsün mü?", "Reset visual and behavior settings to defaults while keeping your API key and history?"),
        ["ResetUiDone"] = ("Görünüm ayarları varsayılana sıfırlandı (API anahtarı korundu).", "Visual settings reset to defaults (API key preserved)."),

        ["CardEffectsTitle"] = ("Görünüm ve Efektler", "Appearance & Effects"),
        ["SettingsTab_Api"] = ("Yapay Zekâ & API", "AI & API"),
        ["SettingsTab_Shell"] = ("Kabuk & Başlangıç", "Shell & Startup"),
        ["SettingsTab_Effects"] = ("Görünüm & Efektler", "Appearance & Effects"),
        ["SettingsTab_About"] = ("Hakkında", "About"),
        ["CursorTrailCheck"] = ("Tema uyumlu imleç izi ve yüzey parlama efektini etkinleştir", "Enable theme-aware cursor trail & ambient surface glow"),
        ["ShowFloatingCheck"] = ("Masaüstünde her zaman üstte Yüzen Hızlı Erişim Simgesini göster (Chrome vb. için)", "Show always-on-top Floating Quick Access Widget (for Chrome & all apps)"),
        ["WidgetSheenCheck"] = ("Yüzen simgede hafif periyodik cam parlamasını etkinleştir (20 sn)", "Enable subtle periodic glass sheen on floating widget (20 s)"),

        ["CardAboutTitle"] = ("Hakkında", "About"),
        ["AboutAppName"] = ("Uygulama: Sağ Tık Menüsü Entegreli Akıllı Ekran ve Pano Asistanı (v3.0.0)", "Application: Context-Menu Integrated Smart Screen & Clipboard Assistant (v3.0.0)"),
        ["AboutStack"] = ("Altyapı: .NET 11 (C# 15) Windows Forms · Google Gemini Multimodal API · Sıfır Harici NuGet", "Stack: .NET 11 (C# 15) Windows Forms · Google Gemini Multimodal API · Zero External NuGet"),
        ["AboutDev"] = ("Geliştirici: Recep Arda KAHRAMAN — Uygulamalı Yapay Zekâ Projesi", "Developer: Recep Arda KAHRAMAN — Applied Artificial Intelligence Project"),
        ["AboutPrivacy"] = ("Gizlilik ve Güvenlik: API anahtarınız Windows DPAPI ile yerel olarak şifrelenir; yakalanan ekran görüntüleri diske kaydedilmeden bellek içinde işlenir.", "Privacy & Security: Your API key is encrypted locally via Windows DPAPI; captured screenshots are processed in memory without being written to disk."),

        ["VerifyConnBtn"] = ("Bağlantıyı Doğrula", "Verify Connection"),
        ["CloseBtn"] = ("Kapat", "Close"),
        ["SaveSettingsBtn"] = ("Ayarları Kaydet", "Save Settings"),

        // API Key Guide Dialog
        ["ApiGuideTitle"] = ("Gemini API Anahtarı Nasıl Alınır?", "How to Get a Gemini API Key"),
        ["ApiGuideStep1"] = ("1. Tarayıcınızdan Google AI Studio API Anahtarı sayfasına gidin ve Google hesabınızla oturum açın:", "1. Open the Google AI Studio API Key page in your browser and sign in with your Google account:"),
        ["ApiGuideStep2"] = ("2. Açılan sayfada \"Create API key\" (API anahtarı oluştur) düğmesine tıklayın ve bir proje seçin.", "2. Click the \"Create API key\" button and select or create a Google Cloud project."),
        ["ApiGuideStep3"] = ("3. Oluşturulan 'AIza...' ile başlayan anahtarı kopyalayıp Ayarlar penceresindeki API Anahtarı kutusuna yapıştırın, ardından 'Ayarları Kaydet' ve 'Bağlantıyı Doğrula' düğmelerine basın.", "3. Copy the generated key starting with 'AIza...', paste it into the API Key box in Settings, then click 'Save Settings' and 'Verify Connection'."),
        ["ApiGuideGotIt"] = ("Anladım", "Got It"),

        // History Search, Drag & Drop, PDF
        ["HistorySearchPlaceholder"] = ("🔍 Geçmişte ara...", "🔍 Search history..."),
        ["DropZoneBanner"] = ("📂 Dosyayı buraya bırakın — Görsel, Kod/Metin veya PDF anında analiz edilir", "📂 Drop file here — Image, Code/Text, or PDF is analyzed instantly"),
        ["PdfDocumentLabel"] = ("PDF Belgesi", "PDF Document"),

        // Snip Annotation & Blur Toolbar
        ["SnipHighlightBtn"] = ("🖊️ İşaretle", "🖊️ Highlight"),
        ["SnipBlurBtn"] = ("💧 Sansür (Blur)", "💧 Blur"),
        ["SnipUndoBtn"] = ("↩️ Geri Al", "↩️ Undo"),
        ["SnipConfirmBtn"] = ("✓ Onayla", "✓ Confirm"),
        ["SnipColorLabel"] = ("Renk", "Color"),
        ["SnipThicknessLabel"] = ("Kalınlık", "Size"),
        ["SnipOpacityLabel"] = ("Opaklık", "Opacity"),
        ["SnipOpHighlighter"] = ("Fosforlu %38", "Highlight 38%"),
        ["SnipOpSemi"] = ("Yarı %65", "Semi 65%"),
        ["SnipOpSolid"] = ("Tam %100", "Solid 100%"),

        // Source Text Editor (ResultPopupForm)
        ["ViewEditTextBtn"] = ("📝 Metni Görüntüle / Düzenle", "📝 View / Edit Text"),
        ["HideTextEditorBtn"] = ("📝 Düzenleyiciyi Gizle", "📝 Hide Text Editor"),
        ["SourceTextEditorTitle"] = ("Kaynak Metin Önizleme ve Düzenleyici", "Source Text Preview & Editor"),
        ["CharCountSuffix"] = ("karakter", "chars"),

        // Output Export (.md/.txt) & Copied Toast
        ["SaveTextFileBtn"] = ("📄 Dosya Olarak Kaydet (.md / .txt)", "📄 Save as File (.md / .txt)"),
        ["CopiedToastBadge"] = ("✓ Panoya Kopyalandı", "✓ Copied to Clipboard"),

        // Custom Prompt Templates
        ["TemplatesTitle"] = ("Özel Prompt Şablonları", "Custom Prompt Templates"),
        ["TemplatesHint"] = ("Aktif şablon seçmek için tıklayın (analiz başlatmaz)", "Click to select active template (won't auto-run)"),
        ["ActiveTemplatePrefix"] = ("Aktif Şablon:", "Active Template:"),
        ["AddTemplateBtn"] = ("+ Şablon Ekle", "+ Add Template"),
        ["DeleteTemplateBtn"] = ("Sil", "Delete"),
        ["TemplateDialogTitle"] = ("Yeni Prompt Şablonu Ekle", "Add Custom Prompt Template"),
        ["SuggestedTemplatesHeader"] = ("Hazır Şablon Önerileri (Tıklayarak Doldur)", "Suggested Templates (Click to Fill)"),
        ["TemplateTitleLabel"] = ("Şablon Başlığı", "Template Title"),
        ["TemplatePromptLabel"] = ("İstem (Prompt) Metni", "Prompt Instructions"),
        ["TemplateSaveBtn"] = ("Şablonu Kaydet", "Save Template"),
        ["TemplatePickLabel"] = ("Şablon:", "Template:"),
        ["TemplateNoneOption"] = ("— Özel Şablon Seç —", "— Pick Custom Template —"),

        // Image Lightbox Preview
        ["PreviewHoverLabel"] = ("🔍 Önizle", "🔍 Preview"),
        ["LightboxTitle"] = ("Görsel Önizleme — Akıllı Ekran ve Pano Asistanı", "Image Preview — Smart Screen & Clipboard Assistant"),
        ["LightboxFitBtn"] = ("Ekrana Sığdır", "Fit to Screen"),
        ["LightboxCopyImageBtn"] = ("Görseli Panoya Kopyala", "Copy Image to Clipboard"),
        ["LightboxImageCopied"] = ("✓ Görsel Panoya Kopyalandı", "✓ Image Copied"),
        ["LightboxCloseEscBtn"] = ("Kapat (ESC)", "Close (ESC)"),
        ["LightboxPanHint"] = ("Tekerlek: Yakınlaştır  ·  Sürükle: Kaydır  ·  ESC: Kapat", "Wheel: Zoom  ·  Drag: Pan  ·  ESC: Close"),

        // Smart Clipboard Monitor
        ["SmartClipboardCheck"] = ("Akıllı pano izleyiciyi etkinleştir (Harici kopyalamada analiz öner)", "Enable smart clipboard monitor (Suggest analysis on external copy)"),

        // Tabbed Single-Window Strip
        ["NewTabMenuTooltip"] = ("Yeni işlem başlat (Ekran, Pano veya Dosya)", "Start new action (Screen, Clipboard, or File)"),
        ["TabCloseTooltip"] = ("Sekmeyi kapat (Orta tık)", "Close tab (Middle-click)"),
        ["TabLimitReachedNotice"] = ("En fazla 8 analiz sekmesi aynı anda açık kalabilir. Aktif veya düzenlenmiş sekmeler korunduğu için lütfen önce bir sekme kapatın.", "Up to 8 analysis tabs can stay open at once. Please close a tab first so active or edited tabs are not lost."),
        ["TabStatusStreaming"] = ("Akış aktif", "Streaming"),
        ["TabStatusCompleted"] = ("Tamamlandı", "Completed"),
        ["TabStatusReady"] = ("Önizleme hazır", "Preview ready"),
        ["TabStatusError"] = ("Hata", "Error"),
        ["TabUntitled"] = ("Analiz", "Analysis"),

        // Voice Command & Click-to-Speak (Phase B)
        ["VoiceMicTooltip"] = ("Sesli takip sorusu (Tıkla-Konuş · Maks. 40 sn · Esc: İptal)", "Voice follow-up (Click-to-Speak · Max 40 s · Esc: Cancel)"),
        ["VoiceStopTooltip"] = ("Kaydı durdur ve metne çevir (Esc: İptal)", "Stop recording & transcribe (Esc: Cancel)"),
        ["VoiceRecordingStatus"] = ("Dinleniyor {0:00}:{1:00} / 00:40 · Durdur veya Esc", "Listening {0:00}:{1:00} / 00:40 · Stop or Esc"),
        ["VoiceTranscribing"] = ("Ses yazıya çevriliyor...", "Transcribing audio..."),
        ["VoiceTranscribedReady"] = ("Ses metne çevrildi — düzenleyip gönderebilirsiniz.", "Audio transcribed — review and send."),
        ["VoiceCancelled"] = ("Ses kaydı iptal edildi.", "Voice recording cancelled."),
        ["VoiceTooShortOrSilent"] = ("Ses çok kısa veya sessiz algılandı; API çağrısı yapılmadı.", "Audio was too short or silent; skipped API call."),
        ["VoiceMissingApiKey"] = ("Sesli komut için önce Ayarlar'dan geçerli bir Gemini API anahtarı girin.", "Enter a valid Gemini API key in Settings before using voice commands."),
        ["VoiceMicNoDevice"] = ("Mikrofon cihazı bulunamadı. Lütfen bir giriş aygıtı bağlayın.", "No microphone device found. Please connect an input device."),
        ["VoiceMicBusy"] = ("Mikrofon başka bir uygulama tarafından kullanılıyor.", "Microphone is currently in use by another application."),
        ["VoiceMicPermissionOrError"] = ("Mikrofon açılamadı. Windows gizlilik ayarlarından mikrofon iznini kontrol edin.", "Could not open microphone. Check Windows microphone privacy permissions."),
        ["VoiceMicFailed"] = ("Ses kaydı başlatılamadı.", "Could not start voice recording."),
        ["VoiceModelUnsupported"] = ("Seçili model ('{0}') ses girdisini desteklemiyor. Ayarlar'dan çok modlu bir Flash veya Flash-Lite modeli seçin.", "The selected model ('{0}') does not support audio input. Select a multimodal Flash or Flash-Lite model in Settings."),
        ["VoiceTranscribeTimeout"] = ("Ses çözümleme zaman aşımına uğradı. Tekrar deneyin.", "Audio transcription timed out. Please try again."),
        ["VoiceTranscribeFailed"] = ("Ses metne çevrilemedi.", "Could not transcribe audio."),
        ["AutoSendVoiceFollowUpCheck"] = ("Sesli takip sorusunu yazıya çevirdikten sonra otomatik gönder (Varsayılan: önce düzenle)", "Auto-send voice follow-up after transcription (Default: review & edit first)"),
        ["SnipSpeakBtn"] = ("Seç ve Söyle", "Snip & Speak"),
        ["SnipSpeakTooltip"] = ("Bölgeyi seçip sesli komutla doğrudan analiz et (Maks. 40 sn)", "Select region and speak your command directly (Max 40 s)"),
        ["SnipSpeakStopBtn"] = ("Durdur ve Gönder", "Stop & Send"),
        ["SnipSpeakCancelBtn"] = ("İptal (Esc)", "Cancel (Esc)"),
        ["SnipSpeakHeader"] = ("Seç ve Söyle · Kayıt {0:00}:{1:00} / 00:40", "Snip & Speak · Recording {0:00}:{1:00} / 00:40"),
        ["TabStatusRecording"] = ("Ses kaydı", "Recording"),

        // Phase C.1 — Smart Voice File Finder, Folder Aliases & Discovery Card
        ["VoiceCommandsCardTitle"] = ("Sesli Komutlar ve Akıllı Dosya Bulucu", "Voice Commands & Smart File Finder"),
        ["VoiceCommandsCardSub"] = ("Konuşarak son Excel/geçmiş kayıtlarını açın, klasörlere gidin veya son görselleri karşılaştırma sepetine ekleyin.", "Speak to open recent Excel/history outputs, jump to folders, or compare your latest screenshots."),
        ["VoiceTryMicBtn"] = ("Mikrofonla Dene", "Try with Mic"),
        ["VoiceStopMicBtn"] = ("Kaydı Durdur", "Stop Recording"),
        ["VoiceAliasesBtn"] = ("Klasör Kısayolları", "Folder Shortcuts"),
        ["VoiceEx1"] = ("\"Son Excel'i aç\"", "\"Open latest Excel\""),
        ["VoiceEx2"] = ("\"Demin kaydettiğim dosyayı göster\"", "\"Show file I just saved\""),
        ["VoiceEx3"] = ("\"Son iki ekran görüntüsünü karşılaştır\"", "\"Compare last two screenshots\""),
        ["VoiceEx4"] = ("\"İndirilenler'deki son PDF'i özetle\"", "\"Summarize latest PDF in Downloads\""),
        ["VoiceEx5"] = ("\"Projeler klasörünü aç\"", "\"Open Projects folder\""),

        ["CardFolderAliasesTitle"] = ("Sesli Klasör Kısayolları", "Voice Folder Shortcuts"),
        ["FolderAliasesHint"] = ("Klasörlere kısa sesli adlar atayın (ör. 'projeler', 'faturalar'); sesli komutlarda bu klasörler öncelikli açılır ve taranır.", "Assign short voice names to folders (e.g., 'projects', 'invoices'); voice commands prioritize opening and searching them."),
        ["FolderAliasColName"] = ("Kısa Ad", "Short Name"),
        ["FolderAliasColPath"] = ("Klasör Yolu", "Folder Path"),
        ["FolderAliasAddBtn"] = ("+ Ekle", "+ Add"),
        ["FolderAliasEditBtn"] = ("Düzenle", "Edit"),
        ["FolderAliasDeleteBtn"] = ("Sil", "Delete"),
        ["FolderAliasBrowseBtn"] = ("Gözat...", "Browse..."),
        ["FolderAliasDialogTitle"] = ("Klasör Kısayolu", "Folder Shortcut"),
        ["FolderAliasNameLabel"] = ("Kısa Ad (ör. projeler, ders notları)", "Short Name (e.g., projects, notes)"),
        ["FolderAliasPathLabel"] = ("Klasör Yolu", "Folder Path"),
        ["FolderAliasInvalidNotice"] = ("Lütfen geçerli bir kısa ad ve var olan bir klasör yolu seçin.", "Please enter a valid short name and an existing folder path."),
        ["FolderAliasDuplicateNotice"] = ("Bu kısa ad zaten tanımlı.", "This short name already exists."),

        ["VoiceBubbleListening"] = ("Dinliyorum...", "Listening..."),
        ["VoiceBubbleProcessing"] = ("Anlaşıldı, işliyorum...", "Got it, working on it..."),
        ["VoiceBubbleMultipleMatches"] = ("Birkaç eşleşme bulundu, seçin", "Multiple matches found, please select"),
        ["VoicePanelListeningBtn"] = ("Dinliyorum... {0:00}:{1:00} / 00:40 (Durdur)", "Listening... {0:00}:{1:00} / 00:40 (Stop)"),
        ["VoicePanelProcessing"] = ("Anlaşıldı, işleniyor...", "Got it, processing..."),
        ["VoicePanelEscHint"] = ("Canlı ses seviyesi · Durdurmak için tekrar tıklayın · Esc: İptal", "Live mic level · Click again to stop · Esc: Cancel"),
        ["VoiceWidgetMicTooltip"] = ("Sesli Komut (Dosya / Geçmiş / Analiz)", "Voice Command (File / History / Analyze)"),
        ["AutoStopOnSilenceCheck"] = ("Konuşma bitince sessizliği algılayıp otomatik gönder (Önerilen)", "Auto-send when silence is detected after speaking (Recommended)"),
        ["VoiceNoSpeechDetected"] = ("Ses algılanamadı.", "No speech detected."),
        ["VoiceBubbleStopTooltip"] = ("Durdur ve gönder", "Stop and send"),
        ["VoiceBubbleCancelTooltip"] = ("İptal (Esc)", "Cancel (Esc)"),
        ["OkBtn"] = ("Tamam", "OK"),
        ["YesBtn"] = ("Evet", "Yes"),
        ["NoBtn"] = ("Hayır", "No"),

        // Dedicated Folder Shortcuts Dialog
        ["FolderShortcutsWindowTitle"] = ("Sesli Klasör Kısayolları", "Voice Folder Shortcuts"),
        ["FolderShortcutsSearchPlaceholder"] = ("Kısa ad veya klasör yolu ara...", "Search short name or folder path..."),
        ["FolderShortcutsDropHint"] = ("İpucu: Dosya Gezgini'nden bir klasörü buraya sürükleyip bırakabilirsiniz.", "Tip: Drag and drop any folder from File Explorer here to add it."),
        ["FolderShortcutsColStatus"] = ("Durum", "Status"),
        ["FolderShortcutsStatusOk"] = ("Erişilebilir", "Accessible"),
        ["FolderShortcutsStatusMissing"] = ("Bulunamadı", "Missing"),
        ["FolderShortcutsOpenBtn"] = ("Klasörü Aç", "Open Folder"),
        ["FolderShortcutsDeleteConfirm"] = ("'{0}' klasör kısayolu silinsin mi?", "Delete folder shortcut '{0}'?"),
        ["FolderShortcutsDropInvalid"] = ("Yalnızca klasör sürükleyip bırakabilirsiniz (dosyalar desteklenmez).", "Only folders can be dropped here (files are not supported)."),
        ["FolderShortcutsSummary"] = ("{0} klasör kısayolu tanımlı", "{0} folder shortcuts configured"),
        ["ManageFolderShortcutsBtn"] = ("Klasör Kısayollarını Yönet...", "Manage Folder Shortcuts..."),

        // Microphone & Detection Settings
        ["CardMicDetectionTitle"] = ("Mikrofon ve Ses Algılama", "Microphone & Voice Detection"),
        ["MicDeviceLabel"] = ("Mikrofon Cihazı", "Microphone Device"),
        ["MicDefaultSystem"] = ("Varsayılan Sistem Mikrofonu", "Default System Microphone"),
        ["MicSensitivityLabel"] = ("Algılama Eşiği", "Detection Threshold"),
        ["MicSensLeft"] = ("Hassas (Kısık Ses)", "Sensitive (Quiet Voice)"),
        ["MicSensRight"] = ("Gürültü Filtreli", "Noise Filtered"),
        ["SilenceWaitLabel"] = ("Otomatik Gönderim Bekleme Süresi", "Auto-Send Silence Delay"),
        ["MicTestStartBtn"] = ("Mikrofonu Test Et", "Test Microphone"),
        ["MicTestStopBtn"] = ("Testi Durdur", "Stop Test"),
        ["MicTestHint"] = ("Konuştuğunuzda çubuk dikey eşik çizgisini geçmeli, sustuğunuzda altında kalmalıdır.", "The level bar should cross the vertical threshold line while speaking and stay below it when silent."),
        ["MicTestActiveHint"] = ("Canlı mikrofon testi aktif (API çağrısı yapılmaz) — eşiği kaydırıcıyla ayarlayın.", "Live microphone test active (no API calls) — adjust the threshold with the slider."),
        ["MicResetDefaultsBtn"] = ("Varsayılana Dön", "Reset Defaults"),
        ["MicResetDefaultsDone"] = ("Varsayılanlara döndürüldü", "Reset to defaults"),

        // Auto History Limit
        ["HistoryLimitLabel"] = ("Oto. Sınır:", "Auto Limit:"),
        ["HistoryLimitOff"] = ("Kapalı", "Off"),
        ["HistoryLimitConfirmTitle"] = ("Geçmiş Sınırı Onayı", "Confirm History Limit"),
        ["HistoryLimitConfirmBody"] = ("En eski {0} kayıt kalıcı olarak silinecek ve otomatik sınır {1} olarak uygulanacak. Devam edilsin mi?", "The oldest {0} entries will be permanently deleted and the auto limit set to {1}. Continue?"),
        ["HistoryAutoSuffix"] = ("Oto.", "Auto"),
        ["HistoryToday"] = ("Bugün", "Today"),
        ["HistoryYesterday"] = ("Dün", "Yesterday"),
        ["SourceBadgeScreen"] = ("Ekran", "Screen"),
        ["SourceBadgeClipboard"] = ("Pano", "Clipboard"),
        ["SourceBadgePdf"] = ("PDF", "PDF"),
        ["SourceBadgeImage"] = ("Görsel", "Image"),
        ["SourceBadgeVoice"] = ("Ses", "Voice"),
        ["SourceBadgeFile"] = ("Dosya", "File"),

        // Theme Mode (Light / Dark / Follow System)
        ["ThemeModeLabel"] = ("Uygulama Teması", "Application Theme"),
        ["ThemeModeLight"] = ("Açık Tema", "Light Theme"),
        ["ThemeModeDark"] = ("Koyu Tema", "Dark Theme"),
        ["ThemeModeSystem"] = ("Sistemi Takip Et", "Follow System"),
        ["ThemeToggleSystem"] = ("Tema: Sistem", "Theme: System"),
        ["ThemeShortDark"] = ("Koyu", "Dark"),
        ["ThemeShortLight"] = ("Açık", "Light"),
        ["ThemeShortSystem"] = ("Sistem", "System"),

        // Side-by-Side 50/50 Image Comparison Dialog
        ["CompareSideBySideBtn"] = ("Yan Yana İncele", "Compare Side-by-Side"),
        ["CompareDialogTitle"] = ("Yan Yana Görsel Karşılaştırma (50/50)", "Side-by-Side Image Comparison (50/50)"),
        ["CompareLeftLabel"] = ("Sol:", "Left:"),
        ["CompareRightLabel"] = ("Sağ:", "Right:"),
        ["CompareSyncCheck"] = ("Senkronize Hareket", "Sync Pan & Zoom"),
        ["CompareFitBtn"] = ("Sığdır", "Fit"),
        ["CompareHint"] = ("Tekerlek: Yakınlaştır · Sürükle: Kaydır · Esc: Kapat", "Wheel: Zoom · Drag: Pan · Esc: Close"),

        // Phase D.2 — Transient Retry, Export Notices & Crop Validation
        ["RetryBtn"] = ("Yeniden Dene", "Retry"),
        ["RetryWaitingStatus"] = ("Geçici sunucu/ağ hatası — yeniden deneniyor ({0}/{1}, {2} sn)...", "Temporary server/network issue — retrying ({0}/{1}, {2} s)..."),
        ["CropMinSelectionTitle"] = ("Geçersiz Seçim", "Invalid Selection"),
        ["CropMinSelectionBody"] = ("Kırpma alanı en az 10×10 piksel olmalıdır.", "Crop area must be at least 10×10 pixels."),
        ["ExportSuccessTitle"] = ("Dışa Aktarma Başarılı", "Export Successful"),
        ["ExportErrorTitle"] = ("Dışa Aktarma Hatası", "Export Error"),
        ["ExportOpenCsvConfirm"] = ("CSV dosyası Türkçe Excel uyumlu (UTF-8 BOM) olarak kaydedildi.\nŞimdi varsayılan uygulama (Excel) ile açılsın mı?", "CSV file saved as UTF-8 BOM.\nOpen it now with the default application?"),
        ["ExportOpenXlsxConfirm"] = ("Biçimlendirilmiş gerçek Excel (.xlsx) dosyası başarıyla oluşturuldu.\nŞimdi Microsoft Excel ile açılsın mı?", "Formatted native Excel (.xlsx) file created successfully.\nOpen it now in Microsoft Excel?"),
        ["ExportErrorBody"] = ("Dosya kaydedilirken hata oluştu:\n{0}", "An error occurred while saving the file:\n{0}"),

        // Modern About Tab
        ["AboutHeroDesc"] = ("Windows 11 sağ tık menüsü, yüzen masaüstü asistanı, tıkla-konuş sesli komutlar ve isteğe bağlı bulut senkronizasyonuyla ekran, pano, PDF ve dosyalarınızı gizlilik öncelikli olarak analiz eden hafif masaüstü asistanı.", "A privacy-first, lightweight desktop assistant that analyzes your screen, clipboard, PDFs, and files via Windows 11 context menu, floating orb, click-to-speak voice commands, and optional cloud sync."),
        ["AboutBadgeZeroNuGet"] = ("0 Harici NuGet", "0 External NuGet"),
        ["AboutBadgeLocalFirst"] = ("Yerel Öncelikli", "Local-First"),
        ["AboutCopySysInfoBtn"] = ("Sistem Bilgisini Kopyala", "Copy System Info"),
        ["AboutCopiedBtn"] = ("Kopyalandı ✓", "Copied ✓"),
        ["AboutCopySysInfoFailed"] = ("Sistem bilgisi panoya kopyalanamadı.", "Could not copy system info to clipboard."),
        ["AboutOpenFolderFailed"] = ("Veri klasörü açılamadı.", "Could not open data folder."),

        ["AboutSysInfoTitle"] = ("Teknik ve Sistem Bilgileri", "Technical & System Information"),
        ["AboutSysKey_Runtime"] = ("Çalışma Zamanı", "Runtime"),
        ["AboutSysKey_Ui"] = ("Arayüz & Entegrasyon", "UI & Integration"),
        ["AboutSysVal_Ui"] = (".NET 11 · WinForms · Windows 11 Sağ Tık", ".NET 11 · WinForms · Windows 11 Context Menu"),
        ["AboutSysKey_AiEngine"] = ("AI Motoru (Akış)", "AI Engine (Streaming)"),
        ["AboutSysVal_AiEngine"] = ("Gemini SSE (MINIMAL thinking · 429/503 Retry)", "Gemini SSE (MINIMAL thinking · 429/503 Retry)"),
        ["AboutSysKey_Model"] = ("Aktif Model", "Active Model"),
        ["AboutSysKey_Ocr"] = ("Çevrimdışı OCR", "Offline OCR"),
        ["AboutSysVal_Ocr"] = ("Windows.Media.Ocr", "Windows.Media.Ocr"),
        ["AboutSysKey_Audio"] = ("Ses Motoru", "Audio Engine"),
        ["AboutSysVal_Audio"] = ("winmm.dll (Bellek içi WAV)", "winmm.dll (In-memory WAV)"),
        ["AboutSysKey_Storage"] = ("Veri Depolama", "Data Storage"),
        ["AboutSysVal_Storage"] = ("Atomik JSON (.tmp/.bak) + SHA-256 LRU", "Atomic JSON (.tmp/.bak) + SHA-256 LRU"),
        ["AboutSysKey_Os"] = ("İşletim Sistemi", "Operating System"),
        ["AboutSysKey_Dpi"] = ("Ekran Ölçeği (DPI)", "Display Scale (DPI)"),
        ["AboutSysKey_ThemeLang"] = ("Aktif Tema & Dil", "Active Theme & Language"),
        ["AboutSysKey_Deps"] = ("Bağımlılıklar", "Dependencies"),

        ["AboutCapTitle"] = ("Temel Yetenekler", "Core Capabilities"),
        ["AboutCap1"] = ("• Ekran bölgesi, pano, metin/kod ve PDF için sekmeli (8 sekme), akışlı (SSE) analiz ve otomatik mod yönlendirme.", "• Tabbed (up to 8 tabs), streaming (SSE) analysis with automatic mode routing for screen regions, clipboard, text/code, and PDFs."),
        ["AboutCap2"] = ("• Sözdizimi renklendirmeli kod bloğu kartları (tek tıkla kopyala), düzenlenebilir tablo ve gerçek .xlsx / CSV / MD / TXT dışa aktarma.", "• Syntax-highlighted code block cards (one-click copy), editable tables, and native .xlsx / CSV / MD / TXT export."),
        ["AboutCap3"] = ("• 4 görsele kadar karşılaştırma sepeti ve 50/50 yakınlaştırmalı yan yana görsel kıyaslama.", "• Up to 4-image comparison basket and synchronized 50/50 zoomable side-by-side image comparison."),
        ["AboutCap4"] = ("• Tıkla-konuş sesli komutlar, Akıllı Dosya Bulucu (klasör kısayolları), \"Seç ve Söyle\" ve çevrimdışı Windows OCR.", "• Click-to-speak voice commands, Smart File Finder (folder shortcuts), \"Snip & Speak\", and offline Windows OCR."),
        ["AboutCap5"] = ("• Koyu, Açık ve Sistemi Takip Et tema desteği (koyu kaydırma çubukları dahil) ve anlık TR/EN dil seçimi.", "• Dark, Light, and Follow System theme support (including dark scrollbars) with instant TR/EN language switching."),

        ["AboutPrivTitle"] = ("Güvenlik, Gizlilik ve Mimari", "Security, Privacy & Architecture"),
        ["AboutPriv1"] = ("• Otomatik Gizlilik Kalkanı: 150 ms ReDoS korumalı PrivacyGuardService ile TCKN, IBAN, Luhn kart ve gizli anahtar taraması; ham veri sıfır sızıntı.", "• Automatic Privacy Shield: PrivacyGuardService with 150 ms ReDoS timeout, National ID/IBAN/Luhn card & secret detection; zero raw data leakage."),
        ["AboutPriv2"] = ("• OCR Otomatik Ekran Sansürü: Ekran görüntüsü onayında hassas alanları yerel OCR ile bulanıklaştırır (yerel OCR çıktısına dayanır; göndermeden önce kontrol etmeniz önerilir).", "• OCR Auto Screen Redaction: Blurs sensitive regions using local OCR on screenshot confirm (relies on local OCR output; reviewing before sending is recommended)."),
        ["AboutPriv3"] = ("• Windows DPAPI & Bellek İçi Ses: API anahtarınız DPAPI ile yerel şifrelenir; ses kayıtları yalnızca RAM'de işlenir, diske .wav yazılmaz ve mikrofon anında kapanır.", "• Windows DPAPI & In-Memory Audio: Your API key is encrypted locally via DPAPI; voice recordings stay strictly in RAM with no .wav written to disk and instant mic release."),
        ["AboutPriv4"] = ("• Güvenli Dosya & Veri Bütünlüğü: 16 çalıştırılabilir/betik uzantısı sesli komutla asla çalıştırılmaz (klasöründe gösterilir); ayarlar ve geçmiş atomik .tmp/.bak JSON ile kaydedilir.", "• Safe Files & Data Integrity: 16 executable/script extensions are never launched by voice (revealed in Explorer instead); settings and history use atomic .tmp/.bak JSON writes."),
        ["AboutPriv5"] = ("• Hafif Masaüstü Performansı: Boşta ~%0 CPU, erken ReleaseSnapshotBuffer bellek salınımı, SHA-256 LRU önbellek ve sıfır Windows uyarı sesi.", "• Lightweight Desktop Performance: ~0% idle CPU, early ReleaseSnapshotBuffer memory release, SHA-256 LRU cache, and zero Windows alert sounds."),
        ["AboutDataFlowLocal"] = ("Yerelde işlenen: API anahtarı (DPAPI), çevrimdışı OCR, ses kaydı (RAM), Gizlilik Kalkanı taraması, ayarlar/geçmiş ve SHA-256 önbellek.", "Processed locally: API key (DPAPI), offline OCR, voice recording (RAM), Privacy Shield scanning, settings/history, and SHA-256 cache."),
        ["AboutDataFlowCloud"] = ("Buluta gönderilen: Yalnızca analiz etmeyi onayladığınız içerik (maskelenmiş metin/görsel veya sesli komut) doğrudan Google Gemini API'ye iletilir.", "Sent to cloud: Only content you explicitly approve for analysis (masked text/images or voice command) is sent directly to the Google Gemini API."),

        ["AboutWhatsNewTitle"] = ("v2 → v3 Yenilikler", "What's New in v3.0"),
        ["AboutWhatsNew1"] = ("• Full-stack Bulut & Web İstemcisi Entegrasyonu: .NET 9 REST API, Neon PostgreSQL ve Vercel mobil uyumlu web istemcisiyle tam bulut deneyimi.", "• Full-stack Cloud & Web Client Integration: Complete cloud workflow powered by .NET 9 REST API, Neon PostgreSQL, and Vercel mobile-friendly web client."),
        ["AboutWhatsNew2"] = ("• PrivacyGuard Otomatik Gizlilik Maskelemesi: IBAN, telefon, e-posta, TCKN ve API anahtarları hem masaüstünde hem sunucuda otomatik maskelenir.", "• PrivacyGuard Automatic Privacy Masking: IBANs, phone numbers, emails, national IDs, and API keys are masked automatically on desktop and server."),
        ["AboutWhatsNew3"] = ("• DPAPI ve JWT Tabanlı Güvenli Senkronizasyon: Bulut oturum tokenları Windows DPAPI ile şifrelenir; isteğe bağlı manuel kayıt aktarımı sunulur.", "• Secure DPAPI & JWT Synchronization: Cloud session tokens are encrypted via Windows DPAPI with optional manual capture upload."),
        ["AboutWhatsNew4"] = ("• Obsidian Koyu / Yüksek Kontrastlı Açık Tema & Sol Kenar Çubuğu: Web istemcisiyle uyumlu modern sidebar düzeni ve 24px dot-grid atmosferi.", "• Obsidian Dark / High-Contrast Light Theme & Sidebar Layout: Web-matched minimalist sidebar layout with subtle 24px dot-grid atmosphere."),
        ["AboutWhatsNew5"] = ("• Saf GDI+ Vektör Mod İkonları & Yenilenen Bileşenler: Sıfır harici NuGet ile 4 analiz modu için vektör ikonlar ve entegre kapatmalı şablon/sesli komut bileşenleri.", "• Pure GDI+ Vector Mode Icons & Polished Components: Zero external NuGet vector icons for all 4 analysis modes plus refined template and voice chips."),
        ["AboutWhatsNew6"] = ("• Genişletilmiş TR/EN Dil Desteği ve Arayüz Bütünlüğü: Masaüstü ve web arasında sadeleştirilmiş ürün dili, SSS ve öğretici tur ile tutarlı deneyim.", "• Expanded TR/EN Localization & UI Cohesion: Consistent product language across desktop and web with FAQ and onboarding guidance."),
        ["AboutWhatsNew7"] = ("• Çevrimdışı Öncelikli Mimari Korundu: Bulut hesabı olmadan yerel OCR, Gemini SSE, .xlsx/CSV dışa aktarma ve atomik JSON geçmişi %100 çalışmaya devam eder.", "• Offline-First Architecture Preserved: Local OCR, Gemini SSE, .xlsx/CSV export, and atomic JSON history continue working 100% offline without a cloud account."),
        ["AboutShowAllBtn"] = ("Tümünü Göster", "Show All"),
        ["AboutCollapseBtn"] = ("Daralt", "Collapse"),

        ["AboutTipsTitle"] = ("Hızlı İpuçları", "Quick Tips"),
        ["AboutTips1"] = ("• Esc: Aktif ses kaydını, ekran seçimini, görsel önizlemeyi veya dosya seçim kartını anında iptal eder.", "• Esc: Immediately cancels active voice recording, screen snip, image preview, or file picker."),
        ["AboutTips2"] = ("• Ctrl+Z: Ekran görüntüsü işaretleme, manuel bulanıklaştırma veya otomatik OCR gizlilik sansürünü geri alır.", "• Ctrl+Z: Undoes screenshot highlights, manual blur strokes, or automatic OCR privacy redactions."),
        ["AboutTips3"] = ("• 1–4 Tuşları: Birden fazla dosya eşleşmesinde hızlı seçim kartından tek tuşla seçim yapar.", "• Keys 1–4: Pick instantly from multiple voice file matches."),
        ["AboutTips4"] = ("• Fare Tekerleği / Sürükle: 50/50 yan yana görsel karşılaştırma ve ışık kutusunda yakınlaştırma ve kaydırma yapar.", "• Mouse Wheel / Drag: Zoom and pan inside the 50/50 side-by-side comparison dialog and image lightbox."),
        ["AboutTips5"] = ("• Windows 11 Sağ Tık & Yüzen Logo: Herhangi bir uygulamanın üzerinden tek tıkla ekran, pano veya sesli analiz başlatın.", "• Windows 11 Context Menu & Floating Orb: Trigger screen, clipboard, or voice analysis from any app with a single click."),

        ["AboutTechFooter"] = ("v3.0.0 · .NET 11 WinForms (PerMonitorV2) · Sıfır Harici NuGet · Geliştirici: Recep Arda KAHRAMAN", "v3.0.0 · .NET 11 WinForms (PerMonitorV2) · Zero External NuGet · Developer: Recep Arda KAHRAMAN"),
        ["AboutDevRolePill"] = ("Geliştirici", "Developer"),
        ["AboutTechLineCompact"] = ("v3.0.0 · .NET 11 WinForms · Sıfır Harici NuGet", "v3.0.0 · .NET 11 WinForms · Zero External NuGet"),
        ["AboutDevSubtitleFormat"] = ("{0} · .NET 11 WinForms · 0 Harici NuGet", "{0} · .NET 11 WinForms · 0 External NuGet"),
        ["AboutCopyrightLine"] = ("© 2026–2027 Recep Arda KAHRAMAN · Açık kaynak portföy projesi", "© 2026–2027 Recep Arda KAHRAMAN · Open-source portfolio project"),
        ["AboutGitHubRepoBtn"] = ("GitHub Deposu", "GitHub Repository"),
        ["AboutFeedbackBtn"] = ("Hata / Geri Bildirim", "Issues & Feedback"),
        ["AboutWebAppBtn"] = ("Web Uygulaması", "Web App"),
        ["AboutThirdPartyNotice"] = ("Üçüncü Taraf Bildirimi: Bu uygulama harici NuGet paketi içermez; yalnızca Microsoft .NET ve yerleşik Windows API'leri (WinForms, DPAPI, Windows.Media.Ocr, winmm.dll, uxtheme.dll) kullanılır. Gemini API kullanımı Google API koşullarına tabidir.", "Third-Party Notice: This application includes no external NuGet packages; it relies solely on Microsoft .NET and built-in Windows APIs (WinForms, DPAPI, Windows.Media.Ocr, winmm.dll, uxtheme.dll). Gemini API usage is subject to Google API terms."),

        ["VoicePickerTitle"] = ("Birden Fazla Eşleşme Bulundu — Seçim Yapın", "Multiple Matches Found — Select One"),
        ["VoicePickerHint"] = ("1–4 tuşlarına basın veya bir satıra tıklayın (Esc: İptal)", "Press keys 1–4 or click a row (Esc: Cancel)"),
        ["VoiceExecBlockedNotice"] = ("Güvenlik nedeniyle çalıştırılabilir/betik dosya doğrudan açılmadı; klasöründe gösterildi: {0}", "For security, executable/script files are not launched directly; revealed in folder: {0}"),
        ["VoiceFileNotFoundNotice"] = ("Söylediğiniz komutla eşleşen dosya veya geçmiş kaydı bulunamadı.", "No matching file or history entry was found for your command."),
        ["VoiceFileOpenedNotice"] = ("Açılıyor: {0}", "Opening: {0}"),
        ["VoiceFileRevealedNotice"] = ("Klasöründe gösteriliyor: {0}", "Revealing in folder: {0}"),
        ["VoiceFolderOpenedNotice"] = ("Klasör açılıyor: {0}", "Opening folder: {0}"),
        ["VoiceBasketAddedNotice"] = ("{0} görsel karşılaştırma sepetine eklendi.", "{0} images added to comparison basket."),
        ["VoiceHistoryOpenedNotice"] = ("Geçmiş kaydı sekmede açıldı: {0}", "Opened history entry in tab: {0}"),
        ["VoiceNeedsVisualHint"] = ("Bu komut için ekrandan bölge seçin — seçiminiz doğrudan '{0}' modunda açılacak.", "Select a screen region for this command — it will open directly in '{0}' mode."),
        ["VoiceDirectCommandMenu"] = ("Sesli Komut (Dosya / Geçmiş / Analiz)", "Voice Command (File / History / Analyze)"),
        ["ClipboardToastText"] = ("Kopyalanan içerik analiz edilsin mi?", "Analyze copied content?"),
        ["ClipboardToastAnalyzeBtn"] = ("Analiz Et", "Analyze"),
        ["CloseNotificationTooltip"] = ("Bildirimi kapat", "Close notification"),
        ["MuteClipboardTooltip"] = ("Pano bildirimlerini sustur", "Mute clipboard notifications"),
        ["ContextClipboardNotifications"] = ("Pano Bildirimleri", "Clipboard Notifications"),

        // Offline OCR / Smart Routing / Image Basket
        ["OcrBtn"] = ("📝 Metni Çıkar", "📝 Extract Text"),
        ["OcrTooltip"] = ("Görseldeki yazıları internet/kota harcamadan metne çevir", "Convert text in the image offline without using internet or API quota"),
        ["OcrCopiedNotice"] = ("Görseldeki metin çevrimdışı çıkarıldı ve panoya kopyalandı ({0} karakter).", "Text extracted offline and copied to clipboard ({0} chars)."),
        ["OcrBannerBadge"] = ("Görseldeki metin çevrimdışı çıkarıldı ve panoya kopyalandı", "Image text extracted offline and copied to clipboard"),
        ["OcrCopyEditedBtn"] = ("Seçili / Düzenlenen Metni Kopyala", "Copy Selected / Edited Text"),
        ["OcrNoTextNotice"] = ("Seçili alanda okunabilir metin bulunamadı.", "No readable text found in the selected area."),
        ["OcrChatInfoHeader"] = ("📝 **Yerel OCR (çevrimdışı)** — metin panoya kopyalandı, API kullanılmadı.", "📝 **Local OCR (offline)** — text copied to clipboard, no API used."),
        ["OcrChatMeta"] = ("Yerel OCR · çevrimdışı", "Local OCR · offline"),
        ["OcrRunning"] = ("Görseldeki metin çıkarılıyor...", "Extracting text offline..."),
        ["TableEditHintSimple"] = ("Hücreye çift tıklayarak düzenleyebilirsiniz", "Double-click a cell to edit"),
        ["AutoDetectedHint"] = ("Otomatik algılandı", "Auto-detected"),
        ["AddImageBtn"] = ("+ Görsel", "+ Image"),
        ["BasketAddBtn"] = ("+ Ekle", "+ Add"),
        ["BasketAddRegion"] = ("Ekran Bölgesi Ekle", "Add Screen Region"),
        ["BasketAddClipboard"] = ("Panodan Ekle", "Add from Clipboard"),
        ["BasketAddFile"] = ("Dosyadan Ekle", "Add from File"),
        ["BasketPreview"] = ("🔍 Önizle", "🔍 Preview"),
        ["BasketCrop"] = ("✂️ Kırp", "✂️ Crop"),
        ["BasketRemove"] = ("× Kaldır", "× Remove"),
        ["BasketFull"] = ("En fazla {0} görsel eklenebilir.", "You can add up to {0} images."),
        ["BasketNoImageInClipboard"] = ("Panoda görsel bulunamadı.", "No image found in clipboard."),
        ["BasketCountLabel"] = ("{0} görsel karşılaştırması", "{0}-image comparison"),

        // Phase E — Automatic Privacy Shield
        ["CardPrivacyGuardTitle"] = ("Gizlilik Kalkanı", "Privacy Shield"),
        ["EnablePrivacyGuardCheck"] = ("Otomatik Gizlilik Kalkanını etkinleştir (Gönderim öncesi hassas veri taraması)", "Enable Automatic Privacy Shield (Scan sensitive data before sending)"),
        ["AutoMaskBeforeSendCheck"] = ("Sormadan otomatik maskele (Onay penceresini atla)", "Auto-mask without asking (Skip confirmation dialog)"),
        ["PrivacyAutoScanScreenshotsCheck"] = ("Ekran görüntüsü seçiminde yerel OCR ile otomatik tara ve sansürle", "Auto-scan and blur screenshots with local OCR on confirm"),
        ["PrivacyMaskSecretsCheck"] = ("API anahtarları, token ve şifreleri maskele", "Mask API keys, tokens, and passwords"),
        ["PrivacyMaskFinanceIdCheck"] = ("Finansal ve kimlik verilerini maskele (TCKN, IBAN, Kredi Kartı)", "Mask financial and ID data (National ID, IBAN, Credit Card)"),
        ["PrivacyMaskContactCheck"] = ("İletişim bilgilerini maskele (E-posta, Telefon)", "Mask contact information (Email, Phone)"),
        ["PrivacyOcrDisclaimer"] = ("Otomatik görsel maskeleme yerel Windows OCR çıktısına dayanır; göndermeden önce ekran görüntüsünü gözden geçirmeniz önerilir.", "Automatic visual masking relies on local Windows OCR output; reviewing the screenshot before sending is recommended."),
        ["PrivacySnipScanBtn"] = ("🛡️ Gizlilik Tara", "🛡️ Privacy Scan"),
        ["PrivacySnipScanTooltip"] = ("Seçili alanda hassas verileri yerel OCR ile tara ve sansürle", "Scan selected region offline with local OCR and blur sensitive data"),
        ["PrivacySnipScanning"] = ("🛡️ Taranıyor...", "🛡️ Scanning..."),
        ["PrivacySnipReviewBannerSingle"] = ("1 alan otomatik gizlendi — kontrol edip onaylayın", "1 area auto-hidden — review and confirm"),
        ["PrivacySnipReviewBannerPlural"] = ("{0} alan otomatik gizlendi — kontrol edip onaylayın", "{0} areas auto-hidden — review and confirm"),
        ["PrivacySnipClearAutoBtn"] = ("Otomatikleri Temizle", "Clear Auto"),
        ["PrivacySnipUndoHint"] = ("Geri Al: Ctrl+Z", "Undo: Ctrl+Z"),
        ["PrivacySnipNoFindings"] = ("Hassas veri bulunamadı", "No sensitive data found"),
        ["PrivacySnipDisabledNotice"] = ("Gizlilik Kalkanı Ayarlar'da kapalı", "Privacy Shield is disabled in Settings"),
        ["PrivacyConfirmTitle"] = ("Hassas Veri Algılandı", "Sensitive Data Detected"),
        ["PrivacyConfirmBody"] = ("Gönderilmek üzere olan içerikte hassas veriler algılandı: {0}.\n\nYapay zekâya göndermeden önce otomatik olarak maskelemek ister misiniz?", "Sensitive data was detected in the content to be sent: {0}.\n\nWould you like to mask it automatically before sending to AI?"),
        ["PrivacyMaskAndSendBtn"] = ("Maskeleyip Gönder", "Mask & Send"),
        ["PrivacySendAsIsBtn"] = ("Olduğu Gibi Gönder", "Send As-Is"),
        ["PrivacyMaskedStatus"] = ("Gizlilik Kalkanı: {0} maskelendi", "Privacy Shield: {0} masked"),
        ["PrivacyMaskedBadgeSingle"] = ("🛡️ 1 hassas veri maskelendi: {0}", "🛡️ 1 sensitive item masked: {0}"),
        ["PrivacyMaskedBadgePlural"] = ("🛡️ {0} hassas veri maskelendi: {1}", "🛡️ {0} sensitive items masked: {1}"),
        ["PrivacyAutoBlurHint"] = ("Gizlilik Kalkanı: {0} otomatik sansürlendi · İnceleyip tekrar Enter/Onayla basın · Geri Al: Ctrl+Z", "Privacy Shield: {0} auto-blurred · Review and press Enter/Confirm again · Undo: Ctrl+Z"),
        ["PrivacyCat_ApiKey"] = ("API Anahtarı", "API Key"),
        ["PrivacyCat_Secret"] = ("Şifre/Gizli Anahtar", "Secret/Password"),
        ["PrivacyCat_Tckn"] = ("TCKN", "National ID"),
        ["PrivacyCat_Iban"] = ("IBAN", "IBAN"),
        ["PrivacyCat_CreditCard"] = ("Kredi Kartı", "Credit Card"),
        ["PrivacyCat_Email"] = ("E-posta", "Email"),
        ["PrivacyCat_Phone"] = ("Telefon", "Phone"),

        // v3 Optional Cloud Account & Sync
        ["CardCloudSyncTitle"] = ("Bulut Hesabı ve Senkronizasyon (İsteğe Bağlı)", "Cloud Account & Sync (Optional)"),
        ["CloudStatusOffline"] = ("Çevrimdışı", "Offline"),
        ["CloudStatusSignedIn"] = ("Bağlı", "Signed In"),
        ["CloudBaseUrlLabel"] = ("API Sunucu Adresi (Base URL)", "API Server Address (Base URL)"),
        ["CloudTestHealthBtn"] = ("Bağlantıyı Test Et", "Test Connection"),
        ["CloudEmailLabel"] = ("E-posta", "Email"),
        ["CloudPasswordLabel"] = ("Şifre", "Password"),
        ["CloudDisplayNameLabel"] = ("Görünen Ad (Kayıt için)", "Display Name (for Register)"),
        ["CloudLoginBtn"] = ("Giriş Yap", "Sign In"),
        ["CloudRegisterBtn"] = ("Kayıt Ol", "Register"),
        ["CloudLogoutBtn"] = ("Çıkış Yap", "Sign Out"),
        ["CloudPushLatestBtn"] = ("☁️ Son Kaydı Buluta Gönder", "☁️ Send Latest Capture to Cloud"),
        ["CloudRefreshBtn"] = ("↻ Bulut Kayıtlarını / Şablonlarını Yenile", "↻ Refresh Cloud Captures / Templates"),
        ["CloudOfflineHint"] = ("İsteğe bağlıdır: Giriş yapılmadığında uygulama %100 çevrimdışı çalışır. JWT token DPAPI ile şifreli saklanır.", "Optional: When signed out, the app works 100% offline. JWT tokens are stored encrypted with Windows DPAPI."),
        ["CloudEmailPasswordRequired"] = ("Lütfen e-posta ve şifre girin.", "Please enter email and password."),
        ["CloudSignInRequired"] = ("Bu işlem için önce bulut hesabınızla giriş yapın.", "Please sign in to your cloud account first."),
        ["CloudSessionExpired"] = ("Bulut oturumunuzun süresi doldu (401). Lütfen yeniden giriş yapın.", "Your cloud session has expired (401). Please sign in again."),
        ["CloudTimeoutError"] = ("Bulut API zaman aşımına uğradı. Yerel modda çalışmaya devam edebilirsiniz.", "Cloud API timed out. You can continue working offline."),
        ["CloudUnreachableError"] = ("Bulut API sunucusuna ulaşılamadı. Adresi kontrol edin veya çevrimdışı devam edin.", "Could not reach the Cloud API server. Check the URL or continue offline."),
        ["CloudInvalidResponseError"] = ("Bulut API sunucusundan beklenmeyen yanıt alındı.", "Received an unexpected response from the Cloud API server."),
        ["CloudInvalidUrlError"] = ("Geçerli bir http:// veya https:// API adresi girin.", "Please enter a valid http:// or https:// API URL."),
        ["CloudHealthOk"] = ("API sağlıklı ve erişilebilir (/health: 200 OK).", "API is healthy and reachable (/health: 200 OK)."),
        ["CloudNoLocalHistory"] = ("Buluta gönderilecek yerel geçmiş kaydı bulunamadı.", "No local history entry found to send to the cloud."),
        ["CloudPushSuccess"] = ("Son kayıt buluta gönderildi.", "Latest capture sent to cloud."),
        ["CloudLogoutDone"] = ("Bulut oturumu kapatıldı. Yerel çalışma devam ediyor.", "Signed out of cloud account. Local mode continues."),

        // Dashboard Cloud & Web Section
        ["NavCloudWeb"] = ("Bulut & Web", "Cloud & Web"),
        ["CloudWebViewSubtitle"] = ("Web istemcisine tek tıkla ulaşın ve bulut senkronizasyon durumunuzu yönetin.", "Open the web client in one click and manage your cloud synchronization status."),
        ["CloudWebClientCardTitle"] = ("Web İstemcisi", "Web Client"),
        ["CloudWebClientCardDesc"] = ("Buluta aktardığınız ekran kesiti ve pano kayıtlarına herhangi bir tarayıcıdan veya mobilden erişin. Tüm hassas veriler PrivacyGuard ile otomatik maskelenir.", "Access your synced screen and clipboard captures from any desktop or mobile browser. All sensitive data is automatically masked by PrivacyGuard."),
        ["OpenWebClientBtn"] = ("Web İstemcisini Aç", "Open Web Client"),
        ["CloudSyncPanelCardTitle"] = ("Bulut Senkronizasyonu", "Cloud Synchronization"),
        ["CloudManageSettingsBtn"] = ("Bulut Ayarlarını Yönet", "Manage Cloud Settings"),
        ["CloudSummaryKey"] = ("Bulut", "Cloud"),
        ["CloudSummaryConnected"] = ("Bağlı", "Connected"),
        ["CloudSummaryNotConfigured"] = ("Kapalı", "Off"),
        ["CloudStatusNotConfiguredBadge"] = ("Yapılandırılmadı", "Not Configured")
    };

    public static void InitializeFromSettings(SettingsStore store)
    {
        var lang = store.Load().Language;
        CurrentLanguage = Normalize(lang);
    }

    public static void SetLanguage(string languageCode, SettingsStore? persistStore = null)
    {
        var normalized = Normalize(languageCode);
        var changed = !CurrentLanguage.Equals(normalized, StringComparison.OrdinalIgnoreCase);
        CurrentLanguage = normalized;

        if (persistStore is not null)
        {
            var settings = persistStore.Load();
            settings.Language = normalized;
            persistStore.Save(settings);
        }

        if (changed || persistStore is not null)
            LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        if (Strings.TryGetValue(key, out var pair))
            return IsEnglish ? pair.En : pair.Tr;
        return key;
    }

    private static string Normalize(string? code) =>
        string.Equals(code?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";
}
