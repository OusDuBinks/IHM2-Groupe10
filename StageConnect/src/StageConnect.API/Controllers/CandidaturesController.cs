using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Data;
using StageConnect.API.Models;
using StageConnect.Shared.Dtos;

namespace StageConnect.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CandidaturesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<ChatHub> _hub;
    public CandidaturesController(AppDbContext db, IHubContext<ChatHub> hub) { _db = db; _hub = hub; }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CandidatureDto>>> GetCandidatures([FromQuery] int? offreId = null)
    {
        var query = _db.Candidatures.AsQueryable();
        if (offreId.HasValue) query = query.Where(c => c.OffreStageId == offreId.Value);
        var items = await query.OrderByDescending(c => c.DateEnvoi).ToListAsync();
        var offres = await _db.OffresStages.ToDictionaryAsync(o => o.Id);
        var candidats = await _db.Candidats.ToDictionaryAsync(c => c.Id);

        return Ok(items.Select(c =>
        {
            offres.TryGetValue(c.OffreStageId, out var offre);
            candidats.TryGetValue(c.CandidatId, out var cand);
            return new CandidatureDto
            {
                Id = c.Id, OffreStageId = c.OffreStageId,
                OffreTitre = offre?.Titre ?? "Stage .NET MAUI", Entreprise = offre?.Entreprise ?? "Sopra Steria",
                CandidatId = c.CandidatId, CandidatNom = cand?.NomComplet ?? "Thomas Dubois",
                CandidatCvFileName = cand?.CvPdfFileName ?? "thomas_dubois_cv.pdf",
                CandidatBadges = cand?.BadgesTechniquesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList() ?? new(),
                MessageAccompagnement = c.MessageAccompagnement, StatutKanban = c.StatutKanban,
                CvConsulte = c.CvConsulte, DateEnvoi = c.DateEnvoi
            };
        }));
    }

    [HttpPost]
    public async Task<ActionResult<CandidatureDto>> Postuler([FromBody] CandidatureDto dto)
    {
        var entity = new Candidature
        {
            OffreStageId = dto.OffreStageId, CandidatId = dto.CandidatId == 0 ? 1 : dto.CandidatId,
            MessageAccompagnement = dto.MessageAccompagnement, StatutKanban = "Nouvelles", DateEnvoi = DateTime.UtcNow
        };
        _db.Candidatures.Add(entity);
        await _db.SaveChangesAsync();
        dto.Id = entity.Id;
        await _hub.Clients.All.SendAsync("NouvelleCandidatureRecue", dto);
        return Ok(dto);
    }

    [HttpPut("{id:int}/statut")]
    public async Task<IActionResult> UpdateStatut(int id, [FromQuery] string nouveauStatut, [FromQuery] bool cvConsulte = true)
    {
        var cand = await _db.Candidatures.FindAsync(id);
        if (cand == null) return NotFound();
        cand.StatutKanban = nouveauStatut;
        cand.CvConsulte = cvConsulte;
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("StatutCandidatureChange", id, nouveauStatut, cvConsulte);
        return NoContent();
    }
}
