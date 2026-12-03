using System.Net.Http.Json;
using System.Text.Json;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Services;

public class ApiService
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static string BaseUrl => DeviceInfo.Platform == DevicePlatform.Android
        ? "http://10.0.2.2:5069"
        : "http://localhost:5069";

    public ApiService()
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = TimeSpan.FromSeconds(10)
        };
    }

    public async Task<List<OffreStageDto>> GetOffresAsync(string? recherche = null, int? dureeMin = null, bool? teletravail = null)
    {
        var queryParams = new List<string>();
        if (!string.IsNullOrWhiteSpace(recherche))
            queryParams.Add($"recherche={Uri.EscapeDataString(recherche)}");
        if (dureeMin.HasValue && dureeMin.Value > 0)
            queryParams.Add($"dureeMin={dureeMin.Value}");
        if (teletravail == true)
            queryParams.Add("teletravail=true");

        var url = "/api/stages" + (queryParams.Count > 0 ? "?" + string.Join("&", queryParams) : "");
        var result = await _http.GetFromJsonAsync<List<OffreStageDto>>(url, _jsonOptions);
        return result ?? new List<OffreStageDto>();
    }

    public async Task PostulerUnClicAsync(CandidatureDto dto)
    {
        var response = await _http.PostAsJsonAsync("/api/candidatures", dto);
        response.EnsureSuccessStatusCode();
    }

    public async Task<List<MessageDto>> GetMessagesAsync()
    {
        var result = await _http.GetFromJsonAsync<List<MessageDto>>("/api/messages", _jsonOptions);
        return result ?? new List<MessageDto>();
    }

    public async Task EnvoyerMessageAsync(MessageDto dto)
    {
        var response = await _http.PostAsJsonAsync("/api/messages", dto);
        response.EnsureSuccessStatusCode();
    }

    public async Task<string> RepondreEntretienAsync(int messageId, bool accepte)
    {
        var response = await _http.PutAsync($"/api/messages/{messageId}/repondre-entretien?accepte={accepte}", null);
        if (!response.IsSuccessStatusCode) return "Erreur lors de la réponse";

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("statutEntretien", out var prop)
            ? prop.GetString() ?? "Confirmé"
            : "Confirmé";
    }
}