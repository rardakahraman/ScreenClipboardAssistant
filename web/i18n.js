(() => {
  "use strict";

  const TRANSLATIONS = {
    tr: {
      pageTitle: "ScreenClipboardAssistant — Bulut Web",
      brandSubtitle: "v3.0.0 Bulut İstemcisi",
      themeLight: "Açık Tema",
      themeDark: "Koyu Tema",
      logout: "Çıkış",
      apiChecking: "API kontrol ediliyor",
      apiWaking: "API uyanıyor (~30-50sn)",
      apiOnline: "API Çevrimiçi",
      apiOffline: "API Erişilemez",

      roleAdmin: "Yönetici",
      roleUser: "Kullanıcı",

      sidebarSummaryTitle: "Hızlı Özet",
      sidebarStatTotal: "Toplam Kayıt",
      sidebarStatAi: "AI Analizli",
      sidebarStatRedacted: "Maskeli Etiket",
      sidebarStatView: "Aktif Görünüm",

      tabLogin: "Giriş Yap",
      tabRegister: "Kayıt Ol",
      emailLabel: "E-posta",
      emailPlaceholder: "ornek@alanadi.com",
      passwordLabel: "Şifre",
      passwordPlaceholder: "••••••••",
      displayNameLabel: "Görünen Ad",
      displayNamePlaceholder: "Ad Soyad",
      registerPasswordLabel: "Şifre (en az 8 karakter, büyük/küçük harf ve rakam)",
      registerPasswordPlaceholder: "En az 8 karakter",
      loginSubmit: "Giriş Yap",
      registerSubmit: "Hesap Oluştur",
      apiOverrideSummary: "API Sunucu Adresi (İsteğe Bağlı Değiştir)",
      apiBaseUrlLabel: "API Base URL",
      applyUrl: "Adresi Uygula",
      resetUrl: "Varsayılana Dön",
      testConnection: "Bağlantıyı Test Et",

      navCaptures: "Kayıtlarım",
      navNewCapture: "Yeni Kayıt",
      navTemplates: "Prompt Şablonları",
      navAdmin: "Admin Paneli",

      searchLabel: "Ara",
      searchPlaceholder: "Başlık, OCR metni veya analiz...",
      sourceFilterLabel: "Kaynak Türü",
      sourceAll: "Tümü",
      sourceScreenSnip: "Ekran Kesiti",
      sourceClipboardText: "Pano Metni",
      sourceClipboardImage: "Pano Görseli",
      sourceFileText: "Dosya Metni",
      sourceFileImage: "Görsel Dosyası",
      sourceFilePdf: "PDF Dosyası",
      sourceApiUpload: "API Yüklemesi",
      filterBtn: "Filtrele",
      refreshBtn: "Yenile",
      capturesEmptyTitle: "Eşleşen kayıt bulunamadı",
      capturesEmptySub: "Yeni bir bulut kaydı oluşturabilir veya filtrelerinizi temizleyebilirsiniz.",
      prevPage: "Önceki",
      nextPage: "Sonraki",
      pageInfo: "Sayfa {page} / {totalPages} (Toplam {totalCount})",
      untitledCapture: "Başlıksız Kayıt",
      badgeAiAnalysis: "AI Analizi Var",
      badgeImages: "{count} Görsel",
      noTextPreview: "Metin önizlemesi yok.",
      openDetail: "Detayı Aç",
      quickCopyTitle: "Metni Kopyala",
      toastCopied: "Metin panoya kopyalandı.",
      footerLeft: "ScreenClipboardAssistant v3.0.0 · Gizlilik Kalkanı",
      footerShortcutHint: "Arama için",

      newCaptureTitleHeading: "Yeni Bulut Kaydı Oluştur",
      newCapturePrivacyNote: "Girilen OCR metni ve prompt, sunucu tarafındaki PrivacyGuard tarafından TCKN, IBAN, kredi kartı, API anahtarı ve iletişim bilgilerine karşı otomatik olarak maskelenir.",
      captureTitleLabel: "Başlık *",
      captureTitlePlaceholder: "Örn: Toplantı Notu veya Hata Ekranı",
      captureSourceLabel: "Kaynak Türü",
      captureOcrLabel: "OCR / İçerik Metni",
      captureOcrPlaceholder: "Metni buraya yapıştırın (hassas veriler sunucuda otomatik maskelenir)...",
      captureTemplateSelectLabel: "Kayıtlı Şablon Seç (İsteğe Bağlı)",
      captureTemplateCustomOpt: "Özel prompt yaz",
      captureImageLabel: "Görsel Ekle (İsteğe Bağlı, PNG/JPG/WEBP, maks. 10 MB)",
      capturePromptLabel: "Prompt / Analiz Talimatı",
      capturePromptPlaceholder: "Örn: Önemli maddeleri özetle ve aksiyon listesi çıkar...",
      captureRunGeminiLabel: "Sunucuda Gemini AI analizi çalıştır (runGeminiAnalysis)",
      captureSubmitBtn: "Kaydı Gönder",
      captureResetBtn: "Formu Temizle",
      captureCreatedHeading: "Kayıt Oluşturuldu",
      aiAnalysisHeading: "AI Analiz Sonucu",
      selectedFileHint: "Seçildi: {name} ({kb} KB)",
      captureCreatedPrivacy: "Kayıt ID: {id} · PrivacyGuard maskeleme sayısı: {count}",

      personalTemplateHeading: "Yeni Kişisel Prompt Şablonu",
      templateTitleLabel: "Şablon Başlığı *",
      personalTemplateTitlePlaceholder: "Örn: Haftalık Durum Özeti",
      templateTextLabel: "Prompt Metni *",
      personalTemplateTextPlaceholder: "İçeriği maddeler halinde özetle...",
      addPersonalTemplateBtn: "Kişisel Şablon Ekle",
      accessibleTemplatesHeading: "Erişilebilir Şablonlar",
      templatesEmptyTitle: "Kayıtlı prompt şablonu bulunamadı",
      templatesEmptySub: "Yukarıdaki formdan kendi kişisel şablonunuzu ekleyebilirsiniz.",
      badgeGlobal: "Global",
      badgePersonal: "Kişisel",
      useInNewCapture: "Yeni Kayıtta Kullan",
      deleteBtn: "Sil",

      adminSummaryHeading: "Yönetici Özeti",
      statUsers: "Toplam Kullanıcı",
      statCaptures: "Toplam Kayıt",
      statGlobalTemplates: "Global Şablon",
      statPersonalTemplates: "Kişisel Şablon",
      addGlobalTemplateHeading: "Global Prompt Şablonu Ekle",
      globalTemplateTitlePlaceholder: "Örn: Teknik Hata Çözümleyici",
      globalTemplateTextPlaceholder: "Tüm kullanıcıların erişebileceği sistem şablonu...",
      addGlobalTemplateBtn: "Global Şablon Ekle",
      globalTemplatesHeading: "Global Şablonlar",
      adminTemplatesEmptyTitle: "Global şablon bulunamadı",
      adminTemplatesEmptySub: "Yukarıdaki formdan tüm kullanıcılar için ortak şablon ekleyebilirsiniz.",
      deleteGlobalTemplateBtn: "Global Şablonu Sil",

      footerApiSetting: "API Bağlantı Ayarı",
      updateBtn: "Güncelle",
      healthTestBtn: "/health Test",

      modalTitleDefault: "Kayıt Detayı",
      closeBtn: "Kapat",
      modalImageLabel: "Ekli Görsel",
      modalOcrLabel: "Maskelenmiş OCR Metni (redactedOcrText)",
      modalPromptLabel: "Kullanılan Prompt (promptUsed)",
      modalAnalysisLabel: "AI Analiz Sonucu (analysisResult)",
      modalDeleteCaptureBtn: "Kaydı Sil",
      copyBtn: "Kopyala",
      copiedBtn: "Kopyalandı",
      noOcrText: "(OCR metni yok)",
      noPromptText: "(Prompt belirtilmedi)",
      noAnalysisText: "(AI analiz sonucu yok)",
      loadingImage: "Görsel yükleniyor...",
      imageLoadFailed: "Görsel yüklenemedi: {error}",
      imageAlt: "Ekli kayıt görseli",
      privacyModalSummary: "PrivacyGuard: {count} hassas veri maskelendi{summary}.",

      errApiUnreachable: "API sunucusuna ({url}) ulaşılamadı. Sunucunun çalıştığından ve CORS izinlerinin doğru yapılandırıldığından emin olun.",
      errSessionExpired: "Oturumunuzun süresi doldu veya yetkiniz geçersiz (401). Lütfen tekrar giriş yapın.",
      errInvalidCredentials: "E-posta veya şifre hatalı.",
      errForbidden: "Bu işlem için yetkiniz bulunmuyor (403).",
      errNotFound: "İstenen kayıt bulunamadı (404).",
      errConflict: "Bu kayıt zaten mevcut (409).",
      errServer: "Sunucu hatası oluştu (HTTP {status}).",
      errInvalidUrl: "Lütfen http:// veya https:// ile başlayan geçerli bir API adresi girin.",
      errEmailPasswordRequired: "Lütfen e-posta ve şifre girin.",
      errRegisterFieldsRequired: "Lütfen tüm kayıt alanlarını doldurun.",
      errTitleRequired: "Lütfen kayıt başlığı girin.",
      errImageTooLarge: "Görsel boyutu en fazla 10 MB olabilir.",
      errImageReadFailed: "Görsel dosyası okunamadı.",
      errTemplateFieldsRequired: "Şablon başlığı ve prompt metni zorunludur.",
      errGlobalTemplateFieldsRequired: "Global şablon başlığı ve prompt metni zorunludur.",
      errCopyFailed: "Panoya kopyalanamadı.",

      msgDefaultUrlRestored: "Varsayılan API adresine dönüldü.",
      msgApiUrlUpdated: "API adresi güncellendi: {url}",
      msgHealthSuccess: "API bağlantısı başarılı (/health: {status}).",
      msgWelcome: "Hoş geldiniz, {name}.",
      msgRegistered: "Hesabınız oluşturuldu ve giriş yapıldı.",
      msgLoggedOut: "Oturum kapatıldı.",
      msgCaptureDeleted: "Kayıt silindi.",
      msgCaptureCreated: "Yeni kayıt buluta kaydedildi.",
      msgPersonalTemplateAdded: "Kişisel şablon eklendi.",
      msgPersonalTemplateDeleted: "Kişisel şablon silindi.",
      msgGlobalTemplateAdded: "Global şablon eklendi.",
      msgGlobalTemplateDeleted: "Global şablon silindi.",

      confirmDeleteCapture: "Bu kaydı kalıcı olarak silmek istiyor musunuz?",
      confirmDeletePersonalTemplate: "Bu kişisel şablon silinsin mi?",
      confirmDeleteGlobalTemplate: "Bu global şablon tüm kullanıcılardan kaldırılsın mı?"
    },
    en: {
      pageTitle: "ScreenClipboardAssistant — Cloud Web",
      brandSubtitle: "v3.0.0 Cloud Client",
      themeLight: "Light Theme",
      themeDark: "Dark Theme",
      logout: "Sign Out",
      apiChecking: "Checking API",
      apiWaking: "Waking API (~30-50s)",
      apiOnline: "API Online",
      apiOffline: "API Unreachable",

      roleAdmin: "Admin",
      roleUser: "User",

      sidebarSummaryTitle: "Quick Overview",
      sidebarStatTotal: "Total Captures",
      sidebarStatAi: "AI Analyzed",
      sidebarStatRedacted: "Redacted Tags",
      sidebarStatView: "Active View",

      tabLogin: "Sign In",
      tabRegister: "Register",
      emailLabel: "Email",
      emailPlaceholder: "name@example.com",
      passwordLabel: "Password",
      passwordPlaceholder: "••••••••",
      displayNameLabel: "Display Name",
      displayNamePlaceholder: "Full Name",
      registerPasswordLabel: "Password (min 8 chars, upper/lowercase & digit)",
      registerPasswordPlaceholder: "At least 8 characters",
      loginSubmit: "Sign In",
      registerSubmit: "Create Account",
      apiOverrideSummary: "API Server Address (Optional Override)",
      apiBaseUrlLabel: "API Base URL",
      applyUrl: "Apply URL",
      resetUrl: "Reset Default",
      testConnection: "Test Connection",

      navCaptures: "My Captures",
      navNewCapture: "New Capture",
      navTemplates: "Prompt Templates",
      navAdmin: "Admin Panel",

      searchLabel: "Search",
      searchPlaceholder: "Title, OCR text, or analysis...",
      sourceFilterLabel: "Source Type",
      sourceAll: "All",
      sourceScreenSnip: "Screen Snip",
      sourceClipboardText: "Clipboard Text",
      sourceClipboardImage: "Clipboard Image",
      sourceFileText: "File Text",
      sourceFileImage: "Image File",
      sourceFilePdf: "PDF File",
      sourceApiUpload: "API Upload",
      filterBtn: "Filter",
      refreshBtn: "Refresh",
      capturesEmptyTitle: "No matching captures found",
      capturesEmptySub: "Create a new cloud capture or clear your search filters.",
      prevPage: "Previous",
      nextPage: "Next",
      pageInfo: "Page {page} / {totalPages} (Total {totalCount})",
      untitledCapture: "Untitled Capture",
      badgeAiAnalysis: "Has AI Analysis",
      badgeImages: "{count} Image(s)",
      noTextPreview: "No text preview available.",
      openDetail: "Open Details",
      quickCopyTitle: "Copy Text",
      toastCopied: "Text copied to clipboard.",
      footerLeft: "ScreenClipboardAssistant v3.0.0 · Privacy Shield",
      footerShortcutHint: "Press to search",

      newCaptureTitleHeading: "Create New Cloud Capture",
      newCapturePrivacyNote: "Submitted OCR text and prompts are automatically redacted by server-side PrivacyGuard for national IDs, IBANs, credit cards, API keys, and contact details.",
      captureTitleLabel: "Title *",
      captureTitlePlaceholder: "e.g., Meeting Notes or Error Screenshot",
      captureSourceLabel: "Source Type",
      captureOcrLabel: "OCR / Content Text",
      captureOcrPlaceholder: "Paste text here (sensitive data is redacted automatically on the server)...",
      captureTemplateSelectLabel: "Select Saved Template (Optional)",
      captureTemplateCustomOpt: "Write custom prompt",
      captureImageLabel: "Attach Image (Optional, PNG/JPG/WEBP, max 10 MB)",
      capturePromptLabel: "Prompt / Analysis Instruction",
      capturePromptPlaceholder: "e.g., Summarize key points and list action items...",
      captureRunGeminiLabel: "Run server-side Gemini AI analysis (runGeminiAnalysis)",
      captureSubmitBtn: "Submit Capture",
      captureResetBtn: "Clear Form",
      captureCreatedHeading: "Capture Created",
      aiAnalysisHeading: "AI Analysis Result",
      selectedFileHint: "Selected: {name} ({kb} KB)",
      captureCreatedPrivacy: "Capture ID: {id} · PrivacyGuard redactions: {count}",

      personalTemplateHeading: "New Personal Prompt Template",
      templateTitleLabel: "Template Title *",
      personalTemplateTitlePlaceholder: "e.g., Weekly Status Summary",
      templateTextLabel: "Prompt Text *",
      personalTemplateTextPlaceholder: "Summarize the content into concise bullet points...",
      addPersonalTemplateBtn: "Add Personal Template",
      accessibleTemplatesHeading: "Accessible Templates",
      templatesEmptyTitle: "No prompt templates found",
      templatesEmptySub: "Create your own personal template using the form above.",
      badgeGlobal: "Global",
      badgePersonal: "Personal",
      useInNewCapture: "Use in New Capture",
      deleteBtn: "Delete",

      adminSummaryHeading: "Admin Overview",
      statUsers: "Total Users",
      statCaptures: "Total Captures",
      statGlobalTemplates: "Global Templates",
      statPersonalTemplates: "Personal Templates",
      addGlobalTemplateHeading: "Add Global Prompt Template",
      globalTemplateTitlePlaceholder: "e.g., Technical Error Debugger",
      globalTemplateTextPlaceholder: "System template shared with all users...",
      addGlobalTemplateBtn: "Add Global Template",
      globalTemplatesHeading: "Global Templates",
      adminTemplatesEmptyTitle: "No global templates found",
      adminTemplatesEmptySub: "Use the form above to add a shared template for all users.",
      deleteGlobalTemplateBtn: "Delete Global Template",

      footerApiSetting: "API Connection Setting",
      updateBtn: "Update",
      healthTestBtn: "/health Test",

      modalTitleDefault: "Capture Details",
      closeBtn: "Close",
      modalImageLabel: "Attached Image",
      modalOcrLabel: "Redacted OCR Text (redactedOcrText)",
      modalPromptLabel: "Prompt Used (promptUsed)",
      modalAnalysisLabel: "AI Analysis Result (analysisResult)",
      modalDeleteCaptureBtn: "Delete Capture",
      copyBtn: "Copy",
      copiedBtn: "Copied",
      noOcrText: "(No OCR text)",
      noPromptText: "(No prompt specified)",
      noAnalysisText: "(No AI analysis result)",
      loadingImage: "Loading image...",
      imageLoadFailed: "Failed to load image: {error}",
      imageAlt: "Attached capture image",
      privacyModalSummary: "PrivacyGuard: {count} sensitive item(s) redacted{summary}.",

      errApiUnreachable: "Could not reach the API server ({url}). Verify the server is running and CORS origins are configured.",
      errSessionExpired: "Your session has expired or is unauthorized (401). Please sign in again.",
      errInvalidCredentials: "Invalid email or password.",
      errForbidden: "You do not have permission for this action (403).",
      errNotFound: "Requested item was not found (404).",
      errConflict: "This record already exists (409).",
      errServer: "Server error occurred (HTTP {status}).",
      errInvalidUrl: "Please enter a valid API URL starting with http:// or https://.",
      errEmailPasswordRequired: "Please enter both email and password.",
      errRegisterFieldsRequired: "Please fill in all registration fields.",
      errTitleRequired: "Please enter a capture title.",
      errImageTooLarge: "Image size cannot exceed 10 MB.",
      errImageReadFailed: "Could not read the selected image file.",
      errTemplateFieldsRequired: "Template title and prompt text are required.",
      errGlobalTemplateFieldsRequired: "Global template title and prompt text are required.",
      errCopyFailed: "Could not copy to clipboard.",

      msgDefaultUrlRestored: "Restored default API URL.",
      msgApiUrlUpdated: "API URL updated: {url}",
      msgHealthSuccess: "API connection healthy (/health: {status}).",
      msgWelcome: "Welcome, {name}.",
      msgRegistered: "Account created and signed in.",
      msgLoggedOut: "Signed out.",
      msgCaptureDeleted: "Capture deleted.",
      msgCaptureCreated: "New capture saved to cloud.",
      msgPersonalTemplateAdded: "Personal template added.",
      msgPersonalTemplateDeleted: "Personal template deleted.",
      msgGlobalTemplateAdded: "Global template added.",
      msgGlobalTemplateDeleted: "Global template deleted.",

      confirmDeleteCapture: "Permanently delete this capture?",
      confirmDeletePersonalTemplate: "Delete this personal template?",
      confirmDeleteGlobalTemplate: "Remove this global template for all users?"
    }
  };

  const SOURCE_TYPE_KEYS = {
    ScreenSnip: "sourceScreenSnip",
    ClipboardText: "sourceClipboardText",
    ClipboardImage: "sourceClipboardImage",
    FileText: "sourceFileText",
    FileImage: "sourceFileImage",
    FilePdf: "sourceFilePdf",
    ApiUpload: "sourceApiUpload"
  };

  const BUILT_IN_GLOBAL_TEMPLATES = [
    {
      trTitle: "Özetle ve Ana Noktaları Çıkar",
      trPrompt: "Yakalanan içeriği temel kararlar, aksiyon maddeleri ve teslim tarihlerini öne çıkararak kısa maddeler hâlinde özetle.",
      enTitle: "Summarize & Extract Key Points",
      enPrompt: "Summarize the captured content concisely into bullet points, highlighting key decisions, action items, and deadlines."
    },
    {
      trTitle: "Yapılandırılmış Tablo Çıkar",
      trPrompt: "Yakalanan metin veya görseli analiz et ve tablo verilerini net sütun başlıklarıyla temiz bir Markdown tablosuna dönüştür.",
      enTitle: "Extract Structured Table",
      enPrompt: "Analyze the captured text or image and extract any tabular data into a clean Markdown table with clear column headers."
    },
    {
      trTitle: "Hata veya Kod Parçacığını Açıkla",
      trPrompt: "Yakalamadaki hata mesajını veya kod parçacığını belirle, kök nedenini açıkça anlat ve uygulanabilir bir çözüm öner.",
      enTitle: "Explain Error or Code Snippet",
      enPrompt: "Identify the error message or code snippet in the capture, explain the root cause clearly, and suggest a practical fix."
    }
  ];

  // Client-side TR/EN display mapping ONLY for the 3 built-in seed captures.
  const BUILT_IN_SAMPLE_CAPTURES = [
    {
      trTitle: "Sprint Planlama Aksiyon Maddeleri",
      trOcr: "Toplantı notları: 3. çeyrek fatura onayı için [REDACTED: EMAIL] veya [REDACTED: PHONE] üzerinden dönüş alınacak.",
      trPrompt: "Özetle ve Ana Noktaları Çıkar",
      trAnalysis: "Ana aksiyon maddesi: Gizlilik maskelemesi sonrasında fatura sorumlusu ile 3. çeyrek fatura onayını teyit edin.",
      enTitle: "Sprint Planning Action Items",
      enOcr: "Meeting notes: Follow up with [REDACTED: EMAIL] or [REDACTED: PHONE] regarding Q3 invoice approval.",
      enPrompt: "Summarize & Extract Key Points",
      enAnalysis: "Key action item: Confirm Q3 invoice approval with the billing contact after privacy redaction."
    },
    {
      trTitle: "API Yapılandırma Tanılaması",
      trOcr: "Uyarı: Yerel ortam kontrolünde yedek anahtar [REDACTED: API_KEY] tespit edildi.",
      trPrompt: "Hata veya Kod Parçacığını Açıkla",
      trAnalysis: "Hassas kimlik doğrulama anahtarları istemci sınırından çıkmadan önce otomatik olarak maskelendi.",
      enTitle: "API Configuration Diagnostic",
      enOcr: "Warning: Fallback key [REDACTED: API_KEY] detected in local environment check.",
      enPrompt: "Explain Error or Code Snippet",
      enAnalysis: "Sensitive credential tokens were masked automatically before leaving the client boundary."
    },
    {
      trTitle: "Tedarikçi Ödeme Özeti",
      trOcr: "Bulut barındırma yenilemesi için transfer referansı [REDACTED: IBAN] — iletişim: [REDACTED: EMAIL].",
      trPrompt: "Yapılandırılmış Tablo Çıkar",
      trAnalysis: "Hassas IBAN ve e-posta bilgileri maskelenerek tedarikçi ödeme özeti çıkarıldı.",
      enTitle: "Vendor Payment Summary",
      enOcr: "Transfer reference [REDACTED: IBAN] for cloud hosting renewal — contact [REDACTED: EMAIL].",
      enPrompt: "Extract Structured Table",
      enAnalysis: "Extracted vendor payment summary with sensitive IBAN and email identifiers redacted."
    }
  ];

  function translateBuiltInTemplate(tpl, lang) {
    if (!tpl || !tpl.isGlobal) {
      return { title: tpl ? tpl.title : "", promptText: tpl ? tpl.promptText : "" };
    }

    const titleLower = String(tpl.title || "").trim().toLowerCase();
    const match = BUILT_IN_GLOBAL_TEMPLATES.find(
      (item) =>
        item.trTitle.toLowerCase() === titleLower ||
        item.enTitle.toLowerCase() === titleLower
    );

    if (!match) {
      return { title: tpl.title, promptText: tpl.promptText };
    }

    return lang === "en"
      ? { title: match.enTitle, promptText: match.enPrompt }
      : { title: match.trTitle, promptText: match.trPrompt };
  }

  function translateBuiltInCapture(item, lang) {
    if (!item) return null;
    const titleLower = String(item.title || "").trim().toLowerCase();
    const match = BUILT_IN_SAMPLE_CAPTURES.find(
      (sample) =>
        sample.trTitle.toLowerCase() === titleLower ||
        sample.enTitle.toLowerCase() === titleLower
    );

    if (!match) {
      return {
        title: item.title,
        ocrPreview: item.redactedOcrTextPreview,
        ocrText: item.redactedOcrText,
        promptUsed: item.promptUsed,
        analysisResult: item.analysisResult
      };
    }

    if (lang === "en") {
      return {
        title: match.enTitle,
        ocrPreview: match.enOcr,
        ocrText: match.enOcr,
        promptUsed: match.enPrompt,
        analysisResult: match.enAnalysis
      };
    }

    return {
      title: match.trTitle,
      ocrPreview: match.trOcr,
      ocrText: match.trOcr,
      promptUsed: match.trPrompt,
      analysisResult: match.trAnalysis
    };
  }

  function translateSourceType(sourceType, lang) {
    const key = SOURCE_TYPE_KEYS[sourceType];
    if (!key) return sourceType || "Capture";
    return t(lang, key);
  }

  function translateRole(role, lang) {
    if (!role) return "";
    const lower = String(role).trim().toLowerCase();
    if (lower === "admin") return t(lang, "roleAdmin");
    if (lower === "user") return t(lang, "roleUser");
    return role;
  }

  const REDACTED_TYPE_TR = {
    IBAN: "IBAN",
    PHONE: "TELEFON",
    EMAIL: "E-POSTA",
    API_KEY: "API ANAHTARI",
    SECRET: "GİZLİ ANAHTAR",
    NATIONAL_ID: "TCKN",
    TCKN: "TCKN",
    CARD: "KREDİ KARTI",
    CREDIT_CARD: "KREDİ KARTI"
  };

  function formatRedactedTag(rawTag, lang) {
    const tag = String(rawTag || "");
    if (lang === "en") return tag;

    const match = /^\[REDACTED:\s*([^\]]+)\]$/i.exec(tag);
    if (!match) return tag;

    const rawType = match[1].trim();
    const mapped = REDACTED_TYPE_TR[rawType.toUpperCase()] || rawType;
    return `[GİZLENDİ: ${mapped}]`;
  }

  function t(lang, key, vars) {
    const dict = TRANSLATIONS[lang] || TRANSLATIONS.tr;
    let text = Object.prototype.hasOwnProperty.call(dict, key)
      ? dict[key]
      : (TRANSLATIONS.tr[key] || key);

    if (vars && typeof vars === "object") {
      Object.keys(vars).forEach((k) => {
        text = text.replaceAll(`{${k}}`, String(vars[k]));
      });
    }
    return text;
  }

  window.SCA_I18N = {
    t,
    translateBuiltInTemplate,
    translateBuiltInCapture,
    translateSourceType,
    translateRole,
    formatRedactedTag
  };
})();
