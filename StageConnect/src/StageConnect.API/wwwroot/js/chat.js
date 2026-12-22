function parseDateToIsoParts(raw) {
    const val = (raw || "").trim();
    const iso = /^(\d{4})-(\d{2})-(\d{2})$/.exec(val);
    if (iso) return { yyyy: iso[1], mm: iso[2], dd: iso[3] };

    const fr = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(val);
    if (fr) {
        const d = parseInt(fr[1], 10);
        const m = parseInt(fr[2], 10);
        const y = parseInt(fr[3], 10);
        const test = new Date(y, m - 1, d);
        if (test.getFullYear() === y && test.getMonth() === m - 1 && test.getDate() === d) {
            return {
                yyyy: String(y),
                mm: String(m).padStart(2, "0"),
                dd: String(d).padStart(2, "0")
            };
        }
    }
    return null;
}

function parseTime24(raw) {
    const val = (raw || "").trim().toLowerCase().replace("h", ":");
    const match = /^(\d{1,2}):(\d{2})$/.exec(val);
    if (!match) return null;
    const hh = parseInt(match[1], 10);
    const min = parseInt(match[2], 10);
    if (hh < 0 || hh > 23 || min < 0 || min > 59) return null;
    return `${String(hh).padStart(2, "0")}:${String(min).padStart(2, "0")}`;
}

function getAllChatThreads() {
    if (Array.isArray(AppState.chatThreads)) {
        return AppState.chatThreads.map(t => ({
            offreStageId: t.offreStageId,
            offreTitre: t.offreTitre || "Offre",
            candidatNom: t.candidatNom || "",
            hasCandidature: t.hasCandidature !== false,
            dernierMessage: t.dernierMessage || "",
            dernierHorodatage: t.dernierHorodatage || null
        }));
    }

    const threads = [];
    const seen = new Set();
    (AppState.candidatures || []).forEach(c => {
        const key = `${c.offreStageId}::${(c.candidatNom || "").toLowerCase()}`;
        if (!seen.has(key)) {
            seen.add(key);
            threads.push({
                offreStageId: c.offreStageId,
                offreTitre: c.offreTitre || "Offre",
                candidatNom: c.candidatNom || "",
                hasCandidature: true,
                dernierMessage: "",
                dernierHorodatage: c.dateEnvoi || null
            });
        }
    });
    return threads;
}

async function refreshChatThreads() {
    if (!AppState.currentUser?.email) return;
    try {
        const emailQuery = encodeURIComponent(AppState.currentUser.email);
        const res = await apiFetch(`/api/messages/threads?recruteurEmail=${emailQuery}`);
        if (!res.ok) return;
        AppState.chatThreads = await res.json();
        if (document.getElementById("tab-chat").style.display !== "none") {
            renderChatContacts();
        }
    } catch {
        // Conserve la liste actuelle en mémoire
    }
}

function openChatForCandidature(candId) {
    const c = AppState.candidatures.find(item => item.id === candId);
    if (!c) return;

    AppState.activeChatThread = {
        offreStageId: c.offreStageId,
        offreTitre: c.offreTitre,
        candidatNom: c.candidatNom
    };

    document.getElementById("chat-offre-filter").value = String(c.offreStageId);
    switchTab("chat");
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

    const allThreads = getAllChatThreads();
    const threads = filterOfferId
        ? allThreads.filter(t => String(t.offreStageId) === String(filterOfferId))
        : allThreads;

    AppState.visibleThreads = threads;
    countEl.innerText = threads.length;

    if (!threads.length) {
        AppState.activeChatThread = null;
        listEl.innerHTML = '<div style="font-size:0.82rem;color:var(--muted);padding:8px;">Aucun candidat pour vos offres.</div>';
        updateChatHeader();
        return;
    }

    if (!AppState.activeChatThread || !threads.some(t =>
        String(t.offreStageId) === String(AppState.activeChatThread.offreStageId) &&
        t.candidatNom.toLowerCase() === (AppState.activeChatThread.candidatNom || "").toLowerCase())) {
        AppState.activeChatThread = threads[0];
    }

    listEl.innerHTML = threads.map((t, idx) => {
        const isActive = String(t.offreStageId) === String(AppState.activeChatThread.offreStageId) &&
            t.candidatNom.toLowerCase() === (AppState.activeChatThread.candidatNom || "").toLowerCase();
        const initials = (t.candidatNom || "?").split(" ").map(p => p[0]).join("").substring(0, 2).toUpperCase();
        const subTag = t.hasCandidature === false
            ? ' <span class="badge" style="font-size:0.65rem;padding:1px 5px;background:#fef3c7;color:#92400e;">Question</span>'
            : "";

        return `
            <div class="contact-item ${isActive ? "active" : ""}" onclick="selectChatThreadByIndex(${idx})">
                <div class="avatar" style="background:${isActive ? "var(--primary)" : "var(--secondary)"};">${escapeHtml(initials)}</div>
                <div style="overflow:hidden;min-width:0;">
                    <div style="font-weight:700;font-size:0.88rem;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${escapeHtml(t.candidatNom)}${subTag}</div>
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

    try {
        const res = await apiFetch(`/api/messages?${params.toString()}`);
        if (!res.ok) {
            box.innerHTML = '<div style="color:var(--danger);text-align:center;margin:auto;">Impossible de charger la conversation.</div>';
            return;
        }
        const msgs = await res.json();

        if (!msgs.length) {
            box.innerHTML = `<div style="color:var(--muted);text-align:center;margin:auto;">Aucun message échangé avec <strong>${escapeHtml(AppState.activeChatThread.candidatNom)}</strong>.</div>`;
            return;
        }

        const candNorm = (AppState.activeChatThread.candidatNom || "").toLowerCase();

        box.innerHTML = msgs.map(m => {
            const isRh = (m.expediteur || "").toLowerCase() !== candNorm;
            const dateFormatted = formatDateTimeFR(m.dateEntretienProposee);
            const safeVisioUrl = sanitizeUrl(m.lienVisio);
            const statutTxt = m.statutEntretien || "En attente de confirmation du candidat";
            const statutLower = statutTxt.toLowerCase();

            let statutStyle = "background:#fef3c7;color:#92400e;";
            if (statutLower.includes("confirmé")) {
                statutStyle = "background:#dcfce7;color:#166534;";
            } else if (statutLower.includes("autre date")) {
                statutStyle = "background:#fee2e2;color:#991b1b;";
            }

            const icsLink = m.id && m.dateEntretienProposee
                ? `<a href="/api/messages/${encodeURIComponent(m.id)}/ics" class="badge" style="background:#e0f2fe;color:#0369a1;text-decoration:none;margin-left:6px;">📅 Ajouter au calendrier (.ics)</a>`
                : "";

            return `
                <div class="msg-bubble ${isRh ? "msg-rh" : "msg-cand"}">
                    <div style="font-size:0.75rem;font-weight:700;opacity:0.8;margin-bottom:4px;">${escapeHtml(m.expediteur)}</div>
                    <div>${escapeHtml(m.contenu)}</div>
                    ${m.estInvitationEntretien ? `
                        <div class="invite-card">
                            <div style="font-weight:700;margin-bottom:4px;">📅 Invitation d'entretien vidéo</div>
                            <div>Créneau : <strong>${escapeHtml(dateFormatted)}</strong></div>
                            ${safeVisioUrl
                                ? `<div style="margin-top:2px;">Lien visio : <a href="${escapeHtml(safeVisioUrl)}" target="_blank" rel="noopener noreferrer" style="color:var(--primary);text-decoration:underline;">${escapeHtml(m.lienVisio)}</a></div>`
                                : (m.lienVisio ? `<div style="color:var(--primary);margin-top:2px;">Lien visio : ${escapeHtml(m.lienVisio)}</div>` : "")}
                            <div style="margin-top:6px;display:flex;flex-wrap:wrap;align-items:center;gap:4px;">
                                <span class="badge" style="${statutStyle}">${escapeHtml(statutTxt)}</span>
                                ${icsLink}
                            </div>
                        </div>` : ""}
                    <div class="msg-time">${formatTime(m.horodatage)}</div>
                </div>`;
        }).join("");
        box.scrollTop = box.scrollHeight;
    } catch {
        box.innerHTML = '<div style="color:var(--danger);text-align:center;margin:auto;">Erreur réseau lors du chargement des messages.</div>';
    }
}

async function sendChatMessage() {
    if (!AppState.activeChatThread || !AppState.currentUser) return;
    const input = document.getElementById("chat-input");
    const text = input.value.trim();
    if (!text) return;

    try {
        const res = await apiFetch("/api/messages", {
            method: "POST",
            body: JSON.stringify({
                offreStageId: AppState.activeChatThread.offreStageId,
                expediteur: AppState.currentUser.nomComplet,
                destinataire: AppState.activeChatThread.candidatNom,
                contenu: text,
                estInvitationEntretien: false
            })
        });

        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "Impossible d'envoyer le message.", true);
            return;
        }

        input.value = "";
        await loadMessages();
    } catch {
        showToast("Erreur réseau lors de l'envoi du message.", true);
    }
}

async function sendMeetingInvite() {
    if (!AppState.activeChatThread || !AppState.currentUser) return;
    const dateVal = document.getElementById("interview-date").value;
    const timeVal = document.getElementById("interview-time").value || "14:00";
    const isVideo = document.getElementById("interview-video").checked;

    const parts = parseDateToIsoParts(dateVal);
    if (!parts) {
        showToast("Date invalide (format attendu : jj/mm/aaaa).", true);
        return;
    }

    const time24 = parseTime24(timeVal);
    if (!time24) {
        showToast("Heure invalide (format 24h attendu : HH:mm).", true);
        return;
    }

    const localDateTimeStr = `${parts.yyyy}-${parts.mm}-${parts.dd}T${time24}:00`;
    const checkDate = new Date(localDateTimeStr);
    if (Number.isNaN(checkDate.getTime()) || checkDate.getTime() < Date.now() - 60000) {
        showToast("Veuillez choisir une date et une heure futures.", true);
        return;
    }

    try {
        const res = await apiFetch("/api/messages", {
            method: "POST",
            body: JSON.stringify({
                offreStageId: AppState.activeChatThread.offreStageId,
                expediteur: AppState.currentUser.nomComplet,
                destinataire: AppState.activeChatThread.candidatNom,
                contenu: isVideo
                    ? "Proposition d'un entretien vidéo avec lien généré automatiquement."
                    : "Proposition d'un créneau d'entretien.",
                estInvitationEntretien: true,
                dateEntretienProposee: localDateTimeStr,
                statutEntretien: "En attente de confirmation du candidat"
            })
        });

        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "Impossible d'envoyer l'invitation.", true);
            return;
        }

        toggleMeetingWidget(false);
        await loadMessages();
    } catch {
        showToast("Erreur réseau lors de l'envoi de l'invitation.", true);
    }
}