using System.ComponentModel.DataAnnotations;

namespace StageConnect.API.Models;

public class OffreStage
{
    [Key] public int Id { get; set; }
    [Required] public string Titre { get; set; } = string.Empty;
    [Required] public string Entreprise { get; set; } = string.Empty;
    public string RecruteurEmail { get; set; } = string.Empty;
    public string TypeContrat { get; set; } = "Stage de fin d'études";
    public string Localisation { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int DureeMois { get; set; } = 6;
    public decimal Gratification { get; set; }
    public bool TeletravailAutorise { get; set; }
    public string Statut { get; set; } = "Active";
    public string BadgesCsv { get; set; } = string.Empty;
    public DateTime DatePublication { get; set; } = DateTime.UtcNow;
    public int NombreVues { get; set; }
    public DateTime? DateDebut { get; set; }
}