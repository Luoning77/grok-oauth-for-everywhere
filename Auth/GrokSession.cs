using System.Net;
using System.Text.Json;
using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal sealed class GrokSession(ICredentialPersistence store, HttpClient transport)
    : AuthenticationSession(store, TimeSpan.FromMinutes(2))
{
    protected override bool UsesRotatingRefreshTokens => true;

    protected override async Task<TokenCredentials> RefreshCoreAsync(
        TokenCredentials credentials,
        CancellationToken cancellationToken)
    {
        var (response, receivedAt) = await RequestTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = credentials.RefreshToken,
                ["client_id"] = GrokProtocol.ClientId
            },
            cancellationToken).ConfigureAwait(false);

        return Normalize(response, credentials, receivedAt);
    }

    protected override async Task<bool> RevokeCoreAsync(TokenCredentials credentials, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(credentials.RefreshToken))
        {
            return true;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, GrokProtocol.RevokeEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["token"] = credentials.RefreshToken,
                    ["token_type_hint"] = "refresh_token",
                    ["client_id"] = GrokProtocol.ClientId
                })
            };
            var response = await SendAsync(transport, request, cancellationToken).ConfigureAwait(false);
            return (int)response.Status is >= 200 and <= 299;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    protected override AuthenticationFailure ClassifyTokenError(HttpStatusCode status, string? code, string? requestId)
    {
        if (code is "invalid_grant" or "invalid_token" or "invalid_refresh_token" or
            "refresh_token_expired" or "refresh_token_invalidated" or "refresh_token_reused")
        {
            return new AuthenticationFailure(AuthenticationRecovery.SignIn, code, status, requestId);
        }

        return new AuthenticationFailure(
            AuthenticationRecovery.RetryLater,
            code ?? $"http_{(int)status}",
            status,
            requestId);
    }

    private Task<(GrokTokenResponse Response, DateTimeOffset ReceivedAt)> RequestTokenAsync(
        Dictionary<string, string> values,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, GrokProtocol.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(values)
        };
        request.Headers.Accept.ParseAdd("application/json");
        return SendTokenRequestAsync(transport, request, GrokJsonContext.Default.GrokTokenResponse, cancellationToken);
    }

    internal static TokenCredentials Normalize(
        GrokTokenResponse response,
        TokenCredentials? previous,
        DateTimeOffset receivedAt)
    {
        if (response.AccessToken is not { Length: > 0 } ||
            (response.TokenType is { Length: > 0 } &&
             !response.TokenType.Equals("Bearer", StringComparison.OrdinalIgnoreCase)))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(
                    AuthenticationRecovery.SignIn,
                    "malformed_token_response",
                    ExchangeOutcome: TokenExchangeOutcome.Unknown));
        }

        var refresh = response.RefreshToken;
        if (string.IsNullOrEmpty(refresh))
        {
            refresh = previous?.RefreshToken ?? "";
        }

        var expiresIn = response.ExpiresIn is > 0 and <= 31_536_000 ? response.ExpiresIn.Value : 3600;
        return new TokenCredentials
        {
            AccessToken = response.AccessToken,
            RefreshToken = refresh,
            IdToken = response.IdToken ?? previous?.IdToken,
            ExpiresAt = receivedAt.AddSeconds(expiresIn),
            Metadata = previous?.Metadata
        };
    }

    internal static TokenCredentials WithSubject(TokenCredentials credentials, string subject)
    {
        var metadata = JsonSerializer.Serialize(new GrokIdentity { Subject = subject }, GrokJsonContext.Default.GrokIdentity);
        return new TokenCredentials
        {
            AccessToken = credentials.AccessToken,
            RefreshToken = credentials.RefreshToken,
            IdToken = credentials.IdToken,
            ExpiresAt = credentials.ExpiresAt,
            Metadata = metadata
        };
    }
}
