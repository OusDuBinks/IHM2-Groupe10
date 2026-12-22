namespace StageConnect.Shared.Dtos;

public class LoginRequestDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string MotDePasse { get; set; } = string.Empty;
}

public class RegisterRequestDto
{
    public string NomComplet { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string MotDePasse { get; set; } = string.Empty;
    public string Entreprise { get; set; } = string.Empty;
    public string Role { get; set; } = "Etudiant";
    public string Diplome { get; set; } = "Master Informatique";
    public string Etablissement { get; set; } = "UGA";
}

public class UpdateProfileRequestDto
{
    public string NomComplet { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Diplome { get; set; } = string.Empty;
    public string Etablissement { get; set; } = string.Empty;
    public List<string> BadgesTechniques { get; set; } = new();
}

public class LoginResponseDto
{
    public int EtudiantId { get; set; }
    public string NomComplet { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Etudiant";
    public string Entreprise { get; set; } = string.Empty;
    public string Diplome { get; set; } = string.Empty;
    public string Etablissement { get; set; } = string.Empty;
    public string Formation { get; set; } = string.Empty;
    public string CvPdfFileName { get; set; } = "Aucun CV importé";
    public int TauxCompletion { get; set; } = 70;
    public List<string> BadgesTechniques { get; set; } = new();
    public string? Token { get; set; }
}