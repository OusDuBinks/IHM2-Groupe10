using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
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
                Expediteur = "Valérie Perrin (RH - Sopra Steria)",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour Thomas, votre profil .NET MAUI a retenu notre attention. Êtes-vous disponible pour une visio ?",
                EstInvitationEntretien = true,
                DateEntretienProposee = DateTime.UtcNow.AddDays(1).Date.AddHours(14)
            },
            new Message
            {
                OffreStageId = idCapgemini,
                Expediteur = "Marc Lefèvre (Tech Lead - Capgemini)",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour Thomas, nous aimerions échanger avec vous au sujet du stage Cloud & API .NET.",
                EstInvitationEntretien = true,
                DateEntretienProposee = DateTime.UtcNow.AddDays(2).Date.AddHours(10)
            },
            new Message
            {
                OffreStageId = idSt,
                Expediteur = "Claire Moreau (Talent - STMicroelectronics)",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour, votre parcours à l'UGA correspond bien à nos besoins sur le site de Crolles.",
                EstInvitationEntretien = false
            }
        );
        db.SaveChanges();
    }
}

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseStaticFiles();
app.UseRouting();
app.MapControllers();
app.MapRazorPages();
app.MapHub<ChatHub>("/chathub");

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
    BadgesTechniques = c.BadgesTechniquesCsv
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToList()
};

// Conservé pour le ChatViewModel mobile
app.MapGet("/api/chat/messages", async (string? utilisateur, AppDbContext db) =>
{
    var query = db.Messages.AsQueryable();

    if (!string.IsNullOrWhiteSpace(utilisateur))
    {
        var userLower = utilisateur.Trim().ToLower();
        query = query.Where(m =>
            m.Expediteur.ToLower() == userLower ||
            m.Destinataire.ToLower() == userLower);
    }

    var list = await query
        .OrderBy(m => m.Horodatage)
        .Select(m => new MessageDto
        {
            Id = m.Id,
            OffreStageId = m.OffreStageId,
            Expediteur = m.Expediteur,
            Destinataire = m.Destinataire,
            Contenu = m.Contenu,
            Horodatage = m.Horodatage,
            EstInvitationEntretien = m.EstInvitationEntretien,
            DateEntretienProposee = m.DateEntretienProposee,
            StatutEntretien = m.StatutEntretien
        })
        .ToListAsync();

    return Results.Ok(list);
});

app.MapPut("/api/profil/{id:int}/cv", async (int id, string fileName, AppDbContext db) =>
{
    var candidat = await db.Candidats.FindAsync(id);
    if (candidat is null) return Results.NotFound();

    candidat.CvPdfFileName = fileName;
    candidat.TauxCompletion = 100;
    await db.SaveChangesAsync();

    return Results.Ok(MapCandidatToDto(candidat));
});

app.MapPut("/api/profil/{id:int}", async (int id, UpdateProfileRequestDto req, AppDbContext db) =>
{
    var candidat = await db.Candidats.FindAsync(id);
    if (candidat is null)
        return Results.NotFound("Profil étudiant introuvable.");

    var nouveauNom = req.NomComplet?.Trim() ?? string.Empty;
    var nouvelEmail = req.Email?.Trim().ToLower() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(nouveauNom) || string.IsNullOrWhiteSpace(nouvelEmail) || !nouvelEmail.Contains('@'))
        return Results.BadRequest("Le nom complet et une adresse e-mail valide sont obligatoires.");

    var emailPris = await db.Candidats.AnyAsync(c =>
        c.Id != id && c.EmailUniversitaire.ToLower() == nouvelEmail);
    if (emailPris)
        return Results.Conflict("Cette adresse e-mail est déjà utilisée par un autre compte.");

    // Synchronise aussi la table Utilisateurs pour la prochaine connexion
    var ancienEmail = candidat.EmailUniversitaire.ToLower();
    var user = await db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == ancienEmail);
    if (user != null)
    {
        user.NomComplet = nouveauNom;
        user.Email = nouvelEmail;
    }

    candidat.NomComplet = nouveauNom;
    candidat.EmailUniversitaire = nouvelEmail;
    candidat.Diplome = string.IsNullOrWhiteSpace(req.Diplome) ? candidat.Diplome : req.Diplome.Trim();
    candidat.Etablissement = string.IsNullOrWhiteSpace(req.Etablissement) ? candidat.Etablissement : req.Etablissement.Trim();

    var badgesPropres = req.BadgesTechniques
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

    await db.SaveChangesAsync();
    return Results.Ok(MapCandidatToDto(candidat));
});

app.Run();

public class ChatHub : Hub { }