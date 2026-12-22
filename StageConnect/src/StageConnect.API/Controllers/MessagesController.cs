using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Data;
using StageConnect.API.Models;
using StageConnect.Shared.Dtos;

namespace StageConnect.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MessagesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<ChatHub> _hub;
    public MessagesController(AppDbContext db, IHubContext<ChatHub> hub) { _db = db; _hub = hub; }

    [HttpGet("conversations")]
    public async Task<ActionResult<IEnumerable<ConversationDto>>> GetConversations([FromQuery] int candidatId)
    {
        if (candidatId <= 0)
            return BadRequest(new { message = "Identifiant candidat invalide." });

        var candidat = await _db.Candidats.FindAsync(candidatId);
        if (candidat == null)
            return NotFound(new { message = "Candidat introuvable." });

        var offreIdsFromCandidatures = await _db.Candidatures
            .Where(c => c.CandidatId == candidatId)
            .OrderByDescending(c => c.DateEnvoi)
            .Select(c => c.OffreStageId)
            .ToListAsync();

        var nomNorm = candidat.NomComplet.Trim().ToLower();
        var offreIdsFromMessages = await _db.Messages
            .Where(m => m.OffreStageId.HasValue &&
                        (m.Expediteur.ToLower() == nomNorm || m.Destinataire.ToLower() == nomNorm))
            .OrderByDescending(m => m.Horodatage)
            .Select(m => m.OffreStageId!.Value)
            .ToListAsync();

        var offreIds = offreIdsFromCandidatures
            .Concat(offreIdsFromMessages)
            .Distinct()
            .ToList();

        if (offreIds.Count == 0)
            return Ok(new List<ConversationDto>());

        var offres = await _db.OffresStages
            .Where(o => offreIds.Contains(o.Id))
            .ToListAsync();

        var emails = offres
            .Select(o => (o.RecruteurEmail ?? string.Empty).Trim().ToLower())
            .Where(e => !string.IsNullOrEmpty(e))
            .Distinct()
            .ToList();

        var recruteurParEmail = new Dictionary<string, string>();
        if (emails.Count > 0)
        {
            var recruteurs = await _db.Utilisateurs
                .Where(u => emails.Contains(u.Email.ToLower()))
                .ToListAsync();

            recruteurParEmail = recruteurs
                .GroupBy(u => u.Email.Trim().ToLower())
                .ToDictionary(g => g.Key, g => g.First().NomComplet);
        }

        var offresParId = offres.ToDictionary(o => o.Id);
        var conversations = new List<ConversationDto>();

        foreach (var id in offreIds)
        {
            if (!offresParId.TryGetValue(id, out var offre)) continue;

            var emailKey = (offre.RecruteurEmail ?? string.Empty).Trim().ToLower();
            var recruteurNom = recruteurParEmail.TryGetValue(emailKey, out var nomTrouve) && !string.IsNullOrWhiteSpace(nomTrouve)
                ? nomTrouve
                : "Équipe RH";

            conversations.Add(new ConversationDto
            {
                OffreStageId = offre.Id,
                Entreprise = offre.Entreprise,
                RecruteurNom = recruteurNom,
                OffreTitre = offre.Titre
            });
        }

        return Ok(conversations);
    }

    [HttpGet("threads")]
    public async Task<ActionResult<IEnumerable<RecruiterThreadDto>>> GetRecruiterThreads([FromQuery] string recruteurEmail)
    {
        if (string.IsNullOrWhiteSpace(recruteurEmail))
            return BadRequest(new { message = "E-mail recruteur requis." });

        var emailNorm = recruteurEmail.Trim().ToLower();
        var offres = await _db.OffresStages
            .Where(o => o.RecruteurEmail.ToLower() == emailNorm)
            .ToListAsync();

        if (offres.Count == 0)
            return Ok(new List<RecruiterThreadDto>());

        var offreIds = offres.Select(o => o.Id).ToList();
        var offresParId = offres.ToDictionary(o => o.Id);

        var recruteur = await _db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == emailNorm);
        var nomsRecruteur = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Équipe RH" };
        if (recruteur != null && !string.IsNullOrWhiteSpace(recruteur.NomComplet))
            nomsRecruteur.Add(recruteur.NomComplet.Trim());

        var threads = new Dictionary<string, RecruiterThreadDto>();

        var candidatures = await _db.Candidatures
            .Where(c => offreIds.Contains(c.OffreStageId))
            .ToListAsync();

        var candIds = candidatures.Select(c => c.CandidatId).Distinct().ToList();
        var candidatsParId = candIds.Count > 0
            ? await _db.Candidats.Where(c => candIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id)
            : new Dictionary<int, Candidat>();

        foreach (var cand in candidatures)
        {
            if (!offresParId.TryGetValue(cand.OffreStageId, out var offre)) continue;
            if (!candidatsParId.TryGetValue(cand.CandidatId, out var candidat) || string.IsNullOrWhiteSpace(candidat.NomComplet)) continue;

            var key = $"{cand.OffreStageId}::{candidat.NomComplet.Trim().ToLowerInvariant()}";
            threads[key] = new RecruiterThreadDto
            {
                OffreStageId = cand.OffreStageId,
                OffreTitre = offre.Titre,
                CandidatNom = candidat.NomComplet.Trim(),
                HasCandidature = true
            };
        }

        var messages = await _db.Messages
            .Where(m => m.OffreStageId.HasValue && offreIds.Contains(m.OffreStageId.Value))
            .OrderByDescending(m => m.Horodatage)
            .ToListAsync();

        foreach (var msg in messages)
        {
            var offreId = msg.OffreStageId!.Value;
            if (!offresParId.TryGetValue(offreId, out var offre)) continue;

            var exp = NettoyerNomContact(msg.Expediteur);
            var dest = NettoyerNomContact(msg.Destinataire);
            var contact = !string.IsNullOrWhiteSpace(exp) && !nomsRecruteur.Contains(exp)
                ? exp
                : (!string.IsNullOrWhiteSpace(dest) && !nomsRecruteur.Contains(dest) ? dest : string.Empty);

            if (string.IsNullOrWhiteSpace(contact)) continue;

            var key = $"{offreId}::{contact.ToLowerInvariant()}";
            if (!threads.TryGetValue(key, out var existing))
            {
                existing = new RecruiterThreadDto
                {
                    OffreStageId = offreId,
                    OffreTitre = offre.Titre,
                    CandidatNom = contact,
                    HasCandidature = false
                };
                threads[key] = existing;
            }

            if (!existing.DernierHorodatage.HasValue || msg.Horodatage > existing.DernierHorodatage.Value)
            {
                existing.DernierHorodatage = msg.Horodatage;
                existing.DernierMessage = msg.Contenu;
            }
        }

        var ordered = threads.Values
            .OrderByDescending(t => t.DernierHorodatage ?? DateTime.MinValue)
            .ThenByDescending(t => t.HasCandidature)
            .ThenBy(t => t.CandidatNom)
            .ToList();

        return Ok(ordered);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<MessageDto>>> GetMessages(
        [FromQuery] int? offreId = null,
        [FromQuery] string? contact = null,
        [FromQuery] string? recruteurEmail = null)
    {
        var query = _db.Messages.AsQueryable();

        if (!string.IsNullOrWhiteSpace(recruteurEmail))
        {
            var emailNorm = recruteurEmail.Trim().ToLower();
            var mesOffreIds = await _db.OffresStages
                .Where(o => o.RecruteurEmail.ToLower() == emailNorm)
                .Select(o => o.Id)
                .ToListAsync();

            query = query.Where(m => m.OffreStageId.HasValue && mesOffreIds.Contains(m.OffreStageId.Value));
        }

        if (offreId.HasValue)
            query = query.Where(m => m.OffreStageId == offreId.Value);

        if (!string.IsNullOrWhiteSpace(contact))
        {
            var contactNorm = contact.Trim().ToLower();
            query = query.Where(m =>
                m.Expediteur.ToLower() == contactNorm ||
                m.Destinataire.ToLower() == contactNorm);
        }

        var msgs = await query.OrderBy(m => m.Horodatage).ToListAsync();
        return Ok(msgs.Select(m => new MessageDto
        {
            Id = m.Id,
            OffreStageId = m.OffreStageId,
            Expediteur = m.Expediteur,
            Destinataire = m.Destinataire,
            Contenu = m.Contenu,
            Horodatage = m.Horodatage,
            EstInvitationEntretien = m.EstInvitationEntretien,
            DateEntretienProposee = m.DateEntretienProposee,
            LienVisio = m.LienVisio,
            StatutEntretien = m.StatutEntretien
        }));
    }

    [HttpPost]
    public async Task<ActionResult<MessageDto>> EnvoyerMessage([FromBody] MessageDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Contenu))
            return BadRequest(new { message = "Le message ne peut pas être vide." });

        if (!dto.OffreStageId.HasValue || dto.OffreStageId.Value <= 0)
            return BadRequest(new { message = "L'offre associée au message est obligatoire." });

        if (dto.EstInvitationEntretien && !dto.DateEntretienProposee.HasValue)
            return BadRequest(new { message = "La date de l'entretien est obligatoire." });

        var expediteur = NettoyerNomContact(dto.Expediteur);
        if (string.IsNullOrWhiteSpace(expediteur))
            return BadRequest(new { message = "L'expéditeur du message est obligatoire." });

        var offre = await _db.OffresStages.FindAsync(dto.OffreStageId.Value);
        if (offre == null)
            return NotFound(new { message = "Offre de stage introuvable." });

        var destinataire = NettoyerNomContact(dto.Destinataire);
        if (string.IsNullOrWhiteSpace(destinataire))
        {
            var recruteurEmail = (offre.RecruteurEmail ?? string.Empty).Trim().ToLower();
            var recruteur = await _db.Utilisateurs
                .FirstOrDefaultAsync(u => u.Email.ToLower() == recruteurEmail);
            destinataire = recruteur?.NomComplet ?? "Équipe RH";
        }

        var statutEntretien = dto.EstInvitationEntretien
            ? (string.IsNullOrWhiteSpace(dto.StatutEntretien)
                ? "En attente de confirmation du candidat"
                : dto.StatutEntretien.Trim())
            : string.Empty;

        var msg = new Message
        {
            OffreStageId = offre.Id,
            Expediteur = expediteur,
            Destinataire = destinataire,
            Contenu = dto.Contenu.Trim(),
            Horodatage = DateTime.UtcNow,
            EstInvitationEntretien = dto.EstInvitationEntretien,
            DateEntretienProposee = dto.DateEntretienProposee,
            LienVisio = dto.EstInvitationEntretien
                ? $"https://meet.stageconnect.fr/entretien-{Guid.NewGuid().ToString("N")[..8]}"
                : null,
            StatutEntretien = statutEntretien
        };

        _db.Messages.Add(msg);
        await _db.SaveChangesAsync();

        dto.Id = msg.Id;
        dto.OffreStageId = msg.OffreStageId;
        dto.Expediteur = msg.Expediteur;
        dto.Destinataire = msg.Destinataire;
        dto.Contenu = msg.Contenu;
        dto.Horodatage = msg.Horodatage;
        dto.LienVisio = msg.LienVisio;
        dto.StatutEntretien = msg.StatutEntretien;

        await _hub.Clients.All.SendAsync("RecevoirMessage", dto);
        return Ok(dto);
    }

    [HttpPut("{id:int}/repondre-entretien")]
    public async Task<IActionResult> RepondreEntretien(int id, [FromQuery] bool accepte)
    {
        var msg = await _db.Messages.FindAsync(id);
        if (msg == null) return NotFound();

        var frCulture = CultureInfo.GetCultureInfo("fr-FR");
        string? dateTxt = null;
        if (msg.DateEntretienProposee.HasValue)
        {
            var dt = msg.DateEntretienProposee.Value;
            if (dt.Kind == DateTimeKind.Utc)
                dt = dt.ToLocalTime();

            dateTxt = dt.ToString("dd/MM/yyyy 'à' HH:mm", frCulture);
        }

        msg.StatutEntretien = accepte
            ? (dateTxt != null
                ? $"Entretien confirmé pour le {dateTxt}. Lien visio disponible."
                : "Entretien confirmé. Lien visio disponible.")
            : "Autre date demandée par le candidat.";

        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("MiseAJourEntretien", id, msg.StatutEntretien);
        return Ok(new { msg.StatutEntretien });
    }

    [HttpGet("{id:int}/ics")]
    public async Task<IActionResult> DownloadEntretienIcs(int id)
    {
        var msg = await _db.Messages.FindAsync(id);
        if (msg == null || !msg.EstInvitationEntretien || !msg.DateEntretienProposee.HasValue)
            return NotFound(new { message = "Invitation d'entretien introuvable." });

        var offre = msg.OffreStageId.HasValue
            ? await _db.OffresStages.FindAsync(msg.OffreStageId.Value)
            : null;

        var rawDate = msg.DateEntretienProposee.Value;
        var dtUtc = rawDate.Kind switch
        {
            DateTimeKind.Utc => rawDate,
            DateTimeKind.Local => rawDate.ToUniversalTime(),
            _ => DateTime.SpecifyKind(rawDate, DateTimeKind.Local).ToUniversalTime()
        };

        var summary = offre != null ? $"Entretien StageConnect — {offre.Titre}" : "Entretien StageConnect";
        var description = msg.Contenu + (string.IsNullOrWhiteSpace(msg.LienVisio) ? "" : $"\nLien visio : {msg.LienVisio}");
        var location = string.IsNullOrWhiteSpace(msg.LienVisio) ? "À confirmer" : msg.LienVisio;
        var status = msg.StatutEntretien.Contains("confirmé", StringComparison.OrdinalIgnoreCase) ? "CONFIRMED" : "TENTATIVE";

        var ics = string.Join("\r\n",
        [
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//StageConnect//Entretien//FR",
            "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH",
            "BEGIN:VEVENT",
            $"UID:stageconnect-msg-{msg.Id}@stageconnect.fr",
            $"DTSTAMP:{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}",
            $"DTSTART:{dtUtc:yyyyMMdd'T'HHmmss'Z'}",
            $"DTEND:{dtUtc.AddHours(1):yyyyMMdd'T'HHmmss'Z'}",
            $"SUMMARY:{EscapeIcs(summary)}",
            $"DESCRIPTION:{EscapeIcs(description)}",
            $"LOCATION:{EscapeIcs(location)}",
            $"STATUS:{status}",
            "END:VEVENT",
            "END:VCALENDAR",
            ""
        ]);

        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", $"entretien-stageconnect-{msg.Id}.ics");
    }

    private static string EscapeIcs(string value) =>
        (value ?? string.Empty)
            .Replace("\\", "\\\\")
            .Replace(";", "\\;")
            .Replace(",", "\\,")
            .Replace("\r\n", "\\n")
            .Replace("\n", "\\n");

    private static string NettoyerNomContact(string? nom)
    {
        if (string.IsNullOrWhiteSpace(nom)) return string.Empty;
        var clean = nom.Trim();
        var idx = clean.IndexOf(" (RH - ", StringComparison.OrdinalIgnoreCase);
        return idx > 0 ? clean[..idx].Trim() : clean;
    }
}