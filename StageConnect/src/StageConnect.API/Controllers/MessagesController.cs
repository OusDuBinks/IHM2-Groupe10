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
        var msg = new Message
        {
            OffreStageId = dto.OffreStageId,
            Expediteur = dto.Expediteur,
            Destinataire = dto.Destinataire,
            Contenu = dto.Contenu,
            Horodatage = DateTime.UtcNow,
            EstInvitationEntretien = dto.EstInvitationEntretien,
            DateEntretienProposee = dto.DateEntretienProposee,
            LienVisio = dto.EstInvitationEntretien
                ? $"https://meet.stageconnect.fr/entretien-{Guid.NewGuid().ToString("N")[..8]}"
                : null,
            StatutEntretien = dto.StatutEntretien
        };

        _db.Messages.Add(msg);
        await _db.SaveChangesAsync();

        dto.Id = msg.Id;
        dto.Horodatage = msg.Horodatage;
        dto.LienVisio = msg.LienVisio;

        await _hub.Clients.All.SendAsync("RecevoirMessage", dto);
        return Ok(dto);
    }

    [HttpPut("{id:int}/repondre-entretien")]
    public async Task<IActionResult> RepondreEntretien(int id, [FromQuery] bool accepte)
    {
        var msg = await _db.Messages.FindAsync(id);
        if (msg == null) return NotFound();

        msg.StatutEntretien = accepte
            ? $"Entretien confirmé pour le {msg.DateEntretienProposee:dd/MM à HH:mm}. Lien visio disponible."
            : "Autre date demandée par le candidat.";

        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("MiseAJourEntretien", id, msg.StatutEntretien);
        return Ok(new { msg.StatutEntretien });
    }
}