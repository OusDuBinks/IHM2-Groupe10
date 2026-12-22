function insertBulletPoint() {
    const area = document.getElementById("offre-description");
    if (!area) return;
    const start = area.selectionStart ?? area.value.length;
    const end = area.selectionEnd ?? area.value.length;
    const before = area.value.slice(0, start);
    const after = area.value.slice(end);
    const prefix = before.length === 0 || before.endsWith("\n") ? "• " : "\n• ";
    area.value = before + prefix + after;
    const pos = start + prefix.length;
    area.selectionStart = area.selectionEnd = pos;
    area.focus();
}

function getOffreStatutBadgeHtml(statut) {
    if (statut === "Brouillon") {
        return '<span class="badge" style="background:#e0f2fe;color:#0369a1;">○ Brouillon</span>';
    }
    if (statut === "Clôturée") {
        return '<span class="badge" style="background:#fee2e2;color:#991b1b;">■ Clôturée</span>';
    }
    return '<span class="badge badge-read">● Active</span>';
}

function renderSelectedBadges() {
    const container = document.getElementById("selected-badges-container");
    container.innerHTML = AppState.selectedBadges.map(b => `
        <span class="badge">
            ${escapeHtml(b)}
            <span style="cursor:pointer;margin-left:4px;" onclick="removeBadge(${escapeHtml(JSON.stringify(b))})">✕</span>
        </span>
    `).join("");
}

function addBadge(badge) {
    const clean = badge.trim();
    if (!clean) return;
    if (!AppState.selectedBadges.some(b => b.toLowerCase() === clean.toLowerCase())) {
        AppState.selectedBadges.push(clean);
        renderSelectedBadges();
    }
    document.getElementById("badge-autocomplete-input").value = "";
    document.getElementById("badge-suggestions").style.display = "none";
}

function removeBadge(badge) {
    AppState.selectedBadges = AppState.selectedBadges.filter(b => b !== badge);
    renderSelectedBadges();
}

function filterBadgeSuggestions() {
    const val = document.getElementById("badge-autocomplete-input").value.trim().toLowerCase();
    const box = document.getElementById("badge-suggestions");
    const selectedLower = new Set(AppState.selectedBadges.map(b => b.toLowerCase()));
    const matches = AVAILABLE_BADGES
        .filter(b => !selectedLower.has(b.toLowerCase()) && (!val || b.toLowerCase().includes(val)))
        .slice(0, 15);

    if (!matches.length) { box.style.display = "none"; return; }
    box.innerHTML = matches.map(m => `
        <div class="autocomplete-item" onclick="addBadge(${escapeHtml(JSON.stringify(m))})">
            <span>${escapeHtml(m)}</span>
            <span style="color:var(--primary);font-weight:700;">+ Ajouter</span>
        </div>
    `).join("");
    box.style.display = "block";
}

function handleBadgeKeydown(e) {
    if (e.key === "Enter" || e.key === ",") {
        e.preventDefault();
        addBadge(e.target.value.replace(/,$/, ""));
    }
}

function renderOffres() {
    const container = document.getElementById("offres-container");
    if (!AppState.offres.length) {
        container.innerHTML = `
            <div class="empty-state">
                <h3>Aucune offre publiée pour le moment</h3>
                <p>Votre espace <strong>${escapeHtml(AppState.currentUser?.entreprise || "recruteur")}</strong> est prêt. Cliquez sur « + Créer une offre » pour publier votre premier stage.</p>
                <button type="button" class="btn btn-primary" onclick="openStepper()">+ Créer ma première offre</button>
            </div>`;
        return;
    }

    container.innerHTML = AppState.offres.map(o => {
        const nbCands = AppState.candidatures.filter(c => c.offreStageId === o.id).length;
        const dateDebutFr = o.dateDebut ? formatDateFR(o.dateDebut) : "";
        const statutAction = o.statut === "Active"
            ? `<button type="button" class="btn btn-ghost" style="padding:6px 10px;font-size:0.78rem;" onclick="changeOffreStatut(${o.id}, 'Clôturée')">Clôturer</button>`
            : `<button type="button" class="btn btn-ghost" style="padding:6px 10px;font-size:0.78rem;color:var(--success);" onclick="changeOffreStatut(${o.id}, 'Active')">${o.statut === "Brouillon" ? "Publier" : "Réactiver"}</button>`;

        return `
            <div class="offre-card" style="${o.statut === "Clôturée" ? "opacity:0.78;" : ""}">
                <div>
                    <div class="offre-header">
                        <div style="display:flex;gap:6px;flex-wrap:wrap;">
                            ${getOffreStatutBadgeHtml(o.statut)}
                            ${o.teletravailAutorise ? '<span class="badge badge-hybrid">Télétravail partiel</span>' : ""}
                        </div>
                        <div style="display:flex;gap:6px;">
                            <button type="button" class="icon-btn" title="Modifier l'offre" onclick="openEditOffre(${o.id})">✏️</button>
                            <button type="button" class="icon-btn" style="background:#fee2e2;color:var(--danger);" title="Supprimer l'offre" onclick="openDeleteOffre(${o.id})">🗑️</button>
                        </div>
                    </div>
                    <div class="offre-title">${escapeHtml(o.titre)}</div>
                    <div style="font-size:0.82rem;color:var(--primary);font-weight:600;margin-bottom:8px;">
                        ${escapeHtml(o.entreprise)} • ${escapeHtml(o.typeContrat)}
                    </div>
                    <div class="offre-meta" style="margin-bottom:10px;">
                        <span>📍 ${escapeHtml(o.localisation)}</span>
                        <span>⏳ ${o.dureeMois} mois</span>
                        <span>💶 <strong>${o.gratification} €/mois</strong></span>
                        ${dateDebutFr ? `<span>📅 Début ${escapeHtml(dateDebutFr)}</span>` : ""}
                    </div>
                    <div class="offre-desc" style="white-space:pre-line;">${escapeHtml(o.description)}</div>
                    <div style="margin-top:10px;">
                        ${(o.badgesCompetences || []).map(b => `<span class="badge">${escapeHtml(b)}</span>`).join("")}
                    </div>
                </div>
                <div class="offre-footer" style="flex-wrap:wrap;gap:8px;">
                    <span style="font-size:0.85rem;font-weight:700;color:var(--slate);">👤 ${nbCands} candidature(s)</span>
                    <div style="display:flex;gap:6px;flex-wrap:wrap;">
                        ${statutAction}
                        <button type="button" class="btn btn-ghost" style="padding:7px 12px;font-size:0.82rem;" onclick="filterKanbanByOffer(${o.id})">
                            Suivi →
                        </button>
                    </div>
                </div>
            </div>
        `;
    }).join("");
}

function openStepper() {
    AppState.editingOffreId = null;
    document.getElementById("offre-titre").value = "";
    document.getElementById("offre-type").value = "Stage de fin d'études";
    document.getElementById("offre-lieu").value = "";
    document.getElementById("offre-description").value = "";
    document.getElementById("offre-duree").value = 6;
    document.getElementById("offre-gratification").value = 1200;
    document.getElementById("offre-teletravail").checked = true;
    const dateInput = document.getElementById("offre-date-debut");
    if (dateInput) {
        dateInput.min = getTodayDateInputValue();
        dateInput.value = getTodayDateInputValue();
    }
    AppState.selectedBadges = ["C#", "MVVM"];

    renderSelectedBadges();
    document.getElementById("stepper-modal").style.display = "flex";
    goStep(1);
}

function openEditOffre(offreId) {
    const offre = AppState.offres.find(o => o.id === offreId);
    if (!offre) return;

    AppState.editingOffreId = offre.id;
    document.getElementById("offre-titre").value = offre.titre || "";
    document.getElementById("offre-type").value = offre.typeContrat || "Stage de fin d'études";
    document.getElementById("offre-lieu").value = offre.localisation || "";
    document.getElementById("offre-description").value = offre.description || "";
    document.getElementById("offre-duree").value = offre.dureeMois || 6;
    document.getElementById("offre-gratification").value = offre.gratification ?? 1200;
    document.getElementById("offre-teletravail").checked = !!offre.teletravailAutorise;
    const dateInput = document.getElementById("offre-date-debut");
    if (dateInput) {
        dateInput.min = "";
        dateInput.value = formatDateInputValue(offre.dateDebut);
    }
    AppState.selectedBadges = [...(offre.badgesCompetences || [])];

    renderSelectedBadges();
    document.getElementById("stepper-modal").style.display = "flex";
    goStep(1);
}

function closeStepper() {
    document.getElementById("stepper-modal").style.display = "none";
    document.getElementById("badge-suggestions").style.display = "none";
}

function goStep(n) {
    const titles = {
        1: "Étape 1 — Informations générales",
        2: "Étape 2 — Missions & Profil",
        3: "Étape 3 — Modalités"
    };
    document.getElementById("step-heading").innerText = titles[n];
    document.getElementById("step-indicator").innerText = `Étape ${n} / 3`;
    [1, 2, 3].forEach(i => {
        document.getElementById("step-" + i).style.display = i === n ? "block" : "none";
        document.getElementById("pill-" + i).classList.toggle("active", i <= n);
    });
}

function openMobilePreview() {
    const titre = document.getElementById("offre-titre").value.trim();
    const typeContrat = document.getElementById("offre-type").value;
    const lieu = document.getElementById("offre-lieu").value.trim();
    const descText = document.getElementById("offre-description").value.trim();
    const duree = document.getElementById("offre-duree").value || 6;
    const gratif = document.getElementById("offre-gratification").value || 1200;
    const dateDebut = document.getElementById("offre-date-debut").value;
    const dateFr = formatDateFR(dateDebut);
    const remote = document.getElementById("offre-teletravail").checked;

    document.getElementById("prev-contrat").innerText = typeContrat;
    document.getElementById("prev-remote").style.display = remote ? "inline-flex" : "none";
    document.getElementById("prev-titre").innerText = titre || "Titre de l'offre";
    document.getElementById("prev-meta").innerText = `📍 ${lieu || "À définir"} • ⏳ ${duree} mois • 💶 ${gratif} €/mois` + (dateFr ? ` • Début ${dateFr}` : "");
    const prevDesc = document.getElementById("prev-desc");
    prevDesc.style.whiteSpace = "pre-line";
    prevDesc.innerText = descText || "Aucune description saisie.";
    document.getElementById("prev-badges").innerHTML = AppState.selectedBadges.map(b => `<span class="badge">${escapeHtml(b)}</span>`).join("");

    document.getElementById("preview-modal").style.display = "flex";
}

function closePreview() {
    document.getElementById("preview-modal").style.display = "none";
}

async function confirmPublishOffre(statut = "Active") {
    const titre = document.getElementById("offre-titre").value.trim();
    if (!titre) {
        showToast("Le titre de l'offre est obligatoire.", true);
        return;
    }

    const dureeMois = parseInt(document.getElementById("offre-duree").value || "6", 10);
    const gratification = parseFloat(document.getElementById("offre-gratification").value || "0");
    const dateDebutRaw = document.getElementById("offre-date-debut").value;

    if (Number.isNaN(dureeMois) || dureeMois <= 0) {
        showToast("La durée du stage doit être supérieure à 0 mois.", true);
        return;
    }
    if (Number.isNaN(gratification) || gratification < 0) {
        showToast("La gratification ne peut pas être négative.", true);
        return;
    }

    const payload = {
        id: AppState.editingOffreId || 0,
        titre,
        typeContrat: document.getElementById("offre-type").value,
        localisation: document.getElementById("offre-lieu").value.trim(),
        description: document.getElementById("offre-description").value.trim(),
        dureeMois,
        gratification,
        dateDebut: dateDebutRaw ? `${dateDebutRaw}T00:00:00Z` : null,
        teletravailAutorise: document.getElementById("offre-teletravail").checked,
        statut,
        badgesCompetences: [...AppState.selectedBadges]
    };

    const isEdit = AppState.editingOffreId !== null;
    const url = isEdit ? `/api/stages/${AppState.editingOffreId}` : "/api/stages";

    try {
        const res = await apiFetch(url, {
            method: isEdit ? "PUT" : "POST",
            body: JSON.stringify(payload)
        });

        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "Erreur lors de l'enregistrement de l'offre.", true);
            return;
        }

        closePreview();
        closeStepper();
        AppState.editingOffreId = null;

        showToast(statut === "Brouillon"
            ? "Offre enregistrée en brouillon."
            : (isEdit ? "Offre mise à jour avec succès !" : "Offre publiée avec succès !"));
        await loadAllData();
        switchTab("offres");
    } catch {
        showToast("Erreur réseau lors de l'enregistrement de l'offre.", true);
    }
}

async function changeOffreStatut(offreId, nouveauStatut) {
    try {
        const res = await apiFetch(`/api/stages/${offreId}/statut?nouveauStatut=${encodeURIComponent(nouveauStatut)}`, {
            method: "PUT"
        });
        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "Impossible de modifier le statut de l'offre.", true);
            return;
        }
        showToast(`Statut mis à jour : ${nouveauStatut}`);
        await loadAllData();
    } catch {
        showToast("Erreur réseau lors de la mise à jour du statut.", true);
    }
}

function openDeleteOffre(offreId) {
    const offre = AppState.offres.find(o => o.id === offreId);
    if (!offre) return;

    AppState.deletingOffreId = offre.id;
    const nbCands = AppState.candidatures.filter(c => c.offreStageId === offre.id).length;

    document.getElementById("delete-offre-title").innerText = offre.titre;
    const warningEl = document.getElementById("delete-offre-warning");
    if (nbCands > 0) {
        warningEl.innerText = `Attention : ${nbCands} candidature(s) seront également supprimée(s).`;
        warningEl.style.display = "block";
    } else {
        warningEl.style.display = "none";
    }

    document.getElementById("delete-offre-modal").style.display = "flex";
}

function closeDeleteModal() {
    AppState.deletingOffreId = null;
    document.getElementById("delete-offre-modal").style.display = "none";
}

async function confirmDeleteOffre() {
    if (!AppState.deletingOffreId) return;

    try {
        const res = await apiFetch(`/api/stages/${AppState.deletingOffreId}`, { method: "DELETE" });
        if (!res.ok) {
            const err = await res.json().catch(() => ({}));
            showToast(err.message || "Erreur lors de la suppression.", true);
            return;
        }

        closeDeleteModal();
        showToast("Offre et candidatures associées supprimées.");
        await loadAllData();
    } catch {
        showToast("Erreur réseau lors de la suppression.", true);
    }
}