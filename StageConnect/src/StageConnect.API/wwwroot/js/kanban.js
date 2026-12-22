let _cvRequestId = 0;

function filterKanbanByOffer(offreId) {
    document.getElementById("kanban-offre-filter").value = String(offreId);
    switchTab("kanban");
    renderKanban();
}

function getMatchBadgeHtml(score) {
    if (typeof score !== "number") return "";
    let style = "background:#f1f5f9;color:#475569;";
    if (score >= 75) style = "background:#dcfce7;color:#166534;";
    else if (score >= 40) style = "background:#fef3c7;color:#92400e;";
    return `<span class="badge" style="${style}" title="Compatibilité compétences CV / offre">${score}% match</span>`;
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

        const items = filtered
            .filter(c => c.statutKanban === col)
            .sort((a, b) => {
                const sa = typeof a.scoreMatching === "number" ? a.scoreMatching : -1;
                const sb = typeof b.scoreMatching === "number" ? b.scoreMatching : -1;
                if (sb !== sa) return sb - sa;
                return new Date(b.dateEnvoi || 0) - new Date(a.dateEnvoi || 0);
            });

        div.innerHTML = `<div class="col-header"><span class="col-title">${col}</span><span class="col-count">${items.length}</span></div>`;

        items.forEach(c => {
            const card = document.createElement("div");
            card.className = "cand-card" + (AppState.lastMovedId === c.id ? " moved-anim" : "");
            card.draggable = true;
            card.ondragstart = () => { AppState.draggedId = c.id; };
            card.onclick = () => openDrawer(c);

            const badgesMini = (c.candidatBadges || []).slice(0, 3).map(b => `<span class="badge">${escapeHtml(b)}</span>`).join("");
            const metaBadges = [
                getMatchBadgeHtml(c.scoreMatching),
                c.cvConsulte ? '<span class="badge badge-read">CV consulté</span>' : "",
                c.cvDisponible ? '<span class="badge" style="background:#e0f2fe;color:#0369a1;">PDF</span>' : ""
            ].filter(Boolean).join("");

            card.innerHTML = `
                <div style="display:flex;justify-content:space-between;align-items:center;gap:6px;">
                    <strong>${escapeHtml(c.candidatNom)}</strong>
                    <button type="button" class="icon-btn" title="Ouvrir la messagerie"
                            onclick="event.stopPropagation(); openChatForCandidature(${c.id})">💬</button>
                </div>
                <div style="font-size:0.78rem;color:var(--muted);margin:4px 0 6px;">${escapeHtml(c.offreTitre)}</div>
                ${metaBadges ? `<div style="display:flex;gap:4px;flex-wrap:wrap;margin-bottom:6px;">${metaBadges}</div>` : ""}
                <div>${badgesMini}</div>
            `;
            div.appendChild(card);
        });
        board.appendChild(div);
    });
    AppState.lastMovedId = null;
}

function ensureAcceptButton(currentStatut) {
    let acceptBtn = document.getElementById("btn-drawer-accept");
    if (!acceptBtn) {
        const refBtn = document.querySelector('#side-drawer button[onclick*="Entretien"]')
            || document.querySelector('#side-drawer button[onclick*="En revue"]')
            || document.querySelector('#side-drawer button[onclick*="moveCandidate"]');
        if (!refBtn || !refBtn.parentElement) return;

        acceptBtn = document.createElement("button");
        acceptBtn.type = "button";
        acceptBtn.id = "btn-drawer-accept";
        acceptBtn.className = "btn";
        acceptBtn.style.cssText = "background:var(--success,#16a34a);color:#fff;margin-left:8px;";
        acceptBtn.onclick = () => moveCandidate("Acceptées");
        refBtn.parentElement.appendChild(acceptBtn);
    }

    const isAccepted = currentStatut === "Acceptées";
    acceptBtn.disabled = isAccepted;
    acceptBtn.style.opacity = isAccepted ? "0.55" : "1";
    acceptBtn.innerText = isAccepted ? "Déjà acceptée" : "Accepter";
}

function resetCvViewer(fileName) {
    const frame = document.getElementById("cv-pdf-frame");
    const fallback = document.getElementById("cv-pdf-fallback");
    const actions = document.getElementById("cv-toolbar-actions");
    const nameEl = document.getElementById("drawer-pdf-name");
    const footer = document.getElementById("cv-footer-note");

    if (nameEl) nameEl.innerText = fileName || "Aucun CV importé";
    if (frame) {
        frame.src = "about:blank";
        frame.style.display = "none";
    }
    if (actions) actions.style.display = "none";
    if (fallback) fallback.style.display = "block";
    if (footer) footer.innerText = "Consultation directe dans le navigateur — aucun téléchargement local requis";
}

async function afficherCvCandidat(candidatId, fileName) {
    const reqId = ++_cvRequestId;
    const frame = document.getElementById("cv-pdf-frame");
    const fallback = document.getElementById("cv-pdf-fallback");
    const actions = document.getElementById("cv-toolbar-actions");
    const openLink = document.getElementById("cv-open-link");
    const dlLink = document.getElementById("cv-download-link");
    const footer = document.getElementById("cv-footer-note");

    resetCvViewer(fileName);

    if (!frame || !fallback || !actions) {
        console.warn("Visionneuse PDF : IDs manquants dans _Modals.cshtml (#cv-pdf-frame, #cv-pdf-fallback, #cv-toolbar-actions).");
        if (footer) {
            footer.innerText = "HTML du tiroir à mettre à jour (IDs cv-pdf-frame / cv-pdf-fallback / cv-toolbar-actions manquants).";
        }
        return;
    }

    if (!candidatId) {
        if (footer) footer.innerText = "Aucun identifiant candidat associé à cette candidature.";
        return;
    }

    if (footer) footer.innerText = "Vérification du fichier PDF...";
    const rawUrl = `/api/profil/${encodeURIComponent(candidatId)}/cv/file`;

    try {
        const res = await apiFetch(rawUrl, { method: "HEAD", cache: "no-store" });
        if (reqId !== _cvRequestId) return;

        const contentType = (res.headers.get("content-type") || "").toLowerCase();
        if (!res.ok || (contentType && !contentType.includes("pdf"))) {
            throw new Error("PDF non déposé");
        }

        const stamp = Date.now();
        frame.src = `${rawUrl}?t=${stamp}#toolbar=1&navpanes=0&view=FitH`;
        if (openLink) openLink.href = `${rawUrl}?t=${stamp}`;
        if (dlLink) dlLink.href = `${rawUrl}?download=1&t=${stamp}`;

        frame.style.display = "block";
        actions.style.display = "flex";
        fallback.style.display = "none";
        if (footer) footer.innerText = "PDF réel chargé depuis le serveur StageConnect";
    } catch {
        if (reqId !== _cvRequestId) return;
        resetCvViewer(fileName);
        if (footer) footer.innerText = "Aucun fichier PDF réel déposé — fiche de synthèse affichée";
    }
}

function openDrawer(c) {
    AppState.selectedCandidature = c;
    const msg = c.messageAccompagnement || "Aucun message d'accompagnement.";
    const badges = c.candidatBadges || [];
    const dateFr = formatDateFR(c.dateEnvoi);
    const matchHtml = getMatchBadgeHtml(c.scoreMatching);

    document.getElementById("drawer-nom").innerText = c.candidatNom;
    document.getElementById("drawer-offre").innerText = c.offreTitre;
    document.getElementById("drawer-summary").innerHTML =
        `<strong>${escapeHtml(c.candidatNom)}</strong> — Candidature reçue${dateFr ? ` le ${escapeHtml(dateFr)}` : ""}${matchHtml ? ` ${matchHtml}` : ""}`;
    document.getElementById("drawer-pdf-name").innerText = c.candidatCvFileName || "Aucun CV importé";
    document.getElementById("drawer-pdf-fullname").innerText = (c.candidatNom || "Candidat").toUpperCase();
    document.getElementById("drawer-pdf-subtitle").innerText = `Candidat — ${c.offreTitre}`;
    document.getElementById("drawer-pdf-skills").innerText = badges.length ? badges.join(", ") : "Non renseignées";
    document.getElementById("drawer-pdf-msg").innerText = msg;
    document.getElementById("drawer-msg").innerText = msg;
    document.getElementById("drawer-badges").innerHTML = badges.map(b => `<span class="badge">${escapeHtml(b)}</span>`).join("");

    ensureAcceptButton(c.statutKanban);

    document.getElementById("drawer-backdrop").style.display = "block";
    document.getElementById("side-drawer").classList.add("open");

    afficherCvCandidat(c.candidatId, c.candidatCvFileName);
}

function closeDrawer() {
    _cvRequestId++;
    resetCvViewer("");
    document.getElementById("drawer-backdrop").style.display = "none";
    document.getElementById("side-drawer").classList.remove("open");
}

async function updateStatutById(id, statut) {
    AppState.lastMovedId = id;
    try {
        const res = await apiFetch(`/api/candidatures/${id}/statut?nouveauStatut=${encodeURIComponent(statut)}&cvConsulte=true`, {
            method: "PUT"
        });
        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "Impossible de modifier cette candidature.", true);
            return;
        }
        showToast(`Candidature déplacée vers "${statut}"`);
        await loadAllData();
    } catch {
        showToast("Erreur réseau lors de la mise à jour du statut.", true);
    }
}

async function moveCandidate(statut) {
    if (!AppState.selectedCandidature) return;
    const id = AppState.selectedCandidature.id;
    closeDrawer();
    setTimeout(() => updateStatutById(id, statut), 220);
}