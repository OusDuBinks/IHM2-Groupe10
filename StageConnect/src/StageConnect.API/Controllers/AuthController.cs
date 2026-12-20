using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Data;
using StageConnect.API.Models;

namespace StageConnect.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    public AuthController(AppDbContext db) => _db = db;

    public record RegisterRequest(
        string? NomComplet,
        string? Email,
        string? MotDePasse,
        string? Password,
        string? Role,
        string? Entreprise,
        string? Diplome,
        string? Etablissement);

    public record LoginRequest(string? Email, string? MotDePasse, string? Password);

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        var role = string.IsNullOrWhiteSpace(req.Role) ? "Etudiant" : req.Role.Trim();
        var motDePasse = !string.IsNullOrWhiteSpace(req.MotDePasse) ? req.MotDePasse : req.Password;

        if (string.IsNullOrWhiteSpace(req.NomComplet))
            return BadRequest(new { message = "Le nom complet est obligatoire." });

        if (role.Equals("Recruteur", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(req.Entreprise))
            return BadRequest(new { message = "Le nom de l'entreprise est obligatoire pour un compte recruteur." });

        if (string.IsNullOrWhiteSpace(req.Email) || !Regex.IsMatch(req.Email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            return BadRequest(new { message = "Veuillez saisir une adresse e-mail valide (ex : prenom.nom@entreprise.fr)." });

        if (!IsPasswordValid(motDePasse, out var pwdError))
            return BadRequest(new { message = pwdError });

        var emailNorm = req.Email.Trim().ToLower();
        if (await _db.Utilisateurs.AnyAsync(u => u.Email.ToLower() == emailNorm))
            return Conflict(new { message = "Un compte existe déjà avec cette adresse e-mail." });

        var estRecruteur = role.Equals("Recruteur", StringComparison.OrdinalIgnoreCase);

        var user = new Utilisateur
        {
            NomComplet = req.NomComplet.Trim(),
            Email = emailNorm,
            MotDePasseHash = HashPassword(motDePasse!),
            Role = estRecruteur ? "Recruteur" : "Etudiant",
            Entreprise = string.IsNullOrWhiteSpace(req.Entreprise)
                ? (estRecruteur ? "Non renseignée" : (req.Etablissement?.Trim() ?? "UGA"))
                : req.Entreprise.Trim(),
            FicheEntrepriseValidee = true
        };

        _db.Utilisateurs.Add(user);

        Candidat? candidat = null;
        if (!estRecruteur)
        {
            candidat = await _db.Candidats.FirstOrDefaultAsync(c => c.EmailUniversitaire.ToLower() == emailNorm);
            if (candidat == null)
            {
                candidat = new Candidat
                {
                    NomComplet = user.NomComplet,
                    EmailUniversitaire = user.Email,
                    Diplome = string.IsNullOrWhiteSpace(req.Diplome) ? "Master Informatique" : req.Diplome.Trim(),
                    Etablissement = string.IsNullOrWhiteSpace(req.Etablissement) ? "UGA" : req.Etablissement.Trim(),
                    CvPdfFileName = "Aucun CV importé",
                    TauxCompletion = 70,
                    BadgesTechniquesCsv = "C#,.NET MAUI,SQL"
                };
                _db.Candidats.Add(candidat);

                _db.Messages.Add(new Message
                {
                    Expediteur = "Valérie Perrin (RH - Sopra Steria)",
                    Destinataire = user.NomComplet,
                    Contenu = $"Bienvenue sur StageConnect {user.NomComplet} ! N'hésitez pas à me contacter pour vos questions sur nos offres.",
                    EstInvitationEntretien = false,
                    Horodatage = DateTime.UtcNow
                });
            }
        }

        await _db.SaveChangesAsync();
        return Ok(BuildAuthResponse(user, candidat));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var motDePasse = !string.IsNullOrWhiteSpace(req.MotDePasse) ? req.MotDePasse : req.Password;
        if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(motDePasse))
            return BadRequest(new { message = "Veuillez renseigner votre adresse e-mail et votre mot de passe." });

        var emailNorm = req.Email.Trim().ToLower();
        var hash = HashPassword(motDePasse);

        var user = await _db.Utilisateurs.FirstOrDefaultAsync(u =>
            u.Email.ToLower() == emailNorm && u.MotDePasseHash == hash);

        if (user == null)
            return Unauthorized(new { message = "Adresse e-mail ou mot de passe incorrect." });

        Candidat? candidat = null;
        if (user.Role.Equals("Etudiant", StringComparison.OrdinalIgnoreCase))
        {
            candidat = await _db.Candidats.FirstOrDefaultAsync(c => c.EmailUniversitaire.ToLower() == emailNorm);
        }

        return Ok(BuildAuthResponse(user, candidat));
    }

    private static object BuildAuthResponse(Utilisateur user, Candidat? candidat) => new
    {
        user.Id,
        EtudiantId = candidat?.Id ?? 0,
        user.NomComplet,
        user.Email,
        user.Role,
        user.Entreprise,
        user.FicheEntrepriseValidee,
        Token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user.Id}:{user.Email}:{Guid.NewGuid()}")),
        Diplome = candidat?.Diplome ?? string.Empty,
        Etablissement = candidat?.Etablissement ?? string.Empty,
        Formation = candidat != null ? $"{candidat.Diplome} — {candidat.Etablissement}" : user.Entreprise,
        CvPdfFileName = candidat?.CvPdfFileName ?? "Aucun CV importé",
        TauxCompletion = candidat?.TauxCompletion ?? 100,
        BadgesTechniques = (candidat?.BadgesTechniquesCsv ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList()
    };

    private static bool IsPasswordValid(string? password, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(password)) { errorMessage = "Le mot de passe est obligatoire."; return false; }
        if (password.Length < 8) { errorMessage = "Le mot de passe doit contenir au moins 8 caractères."; return false; }
        if (!Regex.IsMatch(password, "[A-Z]")) { errorMessage = "Le mot de passe doit contenir au moins une lettre majuscule."; return false; }
        if (!Regex.IsMatch(password, "[a-z]")) { errorMessage = "Le mot de passe doit contenir au moins une lettre minuscule."; return false; }
        if (!Regex.IsMatch(password, "[0-9]")) { errorMessage = "Le mot de passe doit contenir au moins un chiffre."; return false; }
        if (!Regex.IsMatch(password, @"[^a-zA-Z0-9]")) { errorMessage = "Le mot de passe doit contenir au moins un caractère spécial (ex : !, @, #, ?)."; return false; }
        errorMessage = string.Empty;
        return true;
    }

    public static string HashPassword(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes);
    }
}