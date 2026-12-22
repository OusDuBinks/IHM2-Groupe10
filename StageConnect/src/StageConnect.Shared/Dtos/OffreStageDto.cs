namespace StageConnect.Shared.Dtos;

public class OffreStageDto
{
    public int Id { get; set; }
    public string Titre { get; set; } = string.Empty;
    public string Entreprise { get; set; } = string.Empty;
    public string TypeContrat { get; set; } = "Stage de fin d'études";
    public string Localisation { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int DureeMois { get; set; } = 6;
    public decimal Gratification { get; set; }
    public bool TeletravailAutorise { get; set; }
    public DateTime? DateDebut { get; set; }
    public string Statut { get; set; } = "Active";
    public List<string> BadgesCompetences { get; set; } = new();
    public DateTime DatePublication { get; set; } = DateTime.UtcNow;
    public int NombreVues { get; set; }
    public string? RecruteurEmail { get; set; }
}

public class AlumniPostDto
{
    public int Id { get; set; }
    public string AuteurNom { get; set; } = string.Empty;
    public string AuteurRole { get; set; } = string.Empty;
    public string Entreprise { get; set; } = string.Empty;
    public string Titre { get; set; } = string.Empty;
    public string Contenu { get; set; } = string.Empty;
    public int Likes { get; set; }
    public bool EstLike { get; set; }
}

public class CandidatureDto
{
    public int Id { get; set; }
    public int OffreStageId { get; set; }
    public string OffreTitre { get; set; } = string.Empty;
    public string Entreprise { get; set; } = string.Empty;
    public int CandidatId { get; set; }
    public string CandidatNom { get; set; } = string.Empty;
    public string CandidatCvFileName { get; set; } = string.Empty;
    public bool CvDisponible { get; set; }
    public int? ScoreMatching { get; set; }
    public List<string> CandidatBadges { get; set; } = new();
    public string MessageAccompagnement { get; set; } = string.Empty;
    public string StatutKanban { get; set; } = "Nouvelles";
    public bool CvConsulte { get; set; }
    public DateTime DateEnvoi { get; set; } = DateTime.UtcNow;
}

public class MessageDto
{
    public int Id { get; set; }
    public int? OffreStageId { get; set; }
    public string Expediteur { get; set; } = string.Empty;
    public string Destinataire { get; set; } = string.Empty;
    public string Contenu { get; set; } = string.Empty;
    public DateTime Horodatage { get; set; } = DateTime.UtcNow;
    public bool EstLu { get; set; }
    public bool EstInvitationEntretien { get; set; }
    public DateTime? DateEntretienProposee { get; set; }
    public string? LienVisio { get; set; }
    public string StatutEntretien { get; set; } = "En attente de confirmation du candidat";
    public string? RecruteurEmail { get; set; }
}