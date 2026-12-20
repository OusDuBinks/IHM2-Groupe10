function openChatForCandidature(candId) {
    const c = AppState.candidatures.find(item => item.id === candId);
    if (!c) return;

    AppState.activeChatThread = {
        offreStageId: c.offreStageId,
        offreTitre: c.offreTitre,
        candidatNom: c.candidatNom
    };

    switchTab("chat");
    document.getElementById("chat-offre-filter").value = String(c.offreStageId);
    renderChatContacts();
    loadMessages();
}

function syncChatOfferFilter() {
    const chatSelect = document.getElementById("chat-offre-filter");
    const prev = chatSelect.value;
    chatSelect.innerHTML = '<option value="">Toutes mes offres</option>' +
        AppState.offres.map(o => `<option value="${o.id}">${escapeHtml(o.titre)}</option>`).join("");
    if (prev && AppState.offres.some(o => String(o.id) === String(prev))) {
        chatSelect.value = prev;
    }
}

function onChatOfferFilterChange() {
    const selectedOfferId = document.getElementById("chat-offre-filter").value;
    if (AppState.activeChatThread && selectedOfferId && String(AppState.activeChatThread.offreStageId) !== String(selectedOfferId)) {
        AppState.activeChatThread = null;
    }
    renderChatContacts();
    loadMessages();
}

function renderChatContacts() {
    const listEl = document.getElementById("chat-contacts-list");
    const countEl = document.getElementById("chat-contacts-count");
    const filterOfferId = document.getElementById("chat-offre-filter").value;

    const visibleCands = filterOfferId
        ? AppState.candidatures.filter(c => String(c.offreStageId) === String(filterOfferId))
        : AppState.candidatures;

    const threads = [];
    const seen = new Set();
    visibleCands.forEach(c => {
        const key = `${c.offreStageId}::${c.candidatNom}`;
        if (!seen.has(key)) {
            seen.add(key);
            threads.push({
                offreStageId: c.offreStageId,
                offreTitre: c.offreTitre,
                candidatNom: c.candidatNom
            });
        }
    });

    AppState.visibleThreads = threads;
    countEl.innerText = threads.length;

    if (!threads.length) {
        AppState.activeChatThread = null;
        listEl.innerHTML = '<div style="font-size:0.82rem;color:var(--muted);padding:8px;">Aucun candidat pour vos offres.</div>';
        updateChatHeader();
        return;
    }

    if (!AppState.activeChatThread || !threads.some(t =>
        t.offreStageId === AppState.activeChatThread.offreStageId &&
        t.candidatNom === AppState.activeChatThread.candidatNom)) {
        AppState.activeChatThread = threads[0];
    }

    listEl.innerHTML = threads.map((t, idx) => {
        const isActive = t.offreStageId === AppState.activeChatThread.offreStageId &&
            t.candidatNom === AppState.activeChatThread.candidatNom;
        const initials = t.candidatNom.split(" ").map(p => p[0]).join("").substring(0, 2).toUpperCase();

        return `
            <div class="contact-item ${isActive ? "active" : ""}" onclick="selectChatThreadByIndex(${idx})">
                <div class="avatar" style="background:${isActive ? "var(--primary)" : "var(--secondary)"};">${escapeHtml(initials)}</div>
                <div style="overflow:hidden;">
                    <div style="font-weight:700;font-size:0.88rem;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${escapeHtml(t.candidatNom)}</div>
                    <div style="font-size:0.74rem;color:var(--slate);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${escapeHtml(t.offreTitre)}</div>
                </div>
            </div>
        `;
    }).join("");

    updateChatHeader();
}

function selectChatThreadByIndex(index) {
    const thread = AppState.visibleThreads[index];
    if (!thread) return;
    AppState.activeChatThread = thread;
    toggleMeetingWidget(false);
    renderChatContacts();
    loadMessages();
}

function updateChatHeader() {
    const nameEl = document.getElementById("chat-active-name");
    const offerEl = document.getElementById("chat-active-offer");
    const badgeEl = document.getElementById("chat-status-badge");
    const inputEl = document.getElementById("chat-input");
    const sendBtn = document.getElementById("btn-send-chat");
    const meetBtn = document.getElementById("btn-open-meeting");

    if (!AppState.activeChatThread) {
        nameEl.innerText = "Aucune conversation sélectionnée";
        offerEl.innerText = "";
        badgeEl.style.display = "none";
        inputEl.disabled = true;
        sendBtn.disabled = true;
        meetBtn.disabled = true;
        return;
    }

    nameEl.innerText = AppState.activeChatThread.candidatNom;
    offerEl.innerText = `Offre : ${AppState.activeChatThread.offreTitre}`;
    badgeEl.style.display = "inline-flex";
    inputEl.disabled = false;
    inputEl.placeholder = `Écrire un message à ${AppState.activeChatThread.candidatNom}...`;
    sendBtn.disabled = false;
    meetBtn.disabled = false;
}

function toggleMeetingWidget(forceState) {
    const widget = document.getElementById("meeting-widget");
    const show = typeof forceState === "boolean" ? forceState : widget.style.display !== "block";
    widget.style.display = show ? "block" : "none";
}

async function loadMessages() {
    const box = document.getElementById("chat-messages");
    if (!AppState.activeChatThread || !AppState.currentUser) {
        box.innerHTML = '<div style="color:var(--muted);text-align:center;margin:auto;">Sélectionnez un candidat à gauche pour afficher la conversation.</div>';
        return;
    }

    const params = new URLSearchParams({
        offreId: String(AppState.activeChatThread.offreStageId),
        contact: AppState.activeChatThread.candidatNom,
        recruteurEmail: AppState.currentUser.email
    });

    const res = await apiFetch(`/api/messages?${params.toString()}`);
    const msgs = await res.json();

    if (!msgs.length) {
        box.innerHTML = `<div style="color:var(--muted);text-align:center;margin:auto;">Aucun message échangé avec <strong>${escapeHtml(AppState.activeChatThread.candidatNom)}</strong>.</div>`;
        return;
    }

    box.innerHTML = msgs.map(m => {
        const isRh = m.expediteur !== AppState.activeChatThread.candidatNom;
        const dateFormatted = m.dateEntretienProposee
            ? new Date(m.dateEntretienProposee).toLocaleString("fr-FR", { dateStyle: "short", timeStyle: "short" })
            : "";

        return `
            <div class="msg-bubble ${isRh ? "msg-rh" : "msg-cand"}">
                <div style="font-size:0.75rem;font-weight:700;opacity:0.8;margin-bottom:4px;">${escapeHtml(m.expediteur)}</div>
                <div>${escapeHtml(m.contenu)}</div>
                ${m.estInvitationEntretien ? `
                    <div class="invite-card">
                        <div style="font-weight:700;margin-bottom:4px;">📅 Invitation d'entretien vidéo</div>
                        <div>Créneau : <strong>${escapeHtml(dateFormatted)}</strong></div>
                        ${m.lienVisio ? `<div style="color:var(--primary);margin-top:2px;">Lien visio : ${escapeHtml(m.lienVisio)}</div>` : ""}
                        <div style="margin-top:6px;">
                            <span class="badge" style="background:#fef3c7;color:#92400e;">${escapeHtml(m.statutEntretien || "En attente de confirmation du candidat")}</span>
                        </div>
                    </div>` : ""}
                <div class="msg-time">${formatTime(m.horodatage)}</div>
            </div>`;
    }).join("");
    box.scrollTop = box.scrollHeight;
}

async function sendChatMessage() {
    if (!AppState.activeChatThread || !AppState.currentUser) return;
    const input = document.getElementById("chat-input");
    const text = input.value.trim();
    if (!text) return;

    await apiFetch("/api/messages", {
        method: "POST",
        body: JSON.stringify({
            offreStageId: AppState.activeChatThread.offreStageId,
            expediteur: AppState.currentUser.nomComplet,
            destinataire: AppState.activeChatThread.candidatNom,
            contenu: text,
            estInvitationEntretien: false
        })
    });

    input.value = "";
    await loadMessages();
}

async function sendMeetingInvite() {
    if (!AppState.activeChatThread || !AppState.currentUser) return;
    const dateVal = document.getElementById("interview-date").value;
    const timeVal = document.getElementById("interview-time").value || "14:00";
    const isVideo = document.getElementById("interview-video").checked;
    const combinedDate = dateVal ? new Date(`${dateVal}T${timeVal}:00`) : new Date(Date.now() + 86400000);

    await apiFetch("/api/messages", {
        method: "POST",
        body: JSON.stringify({
            offreStageId: AppState.activeChatThread.offreStageId,
            expediteur: AppState.currentUser.nomComplet,
            destinataire: AppState.activeChatThread.candidatNom,
            contenu: isVideo
                ? "Proposition d'un entretien vidéo avec lien généré automatiquement."
                : "Proposition d'un créneau d'entretien.",
            estInvitationEntretien: true,
            dateEntretienProposee: combinedDate.toISOString(),
            statutEntretien: "En attente de confirmation du candidat"
        })
    });

    toggleMeetingWidget(false);
    await loadMessages();
}