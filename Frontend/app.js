const API_BASE_URL = "http://localhost:5000";

let authToken = "";

const authSection = document.getElementById("auth-section");
const reviewSection = document.getElementById("review-section");
const resultSection = document.getElementById("result-section");
const errorMessage = document.getElementById("error-message");

function showError(message) {
  errorMessage.textContent = message;
}

function showReviewSection() {
  authSection.classList.add("hidden");
  reviewSection.classList.remove("hidden");
}

document
  .getElementById("register-form")
  .addEventListener("submit", async (event) => {
    event.preventDefault();
    showError("");

    const form = new FormData();
    form.append(
      "email",
      document.getElementById("register-email").value
    );

    form.append(
      "password",
      document.getElementById("register-password").value
    );

    const response = await fetch(
      `${API_BASE_URL}/api/auth/register`,
      {
        method: "POST",
        body: form
      }
    );

    if (!response.ok) {
      const data = await response.json().catch(() => ({}));
      showError(data.error || "A fiók létrehozása sikertelen.");
      return;
    }

    showError("A fiók létrejött. Kérlek, jelentkezz be.");
  });

document
  .getElementById("login-form")
  .addEventListener("submit", async (event) => {
    event.preventDefault();
    showError("");

    const form = new FormData();
    form.append(
      "email",
      document.getElementById("login-email").value
    );

    form.append(
      "password",
      document.getElementById("login-password").value
    );

    const response = await fetch(
      `${API_BASE_URL}/api/auth/login`,
      {
        method: "POST",
        body: form
      }
    );

    if (!response.ok) {
      showError("Hibás e-mail cím vagy jelszó.");
      return;
    }

    const data = await response.json();
    authToken = data.token;

    showReviewSection();
  });

document
  .getElementById("review-form")
  .addEventListener("submit", async (event) => {
    event.preventDefault();
    showError("");

    const fileInput = document.getElementById("file");
    const reviewButton = document.getElementById("review-button");

    if (!fileInput.files.length) {
      showError("Először válassz dokumentumot.");
      return;
    }

    const form = new FormData();
    form.append("file", fileInput.files);[0]
    form.append("rules", document.getElementById("rules").value);
    form.append(
      "entityType",
      document.getElementById("entity-type").value
    );
    form.append(
      "sector",
      document.getElementById("sector").value
    );

    reviewButton.disabled = true;
    reviewButton.textContent = "Dokumentum elemzése folyamatban...";

    try {
      const response = await fetch(
        `${API_BASE_URL}/api/reviews`,
        {
          method: "POST",
          headers: {
            Authorization: `Bearer ${authToken}`
          },
          body: form
        }
      );

      if (!response.ok) {
        const data = await response.json().catch(() => ({}));
        throw new Error(
          data.error || "A dokumentumelemzés sikertelen."
        );
      }

      const review = await response.json();
      renderReview(review);
    } catch (error) {
      showError(error.message);
    } finally {
      reviewButton.disabled = false;
      reviewButton.textContent = "Dokumentum elemzése";
    }
  });

function renderReview(review) {
  resultSection.classList.remove("hidden");

  document.getElementById("summary").textContent =
    review.summary;

  document.getElementById("overall-maturity").textContent =
    review.overallMaturity;

  document.getElementById("overall-risk-level").textContent =
    review.overallRiskLevel;

  document.getElementById("findings").innerHTML = review.findings
    .map(
      (finding) => `
        <div class="finding">
          <strong>
            ${finding.severity.toUpperCase()} — ${finding.title}
          </strong>
          <p>${finding.explanation}</p>
          <p>
            <em>Hely:</em>
            ${finding.location || "Nincs megadva"}
          </p>
          <p>
            <em>Javaslat:</em>
            ${finding.recommendation}
          </p>
        </div>
      `
    )
    .join("");

  document.getElementById("controls").innerHTML = review.controlAssessments
    .map(
      (control) => `
        <div class="finding">
          <strong>
            ${control.controlCode} — ${control.controlTitle}
          </strong>
          <p>
            <em>Státusz:</em>
            ${control.status}
          </p>
          <p>
            <em>Bizonyíték:</em>
            ${control.evidence}
          </p>
          <p>
            <em>Hiányosság:</em>
            ${control.gap}
          </p>
          <p>
            <em>Javaslat:</em>
            ${control.recommendation}
          </p>
        </div>
      `
    )
    .join("");

  document.getElementById("missing-items").innerHTML = review.missingItems
    .map((item) => `<li>${item}</li>`)
    .join("");

  document.getElementById("questions").innerHTML = review.questions
    .map((question) => `<li>${question}</li>`)
    .join("");

  document.getElementById("recommended-actions").innerHTML =
    review.recommendedActions
      .map((action) => `<li>${action}</li>`)
      .join("");
}