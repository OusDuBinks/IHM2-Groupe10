using System.ComponentModel.DataAnnotations;

namespace StageConnect.API.Models;

public class Utilisateur
{
    [Key] public int Id { get; set; }
    [Required] public string NomComplet { get; set; } = string.Empty;
    [Required] public string Email { get; set; } = string.Empty;
    [Required] public string MotDePasseHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Recruteur"; // "Recruteur" ou "Etudiant"
    public string Entreprise { get; set; } = string.Empty;
    public bool FicheEntrepriseValidee { get; set; } = true;
    public DateTime DateCreation { get; set; } = DateTime.UtcNow;
}