using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Data;
using StageConnect.API.Models;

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
    if (!db.Candidats.Any())
    {
        db.Candidats.Add(new Candidat { Id = 1, NomComplet = "Thomas Dubois", EmailUniversitaire = "thomas.dubois@etu.univ-grenoble-alpes.fr", Diplome = "Master Informatique", Etablissement = "UGA", CvPdfFileName = "thomas_dubois_cv.pdf", TauxCompletion = 100, BadgesTechniquesCsv = "C#,SQL,.NET MAUI,Figma" });
        db.OffresStages.Add(new OffreStage { Id = 1, Titre = "Stage DÃ©veloppeur .NET MAUI", Entreprise = "Sopra Steria", Localisation = "Grenoble (38)", Description = "Conception et dÃ©veloppement mobile .NET MAUI connectÃ© Ã  ASP.NET Core.", DureeMois = 6, Gratification = 1250, TeletravailAutorise = true, BadgesCsv = "C#,MVVM,.NET MAUI,ASP.NET Core" });
        db.Candidatures.Add(new Candidature { OffreStageId = 1, CandidatId = 1, MessageAccompagnement = "TrÃ¨s motivÃ© par .NET MAUI et l'ergonomie IHM.", StatutKanban = "Nouvelles" });
        db.Messages.Add(new Message { Expediteur = "ValÃ©rie Perrin (RH)", Destinataire = "Thomas Dubois", Contenu = "Bonjour Thomas, votre profil a retenu notre attention.", EstInvitationEntretien = true, DateEntretienProposee = DateTime.UtcNow.AddDays(1).Date.AddHours(14) });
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
app.Run();
public class ChatHub : Hub { }
