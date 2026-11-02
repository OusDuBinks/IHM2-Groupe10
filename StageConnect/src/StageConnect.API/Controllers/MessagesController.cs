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
    public async Task<ActionResult<IEnumerable<MessageDto>>> GetMessages()
    {
        var msgs = await _db.Messages.OrderBy(m => m.Horodatage).ToListAsync();
        return Ok(msgs.Select(m => new MessageDto
        {
            Id = m.Id, Expediteur = m.Expediteur, Destinataire = m.Destinataire, Contenu = m.Contenu,
            Horodatage = m.Horodatage, EstInvitationEntretien = m.EstInvitationEntretien,
            DateEntretienProposee = m.DateEntretienProposee, LienVisio = m.LienVisio, StatutEntretien = m.StatutEntretien
        }));
    }

    [HttpPost]
    public async Task<ActionResult<MessageDto>> EnvoyerMessage([FromBody] MessageDto dto)
    {
        var msg = new Message
        {
            Expediteur = dto.Expediteur, Destinataire = dto.Destinataire, Contenu = dto.Contenu,
            Horodatage = DateTime.UtcNow, EstInvitationEntretien = dto.EstInvitationEntretien,
            DateEntretienProposee = dto.DateEntretienProposee,
            LienVisio = dto.EstInvitationEntretien ? "https://meet.stageconnect.fr/entretien-thomas" : null,
            StatutEntretien = dto.StatutEntretien
        };
        _db.Messages.Add(msg);
        await _db.SaveChangesAsync();
        dto.Id = msg.Id; dto.Horodatage = msg.Horodatage; dto.LienVisio = msg.LienVisio;
        await _hub.Clients.All.SendAsync("RecevoirMessage", dto);
        return Ok(dto);
    }

    [HttpPut("{id:int}/repondre-entretien")]
    public async Task<IActionResult> RepondreEntretien(int id, [FromQuery] bool accepte)
    {
        var msg = await _db.Messages.FindAsync(id);
        if (msg == null) return NotFound();
        msg.StatutEntretien = accepte
            ? $"Entretien confirme pour le {msg.DateEntretienProposee:dd/MM a HH:mm}. Lien visio disponible."
            : "Autre date demandee par le candidat.";
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("MiseAJourEntretien", id, msg.StatutEntretien);
        return Ok(new { msg.StatutEntretien });
    }
}
