const API_BASE_URL = "http://localhost:5000";
const DISCLAIMER =
  "TERVEZET – SZAKÉRTŐI FELÜLVIZSGÁLAT SZÜKSÉGES (AI által támogatott NIS2 előkészítés)";

let authToken = "";
let currentReviewId = "";

const authSection = document.getElementById("auth-section");
const reviewSection = document.getElementById("review-section");
const resultSection = document.getElementById("result-section");
const errorMessage = document.getElementById("error-message");

function showError(message) {
  errorMessage.textContent = message;
  errorMessage.classList.toggle("hidden", !message);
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

document.getElementById("login-tab").addEventListener("click", () => {
  document.getElementById("login-tab").classList.add("active");
  document.getElementById("register-tab").classList.remove("active");
  document.getElementById("login-form").classList.remove("hidden");
  document.getElementById("register-form").classList.add("hidden");
  showError("");
});

document.getElementById("register-tab").addEventListener("click", () => {
  document.getElementById("register-tab").classList.add("active");
  document.getElementById("login-tab").classList.remove("active");
  document.getElementById("register-form").classList.remove("hidden");
  document.getElementById("login-form").classList.add("hidden");
  showError("");
});

document.getElementById("register-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  showError("");

  const form = new FormData();
  form.append("email", document.getElementById("register-email").value);
  form.append("password", document.getElementById("register-password").value);

  try {
    const response = await fetch(`${API_BASE_URL}/api/auth/register`, {
      method: "POST",
      body: form
    });

    if (!response.ok) {
      const data = await response.json().catch(() => ({}));
      throw new Error(data.error || "A fiók létrehozása sikertelen.");
    }

    document.getElementById("login-email").value =
      document.getElementById("register-email").value;
    document.getElementById("login-tab").click();
    showError("A fiók létrejött. Kérlek, jelentkezz be.");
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
    authToken = data.token;
    showReviewSection();
    document.getElementById("connection-status").textContent =
      `Bejelentkezve: ${data.email}`;
    document.getElementById("connection-status").className =
      "connection-status online";
    await refreshAuditLogs();
  } catch (error) {
    showError(error.message);
  }
});

document.getElementById("logout-button").addEventListener("click", () => {
  authToken = "";
  currentReviewId = "";
  resultSection.classList.add("hidden");
  reviewSection.classList.add("hidden");
  authSection.classList.remove("hidden");
  document.getElementById("connection-status").textContent =
    "Bejelentkezés szükséges";
  document.getElementById("connection-status").className =
    "connection-status checking";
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

function renderReview(review) {
  currentReviewId = review.id;
  resultSection.classList.remove("hidden");
  document.getElementById("document-name").textContent = review.fileName || "";
  document.getElementById("summary").textContent = review.summary || "Nincs összefoglaló.";
  document.getElementById("overall-maturity").textContent =
    review.overallMaturity || "Nincs megadva";
  document.getElementById("finding-count").textContent =
    (review.findings || []).length;
  document.getElementById("missing-count").textContent =
    (review.missingItems || []).length;

  const riskBadge = document.getElementById("risk-badge");
  const risk = review.overallRiskLevel || "Nincs megadva";
  riskBadge.textContent = `Kockázat: ${risk}`;
  riskBadge.className = `badge ${String(risk).toLowerCase()}`;

  renderFindings(review.findings || []);
  renderControls(review.controlAssessments || []);
  renderTextList("missing-items", review.missingItems || []);
  renderTextList("questions", review.questions || []);
  renderTextList("recommended-actions", review.recommendedActions || []);
  renderGapItems(review.gapItems || []);
  showError("");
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
        <article class="finding non-black-box ${escapeHtml(finding.severity).toLowerCase()}"
          data-finding-id="${escapeHtml(finding.id)}">
          <div class="finding-title-row">
            <h4><span class="label">Állítás</span><br>${escapeHtml(finding.claim || finding.title)}</h4>
            <div class="badge-stack">
              <span class="non-black-box-badge">Non-Black-Box</span>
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
          <p><span class="label">Szakértői döntés</span><br>${escapeHtml(finding.expertDecision || "Pending")}</p>
          <label for="comment-${escapeHtml(finding.id)}">Szakértői megjegyzés</label>
          <textarea id="comment-${escapeHtml(finding.id)}" class="finding-comment" rows="2"
            maxlength="4000" placeholder="Indoklás vagy megjegyzés">${escapeHtml(finding.expertComment || "")}</textarea>
          <div class="button-row">
            <button type="button" class="approve-button" data-decision="Approved">Jóváhagyás</button>
            <button type="button" class="reject-button" data-decision="Rejected">Elutasítás</button>
          </div>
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
        <span class="type-badge severity-badge">${escapeHtml(gap.aiSuggestedSeverity)}</span>
        <p>${escapeHtml(gap.suggestedAction)}</p>
        <span class="table-subtitle">${escapeHtml(gap.responsibleRole)} · ${escapeHtml(gap.targetDays)} nap</span>
        <p class="table-subtitle">${escapeHtml(gap.aiPriorityReason)}</p>
      </td>
      <td class="gap-review-cell">
        <label for="severity-${escapeHtml(gap.id)}">Végleges súlyosság</label>
        <select id="severity-${escapeHtml(gap.id)}" class="gap-severity">
          ${["", "Low", "Medium", "High", "Critical"].map((severity) => `
            <option value="${severity}" ${(gap.finalExpertSeverity || "") === severity ? "selected" : ""}>
              ${severity ? escapeHtml(severity) : "Válassz…"}
            </option>`).join("")}
        </select>
        <label class="checkbox-label">
          <input class="gap-approved" type="checkbox" ${gap.expertApproved ? "checked" : ""}>
          Szakértő által jóváhagyva
        </label>
        <button type="button" class="save-gap-button ghost-button">Felülvizsgálat mentése</button>
      </td>
    </tr>`).join("");
}

document.getElementById("findings").addEventListener("click", async (event) => {
  const button = event.target.closest("[data-decision]");
  if (!button) return;

  const card = button.closest("[data-finding-id]");
  const comment = card.querySelector(".finding-comment").value;
  button.disabled = true;

  try {
    await apiRequest(`/api/findings/${encodeURIComponent(card.dataset.findingId)}/decision`, {
      method: "PATCH",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ decision: button.dataset.decision, comment })
    });
    await loadReview(currentReviewId);
    await refreshAuditLogs();
  } catch (error) {
    showError(error.message);
    button.disabled = false;
  }
});

document.getElementById("generate-gaps-button").addEventListener("click", async (event) => {
  if (!currentReviewId) return;
  const button = event.currentTarget;
  button.disabled = true;
  button.textContent = "Terv készítése folyamatban…";

  try {
    await apiRequest(`/api/reviews/${encodeURIComponent(currentReviewId)}/generate-gaps`, {
      method: "POST"
    });
    await loadReview(currentReviewId);
    await refreshAuditLogs();
  } catch (error) {
    showError(error.message);
  } finally {
    button.disabled = false;
    button.textContent = "Hiányosságok és Intézkedési terv generálása";
  }
});

document.getElementById("gap-items").addEventListener("click", async (event) => {
  const button = event.target.closest(".save-gap-button");
  if (!button) return;

  const row = button.closest("[data-gap-id]");
  const finalExpertSeverity = row.querySelector(".gap-severity").value || null;
  const expertApproved = row.querySelector(".gap-approved").checked;
  button.disabled = true;

  try {
    await apiRequest(`/api/gaps/${encodeURIComponent(row.dataset.gapId)}/review`, {
      method: "PATCH",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ finalExpertSeverity, expertApproved })
    });
    await loadReview(currentReviewId);
    await refreshAuditLogs();
  } catch (error) {
    showError(error.message);
    button.disabled = false;
  }
});

async function loadReview(reviewId) {
  const response = await apiRequest(`/api/reviews/${encodeURIComponent(reviewId)}`);
  renderReview(await response.json());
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
          ${log.detailsJson ? `<code>${escapeHtml(log.detailsJson)}</code>` : ""}
        </li>`).join("")
      : `<li>${escapeHtml(DISCLAIMER)} — még nincs naplózott esemény.</li>`;
  } catch (error) {
    showError(error.message);
  }
}

fetch(`${API_BASE_URL}/api/auth/me`)
  .then(() => {
    document.getElementById("connection-status").textContent = "API elérhető";
    document.getElementById("connection-status").className = "connection-status online";
  })
  .catch(() => {
    document.getElementById("connection-status").textContent = "API nem érhető el";
    document.getElementById("connection-status").className = "connection-status offline";
  });
