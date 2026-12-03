using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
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

var comptesValides = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["thomas.dubois@etu.univ-grenoble-alpes.fr"] = "Stage2026!",
    ["thomas.dubois@univ-grenoble-alpes.fr"] = "Stage2026!",
    ["sarah.benali@etu.univ-grenoble-alpes.fr"] = "Grenoble38!",
    ["sarah.benali@univ-grenoble-alpes.fr"] = "Grenoble38!"
};

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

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

        db.OffresStages.AddRange(
            new OffreStage
            {
                Titre = "Stage Développeur .NET MAUI",
                Entreprise = "Sopra Steria",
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
                Localisation = "Grenoble (38)",
                Description = "Prototypage Figma et intégration d'interfaces web accessibles pour la gestion énergétique.",
                DureeMois = 4,
                Gratification = 1150,
                TeletravailAutorise = true,
                BadgesCsv = "Figma,UX/UI,HTML/CSS,Blazor"
            }
        );

        db.Candidatures.Add(new Candidature
        {
            OffreStageId = 1,
            CandidatId = 1,
            MessageAccompagnement = "Très motivé par .NET MAUI et l'ergonomie IHM.",
            StatutKanban = "Nouvelles"
        });

        db.Messages.AddRange(
            new Message
            {
                Expediteur = "Valérie Perrin (RH - Sopra Steria)",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour Thomas, votre profil .NET MAUI a retenu notre attention. Êtes-vous disponible pour une visio ?",
                EstInvitationEntretien = true,
                DateEntretienProposee = DateTime.UtcNow.AddDays(1).Date.AddHours(14)
            },
            new Message
            {
                Expediteur = "Marc Lefèvre (Tech Lead - Capgemini)",
                Destinataire = "Thomas Dubois",
                Contenu = "Bonjour Thomas, nous aimerions échanger avec vous au sujet du stage Cloud & API .NET.",
                EstInvitationEntretien = true,
                DateEntretienProposee = DateTime.UtcNow.AddDays(2).Date.AddHours(10)
            },
            new Message
            {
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
    Diplome = c.Diplome,
    Etablissement = c.Etablissement,
    Formation = $"{c.Diplome} — {c.Etablissement}",
    CvPdfFileName = c.CvPdfFileName,
    TauxCompletion = c.TauxCompletion,
    BadgesTechniques = c.BadgesTechniquesCsv
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToList()
};

app.MapPost("/api/auth/login", async (LoginRequestDto req, AppDbContext db) =>
{
    var email = req.Email?.Trim() ?? string.Empty;
    if (!comptesValides.TryGetValue(email, out var motDePasseAttendu) || motDePasseAttendu != req.Password)
        return Results.Unauthorized();

    var candidat = await db.Candidats.FirstOrDefaultAsync(c =>
        c.EmailUniversitaire.ToLower() == email.ToLower())
        ?? await db.Candidats.FirstAsync();

    return Results.Ok(MapCandidatToDto(candidat));
});

app.MapPost("/api/auth/register", async (RegisterRequestDto req, AppDbContext db) =>
{
    var email = req.Email?.Trim() ?? string.Empty;
    var nom = req.NomComplet?.Trim() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(nom) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(req.Password))
        return Results.BadRequest("Tous les champs obligatoires doivent être renseignés.");

    if (comptesValides.ContainsKey(email) || await db.Candidats.AnyAsync(c => c.EmailUniversitaire.ToLower() == email.ToLower()))
        return Results.Conflict("Un compte existe déjà avec cette adresse e-mail.");

    var candidat = new Candidat
    {
        NomComplet = nom,
        EmailUniversitaire = email,
        Diplome = string.IsNullOrWhiteSpace(req.Diplome) ? "Master Informatique" : req.Diplome.Trim(),
        Etablissement = string.IsNullOrWhiteSpace(req.Etablissement) ? "UGA" : req.Etablissement.Trim(),
        CvPdfFileName = "Aucun CV importé",
        TauxCompletion = 70,
        BadgesTechniquesCsv = "C#,.NET MAUI,SQL"
    };

    db.Candidats.Add(candidat);

    // Crée un message d'accueil personnel pour le nouvel inscrit
    db.Messages.Add(new Message
    {
        Expediteur = "Valérie Perrin (RH - Sopra Steria)",
        Destinataire = nom,
        Contenu = $"Bienvenue sur StageConnect {nom} ! N'hésitez pas à me contacter ici pour vos questions sur nos offres.",
        EstInvitationEntretien = false,
        Horodatage = DateTime.Now
    });

    await db.SaveChangesAsync();
    comptesValides[email] = req.Password;

    return Results.Ok(MapCandidatToDto(candidat));
});

// Messages strictement filtrés pour l'utilisateur connecté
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
    var nouvelEmail = req.Email?.Trim() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(nouveauNom) || string.IsNullOrWhiteSpace(nouvelEmail) || !nouvelEmail.Contains('@'))
        return Results.BadRequest("Le nom complet et une adresse e-mail valide sont obligatoires.");

    // Vérifie que le nouvel e-mail n'est pas déjà pris par un autre étudiant
    var emailPris = await db.Candidats.AnyAsync(c =>
        c.Id != id && c.EmailUniversitaire.ToLower() == nouvelEmail.ToLower());
    if (emailPris)
        return Results.Conflict("Cette adresse e-mail est déjà utilisée par un autre compte.");

    // Migre le mot de passe en mémoire si l'adresse e-mail a changé
    if (!candidat.EmailUniversitaire.Equals(nouvelEmail, StringComparison.OrdinalIgnoreCase) &&
        comptesValides.TryRemove(candidat.EmailUniversitaire, out var motDePasse))
    {
        comptesValides[nouvelEmail] = motDePasse;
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

    // Calcul dynamique du taux de complétion du profil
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