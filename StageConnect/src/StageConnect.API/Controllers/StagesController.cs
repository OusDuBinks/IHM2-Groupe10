using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Data;
using StageConnect.API.Models;
using StageConnect.Shared.Dtos;

namespace StageConnect.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StagesController : ControllerBase
{
    private readonly AppDbContext _db;
    public StagesController(AppDbContext db) => _db = db;

    private string ResolveRecruteurEmail(string? fallback = null)
    {
        if (Request.Headers.TryGetValue("X-Recruteur-Email", out var headerVal) &&
            !string.IsNullOrWhiteSpace(headerVal))
        {
            return headerVal.ToString().Trim().ToLower();
        }
        return fallback?.Trim().ToLower() ?? string.Empty;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<OffreStageDto>>> GetOffres(
        [FromQuery] string? recherche = null,
        [FromQuery] int? dureeMin = null,
        [FromQuery] bool? teletravail = null,
        [FromQuery] string? recruteurEmail = null)
    {
        var query = _db.OffresStages.Where(o => o.Statut == "Active").AsQueryable();

        if (!string.IsNullOrWhiteSpace(recruteurEmail))
        {
            var emailNorm = recruteurEmail.Trim().ToLower();
            query = query.Where(o => o.RecruteurEmail.ToLower() == emailNorm);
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

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OffreStageDto>> GetOffre(int id)
    {
        var o = await _db.OffresStages.FindAsync(id);
        if (o == null) return NotFound();
        o.NombreVues++;
        await _db.SaveChangesAsync();
        return Ok(MapToDto(o));
    }

    [HttpPost]
    public async Task<ActionResult<OffreStageDto>> CreateOffre([FromBody] OffreStageDto dto)
    {
        var email = ResolveRecruteurEmail(dto.RecruteurEmail);
        if (string.IsNullOrWhiteSpace(email))
            return BadRequest(new { message = "L'identité du recruteur est requise pour créer une offre." });

        var recruteur = await _db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        var entity = new OffreStage
        {
            Titre = dto.Titre,
            Entreprise = !string.IsNullOrWhiteSpace(recruteur?.Entreprise)
                ? recruteur.Entreprise
                : (string.IsNullOrWhiteSpace(dto.Entreprise) ? "Entreprise" : dto.Entreprise.Trim()),
            RecruteurEmail = email,
            TypeContrat = dto.TypeContrat,
            Localisation = dto.Localisation,
            Description = dto.Description,
            DureeMois = dto.DureeMois,
            Gratification = dto.Gratification,
            TeletravailAutorise = dto.TeletravailAutorise,
            Statut = string.IsNullOrWhiteSpace(dto.Statut) ? "Active" : dto.Statut,
            BadgesCsv = string.Join(",", dto.BadgesCompetences ?? new List<string>()),
            DatePublication = DateTime.UtcNow
        };

        _db.OffresStages.Add(entity);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetOffre), new { id = entity.Id }, MapToDto(entity));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<OffreStageDto>> UpdateOffre(int id, [FromBody] OffreStageDto dto)
    {
        var entity = await _db.OffresStages.FindAsync(id);
        if (entity == null) return NotFound(new { message = "Offre introuvable." });

        var email = ResolveRecruteurEmail(dto.RecruteurEmail);
        if (string.IsNullOrWhiteSpace(email) || !entity.RecruteurEmail.Equals(email, StringComparison.OrdinalIgnoreCase))
            return StatusCode(403, new { message = "Vous ne pouvez pas modifier l'offre d'un autre recruteur." });

        entity.Titre = dto.Titre;
        entity.TypeContrat = dto.TypeContrat;
        entity.Localisation = dto.Localisation;
        entity.Description = dto.Description;
        entity.DureeMois = dto.DureeMois;
        entity.Gratification = dto.Gratification;
        entity.TeletravailAutorise = dto.TeletravailAutorise;
        entity.Statut = string.IsNullOrWhiteSpace(dto.Statut) ? entity.Statut : dto.Statut;
        entity.BadgesCsv = string.Join(",", dto.BadgesCompetences ?? new List<string>());

        await _db.SaveChangesAsync();
        return Ok(MapToDto(entity));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteOffre(int id, [FromQuery] string? recruteurEmail = null)
    {
        var entity = await _db.OffresStages.FindAsync(id);
        if (entity == null) return NotFound(new { message = "Offre introuvable." });

        var email = ResolveRecruteurEmail(recruteurEmail);
        if (string.IsNullOrWhiteSpace(email) || !entity.RecruteurEmail.Equals(email, StringComparison.OrdinalIgnoreCase))
            return StatusCode(403, new { message = "Vous ne pouvez pas supprimer l'offre d'un autre recruteur." });

        var candidaturesLiees = await _db.Candidatures.Where(c => c.OffreStageId == id).ToListAsync();
        if (candidaturesLiees.Any()) _db.Candidatures.RemoveRange(candidaturesLiees);

        var messagesLies = await _db.Messages.Where(m => m.OffreStageId == id).ToListAsync();
        if (messagesLies.Any()) _db.Messages.RemoveRange(messagesLies);

        _db.OffresStages.Remove(entity);
        await _db.SaveChangesAsync();

        return NoContent();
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
        Statut = o.Statut,
        BadgesCompetences = o.BadgesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
        DatePublication = o.DatePublication,
        NombreVues = o.NombreVues
    };
}