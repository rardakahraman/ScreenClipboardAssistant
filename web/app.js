(() => {
  "use strict";

  const STORAGE_KEYS = {
    token: "sca_web_access_token",
    user: "sca_web_user",
    theme: "sca_web_theme",
    apiUrlOverride: "sca_web_api_url_override"
  };

  const DEFAULT_API_URL =
    (window.SCA_CONFIG && typeof window.SCA_CONFIG.API_BASE_URL === "string" && window.SCA_CONFIG.API_BASE_URL.trim())
      ? window.SCA_CONFIG.API_BASE_URL.trim().replace(/\/+$/, "")
      : "http://localhost:5000";

  const state = {
    token: localStorage.getItem(STORAGE_KEYS.token) || "",
    user: safeParseJson(localStorage.getItem(STORAGE_KEYS.user)),
    activeView: "captures",
    capturesPage: 1,
    capturesTotalPages: 1,
    templates: [],
    activeModalCaptureId: null,
    activeBlobUrls: [],
    selectedImageBase64: null,
    selectedImageFileName: null,
    selectedImageContentType: null
  };

  const els = {
    themeToggleBtn: document.getElementById("themeToggleBtn"),
    logoutBtn: document.getElementById("logoutBtn"),
    userChip: document.getElementById("userChip"),
    globalAlert: document.getElementById("globalAlert"),

    authSection: document.getElementById("authSection"),
    workspaceSection: document.getElementById("workspaceSection"),
    tabLoginBtn: document.getElementById("tabLoginBtn"),
    tabRegisterBtn: document.getElementById("tabRegisterBtn"),
    loginForm: document.getElementById("loginForm"),
    loginEmail: document.getElementById("loginEmail"),
    loginPassword: document.getElementById("loginPassword"),
    loginSubmitBtn: document.getElementById("loginSubmitBtn"),
    registerForm: document.getElementById("registerForm"),
    registerDisplayName: document.getElementById("registerDisplayName"),
    registerEmail: document.getElementById("registerEmail"),
    registerPassword: document.getElementById("registerPassword"),
    registerSubmitBtn: document.getElementById("registerSubmitBtn"),

    authApiUrlInput: document.getElementById("authApiUrlInput"),
    authSaveApiUrlBtn: document.getElementById("authSaveApiUrlBtn"),
    authResetApiUrlBtn: document.getElementById("authResetApiUrlBtn"),
    authHealthBtn: document.getElementById("authHealthBtn"),

    navButtons: Array.from(document.querySelectorAll(".nav-btn")),
    adminNavBtn: document.getElementById("adminNavBtn"),
    views: {
      captures: document.getElementById("view-captures"),
      "new-capture": document.getElementById("view-new-capture"),
      templates: document.getElementById("view-templates"),
      admin: document.getElementById("view-admin")
    },

    captureSearchInput: document.getElementById("captureSearchInput"),
    captureSourceFilter: document.getElementById("captureSourceFilter"),
    captureFilterBtn: document.getElementById("captureFilterBtn"),
    captureRefreshBtn: document.getElementById("captureRefreshBtn"),
    capturesList: document.getElementById("capturesList"),
    capturesEmpty: document.getElementById("capturesEmpty"),
    capturesPagination: document.getElementById("capturesPagination"),
    capturesPrevBtn: document.getElementById("capturesPrevBtn"),
    capturesPageInfo: document.getElementById("capturesPageInfo"),
    capturesNextBtn: document.getElementById("capturesNextBtn"),

    newCaptureForm: document.getElementById("newCaptureForm"),
    newCaptureTitle: document.getElementById("newCaptureTitle"),
    newCaptureSource: document.getElementById("newCaptureSource"),
    newCaptureOcrText: document.getElementById("newCaptureOcrText"),
    newCaptureTemplateSelect: document.getElementById("newCaptureTemplateSelect"),
    newCaptureImageFile: document.getElementById("newCaptureImageFile"),
    newCaptureImageHint: document.getElementById("newCaptureImageHint"),
    newCapturePrompt: document.getElementById("newCapturePrompt"),
    newCaptureRunGemini: document.getElementById("newCaptureRunGemini"),
    newCaptureSubmitBtn: document.getElementById("newCaptureSubmitBtn"),
    newCaptureResetBtn: document.getElementById("newCaptureResetBtn"),
    newCaptureResultBox: document.getElementById("newCaptureResultBox"),
    newCaptureWarningBox: document.getElementById("newCaptureWarningBox"),
    newCapturePrivacyInfo: document.getElementById("newCapturePrivacyInfo"),
    newCaptureAnalysisWrap: document.getElementById("newCaptureAnalysisWrap"),
    newCaptureAnalysisText: document.getElementById("newCaptureAnalysisText"),

    personalTemplateForm: document.getElementById("personalTemplateForm"),
    personalTemplateTitle: document.getElementById("personalTemplateTitle"),
    personalTemplateText: document.getElementById("personalTemplateText"),
    personalTemplateSubmitBtn: document.getElementById("personalTemplateSubmitBtn"),
    templatesRefreshBtn: document.getElementById("templatesRefreshBtn"),
    templatesList: document.getElementById("templatesList"),
    templatesEmpty: document.getElementById("templatesEmpty"),

    adminRefreshBtn: document.getElementById("adminRefreshBtn"),
    statTotalUsers: document.getElementById("statTotalUsers"),
    statTotalCaptures: document.getElementById("statTotalCaptures"),
    statGlobalTemplates: document.getElementById("statGlobalTemplates"),
    statPersonalTemplates: document.getElementById("statPersonalTemplates"),
    globalTemplateForm: document.getElementById("globalTemplateForm"),
    globalTemplateTitle: document.getElementById("globalTemplateTitle"),
    globalTemplateText: document.getElementById("globalTemplateText"),
    globalTemplateSubmitBtn: document.getElementById("globalTemplateSubmitBtn"),
    adminTemplatesList: document.getElementById("adminTemplatesList"),
    adminTemplatesEmpty: document.getElementById("adminTemplatesEmpty"),

    activeApiUrlLabel: document.getElementById("activeApiUrlLabel"),
    workspaceApiUrlInput: document.getElementById("workspaceApiUrlInput"),
    workspaceSaveApiUrlBtn: document.getElementById("workspaceSaveApiUrlBtn"),
    workspaceHealthBtn: document.getElementById("workspaceHealthBtn"),

    captureModalBackdrop: document.getElementById("captureModalBackdrop"),
    modalTitle: document.getElementById("modalTitle"),
    modalMeta: document.getElementById("modalMeta"),
    modalCloseBtn: document.getElementById("modalCloseBtn"),
    modalDoneBtn: document.getElementById("modalDoneBtn"),
    modalDeleteBtn: document.getElementById("modalDeleteBtn"),
    modalWarningBanner: document.getElementById("modalWarningBanner"),
    modalPrivacySummary: document.getElementById("modalPrivacySummary"),
    modalImageSection: document.getElementById("modalImageSection"),
    modalImageContainer: document.getElementById("modalImageContainer"),
    modalOcrText: document.getElementById("modalOcrText"),
    modalPromptText: document.getElementById("modalPromptText"),
    modalAnalysisText: document.getElementById("modalAnalysisText")
  };

  function safeParseJson(raw) {
    if (!raw) return null;
    try {
      return JSON.parse(raw);
    } catch {
      return null;
    }
  }

  function getApiBaseUrl() {
    const override = localStorage.getItem(STORAGE_KEYS.apiUrlOverride);
    if (override && override.trim()) {
      return override.trim().replace(/\/+$/, "");
    }
    return DEFAULT_API_URL;
  }

  function syncApiUrlInputs() {
    const url = getApiBaseUrl();
    els.authApiUrlInput.value = url;
    els.workspaceApiUrlInput.value = url;
    els.activeApiUrlLabel.textContent = url;
  }

  function setApiUrlOverride(rawUrl) {
    const trimmed = (rawUrl || "").trim().replace(/\/+$/, "");
    if (!trimmed) {
      localStorage.removeItem(STORAGE_KEYS.apiUrlOverride);
      syncApiUrlInputs();
      showAlert("Varsayılan API adresine dönüldü.", "info");
      return;
    }
    if (!/^https?:\/\/.+/i.test(trimmed)) {
      showAlert("Lütfen http:// veya https:// ile başlayan geçerli bir API adresi girin.", "error");
      return;
    }
    localStorage.setItem(STORAGE_KEYS.apiUrlOverride, trimmed);
    syncApiUrlInputs();
    showAlert(`API adresi güncellendi: ${trimmed}`, "success");
  }

  function initTheme() {
    const saved = localStorage.getItem(STORAGE_KEYS.theme) || "dark";
    applyTheme(saved === "light" ? "light" : "dark");
  }

  function applyTheme(theme) {
    document.documentElement.setAttribute("data-theme", theme);
    localStorage.setItem(STORAGE_KEYS.theme, theme);
    els.themeToggleBtn.textContent = theme === "dark" ? "Açık Tema" : "Koyu Tema";
    const metaTheme = document.querySelector('meta[name="theme-color"]');
    if (metaTheme) {
      metaTheme.setAttribute("content", theme === "dark" ? "#09090b" : "#f4f5f7");
    }
  }

  let alertTimer = null;
  function showAlert(message, kind = "info") {
    els.globalAlert.textContent = message;
    els.globalAlert.className = `alert ${kind}`;
    if (alertTimer) clearTimeout(alertTimer);
    if (kind !== "error") {
      alertTimer = setTimeout(() => {
        els.globalAlert.classList.add("hidden");
      }, 5000);
    }
  }

  function clearAlert() {
    els.globalAlert.classList.add("hidden");
    els.globalAlert.textContent = "";
  }

  function isAdmin() {
    return Boolean(state.user && Array.isArray(state.user.roles) && state.user.roles.includes("Admin"));
  }

  function saveSession(token, user) {
    state.token = token;
    state.user = user;
    localStorage.setItem(STORAGE_KEYS.token, token);
    localStorage.setItem(STORAGE_KEYS.user, JSON.stringify(user));
  }

  function clearSession() {
    state.token = "";
    state.user = null;
    localStorage.removeItem(STORAGE_KEYS.token);
    localStorage.removeItem(STORAGE_KEYS.user);
    closeCaptureModal();
  }

  async function apiFetch(path, options = {}) {
    const url = `${getApiBaseUrl()}${path}`;
    const headers = new Headers(options.headers || {});
    if (options.auth !== false && state.token) {
      headers.set("Authorization", `Bearer ${state.token}`);
    }
    if (options.json !== undefined) {
      headers.set("Content-Type", "application/json");
    }

    let response;
    try {
      response = await fetch(url, {
        method: options.method || "GET",
        headers,
        body: options.json !== undefined ? JSON.stringify(options.json) : options.body
      });
    } catch {
      throw new Error(
        `API sunucusuna (${getApiBaseUrl()}) ulaşılamadı. Sunucunun çalıştığından ve CORS izinlerinin doğru yapılandırıldığından emin olun.`
      );
    }

    if (response.status === 401 && options.auth !== false) {
      clearSession();
      renderAuthState();
      throw new Error("Oturumunuzun süresi doldu veya yetkiniz geçersiz (401). Lütfen tekrar giriş yapın.");
    }

    if (!response.ok) {
      const msg = await parseProblemDetails(response);
      throw new Error(msg);
    }

    if (options.responseType === "blob") {
      return await response.blob();
    }

    if (response.status === 204) {
      return null;
    }

    return await response.json();
  }

  async function parseProblemDetails(response) {
    try {
      const data = await response.json();
      if (data && data.errors && typeof data.errors === "object") {
        const parts = [];
        for (const key of Object.keys(data.errors)) {
          const arr = data.errors[key];
          if (Array.isArray(arr)) {
            arr.forEach((m) => parts.push(String(m)));
          }
        }
        if (parts.length > 0) return parts.join(" ");
      }
      if (data && typeof data.detail === "string" && data.detail.trim()) {
        return data.detail.trim();
      }
      if (data && typeof data.title === "string" && data.title.trim()) {
        return data.title.trim();
      }
    } catch {
      // Ignore non-JSON error body.
    }

    if (response.status === 401) return "E-posta veya şifre hatalı.";
    if (response.status === 403) return "Bu işlem için yetkiniz bulunmuyor (403).";
    if (response.status === 404) return "İstenen kayıt bulunamadı (404).";
    if (response.status === 409) return "Bu kayıt zaten mevcut (409).";
    return `Sunucu hatası oluştu (HTTP ${response.status}).`;
  }

  function formatDate(iso) {
    if (!iso) return "-";
    try {
      return new Intl.DateTimeFormat("tr-TR", {
        dateStyle: "short",
        timeStyle: "short"
      }).format(new Date(iso));
    } catch {
      return String(iso);
    }
  }

  function renderAuthState() {
    const signedIn = Boolean(state.token && state.user);
    els.authSection.classList.toggle("hidden", signedIn);
    els.workspaceSection.classList.toggle("hidden", !signedIn);
    els.logoutBtn.classList.toggle("hidden", !signedIn);
    els.userChip.classList.toggle("hidden", !signedIn);

    if (signedIn) {
      const roles = Array.isArray(state.user.roles) ? state.user.roles.join(", ") : "User";
      els.userChip.textContent = `${state.user.displayName || state.user.email} (${roles})`;
      els.adminNavBtn.classList.toggle("hidden", !isAdmin());
      if (state.activeView === "admin" && !isAdmin()) {
        state.activeView = "captures";
      }
      switchView(state.activeView);
    }
  }

  function switchView(viewName) {
    state.activeView = viewName;
    els.navButtons.forEach((btn) => {
      btn.classList.toggle("active", btn.dataset.view === viewName);
    });
    Object.entries(els.views).forEach(([key, section]) => {
      section.classList.toggle("hidden", key !== viewName);
    });

    if (viewName === "captures") {
      loadCaptures();
    } else if (viewName === "new-capture") {
      populateTemplateDropdown();
    } else if (viewName === "templates") {
      loadTemplates();
    } else if (viewName === "admin" && isAdmin()) {
      loadAdminPanel();
    }
  }

  async function testHealth() {
    try {
      const res = await apiFetch("/health", { auth: false });
      const status = res && res.status ? res.status : "ok";
      showAlert(`API bağlantısı başarılı (/health: ${status}).`, "success");
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  async function handleLogin(event) {
    event.preventDefault();
    clearAlert();
    const email = els.loginEmail.value.trim();
    const password = els.loginPassword.value;
    if (!email || !password) {
      showAlert("Lütfen e-posta ve şifre girin.", "error");
      return;
    }

    els.loginSubmitBtn.disabled = true;
    try {
      const data = await apiFetch("/api/v1/auth/login", {
        method: "POST",
        auth: false,
        json: { email, password }
      });
      saveSession(data.accessToken, data.user);
      els.loginPassword.value = "";
      renderAuthState();
      await loadTemplates(true);
      showAlert(`Hoş geldiniz, ${data.user.displayName}.`, "success");
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.loginSubmitBtn.disabled = false;
    }
  }

  async function handleRegister(event) {
    event.preventDefault();
    clearAlert();
    const displayName = els.registerDisplayName.value.trim();
    const email = els.registerEmail.value.trim();
    const password = els.registerPassword.value;
    if (!displayName || !email || !password) {
      showAlert("Lütfen tüm kayıt alanlarını doldurun.", "error");
      return;
    }

    els.registerSubmitBtn.disabled = true;
    try {
      const data = await apiFetch("/api/v1/auth/register", {
        method: "POST",
        auth: false,
        json: { displayName, email, password }
      });
      saveSession(data.accessToken, data.user);
      els.registerPassword.value = "";
      renderAuthState();
      await loadTemplates(true);
      showAlert("Hesabınız oluşturuldu ve giriş yapıldı.", "success");
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.registerSubmitBtn.disabled = false;
    }
  }

  async function handleLogout() {
    try {
      await apiFetch("/api/v1/auth/logout", { method: "POST" });
    } catch {
      // Clear local session even if network fails.
    }
    clearSession();
    renderAuthState();
    showAlert("Oturum kapatıldı.", "info");
  }

  async function loadCaptures() {
    const params = new URLSearchParams({
      page: String(state.capturesPage),
      pageSize: "12"
    });
    const search = els.captureSearchInput.value.trim();
    const sourceType = els.captureSourceFilter.value;
    if (search) params.set("search", search);
    if (sourceType) params.set("sourceType", sourceType);

    try {
      const data = await apiFetch(`/api/v1/captures?${params.toString()}`);
      renderCaptures(data);
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  function renderCaptures(paged) {
    els.capturesList.textContent = "";
    const items = (paged && Array.isArray(paged.items)) ? paged.items : [];
    state.capturesTotalPages = Math.max(1, paged ? paged.totalPages : 1);

    els.capturesEmpty.classList.toggle("hidden", items.length > 0);
    els.capturesPagination.classList.toggle("hidden", items.length === 0);

    items.forEach((item) => {
      const card = document.createElement("article");
      card.className = "item-card";

      const title = document.createElement("h3");
      title.className = "item-title";
      title.textContent = item.title || "Başlıksız Kayıt";

      const badges = document.createElement("div");
      badges.className = "badge-row";

      const srcBadge = document.createElement("span");
      srcBadge.className = "badge accent";
      srcBadge.textContent = item.sourceType || "Capture";
      badges.appendChild(srcBadge);

      if (item.hasAnalysis) {
        const aiBadge = document.createElement("span");
        aiBadge.className = "badge success";
        aiBadge.textContent = "AI Analizi Var";
        badges.appendChild(aiBadge);
      }

      if (item.imageCount > 0) {
        const imgBadge = document.createElement("span");
        imgBadge.className = "badge";
        imgBadge.textContent = `${item.imageCount} Görsel`;
        badges.appendChild(imgBadge);
      }

      const preview = document.createElement("p");
      preview.className = "item-preview";
      preview.textContent = item.redactedOcrTextPreview || "Metin önizlemesi yok.";

      const footer = document.createElement("div");
      footer.className = "row-between";

      const dateEl = document.createElement("span");
      dateEl.className = "muted-text";
      dateEl.textContent = formatDate(item.createdAt);

      const detailBtn = document.createElement("button");
      detailBtn.type = "button";
      detailBtn.className = "btn btn-secondary btn-sm";
      detailBtn.textContent = "Detayı Aç";
      detailBtn.addEventListener("click", () => openCaptureModal(item.id));

      footer.appendChild(dateEl);
      footer.appendChild(detailBtn);

      card.appendChild(title);
      card.appendChild(badges);
      card.appendChild(preview);
      card.appendChild(footer);
      els.capturesList.appendChild(card);
    });

    els.capturesPageInfo.textContent = `Sayfa ${state.capturesPage} / ${state.capturesTotalPages} (Toplam ${paged ? paged.totalCount : 0})`;
    els.capturesPrevBtn.disabled = state.capturesPage <= 1;
    els.capturesNextBtn.disabled = state.capturesPage >= state.capturesTotalPages;
  }

  function revokeModalBlobUrls() {
    while (state.activeBlobUrls.length > 0) {
      const url = state.activeBlobUrls.pop();
      URL.revokeObjectURL(url);
    }
  }

  function closeCaptureModal() {
    revokeModalBlobUrls();
    state.activeModalCaptureId = null;
    els.modalImageContainer.textContent = "";
    els.captureModalBackdrop.classList.add("hidden");
  }

  async function openCaptureModal(captureId) {
    revokeModalBlobUrls();
    els.modalImageContainer.textContent = "";
    els.modalImageSection.classList.add("hidden");
    els.modalWarningBanner.classList.add("hidden");
    els.modalPrivacySummary.classList.add("hidden");

    try {
      const detail = await apiFetch(`/api/v1/captures/${encodeURIComponent(captureId)}`);
      state.activeModalCaptureId = detail.id;

      els.modalTitle.textContent = detail.title || "Kayıt Detayı";
      els.modalMeta.textContent = `${detail.sourceType} · ${formatDate(detail.createdAt)}`;
      els.modalOcrText.textContent = detail.redactedOcrText || "(OCR metni yok)";
      els.modalPromptText.textContent = detail.promptUsed || "(Prompt belirtilmedi)";
      els.modalAnalysisText.textContent = detail.analysisResult || "(AI analiz sonucu yok)";

      if (detail.analysisWarning) {
        els.modalWarningBanner.textContent = detail.analysisWarning;
        els.modalWarningBanner.classList.remove("hidden");
      }

      if (detail.privacyFindingsCount > 0 || detail.redactionSummary) {
        els.modalPrivacySummary.textContent =
          `PrivacyGuard: ${detail.privacyFindingsCount} hassas veri maskelendi${detail.redactionSummary ? ` (${detail.redactionSummary})` : ""}.`;
        els.modalPrivacySummary.classList.remove("hidden");
      }

      els.captureModalBackdrop.classList.remove("hidden");

      if (Array.isArray(detail.images) && detail.images.length > 0) {
        els.modalImageSection.classList.remove("hidden");
        const loadingNote = document.createElement("p");
        loadingNote.className = "muted-text";
        loadingNote.textContent = "Görsel yükleniyor...";
        els.modalImageContainer.appendChild(loadingNote);

        for (const imgMeta of detail.images) {
          try {
            const imgPath = `/api/v1/captures/${encodeURIComponent(detail.id)}/image?imageId=${encodeURIComponent(imgMeta.id)}`;
            const blob = await apiFetch(imgPath, { responseType: "blob" });
            if (state.activeModalCaptureId !== detail.id) {
              return;
            }
            const blobUrl = URL.createObjectURL(blob);
            state.activeBlobUrls.push(blobUrl);

            const imgEl = document.createElement("img");
            imgEl.src = blobUrl;
            imgEl.alt = imgMeta.fileName || "Ekli kayıt görseli";
            els.modalImageContainer.appendChild(imgEl);
          } catch (imgErr) {
            const errNote = document.createElement("p");
            errNote.className = "muted-text";
            errNote.textContent = `Görsel yüklenemedi: ${imgErr.message}`;
            els.modalImageContainer.appendChild(errNote);
          }
        }
        loadingNote.remove();
      }
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  async function deleteActiveModalCapture() {
    if (!state.activeModalCaptureId) return;
    if (!window.confirm("Bu kaydı kalıcı olarak silmek istiyor musunuz?")) return;

    els.modalDeleteBtn.disabled = true;
    try {
      await apiFetch(`/api/v1/captures/${encodeURIComponent(state.activeModalCaptureId)}`, {
        method: "DELETE"
      });
      closeCaptureModal();
      showAlert("Kayıt silindi.", "success");
      await loadCaptures();
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.modalDeleteBtn.disabled = false;
    }
  }

  function handleImageFileChange() {
    state.selectedImageBase64 = null;
    state.selectedImageFileName = null;
    state.selectedImageContentType = null;
    els.newCaptureImageHint.textContent = "";

    const file = els.newCaptureImageFile.files && els.newCaptureImageFile.files[0];
    if (!file) return;

    if (file.size > 10 * 1024 * 1024) {
      showAlert("Görsel boyutu en fazla 10 MB olabilir.", "error");
      els.newCaptureImageFile.value = "";
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === "string" ? reader.result : "";
      const commaIdx = result.indexOf(",");
      state.selectedImageBase64 = commaIdx >= 0 ? result.slice(commaIdx + 1) : result;
      state.selectedImageFileName = file.name;
      state.selectedImageContentType = file.type || "image/png";
      els.newCaptureImageHint.textContent = `Seçildi: ${file.name} (${Math.round(file.size / 1024)} KB)`;
    };
    reader.onerror = () => {
      showAlert("Görsel dosyası okunamadı.", "error");
    };
    reader.readAsDataURL(file);
  }

  async function handleNewCaptureSubmit(event) {
    event.preventDefault();
    clearAlert();

    const title = els.newCaptureTitle.value.trim();
    const ocrText = els.newCaptureOcrText.value.trim();
    const promptUsed = els.newCapturePrompt.value.trim();

    if (!title) {
      showAlert("Lütfen kayıt başlığı girin.", "error");
      return;
    }

    const payload = {
      title,
      sourceType: els.newCaptureSource.value,
      ocrText: ocrText || null,
      promptUsed: promptUsed || null,
      runGeminiAnalysis: els.newCaptureRunGemini.checked,
      imageBase64: state.selectedImageBase64,
      imageFileName: state.selectedImageFileName,
      imageContentType: state.selectedImageContentType
    };

    els.newCaptureSubmitBtn.disabled = true;
    try {
      const created = await apiFetch("/api/v1/captures", {
        method: "POST",
        json: payload
      });

      els.newCaptureResultBox.classList.remove("hidden");
      if (created.analysisWarning) {
        els.newCaptureWarningBox.textContent = created.analysisWarning;
        els.newCaptureWarningBox.classList.remove("hidden");
      } else {
        els.newCaptureWarningBox.classList.add("hidden");
      }

      els.newCapturePrivacyInfo.textContent =
        `Kayıt ID: ${created.id} · PrivacyGuard maskeleme sayısı: ${created.privacyFindingsCount}`;

      if (created.analysisResult) {
        els.newCaptureAnalysisText.textContent = created.analysisResult;
        els.newCaptureAnalysisWrap.classList.remove("hidden");
      } else {
        els.newCaptureAnalysisWrap.classList.add("hidden");
      }

      showAlert("Yeni kayıt buluta kaydedildi.", "success");
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.newCaptureSubmitBtn.disabled = false;
    }
  }

  function resetNewCaptureForm() {
    els.newCaptureForm.reset();
    state.selectedImageBase64 = null;
    state.selectedImageFileName = null;
    state.selectedImageContentType = null;
    els.newCaptureImageHint.textContent = "";
    els.newCaptureResultBox.classList.add("hidden");
  }

  async function loadTemplates(silent = false) {
    try {
      const data = await apiFetch("/api/v1/prompt-templates?page=1&pageSize=50");
      state.templates = (data && Array.isArray(data.items)) ? data.items : [];
      renderTemplates();
      populateTemplateDropdown();
    } catch (err) {
      if (!silent) showAlert(err.message, "error");
    }
  }

  function populateTemplateDropdown() {
    const currentVal = els.newCaptureTemplateSelect.value;
    els.newCaptureTemplateSelect.textContent = "";

    const defaultOpt = document.createElement("option");
    defaultOpt.value = "";
    defaultOpt.textContent = "Özel prompt yaz";
    els.newCaptureTemplateSelect.appendChild(defaultOpt);

    state.templates.forEach((tpl) => {
      const opt = document.createElement("option");
      opt.value = tpl.id;
      opt.textContent = `${tpl.isGlobal ? "[Global] " : "[Kişisel] "}${tpl.title}`;
      els.newCaptureTemplateSelect.appendChild(opt);
    });

    els.newCaptureTemplateSelect.value = currentVal;
  }

  function renderTemplates() {
    els.templatesList.textContent = "";
    els.templatesEmpty.classList.toggle("hidden", state.templates.length > 0);

    state.templates.forEach((tpl) => {
      const card = document.createElement("article");
      card.className = "item-card";

      const head = document.createElement("div");
      head.className = "row-between";

      const title = document.createElement("h3");
      title.className = "item-title";
      title.textContent = tpl.title;

      const badge = document.createElement("span");
      badge.className = tpl.isGlobal ? "badge accent" : "badge success";
      badge.textContent = tpl.isGlobal ? "Global" : "Kişisel";

      head.appendChild(title);
      head.appendChild(badge);

      const body = document.createElement("p");
      body.className = "item-preview";
      body.textContent = tpl.promptText;

      const footer = document.createElement("div");
      footer.className = "row-between";

      const useBtn = document.createElement("button");
      useBtn.type = "button";
      useBtn.className = "btn btn-secondary btn-sm";
      useBtn.textContent = "Yeni Kayıtta Kullan";
      useBtn.addEventListener("click", () => {
        els.newCapturePrompt.value = tpl.promptText;
        switchView("new-capture");
      });
      footer.appendChild(useBtn);

      if (!tpl.isGlobal) {
        const delBtn = document.createElement("button");
        delBtn.type = "button";
        delBtn.className = "btn btn-danger btn-sm";
        delBtn.textContent = "Sil";
        delBtn.addEventListener("click", () => deletePersonalTemplate(tpl.id));
        footer.appendChild(delBtn);
      }

      card.appendChild(head);
      card.appendChild(body);
      card.appendChild(footer);
      els.templatesList.appendChild(card);
    });
  }

  async function handlePersonalTemplateSubmit(event) {
    event.preventDefault();
    clearAlert();
    const title = els.personalTemplateTitle.value.trim();
    const promptText = els.personalTemplateText.value.trim();
    if (!title || !promptText) {
      showAlert("Şablon başlığı ve prompt metni zorunludur.", "error");
      return;
    }

    els.personalTemplateSubmitBtn.disabled = true;
    try {
      await apiFetch("/api/v1/prompt-templates", {
        method: "POST",
        json: { title, promptText }
      });
      els.personalTemplateForm.reset();
      showAlert("Kişisel şablon eklendi.", "success");
      await loadTemplates();
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.personalTemplateSubmitBtn.disabled = false;
    }
  }

  async function deletePersonalTemplate(id) {
    if (!window.confirm("Bu kişisel şablon silinsin mi?")) return;
    try {
      await apiFetch(`/api/v1/prompt-templates/${encodeURIComponent(id)}`, { method: "DELETE" });
      showAlert("Kişisel şablon silindi.", "success");
      await loadTemplates();
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  async function loadAdminPanel() {
    if (!isAdmin()) return;
    try {
      const [stats, globals] = await Promise.all([
        apiFetch("/api/v1/admin/stats"),
        apiFetch("/api/v1/admin/prompt-templates?page=1&pageSize=50")
      ]);

      els.statTotalUsers.textContent = String(stats.totalUsers);
      els.statTotalCaptures.textContent = String(stats.totalCaptures);
      els.statGlobalTemplates.textContent = String(stats.totalGlobalTemplates);
      els.statPersonalTemplates.textContent = String(stats.totalPersonalTemplates);

      renderAdminTemplates((globals && Array.isArray(globals.items)) ? globals.items : []);
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  function renderAdminTemplates(items) {
    els.adminTemplatesList.textContent = "";
    els.adminTemplatesEmpty.classList.toggle("hidden", items.length > 0);

    items.forEach((tpl) => {
      const card = document.createElement("article");
      card.className = "item-card";

      const title = document.createElement("h4");
      title.className = "item-title";
      title.textContent = tpl.title;

      const body = document.createElement("p");
      body.className = "item-preview";
      body.textContent = tpl.promptText;

      const footer = document.createElement("div");
      footer.className = "row-between";

      const dateEl = document.createElement("span");
      dateEl.className = "muted-text";
      dateEl.textContent = formatDate(tpl.createdAt);

      const delBtn = document.createElement("button");
      delBtn.type = "button";
      delBtn.className = "btn btn-danger btn-sm";
      delBtn.textContent = "Global Şablonu Sil";
      delBtn.addEventListener("click", () => deleteGlobalTemplate(tpl.id));

      footer.appendChild(dateEl);
      footer.appendChild(delBtn);

      card.appendChild(title);
      card.appendChild(body);
      card.appendChild(footer);
      els.adminTemplatesList.appendChild(card);
    });
  }

  async function handleGlobalTemplateSubmit(event) {
    event.preventDefault();
    clearAlert();
    const title = els.globalTemplateTitle.value.trim();
    const promptText = els.globalTemplateText.value.trim();
    if (!title || !promptText) {
      showAlert("Global şablon başlığı ve prompt metni zorunludur.", "error");
      return;
    }

    els.globalTemplateSubmitBtn.disabled = true;
    try {
      await apiFetch("/api/v1/admin/prompt-templates", {
        method: "POST",
        json: { title, promptText }
      });
      els.globalTemplateForm.reset();
      showAlert("Global şablon eklendi.", "success");
      await loadAdminPanel();
      await loadTemplates(true);
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.globalTemplateSubmitBtn.disabled = false;
    }
  }

  async function deleteGlobalTemplate(id) {
    if (!window.confirm("Bu global şablon tüm kullanıcılardan kaldırılsın mı?")) return;
    try {
      await apiFetch(`/api/v1/admin/prompt-templates/${encodeURIComponent(id)}`, { method: "DELETE" });
      showAlert("Global şablon silindi.", "success");
      await loadAdminPanel();
      await loadTemplates(true);
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  function bindEvents() {
    els.themeToggleBtn.addEventListener("click", () => {
      const current = document.documentElement.getAttribute("data-theme") || "dark";
      applyTheme(current === "dark" ? "light" : "dark");
    });

    els.tabLoginBtn.addEventListener("click", () => {
      els.tabLoginBtn.classList.add("active");
      els.tabLoginBtn.setAttribute("aria-selected", "true");
      els.tabRegisterBtn.classList.remove("active");
      els.tabRegisterBtn.setAttribute("aria-selected", "false");
      els.loginForm.classList.remove("hidden");
      els.registerForm.classList.add("hidden");
    });

    els.tabRegisterBtn.addEventListener("click", () => {
      els.tabRegisterBtn.classList.add("active");
      els.tabRegisterBtn.setAttribute("aria-selected", "true");
      els.tabLoginBtn.classList.remove("active");
      els.tabLoginBtn.setAttribute("aria-selected", "false");
      els.registerForm.classList.remove("hidden");
      els.loginForm.classList.add("hidden");
    });

    els.loginForm.addEventListener("submit", handleLogin);
    els.registerForm.addEventListener("submit", handleRegister);
    els.logoutBtn.addEventListener("click", handleLogout);

    els.authSaveApiUrlBtn.addEventListener("click", () => setApiUrlOverride(els.authApiUrlInput.value));
    els.authResetApiUrlBtn.addEventListener("click", () => setApiUrlOverride(""));
    els.authHealthBtn.addEventListener("click", testHealth);
    els.workspaceSaveApiUrlBtn.addEventListener("click", () => setApiUrlOverride(els.workspaceApiUrlInput.value));
    els.workspaceHealthBtn.addEventListener("click", testHealth);

    els.navButtons.forEach((btn) => {
      btn.addEventListener("click", () => switchView(btn.dataset.view));
    });

    els.captureFilterBtn.addEventListener("click", () => {
      state.capturesPage = 1;
      loadCaptures();
    });
    els.captureRefreshBtn.addEventListener("click", loadCaptures);
    els.captureSearchInput.addEventListener("keydown", (e) => {
      if (e.key === "Enter") {
        state.capturesPage = 1;
        loadCaptures();
      }
    });
    els.capturesPrevBtn.addEventListener("click", () => {
      if (state.capturesPage > 1) {
        state.capturesPage -= 1;
        loadCaptures();
      }
    });
    els.capturesNextBtn.addEventListener("click", () => {
      if (state.capturesPage < state.capturesTotalPages) {
        state.capturesPage += 1;
        loadCaptures();
      }
    });

    els.newCaptureTemplateSelect.addEventListener("change", () => {
      const selected = state.templates.find((t) => t.id === els.newCaptureTemplateSelect.value);
      if (selected) {
        els.newCapturePrompt.value = selected.promptText;
      }
    });
    els.newCaptureImageFile.addEventListener("change", handleImageFileChange);
    els.newCaptureForm.addEventListener("submit", handleNewCaptureSubmit);
    els.newCaptureResetBtn.addEventListener("click", resetNewCaptureForm);

    els.personalTemplateForm.addEventListener("submit", handlePersonalTemplateSubmit);
    els.templatesRefreshBtn.addEventListener("click", () => loadTemplates());

    els.adminRefreshBtn.addEventListener("click", loadAdminPanel);
    els.globalTemplateForm.addEventListener("submit", handleGlobalTemplateSubmit);

    els.modalCloseBtn.addEventListener("click", closeCaptureModal);
    els.modalDoneBtn.addEventListener("click", closeCaptureModal);
    els.modalDeleteBtn.addEventListener("click", deleteActiveModalCapture);
    els.captureModalBackdrop.addEventListener("click", (e) => {
      if (e.target === els.captureModalBackdrop) closeCaptureModal();
    });
    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && !els.captureModalBackdrop.classList.contains("hidden")) {
        closeCaptureModal();
      }
    });
  }

  async function bootstrap() {
    initTheme();
    syncApiUrlInputs();
    bindEvents();

    if (state.token) {
      try {
        const profile = await apiFetch("/api/v1/auth/me");
        saveSession(state.token, profile);
      } catch {
        clearSession();
      }
    }

    renderAuthState();
    if (state.token) {
      await loadTemplates(true);
    }
  }

  bootstrap();
})();
