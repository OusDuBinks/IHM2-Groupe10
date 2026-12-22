using System.Security.Claims;

namespace StageConnect.API.Auth;

public static class UserClaimsExtensions
{
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public static string GetEmail(this ClaimsPrincipal user) =>
        (user.FindFirstValue(ClaimTypes.Email) ?? string.Empty).Trim().ToLowerInvariant();

    public static string GetFullName(this ClaimsPrincipal user) =>
        (user.FindFirstValue(ClaimTypes.Name) ?? string.Empty).Trim();

    public static string GetRole(this ClaimsPrincipal user) =>
        (user.FindFirstValue(ClaimTypes.Role) ?? string.Empty).Trim();

    public static int GetEtudiantId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue("etudiantId"), out var id) ? id : 0;

    public static bool IsRecruteur(this ClaimsPrincipal user) =>
        user.IsInRole("Recruteur");

    public static bool IsEtudiant(this ClaimsPrincipal user) =>
        user.IsInRole("Etudiant");
}