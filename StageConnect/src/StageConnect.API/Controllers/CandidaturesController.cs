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
    private static readonly string[] StatutsValides =
        ["Nouvelles", "En revue", "Entretien", "Refusées", "Acceptées"];

    private readonly AppDbContext _db;
    private readonly IHubContext<ChatHub> _hub;
    private readonly string _cvFolder;

    public CandidaturesController(AppDbContext db, IHubContext<ChatHub> hub, IWebHostEnvironment env)
    {
        _db = db;
        _hub = hub;
        _cvFolder = Path.Combine(env.ContentRootPath, "Uploads", "cv");
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CandidatureDto>>> GetCandidatures(
        [FromQuery] int? offreId = null,
        [FromQuery] int? candidatId = null,
        [FromQuery] string? recruteurEmail = null)
    {
        var query = _db.Candidatures.AsQueryable();

        if (!string.IsNullOrWhiteSpace(recruteurEmail))
        {
            var emailNorm = recruteurEmail.Trim().ToLower();
            var mesOffreIds = await _db.OffresStages
                .Where(o => o.RecruteurEmail.ToLower() == emailNorm)
                .Select(o => o.Id)
                .ToListAsync();

            query = query.Where(c => mesOffreIds.Contains(c.OffreStageId));
        }

        if (offreId.HasValue)
            query = query.Where(c => c.OffreStageId == offreId.Value);

        if (candidatId.HasValue)
            query = query.Where(c => c.CandidatId == candidatId.Value);

        var items = await query.OrderByDescending(c => c.DateEnvoi).ToListAsync();
        var offres = await _db.OffresStages.ToDictionaryAsync(o => o.Id);
        var candidats = await _db.Candidats.ToDictionaryAsync(c => c.Id);

        return Ok(items.Select(c =>
        {
            offres.TryGetValue(c.OffreStageId, out var offre);
            candidats.TryGetValue(c.CandidatId, out var cand);
            return new CandidatureDto
            {
                Id = c.Id,
                OffreStageId = c.OffreStageId,
                OffreTitre = offre?.Titre ?? "Offre",
                Entreprise = offre?.Entreprise ?? string.Empty,
                CandidatId = c.CandidatId,
                CandidatNom = cand?.NomComplet ?? "Candidat",
                CandidatCvFileName = cand?.CvPdfFileName ?? "Aucun CV importé",
                CvDisponible = HasCvFile(c.CandidatId),
                ScoreMatching = CalculerScoreMatching(offre?.BadgesCsv, cand?.BadgesTechniquesCsv),
                CandidatBadges = ParseBadges(cand?.BadgesTechniquesCsv),
                MessageAccompagnement = c.MessageAccompagnement,
                StatutKanban = c.StatutKanban,
                CvConsulte = c.CvConsulte,
                DateEnvoi = c.DateEnvoi
            };
        }));
    }

    [HttpPost]
    public async Task<ActionResult<CandidatureDto>> Postuler([FromBody] CandidatureDto dto)
    {
        if (dto == null || dto.CandidatId <= 0)
            return BadRequest(new { message = "Identifiant candidat invalide. Veuillez vous reconnecter." });

        if (dto.OffreStageId <= 0)
            return BadRequest(new { message = "Identifiant d'offre invalide." });

        var offre = await _db.OffresStages.FindAsync(dto.OffreStageId);
        if (offre == null)
            return NotFound(new { message = "Offre de stage introuvable." });

        var candidat = await _db.Candidats.FindAsync(dto.CandidatId);
        if (candidat == null)
            return NotFound(new { message = "Profil candidat introuvable. Veuillez vous reconnecter." });

        var dejaPostule = await _db.Candidatures.AnyAsync(c =>
            c.OffreStageId == dto.OffreStageId && c.CandidatId == dto.CandidatId);

        if (dejaPostule)
            return Conflict(new { message = "Vous avez déjà postulé à cette offre." });

        var entity = new Candidature
        {
            OffreStageId = dto.OffreStageId,
            CandidatId = dto.CandidatId,
            MessageAccompagnement = dto.MessageAccompagnement?.Trim() ?? string.Empty,
            StatutKanban = "Nouvelles",
            DateEnvoi = DateTime.UtcNow
        };
        _db.Candidatures.Add(entity);
        await _db.SaveChangesAsync();

        dto.Id = entity.Id;
        dto.OffreTitre = offre.Titre;
        dto.Entreprise = offre.Entreprise;
        dto.CandidatNom = candidat.NomComplet;
        dto.CandidatCvFileName = candidat.CvPdfFileName;
        dto.CvDisponible = HasCvFile(candidat.Id);
        dto.ScoreMatching = CalculerScoreMatching(offre.BadgesCsv, candidat.BadgesTechniquesCsv);
        dto.CandidatBadges = ParseBadges(candidat.BadgesTechniquesCsv);
        dto.MessageAccompagnement = entity.MessageAccompagnement;
        dto.StatutKanban = entity.StatutKanban;
        dto.DateEnvoi = entity.DateEnvoi;

        await _hub.Clients.All.SendAsync("NouvelleCandidatureRecue", dto);
        return Ok(dto);
    }

    [HttpPut("{id:int}/statut")]
    public async Task<IActionResult> UpdateStatut(
        int id,
        [FromQuery] string nouveauStatut,
        [FromQuery] bool cvConsulte = true)
    {
        var statutCanonique = StatutsValides.FirstOrDefault(s =>
            s.Equals(nouveauStatut?.Trim(), StringComparison.OrdinalIgnoreCase));

        if (statutCanonique == null)
            return BadRequest(new { message = "Statut Kanban invalide." });

        if (!Request.Headers.TryGetValue("X-Recruteur-Email", out var headerVal) ||
            string.IsNullOrWhiteSpace(headerVal))
            return Unauthorized(new { message = "Identité du recruteur requise." });

        var cand = await _db.Candidatures.FindAsync(id);
        if (cand == null) return NotFound();

        var offre = await _db.OffresStages.FindAsync(cand.OffreStageId);
        if (offre == null) return NotFound(new { message = "Offre associée introuvable." });

        if (!offre.RecruteurEmail.Equals(headerVal.ToString().Trim(), StringComparison.OrdinalIgnoreCase))
            return StatusCode(403, new { message = "Action refusée sur une candidature d'un autre recruteur." });

        cand.StatutKanban = statutCanonique;
        cand.CvConsulte = cvConsulte;
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("StatutCandidatureChange", id, statutCanonique, cvConsulte);
        return NoContent();
    }

    private bool HasCvFile(int candidatId) =>
        candidatId > 0 && System.IO.File.Exists(Path.Combine(_cvFolder, $"candidat_{candidatId}.pdf"));

    private static List<string> ParseBadges(string? csv) =>
        (csv ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static int? CalculerScoreMatching(string? offreBadgesCsv, string? candBadgesCsv)
    {
        var requis = ParseBadges(offreBadgesCsv);
        if (requis.Count == 0) return null;

        var possedes = new HashSet<string>(ParseBadges(candBadgesCsv), StringComparer.OrdinalIgnoreCase);
        var communs = requis.Count(b => possedes.Contains(b));
        return (int)Math.Round(communs * 100.0 / requis.Count);
    }
}