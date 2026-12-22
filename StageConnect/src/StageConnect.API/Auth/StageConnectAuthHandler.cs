using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace StageConnect.API.Auth;

public sealed class StageConnectAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly TokenService _tokens;

    public StageConnectAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        TokenService tokens)
        : base(options, logger, encoder)
    {
        _tokens = tokens;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? rawToken = null;

        var authHeader = Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authHeader) &&
            authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            rawToken = authHeader["Bearer ".Length..].Trim();
        }
        else if (Request.Cookies.TryGetValue(TokenService.CookieName, out var cookieVal) &&
                 !string.IsNullOrWhiteSpace(cookieVal))
        {
            rawToken = cookieVal;
        }

        if (string.IsNullOrWhiteSpace(rawToken))
            return Task.FromResult(AuthenticateResult.NoResult());

        var principal = _tokens.ValidateToken(rawToken);
        if (principal == null)
            return Task.FromResult(AuthenticateResult.Fail("Jeton d'authentification invalide ou expiré."));

        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}