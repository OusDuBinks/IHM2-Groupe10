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

    [HttpGet]
    public async Task<ActionResult<IEnumerable<OffreStageDto>>> GetOffres(
        [FromQuery] string? recherche = null,
        [FromQuery] int? dureeMin = null,
        [FromQuery] bool? teletravail = null)
    {
        var query = _db.OffresStages.Where(o => o.Statut == "Active").AsQueryable();
        if (!string.IsNullOrWhiteSpace(recherche))
        {
            var term = recherche.ToLower();
            query = query.Where(o => o.Titre.ToLower().Contains(term) || o.Description.ToLower().Contains(term) || o.Localisation.ToLower().Contains(term) || o.BadgesCsv.ToLower().Contains(term));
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
        var entity = new OffreStage
        {
            Titre = dto.Titre,
            Entreprise = string.IsNullOrWhiteSpace(dto.Entreprise) ? "Sopra Steria" : dto.Entreprise,
            TypeContrat = dto.TypeContrat,
            Localisation = dto.Localisation,
            Description = dto.Description,
            DureeMois = dto.DureeMois,
            Gratification = dto.Gratification,
            TeletravailAutorise = dto.TeletravailAutorise,
            Statut = dto.Statut,
            BadgesCsv = string.Join(",", dto.BadgesCompetences),
            DatePublication = DateTime.UtcNow
        };
        _db.OffresStages.Add(entity);
        await _db.SaveChangesAsync();
        dto.Id = entity.Id;
        return CreatedAtAction(nameof(GetOffre), new { id = entity.Id }, dto);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<OffreStageDto>> UpdateOffre(int id, [FromBody] OffreStageDto dto)
    {
        var entity = await _db.OffresStages.FindAsync(id);
        if (entity == null) return NotFound(new { message = "Offre introuvable." });

        entity.Titre = dto.Titre;
        entity.Entreprise = string.IsNullOrWhiteSpace(dto.Entreprise) ? entity.Entreprise : dto.Entreprise;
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
    public async Task<IActionResult> DeleteOffre(int id)
    {
        var entity = await _db.OffresStages.FindAsync(id);
        if (entity == null) return NotFound(new { message = "Offre introuvable." });

        // Supprimer également les candidatures liées à cette offre (évite les erreurs de clé étrangère / données orphelines)
        var candidaturesLiees = await _db.Candidatures
            .Where(c => c.OffreStageId == id)
            .ToListAsync();

        if (candidaturesLiees.Any())
        {
            _db.Candidatures.RemoveRange(candidaturesLiees);
        }

        _db.OffresStages.Remove(entity);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    private static OffreStageDto MapToDto(OffreStage o) => new()
    {
        Id = o.Id, Titre = o.Titre, Entreprise = o.Entreprise, TypeContrat = o.TypeContrat,
        Localisation = o.Localisation, Description = o.Description, DureeMois = o.DureeMois,
        Gratification = o.Gratification, TeletravailAutorise = o.TeletravailAutorise, Statut = o.Statut,
        BadgesCompetences = o.BadgesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
        DatePublication = o.DatePublication, NombreVues = o.NombreVues
    };
}
