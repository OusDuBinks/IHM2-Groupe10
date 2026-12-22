function switchAuthMode(mode) {
    document.getElementById("auth-error").style.display = "none";
    document.getElementById("login-form").style.display = mode === "login" ? "block" : "none";
    document.getElementById("register-form").style.display = mode === "register" ? "block" : "none";
    document.getElementById("tab-btn-login").classList.toggle("active", mode === "login");
    document.getElementById("tab-btn-register").classList.toggle("active", mode === "register");
}

function showAuthError(msg) {
    const el = document.getElementById("auth-error");
    el.innerText = msg;
    el.style.display = "block";
}

function togglePwd(inputId, btn) {
    const input = document.getElementById(inputId);
    const isHidden = input.type === "password";
    input.type = isHidden ? "text" : "password";
    btn.innerText = isHidden ? "🙈" : "👁️";
}

function setFieldError(inputId, show, customMsg) {
    const input = document.getElementById(inputId);
    const err = document.getElementById("err-" + inputId);
    if (!input || !err) return;
    if (customMsg) err.innerText = customMsg;
    input.classList.toggle("input-invalid", show);
    err.style.display = show ? "block" : "none";
}

function clearFieldError(inputId) {
    setFieldError(inputId, false);
}

function updateRuleState(ruleId, isValid, label) {
    const el = document.getElementById(ruleId);
    el.classList.toggle("valid", isValid);
    el.innerHTML = `<span>${isValid ? "✓" : "○"}</span> ${label}`;
}

function checkPasswordStrength() {
    const pwd = document.getElementById("reg-password").value;
    const checks = {
        len: pwd.length >= 8,
        upper: /[A-Z]/.test(pwd),
        lower: /[a-z]/.test(pwd),
        num: /[0-9]/.test(pwd),
        spec: /[^a-zA-Z0-9]/.test(pwd)
    };

    updateRuleState("rule-len", checks.len, "8 caractères min.");
    updateRuleState("rule-upper", checks.upper, "1 majuscule (A-Z)");
    updateRuleState("rule-lower", checks.lower, "1 minuscule (a-z)");
    updateRuleState("rule-num", checks.num, "1 chiffre (0-9)");
    updateRuleState("rule-spec", checks.spec, "1 caractère spécial (!, #, $, ?, ...)");

    const allValid = Object.values(checks).every(Boolean);
    document.getElementById("reg-password").classList.toggle("input-valid", allValid);
    if (allValid) clearFieldError("reg-password");
    if (document.getElementById("reg-password-confirm").value) checkPasswordMatch();
    return allValid;
}

function checkPasswordMatch() {
    const pwd = document.getElementById("reg-password").value;
    const confirm = document.getElementById("reg-password-confirm").value;
    const mismatch = confirm.length > 0 && pwd !== confirm;
    setFieldError("reg-password-confirm", mismatch);
    return !mismatch && confirm.length > 0;
}

function resetRecruiterWorkspace() {
    AppState.offres = [];
    AppState.candidatures = [];
    AppState.chatThreads = null;
    AppState.activeChatThread = null;
    AppState.visibleThreads = [];
    AppState.selectedCandidature = null;
    AppState.editingOffreId = null;
    AppState.deletingOffreId = null;

    if (typeof resetChatUnreadBadge === "function") resetChatUnreadBadge();

    document.getElementById("kanban-offre-filter").value = "";
    document.getElementById("chat-offre-filter").value = "";
    document.getElementById("offres-container").innerHTML = "";
    document.getElementById("kanban-container").innerHTML = "";
    document.getElementById("chat-contacts-list").innerHTML = "";
    document.getElementById("chat-messages").innerHTML = "";
    ["kpi-offres", "kpi-total", "kpi-new", "kpi-interview", "badge-nb-offres", "badge-nb-cands"]
        .forEach(id => { document.getElementById(id).innerText = "0"; });
}

function applyUserSession(user) {
    localStorage.removeItem("stageconnect_user");
    resetRecruiterWorkspace();
    AppState.currentUser = user;

    const initials = (user.nomComplet || "RH").split(" ").map(p => p[0]).join("").substring(0, 2).toUpperCase();
    document.getElementById("user-avatar").innerText = initials || "RH";
    document.getElementById("user-name").innerText = user.nomComplet;
    document.getElementById("user-company").innerText = `${user.entreprise || "Entreprise"} • Fiche validée`;

    document.getElementById("auth-overlay").style.display = "none";
    switchTab("offres");
    if (typeof loadReferentielCompetences === "function") loadReferentielCompetences();
    if (typeof startRealtimeConnection === "function") startRealtimeConnection();
    loadAllData();
}

async function checkExistingSession() {
    localStorage.removeItem("stageconnect_user");
    try {
        const res = await fetch("/api/auth/me", { credentials: "same-origin" });
        if (!res.ok) return;
        const user = await res.json();
        if (user && user.role === "Recruteur") {
            applyUserSession(user);
        }
    } catch {
        // API non joignable : laisse l'écran de connexion affiché
    }
}

async function handleLogin(e) {
    e.preventDefault();
    document.getElementById("auth-error").style.display = "none";

    const email = document.getElementById("login-email").value.trim();
    const password = document.getElementById("login-password").value;
    let hasError = false;

    if (!email || !EMAIL_REGEX.test(email)) {
        setFieldError("login-email", true, !email ? "L'adresse e-mail est obligatoire." : "Format d'adresse e-mail invalide.");
        hasError = true;
    } else clearFieldError("login-email");

    if (!password) {
        setFieldError("login-password", true, "Veuillez saisir votre mot de passe.");
        hasError = true;
    } else clearFieldError("login-password");

    if (hasError) return;

    try {
        const res = await fetch("/api/auth/login", {
            method: "POST",
            credentials: "same-origin",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ email, motDePasse: password })
        });
        const data = await res.json().catch(() => ({}));
        if (!res.ok) return showAuthError(data.message || `Erreur de connexion (${res.status}).`);

        if (data.role && data.role !== "Recruteur") {
            await fetch("/api/auth/logout", { method: "POST", credentials: "same-origin" });
            return showAuthError("Ce portail est réservé aux comptes recruteurs.");
        }

        applyUserSession(data);
        showToast(`Bienvenue ${data.nomComplet} !`);
    } catch {
        showAuthError("Serveur API injoignable. Vérifiez que StageConnect.API est démarré.");
    }
}

async function handleRegister(e) {
    e.preventDefault();
    document.getElementById("auth-error").style.display = "none";

    const nom = document.getElementById("reg-nom").value.trim();
    const entreprise = document.getElementById("reg-entreprise").value.trim();
    const email = document.getElementById("reg-email").value.trim();
    const password = document.getElementById("reg-password").value;
    const confirm = document.getElementById("reg-password-confirm").value;

    let firstInvalid = null;
    if (!nom) { setFieldError("reg-nom", true); firstInvalid ??= "reg-nom"; } else clearFieldError("reg-nom");
    if (!entreprise) { setFieldError("reg-entreprise", true); firstInvalid ??= "reg-entreprise"; } else clearFieldError("reg-entreprise");
    if (!email || !EMAIL_REGEX.test(email)) {
        setFieldError("reg-email", true, !email ? "L'adresse e-mail est obligatoire." : "Format invalide (attendu : exemple@domaine.fr).");
        firstInvalid ??= "reg-email";
    } else clearFieldError("reg-email");
    if (!checkPasswordStrength()) { setFieldError("reg-password", true); firstInvalid ??= "reg-password"; }
    if (!confirm || password !== confirm) {
        setFieldError("reg-password-confirm", true, !confirm ? "Veuillez confirmer votre mot de passe." : "Les deux mots de passe ne correspondent pas.");
        firstInvalid ??= "reg-password-confirm";
    } else clearFieldError("reg-password-confirm");

    if (firstInvalid) { document.getElementById(firstInvalid).focus(); return; }

    try {
        const res = await fetch("/api/auth/register", {
            method: "POST",
            credentials: "same-origin",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                nomComplet: nom,
                entreprise,
                email,
                motDePasse: password,
                role: "Recruteur"
            })
        });
        const data = await res.json().catch(() => ({}));
        if (!res.ok) return showAuthError(data.message || `Erreur lors de l'inscription (${res.status}).`);

        applyUserSession(data);
        showToast("Compte créé ! Publiez votre première offre.");
    } catch {
        showAuthError("Serveur API injoignable. Vérifiez que StageConnect.API est démarré.");
    }
}

function demoQuickLogin() {
    const form = document.getElementById("login-form");
    if (form) form.requestSubmit();
}

function forceSessionExpired() {
    AppState.currentUser = null;
    if (typeof stopRealtimeConnection === "function") stopRealtimeConnection();
    resetRecruiterWorkspace();
    document.getElementById("auth-overlay").style.display = "flex";
    showAuthError("Votre session a expiré. Veuillez vous reconnecter.");
}

async function logout() {
    try {
        await fetch("/api/auth/logout", { method: "POST", credentials: "same-origin" });
    } catch {
        // Ignore si l'API est arrêtée
    }
    if (typeof stopRealtimeConnection === "function") stopRealtimeConnection();
    AppState.currentUser = null;
    resetRecruiterWorkspace();
    document.getElementById("auth-overlay").style.display = "flex";
}