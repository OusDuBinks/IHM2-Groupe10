const KANBAN_COLS = ["Nouvelles", "En revue", "Entretien", "Refusées", "Acceptées"];
let AVAILABLE_BADGES = ["C#", "MVVM", ".NET MAUI", "ASP.NET Core", "XAML", "SQL", "SignalR", "Git", "TypeScript", "Docker"];
const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
let _toastTimer = null;

const AppState = {
    currentUser: null,
    offres: [],
    candidatures: [],
    chatThreads: null,
    selectedBadges: ["C#", "MVVM"],
    selectedCandidature: null,
    draggedId: null,
    lastMovedId: null,
    editingOffreId: null,
    deletingOffreId: null,
    activeChatThread: null,
    visibleThreads: []
};

function apiFetch(url, options = {}) {
    const headers = { ...(options.headers || {}) };
    if (AppState.currentUser?.email) {
        headers["X-Recruteur-Email"] = AppState.currentUser.email;
    }
    if (options.body && !headers["Content-Type"]) {
        headers["Content-Type"] = "application/json";
    }
    return fetch(url, { ...options, headers });
}

function escapeHtml(value) {
    return String(value ?? "")
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
}

function sanitizeUrl(url) {
    const raw = String(url || "").trim();
    if (!raw) return "";
    try {
        const parsed = new URL(raw, window.location.origin);
        if (parsed.protocol === "https:" || parsed.protocol === "http:") {
            return parsed.href;
        }
    } catch {
        return "";
    }
    return "";
}

function showToast(msg, isError = false) {
    const t = document.getElementById("toast");
    if (!t) return;
    t.innerText = msg;
    t.style.borderLeftColor = isError ? "var(--danger)" : "var(--success)";
    t.style.display = "block";
    if (_toastTimer) clearTimeout(_toastTimer);
    _toastTimer = setTimeout(() => {
        t.style.display = "none";
        _toastTimer = null;
    }, 3200);
}

function formatTime(isoString) {
    if (!isoString) return "";
    const d = new Date(isoString);
    if (Number.isNaN(d.getTime())) return "";
    return d.toLocaleTimeString("fr-FR", {
        hour: "2-digit",
        minute: "2-digit",
        hour12: false
    });
}

function formatDateFR(value) {
    if (!value) return "";
    const str = String(value).trim();
    const frMatch = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(str);
    if (frMatch) {
        return `${frMatch[1].padStart(2, "0")}/${frMatch[2].padStart(2, "0")}/${frMatch[3]}`;
    }
    const isoDateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(str);
    if (isoDateOnly) {
        return `${isoDateOnly[3]}/${isoDateOnly[2]}/${isoDateOnly[1]}`;
    }
    const d = new Date(str);
    if (Number.isNaN(d.getTime())) return str;
    const dd = String(d.getDate()).padStart(2, "0");
    const mm = String(d.getMonth() + 1).padStart(2, "0");
    const yyyy = d.getFullYear();
    return `${dd}/${mm}/${yyyy}`;
}

function formatDateTimeFR(isoString) {
    if (!isoString) return "";
    const d = new Date(isoString);
    if (Number.isNaN(d.getTime())) return "";
    const dd = String(d.getDate()).padStart(2, "0");
    const mm = String(d.getMonth() + 1).padStart(2, "0");
    const yyyy = d.getFullYear();
    const hh = String(d.getHours()).padStart(2, "0");
    const min = String(d.getMinutes()).padStart(2, "0");
    return `${dd}/${mm}/${yyyy} à ${hh}:${min}`;
}

function setDefaultDates() {
    const tomorrow = new Date(Date.now() + 86400000);
    const yyyy = tomorrow.getFullYear();
    const mm = String(tomorrow.getMonth() + 1).padStart(2, "0");
    const dd = String(tomorrow.getDate()).padStart(2, "0");

    const interviewDate = document.getElementById("interview-date");
    if (interviewDate) {
        interviewDate.value = interviewDate.type === "date"
            ? `${yyyy}-${mm}-${dd}`
            : `${dd}/${mm}/${yyyy}`;
    }

    const interviewTime = document.getElementById("interview-time");
    if (interviewTime && !interviewTime.value) {
        interviewTime.value = "14:00";
    }

    const offreDate = document.getElementById("offre-date-debut");
    if (offreDate) {
        offreDate.value = offreDate.type === "date"
            ? `${yyyy}-${mm}-${dd}`
            : `${dd}/${mm}/${yyyy}`;
    }
}

async function loadReferentielCompetences() {
    try {
        const res = await fetch("/api/referentiel/competences");
        if (!res.ok) return;
        const list = await res.json();
        if (Array.isArray(list) && list.length > 0) {
            AVAILABLE_BADGES = list;
        }
    } catch {
        // Conserve la liste locale par défaut si l'endpoint n'est pas joignable
    }
}