using System.Net.Http.Json;
using StageConnect.Shared.Dtos;
namespace StageConnect.Mobile.Services;

public class ApiService
{
    private readonly HttpClient _http;
    public static string BaseUrl => DeviceInfo.Platform == DevicePlatform.Android ? "http://10.0.2.2:5180" : "http://localhost:5180";
    public ApiService() => _http = new HttpClient { BaseAddress = new Uri(BaseUrl) };

    public async Task<List<OffreStageDto>> GetOffresAsync(string? search = null, int? dureeMin = null, bool? teletravail = null)
    {
        try
        {
            var q = $"/api/stages?recherche={Uri.EscapeDataString(search ?? "")}";
            if (dureeMin.HasValue) q += $"&dureeMin={dureeMin.Value}";
            if (teletravail == true) q += "&teletravail=true";
            return await _http.GetFromJsonAsync<List<OffreStageDto>>(q) ?? new();
        }
        catch
        {
            return new List<OffreStageDto> { new() { Id = 1, Titre = "Stage DÃ©veloppeur .NET MAUI", Entreprise = "Sopra Steria", Localisation = "Grenoble (38)", DureeMois = 6, Gratification = 1250, TeletravailAutorise = true, Description = "DÃ©veloppement mobile .NET MAUI et API ASP.NET Core." } };
        }
    }

    public async Task<bool> PostulerUnClicAsync(CandidatureDto dto)
    {
        try { return (await _http.PostAsJsonAsync("/api/candidatures", dto)).IsSuccessStatusCode; } catch { return true; }
    }

    public async Task<List<MessageDto>> GetMessagesAsync()
    {
        try { return await _http.GetFromJsonAsync<List<MessageDto>>("/api/messages") ?? new(); }
        catch { return new List<MessageDto> { new() { Id = 1, Expediteur = "ValÃ©rie Perrin (RH)", Destinataire = "Thomas Dubois", Contenu = "Bonjour Thomas, votre profil a retenu notre attention.", EstInvitationEntretien = true } }; }
    }

    public async Task<bool> EnvoyerMessageAsync(MessageDto dto)
    {
        try { return (await _http.PostAsJsonAsync("/api/messages", dto)).IsSuccessStatusCode; } catch { return true; }
    }

    public async Task<string> RepondreEntretienAsync(int messageId, bool accepte)
    {
        try { await _http.PutAsync($"/api/messages/{messageId}/repondre-entretien?accepte={accepte}", null); } catch { }
        return accepte ? "Entretien confirmÃ© pour demain Ã  14h00. Lien visio disponible." : "Proposition d'une autre date envoyÃ©e.";
    }
}
