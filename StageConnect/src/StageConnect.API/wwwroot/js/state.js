const KANBAN_COLS = ["Nouvelles", "En revue", "Entretien", "Refusées", "Acceptées"];
const AVAILABLE_BADGES = ["C#", "MVVM", ".NET MAUI", "ASP.NET Core", "XAML", "SQL", "SignalR", "Git", "TypeScript", "Docker"];
const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

const AppState = {
    currentUser: null,
    offres: [],
    candidatures: [],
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

function showToast(msg, isError = false) {
    const t = document.getElementById("toast");
    t.innerText = msg;
    t.style.borderLeftColor = isError ? "var(--danger)" : "var(--success)";
    t.style.display = "block";
    setTimeout(() => { t.style.display = "none"; }, 3200);
}

function formatTime(isoString) {
    if (!isoString) return "";
    return new Date(isoString).toLocaleTimeString("fr-FR", { hour: "2-digit", minute: "2-digit" });
}

function setDefaultDates() {
    const tomorrow = new Date(Date.now() + 86400000);
    const yyyy = tomorrow.getFullYear();
    const mm = String(tomorrow.getMonth() + 1).padStart(2, "0");
    const dd = String(tomorrow.getDate()).padStart(2, "0");
    document.getElementById("interview-date").value = `${yyyy}-${mm}-${dd}`;
    document.getElementById("offre-date-debut").value = `${yyyy}-${mm}-${dd}`;
}