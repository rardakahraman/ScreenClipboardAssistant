(() => {
  "use strict";

  const SVG_NS = "http://www.w3.org/2000/svg";
  const REDACTED_REGEX = /(\[REDACTED:[^\]]+\])/g;

  const STORAGE_KEYS = {
    token: "sca_web_access_token",
    user: "sca_web_user",
    theme: "sca_web_theme",
    lang: "sca_web_lang",
    apiUrlOverride: "sca_web_api_url_override",
    tourCompleted: "sca_tour_completed"
  };

  const DEFAULT_API_URL =
    (window.SCA_CONFIG && typeof window.SCA_CONFIG.API_BASE_URL === "string" && window.SCA_CONFIG.API_BASE_URL.trim())
      ? window.SCA_CONFIG.API_BASE_URL.trim().replace(/\/+$/, "")
      : "http://localhost:5000";

  const state = {
    lang: localStorage.getItem(STORAGE_KEYS.lang) === "en" ? "en" : "tr",
    token: localStorage.getItem(STORAGE_KEYS.token) || "",
    user: safeParseJson(localStorage.getItem(STORAGE_KEYS.user)),
    activeView: "captures",
    capturesPage: 1,
    capturesTotalPages: 1,
    lastCapturesPaged: null,
    templates: [],
    adminTemplates: [],
    activeModalDetail: null,
    activeModalCaptureId: null,
    activeBlobUrls: [],
    selectedImageBase64: null,
    selectedImageFileName: null,
    selectedImageContentType: null,
    apiHealthState: "checking",
    tourStepIndex: -1,
    tourHighlightedEl: null
  };

  const els = {
    apiStatusPill: document.getElementById("apiStatusPill"),
    apiStatusText: document.getElementById("apiStatusText"),
    langToggleBtn: document.getElementById("langToggleBtn"),
    langCodeTr: document.getElementById("langCodeTr"),
    langCodeEn: document.getElementById("langCodeEn"),
    themeToggleBtn: document.getElementById("themeToggleBtn"),
    themeToggleText: document.getElementById("themeToggleText"),
    themeIconSun: document.getElementById("themeIconSun"),
    themeIconMoon: document.getElementById("themeIconMoon"),
    logoutBtn: document.getElementById("logoutBtn"),
    userChip: document.getElementById("userChip"),
    globalAlert: document.getElementById("globalAlert"),
    toastContainer: document.getElementById("toastContainer"),
    cursorGlowPrimary: document.getElementById("cursorGlowPrimary"),
    cursorGlowTrail: document.getElementById("cursorGlowTrail"),

    sidebarTotalCaptures: document.getElementById("sidebarTotalCaptures"),
    sidebarAiCaptures: document.getElementById("sidebarAiCaptures"),
    sidebarRedactedTags: document.getElementById("sidebarRedactedTags"),
    sidebarActiveView: document.getElementById("sidebarActiveView"),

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
    imageDropzone: document.getElementById("imageDropzone"),
    selectedImageRow: document.getElementById("selectedImageRow"),
    clearImageBtn: document.getElementById("clearImageBtn"),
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
    modalCopyOcrBtn: document.getElementById("modalCopyOcrBtn"),
    modalCopyAnalysisBtn: document.getElementById("modalCopyAnalysisBtn"),
    modalWarningBanner: document.getElementById("modalWarningBanner"),
    modalPrivacySummary: document.getElementById("modalPrivacySummary"),
    modalImageSection: document.getElementById("modalImageSection"),
    modalImageContainer: document.getElementById("modalImageContainer"),
    modalOcrText: document.getElementById("modalOcrText"),
    modalPromptText: document.getElementById("modalPromptText"),
    modalAnalysisText: document.getElementById("modalAnalysisText"),

    openFaqBtn: document.getElementById("openFaqBtn"),
    openAboutBtn: document.getElementById("openAboutBtn"),
    openContactBtn: document.getElementById("openContactBtn"),
    restartTourSep: document.getElementById("restartTourSep"),
    restartTourFooterBtn: document.getElementById("restartTourFooterBtn"),
    restartTourFaqBtn: document.getElementById("restartTourFaqBtn"),
    infoModalBackdrop: document.getElementById("infoModalBackdrop"),
    infoModalTitle: document.getElementById("infoModalTitle"),
    infoModalCloseBtn: document.getElementById("infoModalCloseBtn"),
    infoModalDoneBtn: document.getElementById("infoModalDoneBtn"),
    infoModalAboutBody: document.getElementById("infoModalAboutBody"),
    infoModalContactBody: document.getElementById("infoModalContactBody"),
    infoModalFaqBody: document.getElementById("infoModalFaqBody"),

    tourBackdrop: document.getElementById("tourBackdrop"),
    tourSpotlight: document.getElementById("tourSpotlight"),
    tourCard: document.getElementById("tourCard"),
    tourStepCounter: document.getElementById("tourStepCounter"),
    tourSkipBtn: document.getElementById("tourSkipBtn"),
    tourTitle: document.getElementById("tourTitle"),
    tourDesc: document.getElementById("tourDesc"),
    tourBackBtn: document.getElementById("tourBackBtn"),
    tourNextBtn: document.getElementById("tourNextBtn")
  };

  function tr(key, vars) {
    return window.SCA_I18N.t(state.lang, key, vars);
  }

  function safeParseJson(raw) {
    if (!raw) return null;
    try {
      return JSON.parse(raw);
    } catch {
      return null;
    }
  }

  function createSvgIcon(paths) {
    const svg = document.createElementNS(SVG_NS, "svg");
    svg.setAttribute("class", "icon");
    svg.setAttribute("viewBox", "0 0 24 24");
    svg.setAttribute("aria-hidden", "true");
    paths.forEach((d) => {
      const p = document.createElementNS(SVG_NS, "path");
      p.setAttribute("d", d);
      svg.appendChild(p);
    });
    return svg;
  }

  // Renders plain text while styling [REDACTED: ...] tags safely using DOM nodes only.
  function renderRedactedText(container, rawText) {
    container.textContent = "";
    const text = String(rawText || "");
    if (!text) return;

    const parts = text.split(REDACTED_REGEX);
    parts.forEach((part) => {
      if (!part) return;
      if (part.startsWith("[REDACTED:") && part.endsWith("]")) {
        const chip = document.createElement("span");
        chip.className = "redacted-chip";
        chip.textContent = window.SCA_I18N.formatRedactedTag(part, state.lang);
        container.appendChild(chip);
      } else {
        container.appendChild(document.createTextNode(part));
      }
    });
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
    els.apiStatusPill.title = url;
  }

  function setApiHealthStatus(statusKind) {
    state.apiHealthState = statusKind;
    const pillClass = statusKind === "waking" ? "checking" : statusKind;
    els.apiStatusPill.className = `status-pill ${pillClass}`;
    const key = statusKind === "ok"
      ? "apiOnline"
      : (statusKind === "error"
        ? "apiOffline"
        : (statusKind === "waking" ? "apiWaking" : "apiChecking"));
    els.apiStatusText.textContent = tr(key);
  }

  async function probeApiHealthSilently() {
    setApiHealthStatus("checking");
    const wakingTimer = window.setTimeout(() => {
      if (state.apiHealthState === "checking") {
        setApiHealthStatus("waking");
      }
    }, 4500);
    try {
      await apiFetch("/health", { auth: false });
      setApiHealthStatus("ok");
    } catch {
      setApiHealthStatus("error");
    } finally {
      window.clearTimeout(wakingTimer);
    }
  }

  function setApiUrlOverride(rawUrl) {
    const trimmed = (rawUrl || "").trim().replace(/\/+$/, "");
    if (!trimmed) {
      localStorage.removeItem(STORAGE_KEYS.apiUrlOverride);
      syncApiUrlInputs();
      showToast(tr("msgDefaultUrlRestored"), "info");
      probeApiHealthSilently();
      return;
    }
    if (!/^https?:\/\/.+/i.test(trimmed)) {
      showAlert(tr("errInvalidUrl"), "error");
      return;
    }
    localStorage.setItem(STORAGE_KEYS.apiUrlOverride, trimmed);
    syncApiUrlInputs();
    showToast(tr("msgApiUrlUpdated", { url: trimmed }), "success");
    probeApiHealthSilently();
  }

  function updateUserChip() {
    if (!state.user) return;
    const rawRoles = Array.isArray(state.user.roles) && state.user.roles.length > 0
      ? state.user.roles
      : ["User"];
    const localizedRoles = rawRoles.map((r) => window.SCA_I18N.translateRole(r, state.lang)).join(", ");
    els.userChip.textContent = `${state.user.displayName || state.user.email} (${localizedRoles})`;
  }

  function getActiveViewLabel() {
    switch (state.activeView) {
      case "new-capture": return tr("navNewCapture");
      case "templates": return tr("navTemplates");
      case "admin": return tr("navAdmin");
      default: return tr("navCaptures");
    }
  }

  function updateSidebarSummary() {
    els.sidebarActiveView.textContent = getActiveViewLabel();

    if (!state.lastCapturesPaged) {
      els.sidebarTotalCaptures.textContent = "-";
      els.sidebarAiCaptures.textContent = "-";
      els.sidebarRedactedTags.textContent = "-";
      return;
    }

    const items = Array.isArray(state.lastCapturesPaged.items) ? state.lastCapturesPaged.items : [];
    const totalCount = typeof state.lastCapturesPaged.totalCount === "number"
      ? state.lastCapturesPaged.totalCount
      : items.length;
    const aiCount = items.filter((item) => Boolean(item.hasAnalysis)).length;

    let redactedTagCount = 0;
    items.forEach((item) => {
      const display = window.SCA_I18N.translateBuiltInCapture(item, state.lang);
      const preview = String((display && display.ocrPreview) || "");
      const matches = preview.match(REDACTED_REGEX);
      if (matches) redactedTagCount += matches.length;
    });

    els.sidebarTotalCaptures.textContent = String(totalCount);
    els.sidebarAiCaptures.textContent = String(aiCount);
    els.sidebarRedactedTags.textContent = String(redactedTagCount);
  }

  function applyLanguage(lang) {
    state.lang = lang === "en" ? "en" : "tr";
    localStorage.setItem(STORAGE_KEYS.lang, state.lang);
    document.documentElement.lang = state.lang;
    document.title = tr("pageTitle");

    els.langCodeTr.className = state.lang === "tr" ? "lang-code active" : "lang-code muted";
    els.langCodeEn.className = state.lang === "en" ? "lang-code active" : "lang-code muted";

    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (key) el.textContent = tr(key);
    });

    document.querySelectorAll("[data-i18n-placeholder]").forEach((el) => {
      const key = el.getAttribute("data-i18n-placeholder");
      if (key) el.setAttribute("placeholder", tr(key));
    });

    updateThemeToggleLabel();
    setApiHealthStatus(state.apiHealthState);
    updateUserChip();
    updateSidebarSummary();

    if (state.lastCapturesPaged) {
      renderCaptures(state.lastCapturesPaged);
    }
    renderTemplates();
    populateTemplateDropdown();
    if (state.adminTemplates.length > 0) {
      renderAdminTemplates(state.adminTemplates);
    }
    if (state.activeModalDetail && !els.captureModalBackdrop.classList.contains("hidden")) {
      populateModalDetail(state.activeModalDetail);
    }
    if (state.tourStepIndex >= 0 && els.tourBackdrop && !els.tourBackdrop.classList.contains("hidden")) {
      renderTourStep();
    }
  }

  function initTheme() {
    const saved = localStorage.getItem(STORAGE_KEYS.theme) || "dark";
    applyTheme(saved === "light" ? "light" : "dark");
  }

  function updateThemeToggleLabel() {
    const current = document.documentElement.getAttribute("data-theme") || "dark";
    const isDark = current === "dark";
    els.themeToggleText.textContent = isDark ? tr("themeLight") : tr("themeDark");
    els.themeIconSun.classList.toggle("hidden", !isDark);
    els.themeIconMoon.classList.toggle("hidden", isDark);
  }

  function applyTheme(theme) {
    document.documentElement.setAttribute("data-theme", theme);
    localStorage.setItem(STORAGE_KEYS.theme, theme);
    updateThemeToggleLabel();
    const metaTheme = document.querySelector('meta[name="theme-color"]');
    if (metaTheme) {
      metaTheme.setAttribute("content", theme === "dark" ? "#070709" : "#f4f5f8");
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

  function showToast(message, kind = "info") {
    if (!els.toastContainer || !message) return;

    const toast = document.createElement("div");
    toast.className = `toast ${kind}`;

    const iconPaths = kind === "success"
      ? ["M20 6L9 17l-5-5"]
      : (kind === "error"
        ? ["M18 6L6 18", "M6 6l12 12"]
        : ["M12 16v-4", "M12 8h.01", "M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0z"]);
    toast.appendChild(createSvgIcon(iconPaths));

    const textEl = document.createElement("span");
    textEl.textContent = message;
    toast.appendChild(textEl);

    els.toastContainer.appendChild(toast);
    requestAnimationFrame(() => {
      toast.classList.add("visible");
    });

    setTimeout(() => {
      toast.classList.remove("visible");
      setTimeout(() => {
        toast.remove();
      }, 220);
    }, 2500);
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
    state.lastCapturesPaged = null;
    localStorage.removeItem(STORAGE_KEYS.token);
    localStorage.removeItem(STORAGE_KEYS.user);
    closeCaptureModal();
    closeTour(false);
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
      setApiHealthStatus("error");
      throw new Error(tr("errApiUnreachable", { url: getApiBaseUrl() }));
    }

    if (response.ok) {
      setApiHealthStatus("ok");
    }

    if (response.status === 401 && options.auth !== false) {
      clearSession();
      renderAuthState();
      throw new Error(tr("errSessionExpired"));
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

    if (response.status === 401) return tr("errInvalidCredentials");
    if (response.status === 403) return tr("errForbidden");
    if (response.status === 404) return tr("errNotFound");
    if (response.status === 409) return tr("errConflict");
    return tr("errServer", { status: response.status });
  }

  function formatDate(iso) {
    if (!iso) return "-";
    try {
      return new Intl.DateTimeFormat(state.lang === "en" ? "en-US" : "tr-TR", {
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
    if (els.restartTourFooterBtn) els.restartTourFooterBtn.classList.toggle("hidden", !signedIn);
    if (els.restartTourSep) els.restartTourSep.classList.toggle("hidden", !signedIn);

    if (signedIn) {
      updateUserChip();
      els.adminNavBtn.classList.toggle("hidden", !isAdmin());
      if (state.activeView === "admin" && !isAdmin()) {
        state.activeView = "captures";
      }
      switchView(state.activeView);
      maybeStartFirstLoginTour();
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
    updateSidebarSummary();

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
    setApiHealthStatus("checking");
    try {
      const res = await apiFetch("/health", { auth: false });
      const status = res && res.status ? res.status : "ok";
      setApiHealthStatus("ok");
      showAlert(tr("msgHealthSuccess", { status }), "success");
    } catch (err) {
      setApiHealthStatus("error");
      showAlert(err.message, "error");
    }
  }

  async function handleLogin(event) {
    event.preventDefault();
    clearAlert();
    const email = els.loginEmail.value.trim();
    const password = els.loginPassword.value;
    if (!email || !password) {
      showAlert(tr("errEmailPasswordRequired"), "error");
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
      showAlert(tr("msgWelcome", { name: data.user.displayName }), "success");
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
      showAlert(tr("errRegisterFieldsRequired"), "error");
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
      showAlert(tr("msgRegistered"), "success");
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
    showAlert(tr("msgLoggedOut"), "info");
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
      state.lastCapturesPaged = data;
      renderCaptures(data);
      updateSidebarSummary();
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  function renderCaptures(paged) {
    els.capturesList.textContent = "";
    const items = (paged && Array.isArray(paged.items)) ? paged.items : [];
    state.capturesTotalPages = Math.max(1, paged ? paged.totalPages : 1);

    els.capturesEmpty.classList.toggle("hidden", items.length > 0);
    els.capturesPagination.classList.toggle("hidden", items.length === 0 || state.capturesTotalPages <= 1);

    items.forEach((item, index) => {
      const display = window.SCA_I18N.translateBuiltInCapture(item, state.lang);
      const card = document.createElement("article");
      card.className = "item-card animate-in";
      card.style.animationDelay = `${Math.min(index * 35, 280)}ms`;

      const title = document.createElement("h3");
      title.className = "item-title";
      title.textContent = (display && display.title) || tr("untitledCapture");

      const badges = document.createElement("div");
      badges.className = "badge-row";

      const srcBadge = document.createElement("span");
      srcBadge.className = "badge badge-source";
      srcBadge.textContent = window.SCA_I18N.translateSourceType(item.sourceType, state.lang);
      badges.appendChild(srcBadge);

      if (item.hasAnalysis) {
        const aiBadge = document.createElement("span");
        aiBadge.className = "badge badge-ai";
        aiBadge.textContent = tr("badgeAiAnalysis");
        badges.appendChild(aiBadge);
      }

      if (item.imageCount > 0) {
        const imgBadge = document.createElement("span");
        imgBadge.className = "badge badge-image";
        imgBadge.textContent = tr("badgeImages", { count: item.imageCount });
        badges.appendChild(imgBadge);
      }

      const preview = document.createElement("p");
      preview.className = "item-preview";
      const previewText = (display && display.ocrPreview) || "";
      renderRedactedText(preview, previewText || tr("noTextPreview"));

      const footer = document.createElement("div");
      footer.className = "row-between";

      const dateEl = document.createElement("span");
      dateEl.className = "muted-text";
      dateEl.textContent = formatDate(item.createdAt);

      const actionWrap = document.createElement("div");
      actionWrap.className = "card-actions";

      const copyBtn = document.createElement("button");
      copyBtn.type = "button";
      copyBtn.className = "btn btn-ghost btn-icon";
      copyBtn.title = tr("quickCopyTitle");
      copyBtn.setAttribute("aria-label", tr("quickCopyTitle"));
      copyBtn.disabled = !previewText;
      copyBtn.appendChild(createSvgIcon([
        "M9 9h11a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2V11a2 2 0 0 1 2-2z",
        "M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"
      ]));
      copyBtn.addEventListener("click", () => quickCopyCardText(previewText, copyBtn));

      const detailBtn = document.createElement("button");
      detailBtn.type = "button";
      detailBtn.className = "btn btn-secondary btn-sm";
      detailBtn.appendChild(createSvgIcon([
        "M1 12s4-7 11-7 11 7 11 7-4 7-11 7-11-7-11-7z",
        "M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z"
      ]));
      const detailLabel = document.createElement("span");
      detailLabel.textContent = tr("openDetail");
      detailBtn.appendChild(detailLabel);
      detailBtn.addEventListener("click", () => openCaptureModal(item.id));

      actionWrap.appendChild(copyBtn);
      actionWrap.appendChild(detailBtn);

      footer.appendChild(dateEl);
      footer.appendChild(actionWrap);

      card.appendChild(title);
      card.appendChild(badges);
      card.appendChild(preview);
      card.appendChild(footer);
      els.capturesList.appendChild(card);
    });

    els.capturesPageInfo.textContent = tr("pageInfo", {
      page: state.capturesPage,
      totalPages: state.capturesTotalPages,
      totalCount: paged ? paged.totalCount : 0
    });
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
    state.activeModalDetail = null;
    els.modalImageContainer.textContent = "";
    els.captureModalBackdrop.classList.add("hidden");
  }

  function populateModalDetail(detail) {
    const display = window.SCA_I18N.translateBuiltInCapture(detail, state.lang);
    const localizedSource = window.SCA_I18N.translateSourceType(detail.sourceType, state.lang);

    els.modalTitle.textContent = (display && display.title) || tr("modalTitleDefault");
    els.modalMeta.textContent = `${localizedSource} · ${formatDate(detail.createdAt)}`;
    renderRedactedText(els.modalOcrText, (display && display.ocrText) || tr("noOcrText"));
    renderRedactedText(els.modalPromptText, (display && display.promptUsed) || tr("noPromptText"));
    renderRedactedText(els.modalAnalysisText, (display && display.analysisResult) || tr("noAnalysisText"));

    if (detail.analysisWarning) {
      els.modalWarningBanner.textContent = detail.analysisWarning;
      els.modalWarningBanner.classList.remove("hidden");
    } else {
      els.modalWarningBanner.classList.add("hidden");
    }

    if (detail.privacyFindingsCount > 0 || detail.redactionSummary) {
      els.modalPrivacySummary.textContent = tr("privacyModalSummary", {
        count: detail.privacyFindingsCount,
        summary: detail.redactionSummary ? ` (${detail.redactionSummary})` : ""
      });
      els.modalPrivacySummary.classList.remove("hidden");
    } else {
      els.modalPrivacySummary.classList.add("hidden");
    }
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
      state.activeModalDetail = detail;

      populateModalDetail(detail);
      els.captureModalBackdrop.classList.remove("hidden");

      if (Array.isArray(detail.images) && detail.images.length > 0) {
        els.modalImageSection.classList.remove("hidden");
        const loadingNote = document.createElement("p");
        loadingNote.className = "muted-text";
        loadingNote.textContent = tr("loadingImage");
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
            imgEl.alt = imgMeta.fileName || tr("imageAlt");
            els.modalImageContainer.appendChild(imgEl);
          } catch (imgErr) {
            const errNote = document.createElement("p");
            errNote.className = "muted-text";
            errNote.textContent = tr("imageLoadFailed", { error: imgErr.message });
            els.modalImageContainer.appendChild(errNote);
          }
        }
        loadingNote.remove();
      }
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  async function quickCopyCardText(text, btn) {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      btn.textContent = "";
      btn.appendChild(createSvgIcon(["M20 6L9 17l-5-5"]));
      showToast(tr("toastCopied"), "success");
      setTimeout(() => {
        btn.textContent = "";
        btn.appendChild(createSvgIcon([
          "M9 9h11a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2V11a2 2 0 0 1 2-2z",
          "M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"
        ]));
      }, 1500);
    } catch {
      showToast(tr("errCopyFailed"), "error");
    }
  }

  async function copyTextWithFeedback(text, btn) {
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      showToast(tr("toastCopied"), "success");
      const labelSpan = btn.querySelector("span");
      if (labelSpan) {
        labelSpan.textContent = tr("copiedBtn");
        setTimeout(() => {
          labelSpan.textContent = tr("copyBtn");
        }, 1600);
      }
    } catch {
      showToast(tr("errCopyFailed"), "error");
    }
  }

  async function deleteActiveModalCapture() {
    if (!state.activeModalCaptureId) return;
    if (!window.confirm(tr("confirmDeleteCapture"))) return;

    els.modalDeleteBtn.disabled = true;
    try {
      await apiFetch(`/api/v1/captures/${encodeURIComponent(state.activeModalCaptureId)}`, {
        method: "DELETE"
      });
      closeCaptureModal();
      showToast(tr("msgCaptureDeleted"), "success");
      await loadCaptures();
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.modalDeleteBtn.disabled = false;
    }
  }

  function clearSelectedImage() {
    state.selectedImageBase64 = null;
    state.selectedImageFileName = null;
    state.selectedImageContentType = null;
    els.newCaptureImageFile.value = "";
    els.newCaptureImageHint.textContent = "";
    if (els.selectedImageRow) els.selectedImageRow.classList.add("hidden");
  }

  function processSelectedImageFile(file) {
    clearSelectedImage();
    if (!file) return;

    if (file.size > 10 * 1024 * 1024) {
      showAlert(tr("errImageTooLarge"), "error");
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === "string" ? reader.result : "";
      const commaIdx = result.indexOf(",");
      state.selectedImageBase64 = commaIdx >= 0 ? result.slice(commaIdx + 1) : result;
      state.selectedImageFileName = file.name;
      state.selectedImageContentType = file.type || "image/png";
      els.newCaptureImageHint.textContent = tr("selectedFileHint", {
        name: file.name,
        kb: Math.round(file.size / 1024)
      });
      if (els.selectedImageRow) els.selectedImageRow.classList.remove("hidden");
    };
    reader.onerror = () => {
      showAlert(tr("errImageReadFailed"), "error");
    };
    reader.readAsDataURL(file);
  }

  function handleImageFileChange() {
    const file = els.newCaptureImageFile.files && els.newCaptureImageFile.files[0];
    processSelectedImageFile(file);
  }

  const TOUR_STEPS = [
    {
      titleKey: "tourStep1Title",
      descKey: "tourStep1Desc",
      selector: '.nav-btn[data-view="captures"]'
    },
    {
      titleKey: "tourStep2Title",
      descKey: "tourStep2Desc",
      selector: '.nav-btn[data-view="new-capture"]'
    },
    {
      titleKey: "tourStep3Title",
      descKey: "tourStep3Desc",
      selector: ".sidebar-summary-card"
    },
    {
      titleKey: "tourStep4Title",
      descKey: "tourStep4Desc",
      selector: ".topbar-actions"
    }
  ];

  function clamp(value, min, max) {
    return Math.max(min, Math.min(max, value));
  }

  function clearTourHighlight() {
    state.tourHighlightedEl = null;
    if (els.tourSpotlight) els.tourSpotlight.classList.add("hidden");
    if (els.tourBackdrop) els.tourBackdrop.classList.remove("no-target");
    if (els.tourCard) {
      els.tourCard.classList.remove("positioned", "centered");
      els.tourCard.style.top = "";
      els.tourCard.style.left = "";
    }
  }

  function positionTourElements() {
    if (state.tourStepIndex < 0 || !els.tourBackdrop || els.tourBackdrop.classList.contains("hidden")) {
      return;
    }

    const target = state.tourHighlightedEl;
    const rect = target ? target.getBoundingClientRect() : null;
    const hasVisibleTarget = Boolean(rect && rect.width > 0 && rect.height > 0);

    if (!hasVisibleTarget) {
      els.tourSpotlight.classList.add("hidden");
      els.tourBackdrop.classList.add("no-target");
      els.tourCard.classList.remove("positioned");
      els.tourCard.classList.add("centered");
      els.tourCard.style.top = "";
      els.tourCard.style.left = "";
      return;
    }

    const pad = 7;
    const vw = window.innerWidth;
    const vh = window.innerHeight;
    const spotLeft = Math.max(4, rect.left - pad);
    const spotTop = Math.max(4, rect.top - pad);
    const spotWidth = Math.min(vw - spotLeft - 4, rect.width + pad * 2);
    const spotHeight = Math.min(vh - spotTop - 4, rect.height + pad * 2);

    els.tourBackdrop.classList.remove("no-target");
    els.tourSpotlight.classList.remove("hidden");
    els.tourSpotlight.style.left = `${spotLeft}px`;
    els.tourSpotlight.style.top = `${spotTop}px`;
    els.tourSpotlight.style.width = `${spotWidth}px`;
    els.tourSpotlight.style.height = `${spotHeight}px`;

    if (vw < 768) {
      els.tourCard.classList.remove("positioned", "centered");
      els.tourCard.style.top = "";
      els.tourCard.style.left = "";
      return;
    }

    els.tourCard.classList.remove("centered");
    els.tourCard.classList.add("positioned");

    const cardRect = els.tourCard.getBoundingClientRect();
    const cardW = cardRect.width || 380;
    const cardH = cardRect.height || 180;
    const gap = 16;
    const margin = 16;

    let cardLeft;
    let cardTop;

    if (rect.top < 100) {
      // Topbar target: place card below it, aligned right-to-left within viewport
      cardTop = spotTop + spotHeight + gap;
      cardLeft = clamp(spotLeft + spotWidth - cardW, margin, vw - cardW - margin);
    } else if (spotLeft + spotWidth + gap + cardW <= vw - margin) {
      // Sidebar / left target: place card to its right
      cardLeft = spotLeft + spotWidth + gap;
      cardTop = clamp(spotTop, margin, vh - cardH - margin);
    } else if (spotLeft - gap - cardW >= margin) {
      // Right target: place card to its left
      cardLeft = spotLeft - gap - cardW;
      cardTop = clamp(spotTop, margin, vh - cardH - margin);
    } else {
      // Fallback: place below or above target clamped to viewport
      cardLeft = clamp(spotLeft, margin, vw - cardW - margin);
      cardTop = clamp(spotTop + spotHeight + gap, margin, vh - cardH - margin);
    }

    els.tourCard.style.left = `${Math.round(cardLeft)}px`;
    els.tourCard.style.top = `${Math.round(cardTop)}px`;
  }

  function renderTourStep() {
    if (state.tourStepIndex < 0 || state.tourStepIndex >= TOUR_STEPS.length) return;
    const step = TOUR_STEPS[state.tourStepIndex];

    const target = step.selector ? document.querySelector(step.selector) : null;
    state.tourHighlightedEl = (target && !target.classList.contains("hidden")) ? target : null;

    els.tourStepCounter.textContent = `${state.tourStepIndex + 1} / ${TOUR_STEPS.length}`;
    els.tourTitle.textContent = tr(step.titleKey);
    els.tourDesc.textContent = tr(step.descKey);
    els.tourBackBtn.disabled = state.tourStepIndex === 0;
    els.tourNextBtn.textContent = state.tourStepIndex === TOUR_STEPS.length - 1
      ? tr("tourFinish")
      : tr("tourNext");

    if (state.tourHighlightedEl) {
      state.tourHighlightedEl.scrollIntoView({ behavior: "smooth", block: "nearest" });
    }

    requestAnimationFrame(() => {
      positionTourElements();
      window.setTimeout(positionTourElements, 220);
    });
  }

  function startTour() {
    if (!state.token || !state.user || els.workspaceSection.classList.contains("hidden")) {
      localStorage.removeItem(STORAGE_KEYS.tourCompleted);
      showToast(tr("tourSignInFirstHint"), "info");
      return;
    }
    closeInfoModal();
    closeCaptureModal();
    state.tourStepIndex = 0;
    els.tourBackdrop.classList.remove("hidden");
    renderTourStep();
  }

  function closeTour(markCompleted = true) {
    clearTourHighlight();
    state.tourStepIndex = -1;
    if (els.tourBackdrop) els.tourBackdrop.classList.add("hidden");
    if (markCompleted) {
      localStorage.setItem(STORAGE_KEYS.tourCompleted, "1");
    }
  }

  function maybeStartFirstLoginTour() {
    if (localStorage.getItem(STORAGE_KEYS.tourCompleted) === "1") return;
    if (state.tourStepIndex >= 0) return;
    window.setTimeout(() => {
      if (state.token && state.user &&
          !els.workspaceSection.classList.contains("hidden") &&
          localStorage.getItem(STORAGE_KEYS.tourCompleted) !== "1") {
        startTour();
      }
    }, 350);
  }

  function openInfoModal(mode) {
    const isContact = mode === "contact";
    const isFaq = mode === "faq";
    const titleKey = isFaq ? "faqModalTitle" : (isContact ? "contactModalTitle" : "aboutModalTitle");
    els.infoModalTitle.textContent = tr(titleKey);
    els.infoModalAboutBody.classList.toggle("hidden", isContact || isFaq);
    els.infoModalContactBody.classList.toggle("hidden", !isContact);
    if (els.infoModalFaqBody) els.infoModalFaqBody.classList.toggle("hidden", !isFaq);
    els.infoModalBackdrop.classList.remove("hidden");
  }

  function closeInfoModal() {
    els.infoModalBackdrop.classList.add("hidden");
  }

  async function handleNewCaptureSubmit(event) {
    event.preventDefault();
    clearAlert();

    const title = els.newCaptureTitle.value.trim();
    const ocrText = els.newCaptureOcrText.value.trim();
    const promptUsed = els.newCapturePrompt.value.trim();

    if (!title) {
      showAlert(tr("errTitleRequired"), "error");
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

      els.newCapturePrivacyInfo.textContent = tr("captureCreatedPrivacy", {
        id: created.id,
        count: created.privacyFindingsCount
      });

      if (created.analysisResult) {
        renderRedactedText(els.newCaptureAnalysisText, created.analysisResult);
        els.newCaptureAnalysisWrap.classList.remove("hidden");
      } else {
        els.newCaptureAnalysisWrap.classList.add("hidden");
      }

      showToast(tr("msgCaptureCreated"), "success");
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.newCaptureSubmitBtn.disabled = false;
    }
  }

  function resetNewCaptureForm() {
    els.newCaptureForm.reset();
    clearSelectedImage();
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

  function getDisplayTemplate(tpl) {
    return window.SCA_I18N.translateBuiltInTemplate(tpl, state.lang);
  }

  function populateTemplateDropdown() {
    const currentVal = els.newCaptureTemplateSelect.value;
    els.newCaptureTemplateSelect.textContent = "";

    const defaultOpt = document.createElement("option");
    defaultOpt.value = "";
    defaultOpt.textContent = tr("captureTemplateCustomOpt");
    els.newCaptureTemplateSelect.appendChild(defaultOpt);

    state.templates.forEach((tpl) => {
      const display = getDisplayTemplate(tpl);
      const opt = document.createElement("option");
      opt.value = tpl.id;
      const prefix = tpl.isGlobal ? `[${tr("badgeGlobal")}] ` : `[${tr("badgePersonal")}] `;
      opt.textContent = `${prefix}${display.title}`;
      els.newCaptureTemplateSelect.appendChild(opt);
    });

    els.newCaptureTemplateSelect.value = currentVal;
  }

  function renderTemplates() {
    els.templatesList.textContent = "";
    els.templatesEmpty.classList.toggle("hidden", state.templates.length > 0);

    state.templates.forEach((tpl) => {
      const display = getDisplayTemplate(tpl);
      const card = document.createElement("article");
      card.className = "item-card";

      const head = document.createElement("div");
      head.className = "row-between";

      const title = document.createElement("h3");
      title.className = "item-title";
      title.textContent = display.title;

      const badge = document.createElement("span");
      badge.className = tpl.isGlobal ? "badge badge-global" : "badge badge-personal";
      badge.textContent = tpl.isGlobal ? tr("badgeGlobal") : tr("badgePersonal");

      head.appendChild(title);
      head.appendChild(badge);

      const body = document.createElement("p");
      body.className = "item-preview";
      body.textContent = display.promptText;

      const footer = document.createElement("div");
      footer.className = "row-between";

      const useBtn = document.createElement("button");
      useBtn.type = "button";
      useBtn.className = "btn btn-secondary btn-sm";
      useBtn.appendChild(createSvgIcon(["M5 12h14", "M13 5l7 7-7 7"]));
      const useText = document.createElement("span");
      useText.textContent = tr("useInNewCapture");
      useBtn.appendChild(useText);
      useBtn.addEventListener("click", () => {
        els.newCapturePrompt.value = display.promptText;
        switchView("new-capture");
      });
      footer.appendChild(useBtn);

      if (!tpl.isGlobal) {
        const delBtn = document.createElement("button");
        delBtn.type = "button";
        delBtn.className = "btn btn-danger btn-sm";
        delBtn.appendChild(createSvgIcon([
          "M3 6h18",
          "M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6",
          "M10 11v6",
          "M14 11v6"
        ]));
        const delText = document.createElement("span");
        delText.textContent = tr("deleteBtn");
        delBtn.appendChild(delText);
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
      showAlert(tr("errTemplateFieldsRequired"), "error");
      return;
    }

    els.personalTemplateSubmitBtn.disabled = true;
    try {
      await apiFetch("/api/v1/prompt-templates", {
        method: "POST",
        json: { title, promptText }
      });
      els.personalTemplateForm.reset();
      showToast(tr("msgPersonalTemplateAdded"), "success");
      await loadTemplates();
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.personalTemplateSubmitBtn.disabled = false;
    }
  }

  async function deletePersonalTemplate(id) {
    if (!window.confirm(tr("confirmDeletePersonalTemplate"))) return;
    try {
      await apiFetch(`/api/v1/prompt-templates/${encodeURIComponent(id)}`, { method: "DELETE" });
      showToast(tr("msgPersonalTemplateDeleted"), "success");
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

      state.adminTemplates = (globals && Array.isArray(globals.items)) ? globals.items : [];
      renderAdminTemplates(state.adminTemplates);
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  function renderAdminTemplates(items) {
    els.adminTemplatesList.textContent = "";
    els.adminTemplatesEmpty.classList.toggle("hidden", items.length > 0);

    items.forEach((tpl) => {
      const display = getDisplayTemplate(tpl);
      const card = document.createElement("article");
      card.className = "item-card";

      const head = document.createElement("div");
      head.className = "row-between";

      const title = document.createElement("h4");
      title.className = "item-title";
      title.textContent = display.title;

      const badge = document.createElement("span");
      badge.className = "badge badge-global";
      badge.textContent = tr("badgeGlobal");

      head.appendChild(title);
      head.appendChild(badge);

      const body = document.createElement("p");
      body.className = "item-preview";
      body.textContent = display.promptText;

      const footer = document.createElement("div");
      footer.className = "row-between";

      const dateEl = document.createElement("span");
      dateEl.className = "muted-text";
      dateEl.textContent = formatDate(tpl.createdAt);

      const delBtn = document.createElement("button");
      delBtn.type = "button";
      delBtn.className = "btn btn-danger btn-sm";
      delBtn.appendChild(createSvgIcon([
        "M3 6h18",
        "M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6",
        "M10 11v6",
        "M14 11v6"
      ]));
      const delText = document.createElement("span");
      delText.textContent = tr("deleteGlobalTemplateBtn");
      delBtn.appendChild(delText);
      delBtn.addEventListener("click", () => deleteGlobalTemplate(tpl.id));

      footer.appendChild(dateEl);
      footer.appendChild(delBtn);

      card.appendChild(head);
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
      showAlert(tr("errGlobalTemplateFieldsRequired"), "error");
      return;
    }

    els.globalTemplateSubmitBtn.disabled = true;
    try {
      await apiFetch("/api/v1/admin/prompt-templates", {
        method: "POST",
        json: { title, promptText }
      });
      els.globalTemplateForm.reset();
      showToast(tr("msgGlobalTemplateAdded"), "success");
      await loadAdminPanel();
      await loadTemplates(true);
    } catch (err) {
      showAlert(err.message, "error");
    } finally {
      els.globalTemplateSubmitBtn.disabled = false;
    }
  }

  async function deleteGlobalTemplate(id) {
    if (!window.confirm(tr("confirmDeleteGlobalTemplate"))) return;
    try {
      await apiFetch(`/api/v1/admin/prompt-templates/${encodeURIComponent(id)}`, { method: "DELETE" });
      showToast(tr("msgGlobalTemplateDeleted"), "success");
      await loadAdminPanel();
      await loadTemplates(true);
    } catch (err) {
      showAlert(err.message, "error");
    }
  }

  function bindEvents() {
    els.langToggleBtn.addEventListener("click", () => {
      applyLanguage(state.lang === "tr" ? "en" : "tr");
    });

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
        els.newCapturePrompt.value = getDisplayTemplate(selected).promptText;
      }
    });
    els.newCaptureImageFile.addEventListener("change", handleImageFileChange);
    if (els.imageDropzone) {
      els.imageDropzone.addEventListener("click", () => els.newCaptureImageFile.click());
      els.imageDropzone.addEventListener("keydown", (e) => {
        if (e.key === "Enter" || e.key === " ") {
          e.preventDefault();
          els.newCaptureImageFile.click();
        }
      });
      els.imageDropzone.addEventListener("dragover", (e) => {
        e.preventDefault();
        els.imageDropzone.classList.add("drag-over");
      });
      els.imageDropzone.addEventListener("dragleave", () => {
        els.imageDropzone.classList.remove("drag-over");
      });
      els.imageDropzone.addEventListener("drop", (e) => {
        e.preventDefault();
        els.imageDropzone.classList.remove("drag-over");
        const droppedFile = e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files[0];
        if (droppedFile) processSelectedImageFile(droppedFile);
      });
    }
    if (els.clearImageBtn) {
      els.clearImageBtn.addEventListener("click", clearSelectedImage);
    }
    els.newCaptureForm.addEventListener("submit", handleNewCaptureSubmit);
    els.newCaptureResetBtn.addEventListener("click", resetNewCaptureForm);

    els.personalTemplateForm.addEventListener("submit", handlePersonalTemplateSubmit);
    els.templatesRefreshBtn.addEventListener("click", () => loadTemplates());

    els.adminRefreshBtn.addEventListener("click", loadAdminPanel);
    els.globalTemplateForm.addEventListener("submit", handleGlobalTemplateSubmit);

    els.modalCloseBtn.addEventListener("click", closeCaptureModal);
    els.modalDoneBtn.addEventListener("click", closeCaptureModal);
    els.modalDeleteBtn.addEventListener("click", deleteActiveModalCapture);
    els.modalCopyOcrBtn.addEventListener("click", () => {
      if (state.activeModalDetail) {
        const display = window.SCA_I18N.translateBuiltInCapture(state.activeModalDetail, state.lang);
        copyTextWithFeedback((display && display.ocrText) || "", els.modalCopyOcrBtn);
      }
    });
    els.modalCopyAnalysisBtn.addEventListener("click", () => {
      if (state.activeModalDetail) {
        const display = window.SCA_I18N.translateBuiltInCapture(state.activeModalDetail, state.lang);
        copyTextWithFeedback((display && display.analysisResult) || "", els.modalCopyAnalysisBtn);
      }
    });
    els.captureModalBackdrop.addEventListener("click", (e) => {
      if (e.target === els.captureModalBackdrop) closeCaptureModal();
    });

    if (els.openFaqBtn) els.openFaqBtn.addEventListener("click", () => openInfoModal("faq"));
    if (els.openAboutBtn) els.openAboutBtn.addEventListener("click", () => openInfoModal("about"));
    if (els.openContactBtn) els.openContactBtn.addEventListener("click", () => openInfoModal("contact"));
    if (els.restartTourFooterBtn) els.restartTourFooterBtn.addEventListener("click", startTour);
    if (els.restartTourFaqBtn) els.restartTourFaqBtn.addEventListener("click", startTour);
    if (els.infoModalCloseBtn) els.infoModalCloseBtn.addEventListener("click", closeInfoModal);
    if (els.infoModalDoneBtn) els.infoModalDoneBtn.addEventListener("click", closeInfoModal);
    if (els.infoModalBackdrop) {
      els.infoModalBackdrop.addEventListener("click", (e) => {
        if (e.target === els.infoModalBackdrop) closeInfoModal();
      });
    }

    if (els.tourSkipBtn) els.tourSkipBtn.addEventListener("click", () => closeTour(true));
    if (els.tourBackBtn) {
      els.tourBackBtn.addEventListener("click", () => {
        if (state.tourStepIndex > 0) {
          state.tourStepIndex -= 1;
          renderTourStep();
        }
      });
    }
    if (els.tourNextBtn) {
      els.tourNextBtn.addEventListener("click", () => {
        if (state.tourStepIndex < TOUR_STEPS.length - 1) {
          state.tourStepIndex += 1;
          renderTourStep();
        } else {
          closeTour(true);
        }
      });
    }

    const scheduleTourReposition = () => {
      if (state.tourStepIndex >= 0) {
        requestAnimationFrame(positionTourElements);
      }
    };
    window.addEventListener("resize", scheduleTourReposition, { passive: true });
    window.addEventListener("scroll", scheduleTourReposition, { passive: true });

    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && els.tourBackdrop && !els.tourBackdrop.classList.contains("hidden")) {
        closeTour(true);
        return;
      }
      if (e.key === "Escape" && els.infoModalBackdrop && !els.infoModalBackdrop.classList.contains("hidden")) {
        closeInfoModal();
        return;
      }
      if (e.key === "Escape" && !els.captureModalBackdrop.classList.contains("hidden")) {
        closeCaptureModal();
        return;
      }

      const activeEl = document.activeElement;
      const isEditable = activeEl && (
        activeEl.tagName === "INPUT" ||
        activeEl.tagName === "TEXTAREA" ||
        activeEl.tagName === "SELECT" ||
        activeEl.isContentEditable
      );

      if (e.key === "/" && !e.ctrlKey && !e.metaKey && !e.altKey && !isEditable) {
        if (!els.workspaceSection.classList.contains("hidden") &&
            els.captureModalBackdrop.classList.contains("hidden")) {
          e.preventDefault();
          if (state.activeView !== "captures") {
            switchView("captures");
          }
          els.captureSearchInput.focus();
          els.captureSearchInput.select();
        }
      } else if (e.key === "Escape" && activeEl === els.captureSearchInput) {
        if (els.captureSearchInput.value) {
          els.captureSearchInput.value = "";
          state.capturesPage = 1;
          loadCaptures();
        } else {
          els.captureSearchInput.blur();
        }
      }
    });
  }

  function initCursorEffects() {
    const fineHover = window.matchMedia("(hover: hover) and (pointer: fine)").matches;
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (!fineHover || reducedMotion) return;

    const root = document.documentElement;
    const primaryEl = els.cursorGlowPrimary;
    const trailEl = els.cursorGlowTrail;
    if (!primaryEl || !trailEl) return;

    let targetX = -400;
    let targetY = -400;
    let primaryX = -400;
    let primaryY = -400;
    let trailX = -400;
    let trailY = -400;
    let rafId = 0;
    let idleTimer = 0;
    let initialized = false;

    const REVEAL_SELECTOR = ".item-card, .sidebar-summary-card, .sidebar-api-card, .stat-card";

    function tick() {
      rafId = 0;
      primaryX += (targetX - primaryX) * 0.28;
      primaryY += (targetY - primaryY) * 0.28;
      trailX += (targetX - trailX) * 0.12;
      trailY += (targetY - trailY) * 0.12;

      root.style.setProperty("--mx", `${primaryX.toFixed(1)}px`);
      root.style.setProperty("--my", `${primaryY.toFixed(1)}px`);
      primaryEl.style.transform = `translate3d(${primaryX.toFixed(1)}px, ${primaryY.toFixed(1)}px, 0)`;
      trailEl.style.transform = `translate3d(${trailX.toFixed(1)}px, ${trailY.toFixed(1)}px, 0)`;

      const dist = Math.hypot(targetX - trailX, targetY - trailY);
      if (dist > 0.6) {
        rafId = requestAnimationFrame(tick);
      }
    }

    function scheduleTick() {
      if (!rafId) {
        rafId = requestAnimationFrame(tick);
      }
    }

    document.addEventListener("pointermove", (e) => {
      if (e.pointerType !== "mouse" && e.pointerType !== "pen") return;

      targetX = e.clientX;
      targetY = e.clientY;

      if (!initialized) {
        primaryX = targetX;
        primaryY = targetY;
        trailX = targetX;
        trailY = targetY;
        initialized = true;
      }

      root.classList.add("cursor-active", "cursor-moving");
      clearTimeout(idleTimer);
      idleTimer = window.setTimeout(() => {
        root.classList.remove("cursor-moving");
      }, 280);

      // Fluent Reveal relative cursor coordinates on hovered cards
      const card = e.target && e.target.closest ? e.target.closest(REVEAL_SELECTOR) : null;
      if (card) {
        const rect = card.getBoundingClientRect();
        card.style.setProperty("--cx", `${(e.clientX - rect.left).toFixed(1)}px`);
        card.style.setProperty("--cy", `${(e.clientY - rect.top).toFixed(1)}px`);
      }

      scheduleTick();
    }, { passive: true });

    document.addEventListener("pointerleave", () => {
      root.classList.remove("cursor-active", "cursor-moving");
    });

    window.addEventListener("blur", () => {
      root.classList.remove("cursor-active", "cursor-moving");
    });
  }

  async function bootstrap() {
    initTheme();
    applyLanguage(state.lang);
    syncApiUrlInputs();
    bindEvents();
    initCursorEffects();
    probeApiHealthSilently();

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
