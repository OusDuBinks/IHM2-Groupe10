using System.Globalization;
using System.Text;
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
public class MessagesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<ChatHub> _hub;

    public MessagesController(AppDbContext db, IHubContext<ChatHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    [Authorize(Roles = "Etudiant")]
    [HttpGet("conversations")]
    public async Task<ActionResult<IEnumerable<ConversationDto>>> GetConversations([FromQuery] int? candidatId = null)
    {
        var myEtudiantId = User.GetEtudiantId();
        if (candidatId.HasValue && candidatId.Value != myEtudiantId)
            return Forbid();

        var candidat = await _db.Candidats.FindAsync(myEtudiantId);
        if (candidat == null)
            return NotFound(new { message = "Candidat introuvable." });

        var offreIdsFromCandidatures = await _db.Candidatures
            .Where(c => c.CandidatId == myEtudiantId)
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

        var offreIds = offreIdsFromCandidatures.Concat(offreIdsFromMessages).Distinct().ToList();
        if (offreIds.Count == 0)
            return Ok(new List<ConversationDto>());

        var offres = await _db.OffresStages.Where(o => offreIds.Contains(o.Id)).ToListAsync();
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

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var myNameNorm = User.GetFullName().ToLowerInvariant();
        if (User.IsRecruteur())
        {
            var myEmail = User.GetEmail();
            var mesOffreIds = await _db.OffresStages
                .Where(o => o.RecruteurEmail.ToLower() == myEmail)
                .Select(o => o.Id)
                .ToListAsync();

            var count = mesOffreIds.Count == 0
                ? 0
                : await _db.Messages.CountAsync(m =>
                    m.OffreStageId.HasValue &&
                    mesOffreIds.Contains(m.OffreStageId.Value) &&
                    !m.EstLu &&
                    (m.Destinataire.ToLower() == myNameNorm || m.Destinataire.ToLower() == "équipe rh"));

            return Ok(new { total = count });
        }

        var studentCount = await _db.Messages.CountAsync(m =>
            !m.EstLu && m.Destinataire.ToLower() == myNameNorm);

        return Ok(new { total = studentCount });
    }

    [HttpPut("mark-read")]
    public async Task<IActionResult> MarkThreadAsRead(
        [FromQuery] int offreId,
        [FromQuery] string? contact = null)
    {
        if (offreId <= 0) return BadRequest();

        var offre = await _db.OffresStages.FindAsync(offreId);
        if (offre == null) return NotFound();

        var myNameNorm = User.GetFullName().ToLowerInvariant();
        IQueryable<Message> query = _db.Messages.Where(m => m.OffreStageId == offreId && !m.EstLu);

        if (User.IsRecruteur())
        {
            if (!offre.RecruteurEmail.Equals(User.GetEmail(), StringComparison.OrdinalIgnoreCase))
                return Forbid();

            query = query.Where(m =>
                m.Destinataire.ToLower() == myNameNorm ||
                m.Destinataire.ToLower() == "équipe rh");

            if (!string.IsNullOrWhiteSpace(contact))
            {
                var contactNorm = contact.Trim().ToLowerInvariant();
                query = query.Where(m => m.Expediteur.ToLower() == contactNorm);
            }
        }
        else
        {
            query = query.Where(m => m.Destinataire.ToLower() == myNameNorm);
        }

        var unread = await query.ToListAsync();
        foreach (var m in unread) m.EstLu = true;
        if (unread.Count > 0) await _db.SaveChangesAsync();

        return Ok(new { marked = unread.Count });
    }

    [Authorize(Roles = "Recruteur")]
    [HttpGet("threads")]
    public async Task<ActionResult<IEnumerable<RecruiterThreadDto>>> GetRecruiterThreads([FromQuery] string? recruteurEmail = null)
    {
        var emailNorm = User.GetEmail();
        if (!string.IsNullOrWhiteSpace(recruteurEmail) &&
            !recruteurEmail.Trim().Equals(emailNorm, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        var offres = await _db.OffresStages
            .Where(o => o.RecruteurEmail.ToLower() == emailNorm)
            .ToListAsync();

        if (offres.Count == 0)
            return Ok(new List<RecruiterThreadDto>());

        var offreIds = offres.Select(o => o.Id).ToList();
        var offresParId = offres.ToDictionary(o => o.Id);

        var nomsRecruteur = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Équipe RH" };
        var myName = User.GetFullName();
        if (!string.IsNullOrWhiteSpace(myName)) nomsRecruteur.Add(myName);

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
            var expEstRh = nomsRecruteur.Contains(exp);
            var destEstRh = nomsRecruteur.Contains(dest);

            var contact = !string.IsNullOrWhiteSpace(exp) && !expEstRh
                ? exp
                : (!string.IsNullOrWhiteSpace(dest) && !destEstRh ? dest : string.Empty);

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

            if (!msg.EstLu && !expEstRh && destEstRh)
                existing.NbNonLus++;

            var dtUtc = AsUtc(msg.Horodatage);
            if (!existing.DernierHorodatage.HasValue || dtUtc > existing.DernierHorodatage.Value)
            {
                existing.DernierHorodatage = dtUtc;
                existing.DernierMessage = msg.Contenu;
            }
        }

        var ordered = threads.Values
            .OrderByDescending(t => t.DernierHorodatage ?? DateTime.MinValue)
            .ThenByDescending(t => t.NbNonLus)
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

            if (offreId.HasValue && !mesOffreIds.Contains(offreId.Value))
                return Forbid();

            query = query.Where(m => m.OffreStageId.HasValue && mesOffreIds.Contains(m.OffreStageId.Value));
            if (offreId.HasValue) query = query.Where(m => m.OffreStageId == offreId.Value);

            if (!string.IsNullOrWhiteSpace(contact))
            {
                var contactNorm = contact.Trim().ToLowerInvariant();
                query = query.Where(m =>
                    m.Expediteur.ToLower() == contactNorm ||
                    m.Destinataire.ToLower() == contactNorm);
            }
        }
        else if (User.IsEtudiant())
        {
            var myNameNorm = User.GetFullName().ToLowerInvariant();
            if (offreId.HasValue) query = query.Where(m => m.OffreStageId == offreId.Value);
            query = query.Where(m =>
                m.Expediteur.ToLower() == myNameNorm ||
                m.Destinataire.ToLower() == myNameNorm);
        }
        else
        {
            return Forbid();
        }

        var msgs = await query.OrderBy(m => m.Horodatage).ToListAsync();
        return Ok(msgs.Select(MapMessageDto));
    }

    [HttpPost]
    public async Task<ActionResult<MessageDto>> EnvoyerMessage([FromBody] MessageDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Contenu))
            return BadRequest(new { message = "Le message ne peut pas être vide." });

        if (!dto.OffreStageId.HasValue || dto.OffreStageId.Value <= 0)
            return BadRequest(new { message = "L'offre associée au message est obligatoire." });

        var offre = await _db.OffresStages.FindAsync(dto.OffreStageId.Value);
        if (offre == null)
            return NotFound(new { message = "Offre de stage introuvable." });

        var expediteur = User.GetFullName();
        var myEmail = User.GetEmail();
        string destinataire;
        string? destEmail;

        if (User.IsRecruteur())
        {
            if (!offre.RecruteurEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase))
                return Forbid();

            destinataire = NettoyerNomContact(dto.Destinataire);
            if (string.IsNullOrWhiteSpace(destinataire))
                return BadRequest(new { message = "Le destinataire du message est obligatoire." });

            var destNorm = destinataire.ToLowerInvariant();
            var candUser = await _db.Utilisateurs
                .FirstOrDefaultAsync(u => u.NomComplet.ToLower() == destNorm);
            destEmail = candUser?.Email;
        }
        else if (User.IsEtudiant())
        {
            if (dto.EstInvitationEntretien)
                return Forbid();

            var recEmailNorm = (offre.RecruteurEmail ?? string.Empty).Trim().ToLowerInvariant();
            var recruteur = await _db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == recEmailNorm);
            destinataire = recruteur?.NomComplet ?? "Équipe RH";
            destEmail = recruteur?.Email ?? offre.RecruteurEmail;
        }
        else
        {
            return Forbid();
        }

        DateTime? dateEntretienUtc = null;
        if (dto.EstInvitationEntretien)
        {
            if (!dto.DateEntretienProposee.HasValue)
                return BadRequest(new { message = "La date de l'entretien est obligatoire." });

            dateEntretienUtc = NormalizeToUtc(dto.DateEntretienProposee.Value);
            if (dateEntretienUtc.Value < DateTime.UtcNow.AddMinutes(-2))
                return BadRequest(new { message = "Veuillez choisir une date et une heure futures." });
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
            EstLu = false,
            EstInvitationEntretien = dto.EstInvitationEntretien,
            DateEntretienProposee = dateEntretienUtc,
            LienVisio = dto.EstInvitationEntretien
                ? $"https://meet.stageconnect.fr/entretien-{Guid.NewGuid().ToString("N")[..8]}"
                : null,
            StatutEntretien = statutEntretien
        };

        _db.Messages.Add(msg);
        await _db.SaveChangesAsync();

        var result = MapMessageDto(msg);

        var targets = new[] { myEmail, destEmail }
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(e => ChatHub.UserGroup(e!))
            .ToList();

        await _hub.Clients.Groups(targets).SendAsync("RecevoirMessage", result);
        return Ok(result);
    }

    [Authorize(Roles = "Etudiant")]
    [HttpPut("{id:int}/repondre-entretien")]
    public async Task<IActionResult> RepondreEntretien(
        int id,
        [FromQuery] bool accepte,
        [FromQuery] string? motif = null)
    {
        var msg = await _db.Messages.FindAsync(id);
        if (msg == null || !msg.EstInvitationEntretien) return NotFound();

        if (!msg.Destinataire.Equals(User.GetFullName(), StringComparison.OrdinalIgnoreCase))
            return Forbid();

        var frCulture = CultureInfo.GetCultureInfo("fr-FR");
        string? dateTxt = null;
        if (msg.DateEntretienProposee.HasValue)
        {
            var dtParis = ConvertUtcToParis(AsUtc(msg.DateEntretienProposee.Value));
            dateTxt = dtParis.ToString("dd/MM/yyyy 'à' HH:mm", frCulture);
        }

        var motifClean = string.IsNullOrWhiteSpace(motif) ? null : motif.Trim();

        if (accepte)
        {
            msg.StatutEntretien = dateTxt != null
                ? $"Entretien confirmé pour le {dateTxt}. Lien visio disponible."
                : "Entretien confirmé. Lien visio disponible.";
        }
        else
        {
            msg.StatutEntretien = motifClean != null
                ? $"Autre date demandée par le candidat ({motifClean})."
                : "Autre date demandée par le candidat.";
        }

        Message? replyMsg = null;
        OffreStage? offre = msg.OffreStageId.HasValue
            ? await _db.OffresStages.FindAsync(msg.OffreStageId.Value)
            : null;

        if (!accepte && motifClean != null && msg.OffreStageId.HasValue)
        {
            replyMsg = new Message
            {
                OffreStageId = msg.OffreStageId.Value,
                Expediteur = User.GetFullName(),
                Destinataire = msg.Expediteur,
                Contenu = $"Je souhaiterais proposer une autre date pour l'entretien{(dateTxt != null ? $" (initialement prévu le {dateTxt})" : "")} : {motifClean}",
                Horodatage = DateTime.UtcNow,
                EstLu = false,
                EstInvitationEntretien = false
            };
            _db.Messages.Add(replyMsg);
        }

        await _db.SaveChangesAsync();

        var targets = new[] { User.GetEmail(), offre?.RecruteurEmail }
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(e => ChatHub.UserGroup(e!))
            .ToList();

        await _hub.Clients.Groups(targets).SendAsync("MiseAJourEntretien", id, msg.StatutEntretien);
        if (replyMsg != null)
        {
            await _hub.Clients.Groups(targets).SendAsync("RecevoirMessage", MapMessageDto(replyMsg));
        }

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

        var myName = User.GetFullName();
        var authorized =
            (User.IsRecruteur() && offre != null && offre.RecruteurEmail.Equals(User.GetEmail(), StringComparison.OrdinalIgnoreCase)) ||
            msg.Expediteur.Equals(myName, StringComparison.OrdinalIgnoreCase) ||
            msg.Destinataire.Equals(myName, StringComparison.OrdinalIgnoreCase);

        if (!authorized) return Forbid();

        var dtUtc = AsUtc(msg.DateEntretienProposee.Value);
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

    private static MessageDto MapMessageDto(Message m) => new()
    {
        Id = m.Id,
        OffreStageId = m.OffreStageId,
        Expediteur = m.Expediteur,
        Destinataire = m.Destinataire,
        Contenu = m.Contenu,
        Horodatage = AsUtc(m.Horodatage),
        EstLu = m.EstLu,
        EstInvitationEntretien = m.EstInvitationEntretien,
        DateEntretienProposee = m.DateEntretienProposee.HasValue ? AsUtc(m.DateEntretienProposee.Value) : null,
        LienVisio = m.LienVisio,
        StatutEntretien = m.StatutEntretien
    };

    private static DateTime AsUtc(DateTime dt) =>
        dt.Kind switch
        {
            DateTimeKind.Utc => dt,
            DateTimeKind.Local => dt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };

    private static DateTime NormalizeToUtc(DateTime dt)
    {
        if (dt.Kind == DateTimeKind.Utc) return dt;
        if (dt.Kind == DateTimeKind.Local) return dt.ToUniversalTime();
        // Horodatage sans fuseau envoyé par un ancien client : interprété en heure de Paris
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(dt, DateTimeKind.Unspecified), GetParisTimeZone());
    }

    private static DateTime ConvertUtcToParis(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(AsUtc(utc), GetParisTimeZone());

    private static TimeZoneInfo GetParisTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"); }
        catch
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time"); }
            catch { return TimeZoneInfo.Local; }
        }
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