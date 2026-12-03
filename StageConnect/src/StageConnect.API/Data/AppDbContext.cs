using Microsoft.EntityFrameworkCore;
using StageConnect.API.Models;
namespace StageConnect.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    public DbSet<OffreStage> OffresStages => Set<OffreStage>();
    public DbSet<Candidat> Candidats => Set<Candidat>();
    public DbSet<Candidature> Candidatures => Set<Candidature>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
}
