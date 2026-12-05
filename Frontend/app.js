const API_BASE_URL = "http://localhost:5000";
const DISCLAIMER =
  "TERVEZET – SZAKÉRTŐI FELÜLVIZSGÁLAT SZÜKSÉGES (AI által támogatott NIS2 előkészítés)";

let authToken = "";
let currentReviewId = "";
let currentReview = null;
let isGeneratingGapPlan = false;
let currentAiModel = "";
let reviewFilter = "pending";
let selectedReviewItemKey = "";
let allowedEmailDomains = [];
let legalDocumentVersion = "";
let registrationOptionsLoaded = false;
let authenticatorEnrollmentToken = "";
let authenticatorChallengeToken = "";
let pendingAuthenticatorSetupAuth = null;
const THEME_STORAGE_KEY = "nis2-review-theme";
const EMAIL_PATTERN = /^(?=.{1,254}$)(?=.{1,64}@)[A-Z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Z0-9!#$%&'*+/=?^_`{|}~-]+)*@(?:[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?\.)+[A-Z]{2,63}$/i;

const authSection = document.getElementById("auth-section");
const reviewSection = document.getElementById("review-section");
const resultSection = document.getElementById("result-section");
const errorMessage = document.getElementById("error-message");
const authErrorMessage = document.getElementById("auth-error-message");

function setTheme(theme) {
  document.documentElement.dataset.theme = theme;
  localStorage.setItem(THEME_STORAGE_KEY, theme);
  document.getElementById("theme-toggle").textContent =
    theme === "dark" ? "Világos mód bekapcsolása" : "Sötét mód bekapcsolása";
}

const savedTheme = localStorage.getItem(THEME_STORAGE_KEY);
setTheme(savedTheme || (window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light"));

function showError(message, isSuccess = false) {
  const target = authSection.classList.contains("hidden")
    ? errorMessage
    : authErrorMessage;
  const other = target === errorMessage ? authErrorMessage : errorMessage;
  target.textContent = message;
  target.classList.toggle("hidden", !message);
  target.classList.toggle("success", isSuccess);
  other.textContent = "";
  other.classList.add("hidden");
  other.classList.remove("success");
}

function escapeHtml(value) {
  return String(value ?? "").replace(/[&<>"']/g, (character) => ({
    "&": "&amp;",
    "<": "&lt;",
    ">": "&gt;",
    "\"": "&quot;",
    "'": "&#39;"
  })[character]);
}

function showReviewSection() {
  authSection.classList.add("hidden");
  reviewSection.classList.remove("hidden");
}

function showAuthenticatorSetup(data, email) {
  authenticatorEnrollmentToken = data.enrollmentToken;
  if (data.token) {
    authToken = data.token;
    pendingAuthenticatorSetupAuth = {
      token: data.token,
      email: data.email || email,
      role: data.role || "User"
    };
  }
  authenticatorChallengeToken = "";
  document.getElementById("auth-tabs").classList.add("hidden");
  document.getElementById("login-form").classList.add("hidden");
  document.getElementById("register-form").classList.add("hidden");
  document.getElementById("authenticator-challenge-panel").classList.add("hidden");
  document.getElementById("authenticator-setup-panel").classList.remove("hidden");
  document.getElementById("authenticator-account").textContent = email;
  document.getElementById("authenticator-key-id").textContent =
    data.keyIdentifier || data.secret.slice(-4);
  document.getElementById("authenticator-secret").textContent = data.secret;
  const qrCode = document.getElementById("authenticator-qr-code");
  qrCode.src = data.qrCodeDataUrl;
  qrCode.classList.toggle("hidden", !data.qrCodeDataUrl);
  document.getElementById("authenticator-setup-code").value = "";
  document.getElementById("auth-title").textContent = "Authenticator beállítása";
  document.getElementById("auth-description").textContent =
    "A kétlépcsős hitelesítés választható. Beállíthatod most, vagy később a Beállítások menüben.";
  document.getElementById("skip-authenticator-setup").hidden =
    !pendingAuthenticatorSetupAuth;
}

function showAuthenticatorChallenge(data) {
  authenticatorChallengeToken = data.challengeToken;
  authenticatorEnrollmentToken = "";
  document.getElementById("auth-tabs").classList.add("hidden");
  document.getElementById("login-form").classList.add("hidden");
  document.getElementById("register-form").classList.add("hidden");
  document.getElementById("authenticator-setup-panel").classList.add("hidden");
  document.getElementById("authenticator-challenge-panel").classList.remove("hidden");
  document.getElementById("authenticator-challenge-code").value = "";
  document.getElementById("auth-title").textContent = "Bejelentkezés megerősítése";
  document.getElementById("auth-description").textContent =
    "A jelszavad rendben van; most erősítsd meg a bejelentkezést az authenticator kódjával.";
}

async function completeAuthentication(data) {
  authToken = data.token;
  authenticatorEnrollmentToken = "";
  authenticatorChallengeToken = "";
  pendingAuthenticatorSetupAuth = null;
  document.getElementById("authenticator-setup-panel").classList.add("hidden");
  showReviewSection();
  document.getElementById("account-email").textContent = data.email;
  document.getElementById("connection-status").textContent =
    `Bejelentkezve: ${data.email}`;
  document.getElementById("connection-status").className =
    "connection-status online";
  await loadAiModelSelection();
  await refreshAuditLogs();
}

async function verifyAuthenticator(path, tokenField, token) {
  const form = new FormData();
  form.append(tokenField, token);
  form.append("code", document.getElementById(
    path.endsWith("setup") ? "authenticator-setup-code" : "authenticator-challenge-code"
  ).value.trim());

  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: "POST",
    body: form
  });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) {
    throw new Error(data.error || "Az authenticator-kód ellenőrzése sikertelen.");
  }

  authenticatorEnrollmentToken = "";
  authenticatorChallengeToken = "";
  await completeAuthentication(data);
}

function getPasswordErrors(password) {
  const errors = [];
  if (password.length < 12) errors.push("legalább 12 karakter");
  if (!/\p{Ll}/u.test(password)) errors.push("kisbetű");
  if (!/\p{Lu}/u.test(password)) errors.push("nagybetű");
  if (!/\p{Nd}/u.test(password)) errors.push("szám");
  if (!/[^\p{L}\p{N}\s]/u.test(password)) errors.push("különleges karakter");
  return errors;
}

function updatePasswordRequirements() {
  const password = document.getElementById("register-password").value;
  const metRules = {
    length: password.length >= 12,
    lower: /\p{Ll}/u.test(password),
    upper: /\p{Lu}/u.test(password),
    digit: /\p{Nd}/u.test(password),
    symbol: /[^\p{L}\p{N}\s]/u.test(password)
  };

  document.querySelectorAll("[data-password-rule]").forEach((item) => {
    item.classList.toggle("valid", metRules[item.dataset.passwordRule]);
  });
}

function setAuthMode(mode) {
  const registering = mode === "register";
  authenticatorEnrollmentToken = "";
  authenticatorChallengeToken = "";
  document.getElementById("auth-tabs").classList.remove("hidden");
  document.getElementById("authenticator-setup-panel").classList.add("hidden");
  document.getElementById("authenticator-challenge-panel").classList.add("hidden");
  document.getElementById("login-tab").classList.toggle("active", !registering);
  document.getElementById("register-tab").classList.toggle("active", registering);
  document.getElementById("login-form").classList.toggle("hidden", registering);
  document.getElementById("register-form").classList.toggle("hidden", !registering);
  document.getElementById("auth-title").textContent =
    registering ? "Fiók létrehozása" : "Bejelentkezés";
  document.getElementById("auth-description").textContent = registering
    ? "Hozz létre egy fiókot vállalati vagy személyes e-mail címmel. A jelszavadat erős házirend védi."
    : "Jelentkezz be a dokumentumelemzések és szakértői előzményeid megnyitásához.";
  showError("");
}

function validateRegistrationEmail() {
  const emailInput = document.getElementById("register-email");
  const feedback = document.getElementById("register-email-feedback");
  const email = emailInput.value.trim();

  feedback.classList.remove("valid", "invalid");
  if (!email) {
    feedback.textContent = registrationOptionsLoaded
      ? `Engedélyezett domainek: ${allowedEmailDomains.join(", ")}`
      : "Engedélyezett domainek betöltése…";
    return false;
  }

  if (!EMAIL_PATTERN.test(email)) {
    feedback.textContent = "Adj meg érvényes e-mail címet, például nev@gmail.com.";
    feedback.classList.add("invalid");
    return false;
  }

  if (!registrationOptionsLoaded) {
    feedback.textContent = "A regisztrációs szabályok betöltése folyamatban van.";
    feedback.classList.add("invalid");
    return false;
  }

  const domain = email.slice(email.lastIndexOf("@") + 1).toLowerCase();
  if (!allowedEmailDomains.includes(domain)) {
    feedback.textContent =
      `Ez a domain nem engedélyezett. Választható: ${allowedEmailDomains.join(", ")}.`;
    feedback.classList.add("invalid");
    return false;
  }

  feedback.textContent = `Engedélyezett domain: ${domain}`;
  feedback.classList.add("valid");
  return true;
}

async function loadRegistrationOptions() {
  const feedback = document.getElementById("register-email-feedback");
  const registerButton = document.querySelector("#register-form button[type=submit]");
  registerButton.disabled = true;

  try {
    const response = await fetch(`${API_BASE_URL}/api/auth/registration-options`);
    if (!response.ok) {
      throw new Error("A regisztrációs beállítások nem tölthetők be.");
    }

    const options = await response.json();
    if (!Array.isArray(options.allowedEmailDomains) ||
        options.allowedEmailDomains.length === 0 ||
        typeof options.legalDocumentVersion !== "string") {
      throw new Error("A regisztrációs beállítások érvénytelenek.");
    }

    allowedEmailDomains = options.allowedEmailDomains
      .map((domain) => String(domain).toLowerCase());
    legalDocumentVersion = options.legalDocumentVersion;
    registrationOptionsLoaded = true;
    document.querySelectorAll(".legal-version").forEach((element) => {
      element.textContent = `Dokumentumverzió: ${legalDocumentVersion}`;
    });
    registerButton.disabled = false;
    validateRegistrationEmail();
  } catch (error) {
    feedback.textContent = error.message;
    feedback.classList.add("invalid");
  }
}

async function apiRequest(path, options = {}) {
  const headers = new Headers(options.headers || {});
  headers.set("Authorization", `Bearer ${authToken}`);

  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...options,
    headers
  });

  if (!response.ok) {
    const data = await response.json().catch(() => ({}));
    throw new Error(data.error || `A kérés sikertelen (${response.status}).`);
  }

  return response;
}

document.getElementById("login-tab").addEventListener("click", () => setAuthMode("login"));
document.getElementById("register-tab").addEventListener("click", () => setAuthMode("register"));
document.getElementById("register-email").addEventListener("input", validateRegistrationEmail);
document.getElementById("register-password").addEventListener("input", updatePasswordRequirements);
loadRegistrationOptions();
updatePasswordRequirements();

document.querySelectorAll("[data-open-legal]").forEach((button) => {
  button.addEventListener("click", () => {
    const dialog = document.getElementById(`${button.dataset.openLegal}-dialog`);
    if (dialog instanceof HTMLDialogElement && !dialog.open) {
      dialog.showModal();
    }
  });
});

document.querySelectorAll("[data-close-legal]").forEach((button) => {
  button.addEventListener("click", () => {
    button.closest("dialog")?.close();
  });
});

document.querySelectorAll(".legal-dialog").forEach((dialog) => {
  dialog.addEventListener("click", (event) => {
    if (event.target === dialog) {
      dialog.close();
    }
  });
});

document.getElementById("register-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  showError("");

  if (!registrationOptionsLoaded) {
    showError("A regisztrációs szabályok még nem érhetők el. Próbáld újra később.");
    return;
  }

  if (!validateRegistrationEmail()) {
    document.getElementById("register-email").focus();
    return;
  }

  const passwordErrors = getPasswordErrors(
    document.getElementById("register-password").value);
  if (passwordErrors.length > 0) {
    showError(`A jelszóból hiányzik: ${passwordErrors.join(", ")}.`);
    return;
  }

  if (!document.getElementById("accept-terms").checked ||
      !document.getElementById("accept-privacy").checked) {
    showError("A regisztrációhoz el kell fogadnod az ÁSZF-et és az Adatkezelési tájékoztatót.");
    return;
  }

  const form = new FormData();
  form.append("email", document.getElementById("register-email").value.trim());
  form.append("password", document.getElementById("register-password").value);
  form.append("acceptedTerms", "true");
  form.append("acceptedPrivacy", "true");
  form.append(
    "setupAuthenticator",
    document.getElementById("register-enable-authenticator").checked);

  try {
    const response = await fetch(`${API_BASE_URL}/api/auth/register`, {
      method: "POST",
      body: form
    });

    const data = await response.json().catch(() => ({}));
    if (!response.ok) {
      throw new Error(data.error || "A fiók létrehozása sikertelen.");
    }

    document.getElementById("login-email").value =
      document.getElementById("register-email").value;
    if (data.requiresAuthenticatorSetup) {
      showAuthenticatorSetup(data, data.email);
      showError(
        "A fiók létrejött. Az authenticator beállítása opcionális; most ki is hagyhatod.",
        true);
      return;
    }

    await completeAuthentication(data);
    showError(
      "A fiók létrejött. Az authenticator később, a Beállítások menüben is bekapcsolható.",
      true);
  } catch (error) {
    showError(error.message);
  }
});

document.getElementById("login-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  showError("");

  const form = new FormData();
  form.append("email", document.getElementById("login-email").value);
  form.append("password", document.getElementById("login-password").value);

  try {
    const response = await fetch(`${API_BASE_URL}/api/auth/login`, {
      method: "POST",
      body: form
    });

    if (!response.ok) {
      throw new Error("Hibás e-mail cím vagy jelszó.");
    }

    const data = await response.json();
    if (data.requiresAuthenticatorSetup) {
      showAuthenticatorSetup(data, document.getElementById("login-email").value.trim());
      showError("A fiók még nem rendelkezik authenticatorral. Állítsd be a belépés folytatásához.");
      return;
    }

    if (data.requiresAuthenticator) {
      showAuthenticatorChallenge(data);
      return;
    }

    await completeAuthentication(data);
  } catch (error) {
    showError(error.message);
  }
});

document.getElementById("authenticator-setup-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  showError("");
  try {
    await verifyAuthenticator(
      "/api/auth/verify-authenticator-setup",
      "enrollmentToken",
      authenticatorEnrollmentToken);
  } catch (error) {
    showError(error.message);
  }
});

document.getElementById("skip-authenticator-setup").addEventListener("click", async (event) => {
  const button = event.currentTarget;
  if (!pendingAuthenticatorSetupAuth || !authenticatorEnrollmentToken) {
    showError("A beállítás kihagyása nem érhető el. Jelentkezz be újra.");
    return;
  }

  button.disabled = true;
  showError("");
  try {
    const form = new FormData();
    form.append("enrollmentToken", authenticatorEnrollmentToken);
    await apiRequest("/api/auth/cancel-authenticator-setup", {
      method: "POST",
      body: form
    });

    const authentication = pendingAuthenticatorSetupAuth;
    authenticatorEnrollmentToken = "";
    await completeAuthentication(authentication);
    showError("Authenticator nélkül folytatod. Később a Beállításokban bármikor bekapcsolhatod.", true);
  } catch (error) {
    showError(error.message);
  } finally {
    button.disabled = false;
  }
});

document.getElementById("refresh-authenticator-qr").addEventListener("click", async (event) => {
  const button = event.currentTarget;
  button.disabled = true;
  showError("");
  try {
    const form = new FormData();
    form.append("enrollmentToken", authenticatorEnrollmentToken);
    const response = await fetch(
      `${API_BASE_URL}/api/auth/refresh-authenticator-setup`,
      { method: "POST", body: form });
    const data = await response.json().catch(() => ({}));
    if (response.status === 404) {
      throw new Error(
        "A futó API még nem ismeri az új QR-cserét. Állítsd le az API-t Ctrl+C-vel, indítsd újra a .\\start.ps1 paranccsal, majd frissítsd az oldalt Ctrl+F5-tel.");
    }
    if (!response.ok) {
      throw new Error(data.error || "Az új authenticator-kulcs létrehozása nem sikerült.");
    }

    showAuthenticatorSetup(
      data,
      document.getElementById("authenticator-account").textContent);
    showError("Az előző QR-kód és kulcs érvénytelenítve lett. Olvasd be az új QR-kódot.", true);
  } catch (error) {
    showError(error.message);
  } finally {
    button.disabled = false;
  }
});

document.getElementById("authenticator-challenge-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  showError("");
  try {
    await verifyAuthenticator(
      "/api/auth/verify-authenticator",
      "challengeToken",
      authenticatorChallengeToken);
  } catch (error) {
    showError(error.message);
  }
});

document.getElementById("logout-button").addEventListener("click", () => {
  authToken = "";
  authenticatorEnrollmentToken = "";
  currentReviewId = "";
  pendingAuthenticatorSetupAuth = null;
  document.getElementById("settings-menu").open = false;
  document.getElementById("account-email").textContent = "";
  document.getElementById("review-history").replaceChildren();
  document.getElementById("change-password-form").reset();
  document.getElementById("register-form").reset();
  document.getElementById("password-message").textContent = "";
  document.getElementById("authenticator-reenrollment-form").reset();
  document.getElementById("authenticator-reenrollment-verify-form").reset();
  document.getElementById("authenticator-reenrollment-panel").classList.add("hidden");
  document.getElementById("authenticator-reenrollment-message").textContent = "";
  document.getElementById("ai-api-key-form").reset();
  document.getElementById("ai-api-key-status").textContent = "";
  resultSection.classList.add("hidden");
  reviewSection.classList.add("hidden");
  authSection.classList.remove("hidden");
  document.getElementById("connection-status").textContent =
    "Bejelentkezés szükséges";
  document.getElementById("connection-status").className =
    "connection-status checking";
});

document.getElementById("theme-toggle").addEventListener("click", () => {
  setTheme(document.documentElement.dataset.theme === "dark" ? "light" : "dark");
});

document.getElementById("settings-menu").addEventListener("toggle", (event) => {
  if (event.currentTarget.open) {
    loadReviewHistory();
    loadAiModelSelection();
    loadAiApiKeyStatus();
  }
});

document.getElementById("ai-api-key-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const form = event.currentTarget;
  const input = document.getElementById("ai-api-key-input");
  const status = document.getElementById("ai-api-key-status");
  const button = form.querySelector("button[type=submit]");
  button.disabled = true;
  status.textContent = "Kulcs mentése…";

  try {
    const response = await apiRequest("/api/settings/ai-api-key", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ apiKey: input.value })
    });
    const selection = await response.json();
    input.value = "";
    updateAiApiKeyStatus(selection);
  } catch (error) {
    status.textContent = error.message;
  } finally {
    button.disabled = false;
  }
});

document.getElementById("clear-ai-api-key").addEventListener("click", async (event) => {
  const button = event.currentTarget;
  const status = document.getElementById("ai-api-key-status");
  button.disabled = true;
  status.textContent = "Saját kulcs törlése…";

  try {
    const response = await apiRequest("/api/settings/ai-api-key", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ apiKey: "" })
    });
    updateAiApiKeyStatus(await response.json());
    document.getElementById("ai-api-key-input").value = "";
  } catch (error) {
    status.textContent = error.message;
  } finally {
    button.disabled = false;
  }
});

document.getElementById("ai-model-select").addEventListener("change", async (event) => {
  const select = event.currentTarget;
  const status = document.getElementById("ai-model-status");
  const previousModel = currentAiModel;
  select.disabled = true;
  status.textContent = "Modellváltás mentése…";

  try {
    const response = await apiRequest("/api/settings/ai-model", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ model: select.value })
    });
    const selection = await response.json();
    currentAiModel = selection.currentModel;
    select.value = currentAiModel;
    status.textContent =
      `Aktív modell: ${currentAiModel}. A következő AI-kéréstől használatban.`;
  } catch (error) {
    select.value = previousModel;
    status.textContent = error.message;
  } finally {
    select.disabled = select.options.length < 2;
  }
});

document.getElementById("load-history-button").addEventListener("click", loadReviewHistory);

async function loadAiModelSelection() {
  if (!authToken) return;

  const select = document.getElementById("ai-model-select");
  const status = document.getElementById("ai-model-status");
  select.disabled = true;
  status.textContent = "Az aktuális modell betöltése…";

  try {
    const response = await apiRequest("/api/settings/ai-model");
    const selection = await response.json();
    currentAiModel = selection.currentModel;
    select.innerHTML = selection.availableModels.map((model) => `
      <option value="${escapeHtml(model.modelId)}">
        ${escapeHtml(model.displayName)}
      </option>`).join("");
    select.value = currentAiModel;
    select.disabled = selection.availableModels.length < 2;
    status.textContent =
      `Aktív modell: ${currentAiModel}. A váltás a következő AI-kéréstől érvényes.`;
  } catch (error) {
    select.disabled = true;
    status.textContent = error.message;
  }
}

async function loadAiApiKeyStatus() {
  if (!authToken) return;

  const status = document.getElementById("ai-api-key-status");
  status.textContent = "Kulcsbeállítás betöltése…";
  try {
    const response = await apiRequest("/api/settings/ai-api-key");
    updateAiApiKeyStatus(await response.json());
  } catch (error) {
    status.textContent = error.message;
  }
}

function updateAiApiKeyStatus(selection) {
  const status = document.getElementById("ai-api-key-status");
  if (selection.hasUserApiKey) {
    status.textContent =
      "Saját API-kulcs beállítva. Ezt használjuk a te AI-kéréseidhez.";
  } else if (selection.usesServerApiKey) {
    status.textContent =
      "Nincs saját kulcs megadva; az alkalmazás szerveroldali kulcsát használjuk.";
  } else {
    status.textContent =
      "Nincs API-kulcs beállítva. A dokumentumelemzéshez adj meg egy saját kulcsot.";
  }
}

async function loadReviewHistory() {
  if (!authToken) return;

  const container = document.getElementById("review-history");
  container.innerHTML = "<li class=\"muted\">Előzmények betöltése…</li>";
  try {
    const response = await apiRequest("/api/reviews");
    const reviews = await response.json();
    container.innerHTML = reviews.length
      ? reviews.map((review) => `
        <li>
          <button type="button" class="history-item" data-review-id="${escapeHtml(review.id)}">
            <strong>${escapeHtml(review.fileName)}</strong>
            <span>${escapeHtml(review.status)} · ${escapeHtml(review.complianceScore)} / 100</span>
            <small>${escapeHtml(review.summary || "")}</small>
          </button>
        </li>`).join("")
      : "<li class=\"muted\">Még nincs korábbi elemzés.</li>";
  } catch (error) {
    container.innerHTML = `<li class="muted">${escapeHtml(error.message)}</li>`;
  }
}

document.getElementById("review-history").addEventListener("click", async (event) => {
  const button = event.target.closest("[data-review-id]");
  if (!button) return;

  button.disabled = true;
  try {
    await loadReview(button.dataset.reviewId);
    document.getElementById("settings-menu").open = false;
    resultSection.scrollIntoView({ behavior: "smooth", block: "start" });
  } catch (error) {
    showError(error.message);
    button.disabled = false;
  }
});

document.getElementById("change-password-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  showError("");
  const formElement = event.currentTarget;
  const newPassword = document.getElementById("new-password").value;
  if (newPassword !== document.getElementById("confirm-password").value) {
    document.getElementById("password-message").textContent =
      "Az új jelszó és a megerősítés nem egyezik.";
    return;
  }

  const passwordErrors = getPasswordErrors(newPassword);
  if (passwordErrors.length > 0) {
    document.getElementById("password-message").textContent =
      `A jelszóból hiányzik: ${passwordErrors.join(", ")}.`;
    return;
  }

  const submitButton = formElement.querySelector("button[type=submit]");
  const form = new FormData();
  form.append("currentPassword", document.getElementById("current-password").value);
  form.append("newPassword", newPassword);
  submitButton.disabled = true;
  document.getElementById("password-message").textContent = "";

  try {
    const response = await apiRequest("/api/auth/change-password", {
      method: "POST",
      body: form
    });
    const result = await response.json();
    formElement.reset();
    document.getElementById("password-message").textContent = result.message;
  } catch (error) {
    document.getElementById("password-message").textContent = error.message;
  } finally {
    submitButton.disabled = false;
  }
});

document.getElementById("authenticator-reenrollment-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const formElement = event.currentTarget;
  const button = formElement.querySelector("button[type=submit]");
  const message = document.getElementById("authenticator-reenrollment-message");
  const form = new FormData();
  form.append(
    "currentPassword",
    document.getElementById("authenticator-reenrollment-password").value);
  button.disabled = true;
  message.textContent = "Új authenticator-kulcs létrehozása…";
  document.getElementById("authenticator-reenrollment-panel").classList.add("hidden");

  try {
    const response = await apiRequest("/api/auth/reenroll-authenticator", {
      method: "POST",
      body: form
    });
    const data = await response.json();
    authenticatorEnrollmentToken = data.enrollmentToken;
    document.getElementById("authenticator-reenrollment-key-id").textContent =
      data.keyIdentifier || data.secret.slice(-4);
    document.getElementById("authenticator-reenrollment-secret").textContent =
      data.secret;
    document.getElementById("authenticator-reenrollment-qr-code").src =
      data.qrCodeDataUrl;
    document.getElementById("authenticator-reenrollment-code").value = "";
    document.getElementById("authenticator-reenrollment-panel").classList.remove("hidden");
    formElement.reset();
    message.textContent =
      "A régi kulcs érvénytelen. Olvasd be az új QR-kódot, majd erősítsd meg egy aktuális kóddal.";
  } catch (error) {
    message.textContent = error.message;
  } finally {
    button.disabled = false;
  }
});

document.getElementById("authenticator-reenrollment-verify-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const formElement = event.currentTarget;
  const button = formElement.querySelector("button[type=submit]");
  const message = document.getElementById("authenticator-reenrollment-message");
  const form = new FormData();
  form.append("enrollmentToken", authenticatorEnrollmentToken);
  form.append(
    "code",
    document.getElementById("authenticator-reenrollment-code").value.trim());
  button.disabled = true;
  message.textContent = "Az authenticator-kód ellenőrzése…";

  try {
    const response = await apiRequest("/api/auth/verify-authenticator-setup", {
      method: "POST",
      body: form
    });
    const data = await response.json();
    authenticatorEnrollmentToken = "";
    document.getElementById("authenticator-reenrollment-panel").classList.add("hidden");
    formElement.reset();
    message.textContent = "Az authenticator új beállítása sikeres.";
    await completeAuthentication(data);
  } catch (error) {
    message.textContent = error.message;
  } finally {
    button.disabled = false;
  }
});

document.getElementById("file").addEventListener("change", (event) => {
  const file = event.target.files[0];
  document.getElementById("file-name").textContent =
    file ? file.name : "Kattints ide vagy húzd ide a dokumentumot";
});

document.getElementById("review-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  showError("");

  const fileInput = document.getElementById("file");
  const reviewButton = document.getElementById("review-button");

  if (!fileInput.files.length) {
    showError("Először válassz dokumentumot.");
    return;
  }

  const form = new FormData();
  form.append("file", fileInput.files[0]);
  form.append("rules", document.getElementById("rules").value);
  form.append("entityType", document.getElementById("entity-type").value);
  form.append("sector", document.getElementById("sector").value);

  reviewButton.disabled = true;
  reviewButton.textContent = "Dokumentum elemzése folyamatban…";

  try {
    const response = await apiRequest("/api/reviews", {
      method: "POST",
      body: form
    });
    const review = await response.json();
    renderReview(review);
    await refreshAuditLogs();
  } catch (error) {
    showError(error.message);
  } finally {
    reviewButton.disabled = false;
    reviewButton.textContent = "NIS2 elemzés indítása";
  }
});

function renderReview(review, options = {}) {
  currentReviewId = review.id;
  currentReview = review;
  resultSection.classList.remove("hidden");
  const findings = review.findings || [];
  const controls = review.controlAssessments || [];
  const gaps = review.gapItems || [];
  const missingItems = review.missingItems || [];
  const questions = review.questions || [];
  const recommendedActions = review.recommendedActions || [];
  const reviewStatus = review.status === "PendingExpertReview"
    ? "Szakértői ellenőrzésre vár"
    : review.status || "";
  document.getElementById("document-name").textContent =
    [review.fileName, reviewStatus].filter(Boolean).join(" · ");
  document.getElementById("summary").textContent = review.summary || "Nincs összefoglaló.";
  document.getElementById("overall-maturity").textContent =
    review.overallMaturity || "Nincs megadva";
  document.getElementById("finding-count").textContent = findings.length;
  document.getElementById("missing-count").textContent = missingItems.length;

  const riskBadge = document.getElementById("risk-badge");
  const risk = review.overallRiskLevel || "Nincs megadva";
  riskBadge.textContent = `Kockázat: ${risk}`;
  riskBadge.className = `badge ${severityClass(risk)}`;
  document.getElementById("compliance-score").textContent =
    `${Number(review.complianceScore) || 0} / 100`;
  document.getElementById("summary-accordion-score").textContent =
    `${Number(review.complianceScore) || 0} / 100`;
  document.getElementById("advisory-notice").textContent =
    review.advisoryNotice || "AI-javaslat, szakértői ellenőrzés szükséges.";

  document.getElementById("control-count").textContent = `${controls.length} kontroll`;
  document.getElementById("finding-panel-count").textContent = `${findings.length} tétel`;
  document.getElementById("gap-panel-count").textContent = `${gaps.length} tétel`;
  updateGapPlanButton(review);
  const hasLinkedFinding = findings.some((finding) => finding.nis2RequirementCode);
  document.getElementById("gap-plan-status").textContent = gaps.length
    ? `Mentett hiányossági terv: ${gaps.length} tétel. A szakértői állapot a lenti táblázatban látható.`
    : hasLinkedFinding
      ? "A hiányossági terv még nem készült el."
      : "A tervhez legalább egy NIS2-követelményhez kapcsolt megállapítás szükséges.";
  document.getElementById("supplemental-count").textContent =
    `${missingItems.length + questions.length + recommendedActions.length} tétel`;

  renderFindings(findings);
  renderControls(controls);
  renderTextList("missing-items", missingItems);
  renderTextList("questions", questions);
  renderTextList("recommended-actions", recommendedActions);
  renderGapItems(gaps);
  renderExpertReview(review, options);
  showError("");
}

function updateGapPlanButton(review) {
  const button = document.getElementById("generate-gaps-button");
  const hasLinkedFinding = (review?.findings || [])
    .some((finding) => finding.nis2RequirementCode);
  const hasSavedGaps = (review?.gapItems || []).length > 0;
  button.disabled = isGeneratingGapPlan || !hasLinkedFinding;
  button.textContent = hasSavedGaps
    ? "Meglévő terv újratöltése"
    : "Hiányossági terv készítése";
}

function severityClass(value) {
  const classes = {
    alacsony: "low",
    közepes: "medium",
    magas: "high",
    kritikus: "critical",
    low: "low",
    medium: "medium",
    high: "high",
    critical: "critical"
  };
  return classes[String(value || "").toLowerCase()] || "";
}

function renderFindings(findings) {
  const container = document.getElementById("findings");
  container.innerHTML = findings.length
    ? findings.map((finding) => {
      const requirement = finding.nis2RequirementCode
        ? `${finding.nis2RequirementCode} — ${finding.nis2RequirementTitle || ""}`
        : "Nincs kapcsolt NIS2-követelmény";
      const confidence = Number(finding.confidenceScore);
      const confidenceText = Number.isFinite(confidence)
        ? `${Math.round(confidence <= 1 ? confidence * 100 : confidence)}%`
        : "Nincs megadva";

      return `
        <article class="finding non-black-box ${severityClass(finding.severity)}"
          data-finding-id="${escapeHtml(finding.id)}">
          <div class="finding-title-row">
            <h4><span class="label">Állítás</span><br>${escapeHtml(finding.claim || finding.title)}</h4>
            <div class="badge-stack">
              <span class="type-badge ${finding.isLegalRequirement ? "legal" : "practice"}">
                ${finding.isLegalRequirement ? "Jogszabályi előírás" : "AI jó gyakorlat"}
              </span>
            </div>
          </div>
          <p><span class="label">Indoklás</span><br>${escapeHtml(finding.reasoning || finding.explanation)}</p>
          <p><span class="label">Dokumentumforrás</span><br>${escapeHtml(finding.documentSourceRef || finding.location || "Nincs megadva")}</p>
          <p><span class="label">NIS2-hivatkozás</span><br>${escapeHtml(finding.nis2LawReference || requirement)}</p>
          <p><span class="label">Megbízhatóság / Bizonytalanság</span><br>
            ${confidenceText} · ${escapeHtml(finding.uncertaintyNote || "Nincs megadva")}
          </p>
          <p><span class="label">Szakértői ellenőrzési pont</span><br>
            ${finding.expertCheckRequired ? "Szakértői ellenőrzés szükséges" : "Nincs külön jelzett ellenőrzési pont"}
          </p>
          <p><span class="label">Szakértői döntés</span><br>
            ${escapeHtml(decisionLabel(finding.expertDecision))}
            ${finding.expertComment ? ` · ${escapeHtml(finding.expertComment)}` : ""}
          </p>
        </article>`;
    }).join("")
    : '<p class="muted">Nem érkezett megállapítás.</p>';
}

function renderControls(controls) {
  document.getElementById("controls").innerHTML = controls.length
    ? controls.map((control) => `
      <article class="finding">
        <h4>${escapeHtml(control.controlCode)} — ${escapeHtml(control.controlTitle)}</h4>
        <p><span class="label">Státusz</span><br>${escapeHtml(control.status)}</p>
        <p><span class="label">Bizonyíték</span><br>${escapeHtml(control.evidence)}</p>
        <p><span class="label">Hiányosság</span><br>${escapeHtml(control.gap)}</p>
        <p><span class="label">Javaslat</span><br>${escapeHtml(control.recommendation)}</p>
      </article>`).join("")
    : '<p class="muted">Nincs kontrollértékelés.</p>';
}

function renderTextList(elementId, values) {
  document.getElementById(elementId).innerHTML = values.length
    ? values.map((value) => `<li>${escapeHtml(value)}</li>`).join("")
    : "<li>Nincs megadott elem.</li>";
}

function renderGapItems(gaps) {
  const body = document.getElementById("gap-items");
  document.getElementById("empty-gaps").classList.toggle("hidden", gaps.length > 0);
  body.innerHTML = gaps.map((gap) => `
    <tr data-gap-id="${escapeHtml(gap.id)}">
      <td>
        <strong>${escapeHtml(gap.gapDescription)}</strong>
        <span class="table-subtitle">${escapeHtml(gap.nis2RequirementCode || "")}</span>
      </td>
      <td>${escapeHtml(gap.missingEvidence)}</td>
      <td>
        <span class="type-badge severity-badge ${severityClass(gap.aiSuggestedSeverity)}">${escapeHtml(gap.aiSuggestedSeverity)}</span>
        <p>${escapeHtml(gap.suggestedAction)}</p>
        <span class="table-subtitle">${escapeHtml(gap.responsibleRole)} · ${escapeHtml(gap.targetDays)} nap</span>
        <p class="table-subtitle">${escapeHtml(gap.aiPriorityReason)}</p>
      </td>
      <td>
        <strong>${escapeHtml(decisionLabel(gap.expertDecision))}</strong>
        ${gap.finalExpertSeverity ? `<p>Végleges súlyosság: ${escapeHtml(toHungarianSeverity(gap.finalExpertSeverity))}</p>` : ""}
        ${gap.expertComment ? `<p class="table-subtitle">${escapeHtml(gap.expertComment)}</p>` : ""}
      </td>
    </tr>`).join("");
}

function toHungarianSeverity(value) {
  const translations = {
    low: "Alacsony",
    medium: "Közepes",
    high: "Magas",
    critical: "Kritikus"
  };
  const normalized = String(value || "").toLowerCase();
  return translations[normalized] || value || "";
}

function decisionLabel(value) {
  const labels = {
    pending: "Függőben",
    approved: "Jóváhagyva",
    rejected: "Elutasítva"
  };
  const normalized = String(value || "Pending").toLowerCase();
  return labels[normalized] || value || "Függőben";
}

function getReviewItems(review) {
  const findings = (review.findings || []).map((finding) => ({
    key: `finding:${finding.id}`,
    type: "finding",
    item: finding,
    decision: finding.expertDecision || "Pending"
  }));
  const gaps = (review.gapItems || []).map((gap) => ({
    key: `gap:${gap.id}`,
    type: "gap",
    item: gap,
    decision: gap.expertDecision || (gap.expertApproved ? "Approved" : "Pending")
  }));

  return [...findings, ...gaps];
}

function renderExpertReview(review, options = {}) {
  const card = document.getElementById("expert-review-card");
  const filter = document.getElementById("expert-review-filter");
  const allItems = getReviewItems(review);
  const pendingItems = allItems.filter((item) =>
    String(item.decision).toLowerCase() === "pending");
  const reviewedCount = allItems.length - pendingItems.length;
  const progressPercent = allItems.length
    ? Math.round((reviewedCount / allItems.length) * 100)
    : 0;

  document.getElementById("pending-review-badge").textContent =
    `${pendingItems.length} függőben`;
  document.getElementById("review-counts").textContent =
    `${pendingItems.length} függőben · ${reviewedCount} átnézve`;
  document.getElementById("review-progress-label").textContent =
    `${reviewedCount} / ${allItems.length} átnézve`;
  document.getElementById("review-progress-bar").style.width =
    `${progressPercent}%`;

  if (options.advanceFromKey) {
    const previousIndex = allItems.findIndex(
      (item) => item.key === options.advanceFromKey);
    selectedReviewItemKey = pendingItems.find((item) =>
      allItems.indexOf(item) > previousIndex)?.key || pendingItems[0]?.key || "";
    reviewFilter = "pending";
    filter.value = reviewFilter;
  }

  const visibleItems = reviewFilter === "pending" ? pendingItems : allItems;
  let selectedIndex = visibleItems.findIndex(
    (item) => item.key === selectedReviewItemKey);
  if (selectedIndex < 0 && visibleItems.length > 0) {
    selectedIndex = 0;
    selectedReviewItemKey = visibleItems[0].key;
  }

  const navigation = document.querySelector(".review-navigation");
  const position = document.getElementById("review-position");
  navigation.classList.toggle("hidden", visibleItems.length === 0);

  if (allItems.length === 0) {
    card.innerHTML = '<div class="empty-review">Nincs szakértői felülvizsgálati tétel.</div>';
    position.textContent = "";
    document.getElementById("review-previous").disabled = true;
    document.getElementById("review-next").disabled = true;
    return;
  }

  if (reviewFilter === "pending" && pendingItems.length === 0) {
    card.innerHTML = `
      <div class="review-complete">
        <h3>Minden elem átnézve</h3>
        <p>Az összes megállapításhoz és hiányossághoz rögzítettél szakértői döntést.</p>
        <button id="review-show-all" class="ghost-button" type="button">
          Átnézett tételek megnyitása
        </button>
        <button id="review-open-export" class="primary-button compact-button" type="button">
          Jelentés és export
        </button>
      </div>`;
    position.textContent = `${reviewedCount} / ${allItems.length} átnézve`;
    document.getElementById("review-previous").disabled = true;
    document.getElementById("review-next").disabled = true;
    animateReviewCard(card, options.animateNext);
    return;
  }

  const selected = visibleItems[selectedIndex];
  position.textContent = `${selectedIndex + 1} / ${visibleItems.length}`;
  document.getElementById("review-previous").disabled = selectedIndex <= 0;
  document.getElementById("review-next").disabled =
    selectedIndex >= visibleItems.length - 1;
  card.innerHTML = renderReviewCard(selected);
  animateReviewCard(card, options.animateNext);
}

function animateReviewCard(card, animate) {
  card.classList.remove("slide-out", "slide-in", "slide-in-active");
  if (!animate) return;

  card.classList.add("slide-in");
  requestAnimationFrame(() => {
    card.classList.add("slide-in-active");
    window.setTimeout(() => {
      card.classList.remove("slide-in", "slide-in-active");
    }, 210);
  });
}

function renderReviewCard(reviewItem) {
  const item = reviewItem.item;
  const isFinding = reviewItem.type === "finding";
  const title = isFinding
    ? item.claim || item.title
    : item.gapDescription;
  const reference = isFinding
    ? item.nis2LawReference || item.nis2RequirementCode || "Nincs kapcsolt követelmény"
    : item.nis2RequirementCode || "Nincs kapcsolt követelmény";
  const evidence = isFinding
    ? item.documentSourceRef || item.location || item.reasoning
    : item.missingEvidence;
  const recommendation = isFinding
    ? item.recommendation
    : item.suggestedAction;
  const severity = isFinding
    ? item.severity
    : item.aiSuggestedSeverity;
  const existingComment = item.expertComment || "";
  const gapSeverityInput = isFinding ? "" : `
    <label for="review-gap-severity">Szakértői súlyosság</label>
    <select id="review-gap-severity" required>
      ${["", "Alacsony", "Közepes", "Magas", "Kritikus"].map((value) => `
        <option value="${value}" ${toHungarianSeverity(item.finalExpertSeverity) === value ? "selected" : ""}>
          ${value || "Válassz…"}
        </option>`).join("")}
    </select>`;

  return `
    <div class="review-card-heading">
      <h3>${isFinding ? "Megállapítás" : "Hiányosság"}</h3>
      <span class="type-badge ${severityClass(severity)}">
        ${escapeHtml(severity || "Nincs súlyosság")}
      </span>
    </div>
    <p class="review-card-detail"><strong>${escapeHtml(title)}</strong></p>
    <p class="review-card-detail"><strong>NIS2-hivatkozás:</strong> ${escapeHtml(reference)}</p>
    <p class="review-card-detail"><strong>${isFinding ? "Dokumentumbizonyíték" : "Hiányzó bizonyíték"}:</strong> ${escapeHtml(evidence || "Nincs megadva")}</p>
    <p class="review-card-detail"><strong>AI-javaslat:</strong> ${escapeHtml(recommendation || "Nincs megadva")}</p>
    ${gapSeverityInput}
    <div class="review-card-comment">
      <label for="review-item-comment">Szakértői megjegyzés</label>
      <textarea id="review-item-comment" maxlength="4000" rows="2"
        placeholder="Indoklás vagy észrevétel">${escapeHtml(existingComment)}</textarea>
    </div>
    <div class="review-card-actions">
      <button type="button" class="approve-button" data-review-decision="Approved">Jóváhagyás</button>
      <button type="button" class="reject-button" data-review-decision="Rejected">Elutasítás</button>
    </div>`;
}

function moveReviewItem(offset) {
  if (!currentReview) return;

  const items = getReviewItems(currentReview);
  const visibleItems = reviewFilter === "pending"
    ? items.filter((item) => String(item.decision).toLowerCase() === "pending")
    : items;
  const currentIndex = visibleItems.findIndex(
    (item) => item.key === selectedReviewItemKey);
  const nextIndex = currentIndex + offset;
  if (nextIndex < 0 || nextIndex >= visibleItems.length) return;

  selectedReviewItemKey = visibleItems[nextIndex].key;
  renderExpertReview(currentReview);
}

document.getElementById("expert-review-filter").addEventListener("change", (event) => {
  reviewFilter = event.currentTarget.value;
  selectedReviewItemKey = "";
  if (currentReview) renderExpertReview(currentReview);
});

document.getElementById("review-previous").addEventListener("click", () => moveReviewItem(-1));
document.getElementById("review-next").addEventListener("click", () => moveReviewItem(1));

document.getElementById("expert-review-card").addEventListener("click", async (event) => {
  const showAllButton = event.target.closest("#review-show-all");
  if (showAllButton) {
    reviewFilter = "all";
    selectedReviewItemKey = "";
    document.getElementById("expert-review-filter").value = "all";
    renderExpertReview(currentReview);
    return;
  }

  const exportButton = event.target.closest("#review-open-export");
  if (exportButton) {
    const exportPanel = document.getElementById("audit-export-panel");
    exportPanel.open = true;
    exportPanel.scrollIntoView({ behavior: "smooth", block: "nearest" });
    return;
  }

  const decisionButton = event.target.closest("[data-review-decision]");
  if (!decisionButton) return;

  const items = getReviewItems(currentReview);
  const reviewItem = items.find((item) => item.key === selectedReviewItemKey);
  if (!reviewItem) return;

  const comment = document.getElementById("review-item-comment").value;
  const decision = decisionButton.dataset.reviewDecision;
  const finalExpertSeverity = reviewItem.type === "gap"
    ? document.getElementById("review-gap-severity").value || null
    : null;
  if (reviewItem.type === "gap" &&
      decision === "Approved" &&
      !finalExpertSeverity) {
    showError("A hiányosság jóváhagyásához válassz szakértői súlyosságot.");
    return;
  }

  const buttons = document.querySelectorAll(
    "#expert-review-card [data-review-decision]");
  buttons.forEach((button) => {
    button.disabled = true;
  });

  try {
    const path = reviewItem.type === "finding"
      ? `/api/findings/${encodeURIComponent(reviewItem.item.id)}/decision`
      : `/api/gaps/${encodeURIComponent(reviewItem.item.id)}/review`;
    const body = reviewItem.type === "finding"
      ? { decision, comment }
      : {
          decision,
          comment,
          finalExpertSeverity,
          expertApproved: decision === "Approved"
        };
    await apiRequest(path, {
      method: "PATCH",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body)
    });

    document.getElementById("expert-review-card").classList.add("slide-out");
    await new Promise((resolve) => window.setTimeout(resolve, 180));
    await loadReview(currentReviewId, {
      advanceFromKey: reviewItem.key,
      animateNext: true
    });
    await refreshAuditLogs();
  } catch (error) {
    document.getElementById("expert-review-card").classList.remove("slide-out");
    buttons.forEach((button) => {
      button.disabled = false;
    });
    showError(error.message);
  }
});

document.getElementById("generate-gaps-button").addEventListener("click", async (event) => {
  if (!currentReviewId) return;
  const button = event.currentTarget;
  const hadSavedPlan = (currentReview?.gapItems || []).length > 0;
  const status = document.getElementById("gap-plan-status");
  isGeneratingGapPlan = true;
  button.disabled = true;
  button.textContent = "Terv készítése folyamatban…";
  status.textContent = hadSavedPlan
    ? "A mentett terv betöltése…"
    : "Az AI a kapcsolt megállapításokból készít tervezetet…";

  try {
    const response = await apiRequest(`/api/reviews/${encodeURIComponent(currentReviewId)}/generate-gaps`, {
      method: "POST"
    });
    const gaps = await response.json();
    await loadReview(currentReviewId);
    status.textContent = hadSavedPlan
      ? `A meglévő terv újratöltve: ${gaps.length} tétel.`
      : gaps.length
        ? `A tervezet elkészült: ${gaps.length} hiányosság. Szakértői ellenőrzés szükséges.`
        : "Az AI nem javasolt hiányossági tervbe veendő tételt.";
    await refreshAuditLogs();
  } catch (error) {
    status.textContent = error.message;
    showError(error.message);
  } finally {
    isGeneratingGapPlan = false;
    if (currentReview) updateGapPlanButton(currentReview);
  }
});

document.getElementById("reanalyze-button").addEventListener("click", async (event) => {
  if (!currentReviewId) return;
  const button = event.currentTarget;
  button.disabled = true;
  button.textContent = "Új elemzés folyamatban…";

  try {
    const response = await apiRequest(
      `/api/reviews/${encodeURIComponent(currentReviewId)}/reanalyze`,
      { method: "POST" }
    );
    renderReview(await response.json());
    await refreshAuditLogs();
  } catch (error) {
    showError(error.message);
  } finally {
    button.disabled = false;
    button.textContent = "Elemzés újrafuttatása";
  }
});

async function loadReview(reviewId, options = {}) {
  const response = await apiRequest(`/api/reviews/${encodeURIComponent(reviewId)}`);
  renderReview(await response.json(), options);
}

async function exportReview(format) {
  if (!currentReviewId) return;
  try {
    const response = await apiRequest(
      `/api/reviews/${encodeURIComponent(currentReviewId)}/export?format=${format}`
    );
    const blob = await response.blob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = `nis2-review-${currentReviewId}.${format}`;
    document.body.append(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
    await refreshAuditLogs();
  } catch (error) {
    showError(error.message);
  }
}

document.getElementById("export-md-button").addEventListener("click", () => exportReview("md"));
document.getElementById("export-csv-button").addEventListener("click", () => exportReview("csv"));
document.getElementById("refresh-audit-button").addEventListener("click", refreshAuditLogs);
document.getElementById("audit-panel").addEventListener("toggle", (event) => {
  if (event.currentTarget.open) refreshAuditLogs();
});

async function refreshAuditLogs() {
  if (!authToken) return;

  try {
    const response = await apiRequest("/api/audit-logs?limit=50");
    const logs = await response.json();
    document.getElementById("audit-logs").innerHTML = logs.length
      ? logs.map((log) => `
        <li>
          <time>${escapeHtml(new Date(log.timestamp).toLocaleString("hu-HU"))}</time>
          <strong>${escapeHtml(log.actionType)}</strong>
          <span>${escapeHtml(log.entityName)} · ${escapeHtml(log.entityId)}</span>
          ${log.aiProviderUsed ? `<small>${escapeHtml(log.aiProviderUsed)} · ${escapeHtml(log.aiModelUsed || "")}</small>` : ""}
          ${log.detailsJson ? `<code>${escapeHtml(log.detailsJson)}</code>` : ""}
        </li>`).join("")
      : `<li>${escapeHtml(DISCLAIMER)} — még nincs naplózott esemény.</li>`;
  } catch (error) {
    showError(error.message);
  }
}

fetch(`${API_BASE_URL}/api/health`)
  .then((response) => {
    if (!response.ok) throw new Error("Az API nem érhető el.");
    document.getElementById("connection-status").textContent = "API elérhető";
    document.getElementById("connection-status").className = "connection-status online";
  })
  .catch(() => {
    document.getElementById("connection-status").textContent = "API nem érhető el";
    document.getElementById("connection-status").className = "connection-status offline";
  });
