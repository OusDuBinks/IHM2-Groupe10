function filterKanbanByOffer(offreId) {
    document.getElementById("kanban-offre-filter").value = String(offreId);
    switchTab("kanban");
    renderKanban();
}

function renderKanban() {
    const filterId = document.getElementById("kanban-offre-filter").value;
    const filtered = filterId
        ? AppState.candidatures.filter(c => String(c.offreStageId) === String(filterId))
        : AppState.candidatures;

    const board = document.getElementById("kanban-container");
    board.innerHTML = "";

    KANBAN_COLS.forEach(col => {
        const div = document.createElement("div");
        div.className = "kanban-col";
        div.ondragover = e => { e.preventDefault(); div.classList.add("drag-over"); };
        div.ondragleave = () => div.classList.remove("drag-over");
        div.ondrop = async e => {
            e.preventDefault();
            div.classList.remove("drag-over");
            if (AppState.draggedId) await updateStatutById(AppState.draggedId, col);
        };

        const items = filtered.filter(c => c.statutKanban === col);
        div.innerHTML = `<div class="col-header"><span class="col-title">${col}</span><span class="col-count">${items.length}</span></div>`;

        items.forEach(c => {
            const card = document.createElement("div");
            card.className = "cand-card" + (AppState.lastMovedId === c.id ? " moved-anim" : "");
            card.draggable = true;
            card.ondragstart = () => { AppState.draggedId = c.id; };
            card.onclick = () => openDrawer(c);

            const badgesMini = (c.candidatBadges || []).slice(0, 3).map(b => `<span class="badge">${escapeHtml(b)}</span>`).join("");
            card.innerHTML = `
                <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;">
                    <strong>${escapeHtml(c.candidatNom)}</strong>
                    <button type="button" class="icon-btn" title="Ouvrir la messagerie"
                            onclick="event.stopPropagation(); openChatForCandidature(${c.id})">💬</button>
                </div>
                <div style="font-size:0.78rem;color:var(--muted);margin:4px 0 8px;">${escapeHtml(c.offreTitre)}</div>
                <div>${badgesMini}</div>
            `;
            div.appendChild(card);
        });
        board.appendChild(div);
    });
    AppState.lastMovedId = null;
}

function openDrawer(c) {
    AppState.selectedCandidature = c;
    const msg = c.messageAccompagnement || "Aucun message d'accompagnement.";
    const badges = c.candidatBadges || [];

    document.getElementById("drawer-nom").innerText = c.candidatNom;
    document.getElementById("drawer-offre").innerText = c.offreTitre;
    document.getElementById("drawer-summary").innerHTML = `<strong>${escapeHtml(c.candidatNom)}</strong> — Candidature reçue`;
    document.getElementById("drawer-pdf-name").innerText = c.candidatCvFileName || "Aucun CV importé";
    document.getElementById("drawer-pdf-fullname").innerText = (c.candidatNom || "Candidat").toUpperCase();
    document.getElementById("drawer-pdf-subtitle").innerText = `Candidat — ${c.offreTitre}`;
    document.getElementById("drawer-pdf-skills").innerText = badges.length ? badges.join(", ") : "Non renseignées";
    document.getElementById("drawer-pdf-msg").innerText = msg;
    document.getElementById("drawer-msg").innerText = msg;
    document.getElementById("drawer-badges").innerHTML = badges.map(b => `<span class="badge">${escapeHtml(b)}</span>`).join("");

    document.getElementById("drawer-backdrop").style.display = "block";
    document.getElementById("side-drawer").classList.add("open");
}

function closeDrawer() {
    document.getElementById("drawer-backdrop").style.display = "none";
    document.getElementById("side-drawer").classList.remove("open");
}

async function updateStatutById(id, statut) {
    AppState.lastMovedId = id;
    const res = await apiFetch(`/api/candidatures/${id}/statut?nouveauStatut=${encodeURIComponent(statut)}&cvConsulte=true`, {
        method: "PUT"
    });
    if (!res.ok) {
        showToast("Impossible de modifier cette candidature.", true);
        return;
    }
    showToast(`Candidature déplacée vers "${statut}"`);
    await loadAllData();
}

async function moveCandidate(statut) {
    if (!AppState.selectedCandidature) return;
    const id = AppState.selectedCandidature.id;
    closeDrawer();
    setTimeout(() => updateStatutById(id, statut), 220);
}