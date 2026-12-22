let _unreadChatCount = 0;

function updateChatUnreadBadge() {
    const badge = document.getElementById("badge-unread-chat");
    if (!badge) return;
    badge.innerText = _unreadChatCount > 99 ? "99+" : String(_unreadChatCount);
    badge.style.display = _unreadChatCount > 0 ? "inline-flex" : "none";
}

function resetChatUnreadBadge() {
    _unreadChatCount = 0;
    updateChatUnreadBadge();
}

async function loadUnreadCount() {
    if (!AppState.currentUser) return;
    try {
        const res = await apiFetch("/api/messages/unread-count");
        if (!res.ok) return;
        const data = await res.json();
        _unreadChatCount = Number(data.total || 0);
        updateChatUnreadBadge();
    } catch {
        // Ignore temporairement
    }
}

async function loadAllData() {
    if (!AppState.currentUser) return;

    try {
        const [resOffres, resCands, resThreads] = await Promise.all([
            apiFetch("/api/stages?inclureInactives=true"),
            apiFetch("/api/candidatures"),
            apiFetch("/api/messages/threads").catch(() => null)
        ]);

        if (!resOffres.ok || !resCands.ok) {
            if (resOffres.status !== 401 && resCands.status !== 401) {
                showToast("Impossible de synchroniser toutes les données avec le serveur.", true);
            }
            return;
        }

        AppState.offres = await resOffres.json();
        AppState.candidatures = await resCands.json();
        AppState.chatThreads = resThreads && resThreads.ok ? await resThreads.json() : null;

        const nbActives = AppState.offres.filter(o => o.statut === "Active").length;
        document.getElementById("kpi-offres").innerText = nbActives;
        document.getElementById("badge-nb-offres").innerText = AppState.offres.length;
        document.getElementById("badge-nb-cands").innerText = AppState.candidatures.length;
        document.getElementById("kpi-total").innerText = AppState.candidatures.length;
        document.getElementById("kpi-new").innerText = AppState.candidatures.filter(c => c.statutKanban === "Nouvelles").length;
        document.getElementById("kpi-interview").innerText = AppState.candidatures.filter(c => c.statutKanban === "Entretien").length;

        const select = document.getElementById("kanban-offre-filter");
        if (select) {
            const currentVal = select.value;
            select.innerHTML = `<option value="">Toutes mes offres (${AppState.candidatures.length})</option>` +
                AppState.offres.map(o => `<option value="${o.id}">${escapeHtml(o.titre)}${o.statut !== "Active" ? ` (${escapeHtml(o.statut)})` : ""}</option>`).join("");
            if (currentVal && AppState.offres.some(o => String(o.id) === String(currentVal))) {
                select.value = currentVal;
            }
        }

        if (typeof syncChatOfferFilter === "function") syncChatOfferFilter();
        renderOffres();
        renderKanban();
        await loadUnreadCount();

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
        offres: ["Mes Offres de Stage", "Gérez vos offres actives, brouillons et clôturées"],
        kanban: ["Suivi des offres", "Examinez les candidatures et faites évoluer leur statut dans le pipeline"],
        chat: ["Messagerie", "Échangez avec les candidats et planifiez vos entretiens"]
    };
    document.getElementById("page-title").innerText = titles[tab][0];
    document.getElementById("page-subtitle").innerText = titles[tab][1];

    if (tab === "chat") {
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

const conn = new signalR.HubConnectionBuilder()
    .withUrl("/chathub")
    .withAutomaticReconnect()
    .build();

conn.on("RecevoirMessage", async msg => {
    if (!AppState.currentUser) return;

    const myName = (AppState.currentUser.nomComplet || "").trim().toLowerCase();
    const exp = (msg.expediteur || "").trim().toLowerCase();
    const dest = (msg.destinataire || "").trim().toLowerCase();
    const fromMe = myName && exp === myName;

    const chatVisible = document.getElementById("tab-chat").style.display !== "none";
    const active = AppState.activeChatThread;
    const candActive = (active?.candidatNom || "").trim().toLowerCase();
    const sameThread = !!active &&
        String(msg.offreStageId) === String(active.offreStageId) &&
        (exp === candActive || dest === candActive);

    if (chatVisible && sameThread) {
        await loadMessages();
        if (!fromMe && typeof refreshChatThreads === "function") {
            await refreshChatThreads();
        }
    } else if (!fromMe) {
        showToast(`Nouveau message de ${msg.expediteur || "un candidat"}`);
        await loadUnreadCount();
        if (typeof refreshChatThreads === "function") {
            await refreshChatThreads();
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

conn.on("NouvelleCandidatureRecue", () => {
    if (!AppState.currentUser) return;
    showToast("Nouvelle candidature reçue !");
    loadAllData();
});

conn.on("StatutCandidatureChange", () => {
    if (AppState.currentUser) loadAllData();
});

async function startRealtimeConnection() {
    if (conn.state === signalR.HubConnectionState.Disconnected) {
        try {
            await conn.start();
        } catch {
            // Reconnexion automatique / au rechargement
        }
    }
}

async function stopRealtimeConnection() {
    if (conn.state !== signalR.HubConnectionState.Disconnected) {
        try {
            await conn.stop();
        } catch {
            // Ignore
        }
    }
}

if (typeof setDefaultDates === "function") setDefaultDates();
checkExistingSession();