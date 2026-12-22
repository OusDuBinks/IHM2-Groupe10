using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StageConnect.API.Auth;
using StageConnect.API.Data;
using StageConnect.API.Models;

namespace StageConnect.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private static readonly PasswordHasher<Utilisateur> Hasher = new();
    private readonly AppDbContext _db;
    private readonly TokenService _tokens;

    public AuthController(AppDbContext db, TokenService tokens)
    {
        _db = db;
        _tokens = tokens;
    }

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

    [AllowAnonymous]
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

        var emailNorm = req.Email.Trim().ToLowerInvariant();
        if (await _db.Utilisateurs.AnyAsync(u => u.Email.ToLower() == emailNorm))
            return Conflict(new { message = "Un compte existe déjà avec cette adresse e-mail." });

        var estRecruteur = role.Equals("Recruteur", StringComparison.OrdinalIgnoreCase);

        var user = new Utilisateur
        {
            NomComplet = req.NomComplet.Trim(),
            Email = emailNorm,
            Role = estRecruteur ? "Recruteur" : "Etudiant",
            Entreprise = string.IsNullOrWhiteSpace(req.Entreprise)
                ? (estRecruteur ? "Non renseignée" : (req.Etablissement?.Trim() ?? "UGA"))
                : req.Entreprise.Trim(),
            FicheEntrepriseValidee = true
        };
        user.MotDePasseHash = Hasher.HashPassword(user, motDePasse!);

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

                var offreAccueil = await _db.OffresStages
                    .FirstOrDefaultAsync(o => o.Statut == "Active" && o.Entreprise == "Sopra Steria")
                    ?? await _db.OffresStages.FirstOrDefaultAsync(o => o.Statut == "Active");

                if (offreAccueil != null)
                {
                    var recruteurEmail = (offreAccueil.RecruteurEmail ?? string.Empty).Trim().ToLowerInvariant();
                    var recruteurAccueil = await _db.Utilisateurs
                        .FirstOrDefaultAsync(u => u.Email.ToLower() == recruteurEmail);

                    _db.Messages.Add(new Message
                    {
                        OffreStageId = offreAccueil.Id,
                        Expediteur = recruteurAccueil?.NomComplet ?? "Valérie Perrin",
                        Destinataire = user.NomComplet,
                        Contenu = $"Bienvenue sur StageConnect {user.NomComplet} ! N'hésitez pas à me contacter pour vos questions sur nos offres.",
                        EstInvitationEntretien = false,
                        EstLu = false,
                        Horodatage = DateTime.UtcNow
                    });
                }
            }
        }

        await _db.SaveChangesAsync();

        var token = _tokens.CreateToken(user, candidat);
        TokenService.AppendAuthCookie(Response, Request, token);
        return Ok(BuildAuthResponse(user, candidat, token));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var motDePasse = !string.IsNullOrWhiteSpace(req.MotDePasse) ? req.MotDePasse : req.Password;
        if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(motDePasse))
            return BadRequest(new { message = "Veuillez renseigner votre adresse e-mail et votre mot de passe." });

        var emailNorm = req.Email.Trim().ToLowerInvariant();
        var user = await _db.Utilisateurs.FirstOrDefaultAsync(u => u.Email.ToLower() == emailNorm);

        if (user == null || !VerifyPassword(user, motDePasse, out var needsRehash))
            return Unauthorized(new { message = "Adresse e-mail ou mot de passe incorrect." });

        if (needsRehash)
        {
            user.MotDePasseHash = Hasher.HashPassword(user, motDePasse);
            await _db.SaveChangesAsync();
        }

        Candidat? candidat = null;
        if (user.Role.Equals("Etudiant", StringComparison.OrdinalIgnoreCase))
        {
            candidat = await _db.Candidats.FirstOrDefaultAsync(c => c.EmailUniversitaire.ToLower() == emailNorm);
        }

        var token = _tokens.CreateToken(user, candidat);
        TokenService.AppendAuthCookie(Response, Request, token);
        return Ok(BuildAuthResponse(user, candidat, token));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var userId = User.GetUserId();
        var user = await _db.Utilisateurs.FindAsync(userId);
        if (user == null)
        {
            TokenService.ClearAuthCookie(Response, Request);
            return Unauthorized(new { message = "Session expirée." });
        }

        Candidat? candidat = null;
        if (user.Role.Equals("Etudiant", StringComparison.OrdinalIgnoreCase))
        {
            var emailNorm = user.Email.Trim().ToLowerInvariant();
            candidat = await _db.Candidats.FirstOrDefaultAsync(c => c.EmailUniversitaire.ToLower() == emailNorm);
        }

        return Ok(BuildAuthResponse(user, candidat, token: null));
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        TokenService.ClearAuthCookie(Response, Request);
        return NoContent();
    }

    private static object BuildAuthResponse(Utilisateur user, Candidat? candidat, string? token) => new
    {
        user.Id,
        EtudiantId = candidat?.Id ?? 0,
        user.NomComplet,
        user.Email,
        user.Role,
        user.Entreprise,
        user.FicheEntrepriseValidee,
        Token = token,
        Diplome = candidat?.Diplome ?? string.Empty,
        Etablissement = candidat?.Etablissement ?? string.Empty,
        Formation = candidat != null ? $"{candidat.Diplome} — {candidat.Etablissement}" : user.Entreprise,
        CvPdfFileName = candidat?.CvPdfFileName ?? "Aucun CV importé",
        TauxCompletion = candidat?.TauxCompletion ?? 100,
        BadgesTechniques = (candidat?.BadgesTechniquesCsv ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList()
    };

    private static bool VerifyPassword(Utilisateur user, string password, out bool needsRehash)
    {
        needsRehash = false;
        if (string.IsNullOrWhiteSpace(user.MotDePasseHash))
            return false;

        if (Regex.IsMatch(user.MotDePasseHash, @"^[0-9a-fA-F]{64}$"))
        {
            var legacyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
            var match = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(legacyHash),
                Encoding.UTF8.GetBytes(user.MotDePasseHash.ToUpperInvariant()));
            if (match) needsRehash = true;
            return match;
        }

        try
        {
            var result = Hasher.VerifyHashedPassword(user, user.MotDePasseHash, password);
            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                needsRehash = true;
                return true;
            }
            return result == PasswordVerificationResult.Success;
        }
        catch (FormatException)
        {
            return false;
        }
    }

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

    public static string HashPassword(string password) =>
        Hasher.HashPassword(new Utilisateur(), password);
}