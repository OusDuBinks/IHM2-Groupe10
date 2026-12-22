using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Auth;
using StageConnect.API.Data;
using StageConnect.API.Models;
using StageConnect.Shared.Dtos;

namespace StageConnect.API.Controllers;

[Authorize]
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

        if (User.IsRecruteur())
        {
            var myEmail = User.GetEmail();
            if (!string.IsNullOrWhiteSpace(recruteurEmail) &&
                !recruteurEmail.Trim().Equals(myEmail, StringComparison.OrdinalIgnoreCase))
            {
                return Forbid();
            }

            var mesOffreIds = await _db.OffresStages
                .Where(o => o.RecruteurEmail.ToLower() == myEmail)
                .Select(o => o.Id)
                .ToListAsync();

            query = query.Where(c => mesOffreIds.Contains(c.OffreStageId));
            if (offreId.HasValue) query = query.Where(c => c.OffreStageId == offreId.Value);
            if (candidatId.HasValue) query = query.Where(c => c.CandidatId == candidatId.Value);
        }
        else if (User.IsEtudiant())
        {
            var myEtudiantId = User.GetEtudiantId();
            if (candidatId.HasValue && candidatId.Value != myEtudiantId)
                return Forbid();

            query = query.Where(c => c.CandidatId == myEtudiantId);
            if (offreId.HasValue) query = query.Where(c => c.OffreStageId == offreId.Value);
        }
        else
        {
            return Forbid();
        }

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
                DateEnvoi = DateTime.SpecifyKind(c.DateEnvoi, DateTimeKind.Utc)
            };
        }));
    }

    [Authorize(Roles = "Etudiant")]
    [HttpPost]
    public async Task<ActionResult<CandidatureDto>> Postuler([FromBody] CandidatureDto dto)
    {
        if (dto == null || dto.OffreStageId <= 0)
            return BadRequest(new { message = "Identifiant d'offre invalide." });

        var candidatId = User.GetEtudiantId();
        if (candidatId <= 0)
            return Unauthorized(new { message = "Profil étudiant introuvable. Veuillez vous reconnecter." });

        var offre = await _db.OffresStages.FindAsync(dto.OffreStageId);
        if (offre == null)
            return NotFound(new { message = "Offre de stage introuvable." });

        if (!offre.Statut.Equals("Active", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Cette offre n'accepte plus de candidatures." });

        var candidat = await _db.Candidats.FindAsync(candidatId);
        if (candidat == null)
            return NotFound(new { message = "Profil candidat introuvable. Veuillez vous reconnecter." });

        var dejaPostule = await _db.Candidatures.AnyAsync(c =>
            c.OffreStageId == dto.OffreStageId && c.CandidatId == candidatId);

        if (dejaPostule)
            return Conflict(new { message = "Vous avez déjà postulé à cette offre." });

        var entity = new Candidature
        {
            OffreStageId = dto.OffreStageId,
            CandidatId = candidatId,
            MessageAccompagnement = dto.MessageAccompagnement?.Trim() ?? string.Empty,
            StatutKanban = "Nouvelles",
            DateEnvoi = DateTime.UtcNow
        };
        _db.Candidatures.Add(entity);
        await _db.SaveChangesAsync();

        var result = new CandidatureDto
        {
            Id = entity.Id,
            OffreStageId = entity.OffreStageId,
            OffreTitre = offre.Titre,
            Entreprise = offre.Entreprise,
            CandidatId = candidat.Id,
            CandidatNom = candidat.NomComplet,
            CandidatCvFileName = candidat.CvPdfFileName,
            CvDisponible = HasCvFile(candidat.Id),
            ScoreMatching = CalculerScoreMatching(offre.BadgesCsv, candidat.BadgesTechniquesCsv),
            CandidatBadges = ParseBadges(candidat.BadgesTechniquesCsv),
            MessageAccompagnement = entity.MessageAccompagnement,
            StatutKanban = entity.StatutKanban,
            DateEnvoi = DateTime.SpecifyKind(entity.DateEnvoi, DateTimeKind.Utc)
        };

        var targets = new[] { offre.RecruteurEmail, candidat.EmailUniversitaire }
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(ChatHub.UserGroup)
            .ToList();

        await _hub.Clients.Groups(targets).SendAsync("NouvelleCandidatureRecue", result);
        return Ok(result);
    }

    [Authorize(Roles = "Recruteur")]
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

        var cand = await _db.Candidatures.FindAsync(id);
        if (cand == null) return NotFound();

        var offre = await _db.OffresStages.FindAsync(cand.OffreStageId);
        if (offre == null) return NotFound(new { message = "Offre associée introuvable." });

        if (!offre.RecruteurEmail.Equals(User.GetEmail(), StringComparison.OrdinalIgnoreCase))
            return StatusCode(403, new { message = "Action refusée sur une candidature d'un autre recruteur." });

        var ancienStatut = cand.StatutKanban;
        cand.StatutKanban = statutCanonique;
        cand.CvConsulte = cvConsulte;

        var candidat = await _db.Candidats.FindAsync(cand.CandidatId);
        Message? messageRefus = null;

        // Si le recruteur passe la candidature en "Refusées", on notifie automatiquement l'étudiant
        if (statutCanonique == "Refusées" &&
            !string.Equals(ancienStatut, "Refusées", StringComparison.OrdinalIgnoreCase) &&
            candidat != null)
        {
            var recruteurNom = User.GetFullName();
            if (string.IsNullOrWhiteSpace(recruteurNom))
                recruteurNom = offre.Entreprise;

            var dejaNotifie = await _db.Messages.AnyAsync(m =>
                m.OffreStageId == offre.Id &&
                m.Destinataire.ToLower() == candidat.NomComplet.ToLower() &&
                m.Contenu.Contains("ne pouvons malheureusement pas donner suite"));

            if (!dejaNotifie)
            {
                var prenom = candidat.NomComplet
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault() ?? candidat.NomComplet;

                messageRefus = new Message
                {
                    OffreStageId = offre.Id,
                    Expediteur = recruteurNom,
                    Destinataire = candidat.NomComplet,
                    Contenu = $"Bonjour {prenom}, merci pour l'intérêt porté à notre offre « {offre.Titre} ». Après étude de votre profil, nous ne pouvons malheureusement pas donner suite à votre candidature pour ce stage. Nous vous souhaitons beaucoup de réussite dans vos recherches !",
                    Horodatage = DateTime.UtcNow,
                    EstLu = false,
                    EstInvitationEntretien = false
                };
                _db.Messages.Add(messageRefus);
            }
        }

        await _db.SaveChangesAsync();

        var targets = new[] { offre.RecruteurEmail, candidat?.EmailUniversitaire }
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(e => ChatHub.UserGroup(e!))
            .ToList();

        await _hub.Clients.Groups(targets).SendAsync("StatutCandidatureChange", id, statutCanonique, cvConsulte);

        if (messageRefus != null)
        {
            var msgDto = new MessageDto
            {
                Id = messageRefus.Id,
                OffreStageId = messageRefus.OffreStageId,
                Expediteur = messageRefus.Expediteur,
                Destinataire = messageRefus.Destinataire,
                Contenu = messageRefus.Contenu,
                Horodatage = DateTime.SpecifyKind(messageRefus.Horodatage, DateTimeKind.Utc),
                EstLu = messageRefus.EstLu,
                EstInvitationEntretien = false
            };
            await _hub.Clients.Groups(targets).SendAsync("RecevoirMessage", msgDto);
        }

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