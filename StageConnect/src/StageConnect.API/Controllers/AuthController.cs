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

    public record RegisterRequest(string NomComplet, string Email, string MotDePasse, string Role, string? Entreprise);
    public record LoginRequest(string Email, string MotDePasse);

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        var role = string.IsNullOrWhiteSpace(req.Role) ? "Recruteur" : req.Role.Trim();

        // 1. Vérification des champs manquants
        if (string.IsNullOrWhiteSpace(req.NomComplet))
            return BadRequest(new { message = "Le nom complet est obligatoire." });

        if (role == "Recruteur" && string.IsNullOrWhiteSpace(req.Entreprise))
            return BadRequest(new { message = "Le nom de l'entreprise est obligatoire pour un compte recruteur." });

        if (string.IsNullOrWhiteSpace(req.Email) || !Regex.IsMatch(req.Email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            return BadRequest(new { message = "Veuillez saisir une adresse e-mail valide (ex : prenom.nom@entreprise.fr)." });

        // 2. Vérification du format du mot de passe
        if (!IsPasswordValid(req.MotDePasse, out var pwdError))
            return BadRequest(new { message = pwdError });

        var emailNorm = req.Email.Trim().ToLower();
        if (await _db.Utilisateurs.AnyAsync(u => u.Email.ToLower() == emailNorm))
            return Conflict(new { message = "Un compte existe déjà avec cette adresse e-mail." });

        var user = new Utilisateur
        {
            NomComplet = req.NomComplet.Trim(),
            Email = emailNorm,
            MotDePasseHash = HashPassword(req.MotDePasse),
            Role = role,
            Entreprise = string.IsNullOrWhiteSpace(req.Entreprise) ? "Non renseignée" : req.Entreprise.Trim(),
            FicheEntrepriseValidee = true
        };

        _db.Utilisateurs.Add(user);

        if (user.Role == "Etudiant" && !await _db.Candidats.AnyAsync(c => c.EmailUniversitaire.ToLower() == emailNorm))
        {
            _db.Candidats.Add(new Candidat
            {
                NomComplet = user.NomComplet,
                EmailUniversitaire = user.Email,
                Diplome = "Master 1 Informatique",
                Etablissement = "UGA"
            });
        }

        await _db.SaveChangesAsync();

        return Ok(new
        {
            user.Id,
            user.NomComplet,
            user.Email,
            user.Role,
            user.Entreprise,
            user.FicheEntrepriseValidee,
            Token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user.Id}:{user.Email}:{Guid.NewGuid()}"))
        });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.MotDePasse))
            return BadRequest(new { message = "Veuillez renseigner votre adresse e-mail et votre mot de passe." });

        var emailNorm = req.Email.Trim().ToLower();
        var hash = HashPassword(req.MotDePasse);

        var user = await _db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == emailNorm && u.MotDePasseHash == hash);
        if (user == null)
            return Unauthorized(new { message = "Adresse e-mail ou mot de passe incorrect." });

        return Ok(new
        {
            user.Id,
            user.NomComplet,
            user.Email,
            user.Role,
            user.Entreprise,
            user.FicheEntrepriseValidee,
            Token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user.Id}:{user.Email}:{Guid.NewGuid()}"))
        });
    }

    private static bool IsPasswordValid(string? password, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            errorMessage = "Le mot de passe est obligatoire.";
            return false;
        }
        if (password.Length < 8)
        {
            errorMessage = "Le mot de passe doit contenir au moins 8 caractères.";
            return false;
        }
        if (!Regex.IsMatch(password, "[A-Z]"))
        {
            errorMessage = "Le mot de passe doit contenir au moins une lettre majuscule.";
            return false;
        }
        if (!Regex.IsMatch(password, "[a-z]"))
        {
            errorMessage = "Le mot de passe doit contenir au moins une lettre minuscule.";
            return false;
        }
        if (!Regex.IsMatch(password, "[0-9]"))
        {
            errorMessage = "Le mot de passe doit contenir au moins un chiffre.";
            return false;
        }
        if (!Regex.IsMatch(password, @"[^a-zA-Z0-9]"))
        {
            errorMessage = "Le mot de passe doit contenir au moins un caractère spécial (ex : !, @, #, ?).";
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    private static string HashPassword(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes);
    }
}