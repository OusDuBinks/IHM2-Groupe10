namespace StageConnect.Shared.Dtos;

public class ConversationDto
{
    public int OffreStageId { get; set; }
    public string Entreprise { get; set; } = string.Empty;
    public string RecruteurNom { get; set; } = string.Empty;
    public string OffreTitre { get; set; } = string.Empty;
    public string TitreAffiche => $"{Entreprise} — {RecruteurNom}";
}