using System.ComponentModel.DataAnnotations;
namespace StageConnect.API.Models;

public class Message
{
    [Key] public int Id { get; set; }
    public int? OffreStageId { get; set; }
    public string Expediteur { get; set; } = string.Empty;
    public string Destinataire { get; set; } = string.Empty;
    public string Contenu { get; set; } = string.Empty;
    public DateTime Horodatage { get; set; } = DateTime.UtcNow;
    public bool EstInvitationEntretien { get; set; }
    public DateTime? DateEntretienProposee { get; set; }
    public string? LienVisio { get; set; }
    public string StatutEntretien { get; set; } = "En attente de confirmation du candidat";
    public bool EstLu { get; set; }
}