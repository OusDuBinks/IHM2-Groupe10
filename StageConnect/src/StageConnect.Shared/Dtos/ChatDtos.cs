namespace StageConnect.Shared.Dtos;

public class ConversationDto
{
    public int OffreStageId { get; set; }
    public string Entreprise { get; set; } = string.Empty;
    public string RecruteurNom { get; set; } = string.Empty;
    public string OffreTitre { get; set; } = string.Empty;
    public string TitreAffiche => $"{Entreprise} — {RecruteurNom}";
}

public class RecruiterThreadDto
{
    public int OffreStageId { get; set; }
    public string OffreTitre { get; set; } = string.Empty;
    public string CandidatNom { get; set; } = string.Empty;
    public bool HasCandidature { get; set; }
    public string DernierMessage { get; set; } = string.Empty;
    public DateTime? DernierHorodatage { get; set; }
    public int NbNonLus { get; set; }
}