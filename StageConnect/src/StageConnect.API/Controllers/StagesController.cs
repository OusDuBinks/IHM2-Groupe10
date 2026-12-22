using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Auth;
using StageConnect.API.Data;
using StageConnect.API.Models;
using StageConnect.Shared.Dtos;

namespace StageConnect.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StagesController : ControllerBase
{
    private static readonly string[] StatutsOffreValides = ["Active", "Brouillon", "Clôturée"];
    private readonly AppDbContext _db;

    public StagesController(AppDbContext db) => _db = db;

    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IEnumerable<OffreStageDto>>> GetOffres(
        [FromQuery] string? recherche = null,
        [FromQuery] int? dureeMin = null,
        [FromQuery] bool? teletravail = null,
        [FromQuery] string? recruteurEmail = null,
        [FromQuery] bool inclureInactives = false)
    {
        IQueryable<OffreStage> query = _db.OffresStages;

        if (inclureInactives)
        {
            if (User.Identity?.IsAuthenticated != true || !User.IsRecruteur())
                return Forbid();

            var monEmail = User.GetEmail();
            query = query.Where(o => o.RecruteurEmail.ToLower() == monEmail);
        }
        else
        {
            query = query.Where(o => o.Statut == "Active");
            if (!string.IsNullOrWhiteSpace(recruteurEmail))
            {
                var emailNorm = recruteurEmail.Trim().ToLowerInvariant();
                query = query.Where(o => o.RecruteurEmail.ToLower() == emailNorm);
            }
        }

        if (!string.IsNullOrWhiteSpace(recherche))
        {
            var term = recherche.ToLower();
            query = query.Where(o =>
                o.Titre.ToLower().Contains(term) ||
                o.Description.ToLower().Contains(term) ||
                o.Localisation.ToLower().Contains(term) ||
                o.BadgesCsv.ToLower().Contains(term));
        }

        if (dureeMin.HasValue) query = query.Where(o => o.DureeMois >= dureeMin.Value);
        if (teletravail == true) query = query.Where(o => o.TeletravailAutorise);

        var list = await query.OrderByDescending(o => o.DatePublication).ToListAsync();
        return Ok(list.Select(MapToDto));
    }

    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<OffreStageDto>> GetOffre(int id)
    {
        var o = await _db.OffresStages.FindAsync(id);
        if (o == null) return NotFound();

        if (!o.Statut.Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            if (User.Identity?.IsAuthenticated != true ||
                !User.IsRecruteur() ||
                !o.RecruteurEmail.Equals(User.GetEmail(), StringComparison.OrdinalIgnoreCase))
            {
                return NotFound();
            }
        }
        else
        {
            o.NombreVues++;
            await _db.SaveChangesAsync();
        }

        return Ok(MapToDto(o));
    }

    [Authorize(Roles = "Recruteur")]
    [HttpPost]
    public async Task<ActionResult<OffreStageDto>> CreateOffre([FromBody] OffreStageDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Titre))
            return BadRequest(new { message = "Le titre de l'offre est obligatoire." });

        if (dto.DureeMois <= 0)
            return BadRequest(new { message = "La durée du stage doit être supérieure à 0 mois." });

        if (dto.Gratification < 0)
            return BadRequest(new { message = "La gratification ne peut pas être négative." });

        var statut = ResolveStatutOffre(dto.Statut);
        if (statut == null)
            return BadRequest(new { message = "Statut d'offre invalide (attendu : Active, Brouillon ou Clôturée)." });

        var email = User.GetEmail();
        var recruteur = await _db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        var entity = new OffreStage
        {
            Titre = dto.Titre.Trim(),
            Entreprise = !string.IsNullOrWhiteSpace(recruteur?.Entreprise) ? recruteur.Entreprise : "Entreprise",
            RecruteurEmail = email,
            TypeContrat = string.IsNullOrWhiteSpace(dto.TypeContrat) ? "Stage de fin d'études" : dto.TypeContrat.Trim(),
            Localisation = dto.Localisation?.Trim() ?? string.Empty,
            Description = dto.Description?.Trim() ?? string.Empty,
            DureeMois = dto.DureeMois,
            Gratification = dto.Gratification,
            TeletravailAutorise = dto.TeletravailAutorise,
            DateDebut = dto.DateDebut.HasValue ? DateTime.SpecifyKind(dto.DateDebut.Value.Date, DateTimeKind.Utc) : null,
            Statut = statut,
            BadgesCsv = string.Join(",", dto.BadgesCompetences ?? new List<string>()),
            DatePublication = DateTime.UtcNow
        };

        _db.OffresStages.Add(entity);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetOffre), new { id = entity.Id }, MapToDto(entity));
    }

    [Authorize(Roles = "Recruteur")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<OffreStageDto>> UpdateOffre(int id, [FromBody] OffreStageDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Titre))
            return BadRequest(new { message = "Le titre de l'offre est obligatoire." });

        if (dto.DureeMois <= 0)
            return BadRequest(new { message = "La durée du stage doit être supérieure à 0 mois." });

        if (dto.Gratification < 0)
            return BadRequest(new { message = "La gratification ne peut pas être négative." });

        var entity = await _db.OffresStages.FindAsync(id);
        if (entity == null) return NotFound(new { message = "Offre introuvable." });

        if (!entity.RecruteurEmail.Equals(User.GetEmail(), StringComparison.OrdinalIgnoreCase))
            return StatusCode(403, new { message = "Vous ne pouvez pas modifier l'offre d'un autre recruteur." });

        var statut = string.IsNullOrWhiteSpace(dto.Statut) ? entity.Statut : ResolveStatutOffre(dto.Statut);
        if (statut == null)
            return BadRequest(new { message = "Statut d'offre invalide (attendu : Active, Brouillon ou Clôturée)." });

        entity.Titre = dto.Titre.Trim();
        entity.TypeContrat = string.IsNullOrWhiteSpace(dto.TypeContrat) ? entity.TypeContrat : dto.TypeContrat.Trim();
        entity.Localisation = dto.Localisation?.Trim() ?? string.Empty;
        entity.Description = dto.Description?.Trim() ?? string.Empty;
        entity.DureeMois = dto.DureeMois;
        entity.Gratification = dto.Gratification;
        entity.TeletravailAutorise = dto.TeletravailAutorise;
        entity.DateDebut = dto.DateDebut.HasValue ? DateTime.SpecifyKind(dto.DateDebut.Value.Date, DateTimeKind.Utc) : null;
        entity.Statut = statut;
        entity.BadgesCsv = string.Join(",", dto.BadgesCompetences ?? new List<string>());

        await _db.SaveChangesAsync();
        return Ok(MapToDto(entity));
    }

    [Authorize(Roles = "Recruteur")]
    [HttpPut("{id:int}/statut")]
    public async Task<IActionResult> UpdateStatutOffre(int id, [FromQuery] string nouveauStatut)
    {
        var statut = ResolveStatutOffre(nouveauStatut);
        if (statut == null)
            return BadRequest(new { message = "Statut d'offre invalide (attendu : Active, Brouillon ou Clôturée)." });

        var entity = await _db.OffresStages.FindAsync(id);
        if (entity == null) return NotFound(new { message = "Offre introuvable." });

        if (!entity.RecruteurEmail.Equals(User.GetEmail(), StringComparison.OrdinalIgnoreCase))
            return StatusCode(403, new { message = "Vous ne pouvez pas modifier l'offre d'un autre recruteur." });

        entity.Statut = statut;
        await _db.SaveChangesAsync();
        return Ok(MapToDto(entity));
    }

    [Authorize(Roles = "Recruteur")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteOffre(int id)
    {
        var entity = await _db.OffresStages.FindAsync(id);
        if (entity == null) return NotFound(new { message = "Offre introuvable." });

        if (!entity.RecruteurEmail.Equals(User.GetEmail(), StringComparison.OrdinalIgnoreCase))
            return StatusCode(403, new { message = "Vous ne pouvez pas supprimer l'offre d'un autre recruteur." });

        var candidaturesLiees = await _db.Candidatures.Where(c => c.OffreStageId == id).ToListAsync();
        if (candidaturesLiees.Any()) _db.Candidatures.RemoveRange(candidaturesLiees);

        var messagesLies = await _db.Messages.Where(m => m.OffreStageId == id).ToListAsync();
        if (messagesLies.Any()) _db.Messages.RemoveRange(messagesLies);

        _db.OffresStages.Remove(entity);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    private static string? ResolveStatutOffre(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Active";
        return StatutsOffreValides.FirstOrDefault(s =>
            s.Equals(raw.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static OffreStageDto MapToDto(OffreStage o) => new()
    {
        Id = o.Id,
        Titre = o.Titre,
        Entreprise = o.Entreprise,
        RecruteurEmail = o.RecruteurEmail,
        TypeContrat = o.TypeContrat,
        Localisation = o.Localisation,
        Description = o.Description,
        DureeMois = o.DureeMois,
        Gratification = o.Gratification,
        TeletravailAutorise = o.TeletravailAutorise,
        DateDebut = o.DateDebut.HasValue ? DateTime.SpecifyKind(o.DateDebut.Value, DateTimeKind.Utc) : null,
        Statut = o.Statut,
        BadgesCompetences = (o.BadgesCsv ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList(),
        DatePublication = DateTime.SpecifyKind(o.DatePublication, DateTimeKind.Utc),
        NombreVues = o.NombreVues
    };
}