using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Auth;
using StageConnect.API.Controllers;
using StageConnect.API.Data;
using StageConnect.API.Models;
using StageConnect.Shared.Dtos;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddDbContext<AppDbContext>(opt => opt.UseSqlite("Data Source=stageconnect.db"));
builder.Services.AddCors(opt => opt.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddSingleton<TokenService>();
builder.Services
    .AddAuthentication(TokenService.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, StageConnectAuthHandler>(TokenService.SchemeName, null);
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    if (!db.Utilisateurs.Any())
    {
        db.Utilisateurs.AddRange(
            new Utilisateur
            {
                NomComplet = "Valérie Perrin",
                Email = "valerie.perrin@soprasteria.com",
                MotDePasseHash = AuthController.HashPassword("Demo1234!"),
                Role = "Recruteur",
                Entreprise = "Sopra Steria",
                FicheEntrepriseValidee = true
            },
            new Utilisateur
            {
                NomComplet = "Marc Lefèvre",
                Email = "marc.lefevre@capgemini.com",
                MotDePasseHash = AuthController.HashPassword("Demo1234!"),
                Role = "Recruteur",
                Entreprise = "Capgemini",
                FicheEntrepriseValidee = true
            },
            new Utilisateur
            {
                NomComplet = "Claire Moreau",
                Email = "claire.moreau@st.com",
                MotDePasseHash = AuthController.HashPassword("Demo1234!"),
                Role = "Recruteur",
                Entreprise = "STMicroelectronics",
                FicheEntrepriseValidee = true
            },
            new Utilisateur
            {
                NomComplet = "Sophie Laurent",
                Email = "sophie.laurent@se.com",
                MotDePasseHash = AuthController.HashPassword("Demo1234!"),
                Role = "Recruteur",
                Entreprise = "Schneider Electric",
                FicheEntrepriseValidee = true
            },
            new Utilisateur
            {
                NomComplet = "Thomas Dubois",
                Email = "thomas.dubois@etu.univ-grenoble-alpes.fr",
                MotDePasseHash = AuthController.HashPassword("Stage2026!"),
                Role = "Etudiant",
                Entreprise = "UGA"
            },
            new Utilisateur
            {
                NomComplet = "Sarah Benali",
                Email = "sarah.benali@etu.univ-grenoble-alpes.fr",
                MotDePasseHash = AuthController.HashPassword("Grenoble38!"),
                Role = "Etudiant",
                Entreprise = "UGA"
            }
        );
        db.SaveChanges();
    }

    if (!db.Candidats.Any())
    {
        db.Candidats.AddRange(
            new Candidat
            {
                NomComplet = "Thomas Dubois",
                EmailUniversitaire = "thomas.dubois@etu.univ-grenoble-alpes.fr",
                Diplome = "Master Informatique",
                Etablissement = "UGA",
                CvPdfFileName = "thomas_dubois_cv.pdf",
                TauxCompletion = 100,
                BadgesTechniquesCsv = "C#,SQL,.NET MAUI,Figma"
            },
            new Candidat
            {
                NomComplet = "Sarah Benali",
                EmailUniversitaire = "sarah.benali@etu.univ-grenoble-alpes.fr",
                Diplome = "Master 2 MIAGE",
                Etablissement = "UGA",
                CvPdfFileName = "sarah_benali_cv.pdf",
                TauxCompletion = 100,
                BadgesTechniquesCsv = "React,C#,Azure,SQL"
            }
        );
        db.SaveChanges();
    }

    if (!db.OffresStages.Any())
    {
        db.OffresStages.AddRange(
            new OffreStage
            {
                Titre = "Stage Développeur .NET MAUI",
                Entreprise = "Sopra Steria",
                RecruteurEmail = "valerie.perrin@soprasteria.com",
                Localisation = "Grenoble (38)",
                Description = "Conception et développement d'une application mobile .NET MAUI connectée à ASP.NET Core.",
                DureeMois = 6,
                Gratification = 1250,
                TeletravailAutorise = true,
                Statut = "Active",
                BadgesCsv = "C#,MVVM,.NET MAUI,ASP.NET Core"
            },
            new OffreStage
            {
                Titre = "Stage Ingénieur Cloud & API .NET",
                Entreprise = "Capgemini",
                RecruteurEmail = "marc.lefevre@capgemini.com",
                Localisation = "Meylan (38)",
                Description = "Développement de microservices REST en C# .NET et déploiement continu sur Azure.",
                DureeMois = 6,
                Gratification = 1300,
                TeletravailAutorise = true,
                Statut = "Active",
                BadgesCsv = "C#,ASP.NET Core,Azure,Docker"
            },
            new OffreStage
            {
                Titre = "Stage Développeur Logiciel Industriel",
                Entreprise = "STMicroelectronics",
                RecruteurEmail = "claire.moreau@st.com",
                Localisation = "Crolles (38)",
                Description = "Création d'outils de visualisation temps réel pour les lignes de production semi-conducteurs.",
                DureeMois = 5,
                Gratification = 1350,
                TeletravailAutorise = false,
                Statut = "Active",
                BadgesCsv = "C#,SQL,WPF,Git"
            },
            new OffreStage
            {
                Titre = "Stage Analyste UX / Développeur Front",
                Entreprise = "Schneider Electric",
                RecruteurEmail = "sophie.laurent@se.com",
                Localisation = "Grenoble (38)",
                Description = "Prototypage Figma et intégration d'interfaces web accessibles pour la gestion énergétique.",
                DureeMois = 4,
                Gratification = 1150,
                TeletravailAutorise = true,
                Statut = "Active",
                BadgesCsv = "Figma,UX/UI,HTML/CSS,Blazor"
            }
        );
        db.SaveChanges();
    }

    if (!db.Candidatures.Any())
    {
        var offreSopra = db.OffresStages.FirstOrDefault(o => o.Entreprise == "Sopra Steria");
        var thomas = db.Candidats.FirstOrDefault(c => c.EmailUniversitaire.StartsWith("thomas.dubois"));
        if (offreSopra != null && thomas != null)
        {
            db.Candidatures.Add(new Candidature
            {
                OffreStageId = offreSopra.Id,
                CandidatId = thomas.Id,
                MessageAccompagnement = "Très motivé par .NET MAUI et l'ergonomie IHM.",
                StatutKanban = "Nouvelles"
            });
            db.SaveChanges();
        }
    }

    if (!db.Messages.Any())
    {
        var idSopra = db.OffresStages.FirstOrDefault(o => o.Entreprise == "Sopra Steria")?.Id;
        var idCapgemini = db.OffresStages.FirstOrDefault(o => o.Entreprise == "Capgemini")?.Id;
        var idSt = db.OffresStages.FirstOrDefault(o => o.Entreprise == "STMicroelectronics")?.Id;

        db.Messages.AddRange(
            new Message
            {
                OffreStageId = idSopra,
                Expediteur = "Valérie Perrin",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour Thomas, votre profil .NET MAUI a retenu notre attention. Êtes-vous disponible pour une visio ?",
                EstLu = false,
                EstInvitationEntretien = true,
                DateEntretienProposee = DateTime.SpecifyKind(DateTime.UtcNow.AddDays(1).Date.AddHours(13), DateTimeKind.Utc),
                LienVisio = "https://meet.stageconnect.fr/entretien-sopra01"
            },
            new Message
            {
                OffreStageId = idCapgemini,
                Expediteur = "Marc Lefèvre",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour Thomas, nous aimerions échanger avec vous au sujet du stage Cloud & API .NET.",
                EstLu = false,
                EstInvitationEntretien = true,
                DateEntretienProposee = DateTime.SpecifyKind(DateTime.UtcNow.AddDays(2).Date.AddHours(9), DateTimeKind.Utc),
                LienVisio = "https://meet.stageconnect.fr/entretien-cap01"
            },
            new Message
            {
                OffreStageId = idSt,
                Expediteur = "Claire Moreau",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour, votre parcours à l'UGA correspond bien à nos besoins sur le site de Crolles.",
                EstLu = false,
                EstInvitationEntretien = false
            }
        );
        db.SaveChanges();
    }
}

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseStaticFiles();
app.UseRouting();
app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapRazorPages();
app.MapHub<ChatHub>("/chathub");

static DateTime AsUtc(DateTime dt) =>
    dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };

static LoginResponseDto MapCandidatToDto(Candidat c) => new()
{
    EtudiantId = c.Id,
    NomComplet = c.NomComplet,
    Email = c.EmailUniversitaire,
    Role = "Etudiant",
    Diplome = c.Diplome,
    Etablissement = c.Etablissement,
    Formation = $"{c.Diplome} — {c.Etablissement}",
    CvPdfFileName = c.CvPdfFileName,
    TauxCompletion = c.TauxCompletion,
    BadgesTechniques = (c.BadgesTechniquesCsv ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToList()
};

// Conservé pour le ChatViewModel mobile — désormais protégé par authentification
app.MapGet("/api/chat/messages", async (string? utilisateur, ClaimsPrincipal userPrincipal, AppDbContext db) =>
{
    var query = db.Messages.AsQueryable();

    if (userPrincipal.IsEtudiant())
    {
        var myName = userPrincipal.GetFullName();
        if (!string.IsNullOrWhiteSpace(utilisateur) &&
            !utilisateur.Trim().Equals(myName, StringComparison.OrdinalIgnoreCase))
        {
            return Results.Forbid();
        }

        var myNameLower = myName.ToLowerInvariant();
        query = query.Where(m =>
            m.Expediteur.ToLower() == myNameLower ||
            m.Destinataire.ToLower() == myNameLower);
    }
    else if (userPrincipal.IsRecruteur())
    {
        var myEmail = userPrincipal.GetEmail();
        var mesOffreIds = await db.OffresStages
            .Where(o => o.RecruteurEmail.ToLower() == myEmail)
            .Select(o => o.Id)
            .ToListAsync();

        query = query.Where(m => m.OffreStageId.HasValue && mesOffreIds.Contains(m.OffreStageId.Value));

        if (!string.IsNullOrWhiteSpace(utilisateur))
        {
            var userLower = utilisateur.Trim().ToLowerInvariant();
            query = query.Where(m =>
                m.Expediteur.ToLower() == userLower ||
                m.Destinataire.ToLower() == userLower);
        }
    }
    else
    {
        return Results.Forbid();
    }

    var msgs = await query.OrderBy(m => m.Horodatage).ToListAsync();
    var list = msgs.Select(m => new MessageDto
    {
        Id = m.Id,
        OffreStageId = m.OffreStageId,
        Expediteur = m.Expediteur,
        Destinataire = m.Destinataire,
        Contenu = m.Contenu,
        Horodatage = AsUtc(m.Horodatage),
        EstLu = m.EstLu,
        EstInvitationEntretien = m.EstInvitationEntretien,
        DateEntretienProposee = m.DateEntretienProposee.HasValue ? AsUtc(m.DateEntretienProposee.Value) : null,
        LienVisio = m.LienVisio,
        StatutEntretien = m.StatutEntretien
    }).ToList();

    return Results.Ok(list);
}).RequireAuthorization();

app.MapPut("/api/profil/{id:int}/cv", async (int id, string fileName, ClaimsPrincipal userPrincipal, AppDbContext db) =>
{
    if (!userPrincipal.IsEtudiant() || userPrincipal.GetEtudiantId() != id)
        return Results.Forbid();

    if (string.IsNullOrWhiteSpace(fileName))
        return Results.BadRequest(new { message = "Le nom de fichier est obligatoire." });

    var candidat = await db.Candidats.FindAsync(id);
    if (candidat is null) return Results.NotFound();

    candidat.CvPdfFileName = Path.GetFileName(fileName.Trim());
    candidat.TauxCompletion = 100;
    await db.SaveChangesAsync();

    return Results.Ok(MapCandidatToDto(candidat));
}).RequireAuthorization();

app.MapPut("/api/profil/{id:int}", async (
    int id,
    UpdateProfileRequestDto req,
    ClaimsPrincipal userPrincipal,
    HttpContext httpContext,
    TokenService tokens,
    AppDbContext db) =>
{
    if (!userPrincipal.IsEtudiant() || userPrincipal.GetEtudiantId() != id)
        return Results.Forbid();

    var candidat = await db.Candidats.FindAsync(id);
    if (candidat is null)
        return Results.NotFound("Profil étudiant introuvable.");

    var nouveauNom = req.NomComplet?.Trim() ?? string.Empty;
    var nouvelEmail = req.Email?.Trim().ToLowerInvariant() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(nouveauNom) || string.IsNullOrWhiteSpace(nouvelEmail) || !nouvelEmail.Contains('@'))
        return Results.BadRequest("Le nom complet et une adresse e-mail valide sont obligatoires.");

    var emailPrisCandidat = await db.Candidats.AnyAsync(c =>
        c.Id != id && c.EmailUniversitaire.ToLower() == nouvelEmail);
    if (emailPrisCandidat)
        return Results.Conflict("Cette adresse e-mail est déjà utilisée par un autre compte.");

    var ancienEmail = candidat.EmailUniversitaire.ToLowerInvariant();
    var ancienNom = candidat.NomComplet.Trim();
    var user = await db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == ancienEmail);

    if (user != null)
    {
        var emailPrisUser = await db.Utilisateurs.AnyAsync(u =>
            u.Id != user.Id && u.Email.ToLower() == nouvelEmail);
        if (emailPrisUser)
            return Results.Conflict("Cette adresse e-mail est déjà utilisée par un autre compte.");

        user.NomComplet = nouveauNom;
        user.Email = nouvelEmail;
    }

    candidat.NomComplet = nouveauNom;
    candidat.EmailUniversitaire = nouvelEmail;
    candidat.Diplome = string.IsNullOrWhiteSpace(req.Diplome) ? candidat.Diplome : req.Diplome.Trim();
    candidat.Etablissement = string.IsNullOrWhiteSpace(req.Etablissement) ? candidat.Etablissement : req.Etablissement.Trim();

    var badgesPropres = (req.BadgesTechniques ?? new List<string>())
        .Where(b => !string.IsNullOrWhiteSpace(b))
        .Select(b => b.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    candidat.BadgesTechniquesCsv = string.Join(",", badgesPropres);

    var score = 40;
    if (!string.IsNullOrWhiteSpace(candidat.Diplome) && !string.IsNullOrWhiteSpace(candidat.Etablissement)) score += 20;
    if (badgesPropres.Count > 0) score += 20;
    if (!string.IsNullOrWhiteSpace(candidat.CvPdfFileName) && candidat.CvPdfFileName != "Aucun CV importé") score += 20;
    candidat.TauxCompletion = score;

    if (!string.IsNullOrWhiteSpace(ancienNom) && !ancienNom.Equals(nouveauNom, StringComparison.Ordinal))
    {
        var ancienNomLower = ancienNom.ToLowerInvariant();
        var messagesLies = await db.Messages
            .Where(m => m.Expediteur.ToLower() == ancienNomLower ||
                        m.Destinataire.ToLower() == ancienNomLower)
            .ToListAsync();

        foreach (var msg in messagesLies)
        {
            if (msg.Expediteur.Equals(ancienNom, StringComparison.OrdinalIgnoreCase))
                msg.Expediteur = nouveauNom;
            if (msg.Destinataire.Equals(ancienNom, StringComparison.OrdinalIgnoreCase))
                msg.Destinataire = nouveauNom;
        }
    }

    await db.SaveChangesAsync();
    var dto = MapCandidatToDto(candidat);
    // Rafraîchit le cookie de session (web) et le jeton Bearer (mobile)
    if (user != null)
    {
        var refreshedToken = tokens.CreateToken(user, candidat);
        TokenService.AppendAuthCookie(httpContext.Response, httpContext.Request, refreshedToken);
        dto.Token = refreshedToken;
    }

    return Results.Ok(dto);
}).RequireAuthorization();

app.Run();

[Authorize]
public class ChatHub : Hub
{
    public static string UserGroup(string email) =>
        $"user:{email.Trim().ToLowerInvariant()}";

    public override async Task OnConnectedAsync()
    {
        var email = Context.User?.GetEmail();
        if (!string.IsNullOrWhiteSpace(email))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(email));
        }
        await base.OnConnectedAsync();
    }
}