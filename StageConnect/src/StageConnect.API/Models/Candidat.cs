using System.ComponentModel.DataAnnotations;
namespace StageConnect.API.Models;

public class Candidat
{
    [Key] public int Id { get; set; }
    [Required] public string NomComplet { get; set; } = string.Empty;
    [Required] public string EmailUniversitaire { get; set; } = string.Empty;
    public string Diplome { get; set; } = string.Empty;
    public string Etablissement { get; set; } = string.Empty;
    public string Promotion { get; set; } = "2026-2027";
    public string CvPdfFileName { get; set; } = string.Empty;
    public int TauxCompletion { get; set; } = 10;
    public string BadgesTechniquesCsv { get; set; } = string.Empty;
    public string SoftSkillsCsv { get; set; } = string.Empty;
    public string LanguesCsv { get; set; } = string.Empty;
}

public class Candidature
{
    [Key] public int Id { get; set; }
    public int OffreStageId { get; set; }
    public int CandidatId { get; set; }
    public string MessageAccompagnement { get; set; } = string.Empty;
    public string StatutKanban { get; set; } = "Nouvelles";
    public bool CvConsulte { get; set; }
    public DateTime DateEnvoi { get; set; } = DateTime.UtcNow;
}
