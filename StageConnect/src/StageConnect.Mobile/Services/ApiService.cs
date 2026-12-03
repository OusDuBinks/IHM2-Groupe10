using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Services;

public class ApiService
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static string ActiveBaseUrl { get; private set; } = DeviceInfo.Platform == DevicePlatform.Android
        ? "http://10.0.2.2:5069"
        : "http://localhost:5069";

    public static string BaseUrl => ActiveBaseUrl;

    public static LoginResponseDto? UtilisateurConnecte { get; set; }

    public ApiService()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
    }

    private async Task<string> ResolveWorkingBaseUrlAsync()
    {
        if (DeviceInfo.Platform != DevicePlatform.Android)
        {
            ActiveBaseUrl = "http://localhost:5069";
            return ActiveBaseUrl;
        }

        string[] candidates = ["http://localhost:5069", "http://10.0.2.2:5069"];
        foreach (var url in candidates)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                using var response = await _http.GetAsync($"{url}/api/stages", cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    ActiveBaseUrl = url;
                    return url;
                }
            }
            catch
            {
                // Teste l'URL suivante
            }
        }

        return ActiveBaseUrl;
    }

    public async Task<LoginResponseDto?> ConnexionAsync(string email, string password)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        var response = await _http.PostAsJsonAsync($"{baseUrl}/api/auth/login", new LoginRequestDto
        {
            Email = email,
            Password = password
        });

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;

        response.EnsureSuccessStatusCode();
        UtilisateurConnecte = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
        return UtilisateurConnecte;
    }

    public async Task<LoginResponseDto?> InscriptionAsync(RegisterRequestDto dto)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        var response = await _http.PostAsJsonAsync($"{baseUrl}/api/auth/register", dto);

        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new InvalidOperationException("Un compte existe déjà avec cette adresse e-mail.");

        if (response.StatusCode == HttpStatusCode.BadRequest)
            throw new InvalidOperationException("Veuillez renseigner tous les champs obligatoires.");

        response.EnsureSuccessStatusCode();
        UtilisateurConnecte = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
        return UtilisateurConnecte;
    }

    public async Task<List<OffreStageDto>> GetOffresAsync(string? recherche = null, int? dureeMin = null, bool? teletravail = null)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();

        var queryParams = new List<string>();
        if (!string.IsNullOrWhiteSpace(recherche))
            queryParams.Add($"recherche={Uri.EscapeDataString(recherche)}");
        if (dureeMin.HasValue && dureeMin.Value > 0)
            queryParams.Add($"dureeMin={dureeMin.Value}");
        if (teletravail == true)
            queryParams.Add("teletravail=true");

        var url = $"{baseUrl}/api/stages" + (queryParams.Count > 0 ? "?" + string.Join("&", queryParams) : "");
        var result = await _http.GetFromJsonAsync<List<OffreStageDto>>(url, _jsonOptions);
        return result ?? new List<OffreStageDto>();
    }

    public async Task PostulerUnClicAsync(CandidatureDto dto)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        var response = await _http.PostAsJsonAsync($"{baseUrl}/api/candidatures", dto);
        response.EnsureSuccessStatusCode();
    }

    public async Task<List<MessageDto>> GetMessagesAsync(string? utilisateur = null)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        var user = utilisateur ?? UtilisateurConnecte?.NomComplet;

        var url = string.IsNullOrWhiteSpace(user)
            ? $"{baseUrl}/api/chat/messages"
            : $"{baseUrl}/api/chat/messages?utilisateur={Uri.EscapeDataString(user)}";

        var result = await _http.GetFromJsonAsync<List<MessageDto>>(url, _jsonOptions);
        return result ?? new List<MessageDto>();
    }

    public async Task EnvoyerMessageAsync(MessageDto dto)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        var response = await _http.PostAsJsonAsync($"{baseUrl}/api/messages", dto);
        response.EnsureSuccessStatusCode();
    }

    public async Task<string> RepondreEntretienAsync(int messageId, bool accepte)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        var response = await _http.PutAsync($"{baseUrl}/api/messages/{messageId}/repondre-entretien?accepte={accepte}", null);
        if (!response.IsSuccessStatusCode) return "Erreur lors de la réponse";

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("statutEntretien", out var prop)
            ? prop.GetString() ?? "Confirmé"
            : "Confirmé";
    }

public async Task<LoginResponseDto?> MettreAJourProfilAsync(int etudiantId, UpdateProfileRequestDto dto)
{
    var baseUrl = await ResolveWorkingBaseUrlAsync();
    var response = await _http.PutAsJsonAsync($"{baseUrl}/api/profil/{etudiantId}", dto);

    if (response.StatusCode == HttpStatusCode.Conflict)
        throw new InvalidOperationException("Cette adresse e-mail est déjà utilisée par un autre compte.");

    if (response.StatusCode == HttpStatusCode.BadRequest)
        throw new InvalidOperationException("Veuillez vérifier le nom complet et l'adresse e-mail.");

    response.EnsureSuccessStatusCode();

    var profilMaj = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
    if (profilMaj != null)
        UtilisateurConnecte = profilMaj;

    return profilMaj;
}

public static void Deconnecter()
{
    UtilisateurConnecte = null;
}
    public async Task MettreAJourCvAsync(int etudiantId, string fileName)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        var response = await _http.PutAsync($"{baseUrl}/api/profil/{etudiantId}/cv?fileName={Uri.EscapeDataString(fileName)}", null);
        if (response.IsSuccessStatusCode)
        {
            var maj = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
            if (maj != null) UtilisateurConnecte = maj;
        }
    }
}