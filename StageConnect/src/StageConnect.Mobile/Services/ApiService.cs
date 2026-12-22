using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Services;

public class ApiService
{
    private static readonly HttpClient _http = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromSeconds(30),
        PooledConnectionIdleTimeout = TimeSpan.FromSeconds(10),
        ConnectTimeout = TimeSpan.FromSeconds(5),
        Expect100ContinueTimeout = TimeSpan.Zero,
        UseProxy = false
    })
    {
        Timeout = TimeSpan.FromSeconds(15),
        DefaultRequestVersion = HttpVersion.Version11,
        DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact
    };

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static bool _baseUrlResolved;

    public static string ActiveBaseUrl { get; private set; } = DeviceInfo.Platform == DevicePlatform.Android
        ? "http://10.0.2.2:5069"
        : "http://localhost:5069";

    public static string BaseUrl => ActiveBaseUrl;
    public static LoginResponseDto? UtilisateurConnecte { get; set; }
    public static event Action? SessionDeconnectee;

    public Task<string> GetBaseUrlAsync() => ResolveWorkingBaseUrlAsync();

    private static async Task<string> ResolveWorkingBaseUrlAsync(bool forcer = false)
    {
        if (DeviceInfo.Platform != DevicePlatform.Android)
        {
            ActiveBaseUrl = "http://localhost:5069";
            _baseUrlResolved = true;
            return ActiveBaseUrl;
        }

        if (_baseUrlResolved && !forcer)
            return ActiveBaseUrl;

        string[] candidates = ["http://10.0.2.2:5069", "http://localhost:5069"];
        foreach (var url in candidates)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                using var response = await _http.GetAsync($"{url}/api/stages", cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    ActiveBaseUrl = url;
                    _baseUrlResolved = true;
                    return url;
                }
            }
            catch { }
        }

        _baseUrlResolved = false;
        return ActiveBaseUrl;
    }

    private static async Task<HttpResponseMessage> EnvoyerRequeteAsync(HttpMethod method, string url, object? payload = null)
    {
        using var req = new HttpRequestMessage(method, url);
        if (payload != null)
        {
            var json = JsonSerializer.Serialize(payload, _jsonOptions);
            req.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }
        return await _http.SendAsync(req);
    }

    private static async Task<T?> GetJsonAsync<T>(string relativePath)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        HttpResponseMessage? response = null;

        try
        {
            response = await EnvoyerRequeteAsync(HttpMethod.Get, $"{baseUrl}{relativePath}");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException)
        {
            var retryUrl = await ResolveWorkingBaseUrlAsync(forcer: true);
            response = await EnvoyerRequeteAsync(HttpMethod.Get, $"{retryUrl}{relativePath}");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var msg = await ExtraireMessageErreurAsync(
                    response,
                    $"Erreur serveur ({(int)response.StatusCode} {response.ReasonPhrase}).");
                throw new InvalidOperationException(msg);
            }

            return await response.Content.ReadFromJsonAsync<T>(_jsonOptions);
        }
    }

    private static async Task<string> ExtraireMessageErreurAsync(HttpResponseMessage response, string fallback)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(body)) return fallback;

        var trimmed = body.Trim();
        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                foreach (var key in new[] { "message", "Message", "detail" })
                {
                    if (doc.RootElement.TryGetProperty(key, out var prop) &&
                        prop.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(prop.GetString()))
                    {
                        return prop.GetString()!;
                    }
                }
            }
            catch (JsonException) { }
        }
        else if (trimmed.StartsWith('"') && trimmed.EndsWith('"'))
        {
            try
            {
                var texte = JsonSerializer.Deserialize<string>(trimmed);
                if (!string.IsNullOrWhiteSpace(texte)) return texte;
            }
            catch (JsonException) { }
        }

        return fallback;
    }

    public async Task<LoginResponseDto?> ConnexionAsync(string email, string password)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        using var response = await EnvoyerRequeteAsync(HttpMethod.Post, $"{baseUrl}/api/auth/login", new LoginRequestDto
        {
            Email = email.Trim(),
            Password = password,
            MotDePasse = password
        });

        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ExtraireMessageErreurAsync(response, "Erreur lors de la connexion."));

        var user = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
        if (user != null && !string.Equals(user.Role, "Etudiant", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Cette application mobile est réservée aux étudiants.");

        UtilisateurConnecte = user;
        return user;
    }

    public async Task<LoginResponseDto?> InscriptionAsync(RegisterRequestDto dto)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        dto.Role = "Etudiant";
        dto.MotDePasse = string.IsNullOrWhiteSpace(dto.MotDePasse) ? dto.Password : dto.MotDePasse;
        dto.Password = dto.MotDePasse;

        using var response = await EnvoyerRequeteAsync(HttpMethod.Post, $"{baseUrl}/api/auth/register", dto);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ExtraireMessageErreurAsync(response, "Impossible de créer le compte."));

        UtilisateurConnecte = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
        return UtilisateurConnecte;
    }

    public async Task<List<OffreStageDto>> GetOffresAsync(string? recherche = null, int? dureeMin = null, bool? teletravail = null)
    {
        var q = new List<string>();
        if (!string.IsNullOrWhiteSpace(recherche)) q.Add($"recherche={Uri.EscapeDataString(recherche)}");
        if (dureeMin.HasValue && dureeMin.Value > 0) q.Add($"dureeMin={dureeMin.Value}");
        if (teletravail == true) q.Add("teletravail=true");

        var path = "/api/stages" + (q.Count > 0 ? "?" + string.Join("&", q) : "");
        return await GetJsonAsync<List<OffreStageDto>>(path) ?? new List<OffreStageDto>();
    }

    public async Task<CandidatureDto?> GetCandidatureExistanteAsync(int candidatId, int offreStageId)
    {
        if (candidatId <= 0 || offreStageId <= 0) return null;
        var list = await GetJsonAsync<List<CandidatureDto>>(
                       $"/api/candidatures?candidatId={candidatId}&offreId={offreStageId}")
                   ?? new List<CandidatureDto>();
        return list.FirstOrDefault();
    }

    public async Task PostulerUnClicAsync(CandidatureDto dto)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        using var response = await EnvoyerRequeteAsync(HttpMethod.Post, $"{baseUrl}/api/candidatures", dto);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ExtraireMessageErreurAsync(response, "Impossible d'envoyer la candidature."));
    }

    public async Task<List<ConversationDto>> GetConversationsAsync(int candidatId)
    {
        return await GetJsonAsync<List<ConversationDto>>(
                   $"/api/messages/conversations?candidatId={candidatId}")
               ?? new List<ConversationDto>();
    }

    public async Task<List<MessageDto>> GetMessagesConversationAsync(int offreStageId, string nomUtilisateur)
    {
        var contact = Uri.EscapeDataString(nomUtilisateur.Trim());
        return await GetJsonAsync<List<MessageDto>>(
                   $"/api/messages?offreId={offreStageId}&contact={contact}")
               ?? new List<MessageDto>();
    }

    public async Task<List<MessageDto>> GetMessagesAsync(string? utilisateur = null)
    {
        var user = utilisateur ?? UtilisateurConnecte?.NomComplet;
        var path = string.IsNullOrWhiteSpace(user)
            ? "/api/chat/messages"
            : $"/api/chat/messages?utilisateur={Uri.EscapeDataString(user)}";

        return await GetJsonAsync<List<MessageDto>>(path) ?? new List<MessageDto>();
    }

    public async Task<MessageDto?> EnvoyerMessageAsync(MessageDto dto)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        using var response = await EnvoyerRequeteAsync(HttpMethod.Post, $"{baseUrl}/api/messages", dto);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ExtraireMessageErreurAsync(response, "Impossible d'envoyer le message."));

        return await response.Content.ReadFromJsonAsync<MessageDto>(_jsonOptions);
    }

    public async Task<string> RepondreEntretienAsync(int messageId, bool accepte)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        using var response = await EnvoyerRequeteAsync(
            HttpMethod.Put,
            $"{baseUrl}/api/messages/{messageId}/repondre-entretien?accepte={accepte.ToString().ToLowerInvariant()}");

        if (!response.IsSuccessStatusCode)
            return "Erreur lors de la réponse";

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("statutEntretien", out var prop)
            ? prop.GetString() ?? "Confirmé"
            : "Confirmé";
    }

    public async Task<LoginResponseDto?> MettreAJourProfilAsync(int etudiantId, UpdateProfileRequestDto dto)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        using var response = await EnvoyerRequeteAsync(HttpMethod.Put, $"{baseUrl}/api/profil/{etudiantId}", dto);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ExtraireMessageErreurAsync(response, "Impossible de mettre à jour le profil."));

        var profilMaj = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
        if (profilMaj != null) UtilisateurConnecte = profilMaj;
        return profilMaj;
    }

    public async Task<(LoginResponseDto? Profil, int NbCompetencesDetectees)> UploadCvAsync(
        int etudiantId,
        FileResult file,
        bool remplacerBadges = false)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();

        await using var sourceStream = await file.OpenReadAsync();
        using var ms = new MemoryStream();
        await sourceStream.CopyToAsync(ms);
        var fileBytes = ms.ToArray();

        if (fileBytes.Length == 0)
            throw new InvalidOperationException("Le fichier PDF sélectionné est vide.");

        using var content = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(fileBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(fileContent, "file", file.FileName);

        var url = $"{baseUrl}/api/profil/{etudiantId}/cv/upload?remplacerBadges={remplacerBadges.ToString().ToLowerInvariant()}";
        using var response = await _http.PostAsync(url, content);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ExtraireMessageErreurAsync(response, "Échec de l'envoi du CV PDF."));

        var nbDetectees = 0;
        if (response.Headers.TryGetValues("X-Cv-Skills-Detected", out var values) &&
            int.TryParse(values.FirstOrDefault(), out var parsed))
        {
            nbDetectees = parsed;
        }

        var maj = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
        if (maj != null) UtilisateurConnecte = maj;
        return (maj, nbDetectees);
    }

    public async Task MettreAJourCvAsync(int etudiantId, string fileName)
    {
        var baseUrl = await ResolveWorkingBaseUrlAsync();
        using var response = await EnvoyerRequeteAsync(
            HttpMethod.Put,
            $"{baseUrl}/api/profil/{etudiantId}/cv?fileName={Uri.EscapeDataString(fileName)}");

        if (response.IsSuccessStatusCode)
        {
            var maj = await response.Content.ReadFromJsonAsync<LoginResponseDto>(_jsonOptions);
            if (maj != null) UtilisateurConnecte = maj;
        }
    }

    public static void Deconnecter()
    {
        UtilisateurConnecte = null;
        SessionDeconnectee?.Invoke();
    }
}