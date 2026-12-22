let _unreadChatCount = 0;

function updateChatUnreadBadge() {
    const navChat = document.getElementById("nav-chat");
    if (!navChat) return;

    let badge = document.getElementById("badge-unread-chat");
    if (!badge) {
        badge = document.createElement("span");
        badge.id = "badge-unread-chat";
        badge.style.cssText = "margin-left:auto;background:var(--danger,#dc2626);color:#fff;border-radius:999px;font-size:0.72rem;font-weight:700;padding:2px 7px;min-width:20px;align-items:center;justify-content:center;display:none;";
        navChat.appendChild(badge);
    }

    badge.innerText = _unreadChatCount > 99 ? "99+" : String(_unreadChatCount);
    badge.style.display = _unreadChatCount > 0 ? "inline-flex" : "none";
}

function resetChatUnreadBadge() {
    _unreadChatCount = 0;
    updateChatUnreadBadge();
}

async function loadAllData() {
    if (!AppState.currentUser?.email) return;

    try {
        const emailQuery = encodeURIComponent(AppState.currentUser.email);
        const [resOffres, resCands, resThreads] = await Promise.all([
            apiFetch(`/api/stages?recruteurEmail=${emailQuery}`),
            apiFetch(`/api/candidatures?recruteurEmail=${emailQuery}`),
            apiFetch(`/api/messages/threads?recruteurEmail=${emailQuery}`).catch(() => null)
        ]);

        if (!resOffres.ok || !resCands.ok) {
            showToast("Impossible de synchroniser toutes les données avec le serveur.", true);
            return;
        }

        AppState.offres = await resOffres.json();
        AppState.candidatures = await resCands.json();
        AppState.chatThreads = resThreads && resThreads.ok ? await resThreads.json() : null;

        document.getElementById("kpi-offres").innerText = AppState.offres.length;
        document.getElementById("badge-nb-offres").innerText = AppState.offres.length;
        document.getElementById("badge-nb-cands").innerText = AppState.candidatures.length;
        document.getElementById("kpi-total").innerText = AppState.candidatures.length;
        document.getElementById("kpi-new").innerText = AppState.candidatures.filter(c => c.statutKanban === "Nouvelles").length;
        document.getElementById("kpi-interview").innerText = AppState.candidatures.filter(c => c.statutKanban === "Entretien").length;

        const select = document.getElementById("kanban-offre-filter");
        if (select) {
            const currentVal = select.value;
            select.innerHTML = `<option value="">Toutes mes offres (${AppState.candidatures.length})</option>` +
                AppState.offres.map(o => `<option value="${o.id}">${escapeHtml(o.titre)}</option>`).join("");
            if (currentVal && AppState.offres.some(o => String(o.id) === String(currentVal))) {
                select.value = currentVal;
            }
        }

        if (typeof syncChatOfferFilter === "function") syncChatOfferFilter();
        renderOffres();
        renderKanban();

        if (document.getElementById("tab-chat").style.display !== "none") {
            renderChatContacts();
            loadMessages();
        }
    } catch {
        showToast("Serveur API injoignable. Vérifiez que StageConnect.API est démarré.", true);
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
        resetChatUnreadBadge();
        renderChatContacts();
        loadMessages();
        if (typeof refreshChatThreads === "function") refreshChatThreads();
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
    if (!AppState.currentUser) return;

    const myName = (AppState.currentUser.nomComplet || "").trim().toLowerCase();
    const exp = (msg.expediteur || "").trim().toLowerCase();
    const dest = (msg.destinataire || "").trim().toLowerCase();
    const fromMe = myName && exp === myName;
    const isMyOffer = AppState.offres.some(o => String(o.id) === String(msg.offreStageId));

    if (!isMyOffer && dest !== myName) return;

    const chatVisible = document.getElementById("tab-chat").style.display !== "none";
    const active = AppState.activeChatThread;
    const candActive = (active?.candidatNom || "").trim().toLowerCase();
    const sameThread = !!active &&
        String(msg.offreStageId) === String(active.offreStageId) &&
        (exp === candActive || dest === candActive);

    if (chatVisible && sameThread) {
        loadMessages();
    } else if (!fromMe) {
        _unreadChatCount++;
        updateChatUnreadBadge();
        showToast(`Nouveau message de ${msg.expediteur || "un candidat"}`);
        if (chatVisible && typeof refreshChatThreads === "function") {
            refreshChatThreads();
        }
    }
});

conn.on("MiseAJourEntretien", () => {
    if (!AppState.currentUser) return;
    const chatVisible = document.getElementById("tab-chat").style.display !== "none";
    if (chatVisible && AppState.activeChatThread) {
        loadMessages();
    } else {
        showToast("Réponse à une invitation d'entretien reçue.");
    }
});

conn.on("NouvelleCandidatureRecue", dto => {
    if (AppState.offres.some(o => String(o.id) === String(dto.offreStageId))) {
        showToast("Nouvelle candidature reçue !");
        loadAllData();
    }
});

conn.on("StatutCandidatureChange", () => {
    if (AppState.currentUser) loadAllData();
});

conn.start().catch(() => {});

if (typeof setDefaultDates === "function") setDefaultDates();

const savedUser = localStorage.getItem("stageconnect_user");
if (savedUser) {
    try {
        applyUserSession(JSON.parse(savedUser));
    } catch {
        localStorage.removeItem("stageconnect_user");
    }
}