async function loadAllData() {
    if (!AppState.currentUser?.email) return;

    const emailQuery = encodeURIComponent(AppState.currentUser.email);
    const [resOffres, resCands] = await Promise.all([
        apiFetch(`/api/stages?recruteurEmail=${emailQuery}`),
        apiFetch(`/api/candidatures?recruteurEmail=${emailQuery}`)
    ]);

    AppState.offres = resOffres.ok ? await resOffres.json() : [];
    AppState.candidatures = resCands.ok ? await resCands.json() : [];

    document.getElementById("kpi-offres").innerText = AppState.offres.length;
    document.getElementById("badge-nb-offres").innerText = AppState.offres.length;
    document.getElementById("badge-nb-cands").innerText = AppState.candidatures.length;
    document.getElementById("kpi-total").innerText = AppState.candidatures.length;
    document.getElementById("kpi-new").innerText = AppState.candidatures.filter(c => c.statutKanban === "Nouvelles").length;
    document.getElementById("kpi-interview").innerText = AppState.candidatures.filter(c => c.statutKanban === "Entretien").length;

    const select = document.getElementById("kanban-offre-filter");
    const currentVal = select.value;
    select.innerHTML = `<option value="">Toutes mes offres (${AppState.candidatures.length})</option>` +
        AppState.offres.map(o => `<option value="${o.id}">${escapeHtml(o.titre)}</option>`).join("");
    if (currentVal && AppState.offres.some(o => String(o.id) === String(currentVal))) {
        select.value = currentVal;
    }

    syncChatOfferFilter();
    renderOffres();
    renderKanban();

    if (document.getElementById("tab-chat").style.display !== "none") {
        renderChatContacts();
        loadMessages();
    }
}

function switchTab(tab) {
    document.getElementById("tab-offres").style.display = tab === "offres" ? "block" : "none";
    document.getElementById("tab-kanban").style.display = tab === "kanban" ? "block" : "none";
    document.getElementById("tab-chat").style.display = tab === "chat" ? "block" : "none";

    ["offres", "kanban", "chat"].forEach(t =>
        document.getElementById("nav-" + t).classList.toggle("active", t === tab));

    const titles = {
        offres: ["Mes Offres de Stage", "Gérez vos offres actives et suivez les candidatures reçues"],
        kanban: ["Suivi des offres", "Examinez les candidatures et faites évoluer leur statut dans le pipeline"],
        chat: ["Messagerie", "Échangez avec les candidats et planifiez vos entretiens"]
    };
    document.getElementById("page-title").innerText = titles[tab][0];
    document.getElementById("page-subtitle").innerText = titles[tab][1];

    if (tab === "chat") {
        renderChatContacts();
        loadMessages();
    }
}

document.addEventListener("click", e => {
    if (!e.target.closest(".autocomplete-wrap")) {
        const box = document.getElementById("badge-suggestions");
        if (box) box.style.display = "none";
    }
});

const conn = new signalR.HubConnectionBuilder().withUrl("/chathub").withAutomaticReconnect().build();
conn.on("RecevoirMessage", msg => {
    if (!AppState.currentUser || !AppState.activeChatThread) return;
    if (msg.offreStageId === AppState.activeChatThread.offreStageId) loadMessages();
});
conn.on("MiseAJourEntretien", () => {
    if (AppState.currentUser && AppState.activeChatThread) loadMessages();
});
conn.on("NouvelleCandidatureRecue", dto => {
    if (AppState.offres.some(o => o.id === dto.offreStageId)) {
        showToast("Nouvelle candidature reçue !");
        loadAllData();
    }
});
conn.start().catch(() => {});

setDefaultDates();

const savedUser = localStorage.getItem("stageconnect_user");
if (savedUser) {
    try {
        applyUserSession(JSON.parse(savedUser));
    } catch {
        localStorage.removeItem("stageconnect_user");
    }
}