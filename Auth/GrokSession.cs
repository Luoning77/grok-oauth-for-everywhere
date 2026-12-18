using System.Net;
using System.Text.Json;
using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal sealed class GrokSession(ICredentialPersistence store, HttpClient transport, GrokIdentityValidator identity)
    : AuthenticationSession(store, TimeSpan.Zero)
{
    protected override bool UsesRotatingRefreshTokens => false;

    protected override async Task<TokenCredentials> RefreshCoreAsync(
        TokenCredentials credentials,
        CancellationToken cancellationToken)
    {
        await identity.WarmupAsync(cancellationToken).ConfigureAwait(false);

        var (response, receivedAt) = await RequestTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = credentials.RefreshToken,
                ["client_id"] = GrokProtocol.ClientId
            },
            cancellationToken).ConfigureAwait(false);

        var grant = ReadGrant(credentials.Metadata);
        if (response.IdToken is { Length: > 0 } idToken)
        {
            var verified = await identity.ValidateAsync(idToken, grant?.Nonce, cancellationToken).ConfigureAwait(false);
            if (grant?.Subject is { Length: > 0 } subject &&
                !string.Equals(verified.Subject, subject, StringComparison.Ordinal))
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.SignIn, GrokIdTokenCodes.SubjectMismatch));
            }
        }

        return Normalize(response, credentials, receivedAt);
    }

    protected override async Task<bool> RevokeCoreAsync(TokenCredentials credentials, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(credentials.RefreshToken))
        {
            return true;
        }

        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, ShutdownToken);
        bounded.CancelAfter(TimeSpan.FromSeconds(15));
        var endpoint = await identity.GetRevocationEndpointAsync(bounded.Token).ConfigureAwait(false);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new FormUrlEncodedContent(new Dictionary<string, string>
                    {
                        ["token"] = credentials.RefreshToken,
                        ["token_type_hint"] = "refresh_token",
                        ["client_id"] = GrokProtocol.ClientId
                    })
                };
                var response = await SendAsync(transport, request, bounded.Token).ConfigureAwait(false);
                if (IsConfirmedRevocation(response.Status, response.Body))
                {
                    return !credentials.RenewalPending;
                }

                if ((int)response.Status < 500)
                {
                    return false;
                }
            }
            catch (HttpRequestException)
            {
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250 * (1 << attempt)), bounded.Token).ConfigureAwait(false);
        }

        return false;
    }

    protected override AuthenticationFailure ClassifyTokenError(HttpStatusCode status, string? code, string? requestId) =>
        GrokErrors.FromCode(code, status, requestId, null);

    internal static bool IsConfirmedRevocation(HttpStatusCode status, ReadOnlySpan<byte> body)
    {
        if (status == HttpStatusCode.NoContent)
        {
            return true;
        }

        if (status != HttpStatusCode.OK)
        {
            return false;
        }

        return IsBlank(body) || IsSuccessObject(body);
    }

    private static bool IsBlank(ReadOnlySpan<byte> body)
    {
        foreach (var value in body)
        {
            if (value is not (byte)' ' and not (byte)'\t' and not (byte)'\r' and not (byte)'\n')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSuccessObject(ReadOnlySpan<byte> body)
    {
        try
        {
            using var document = JsonDocument.Parse(body.ToArray());
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.NameEquals("error") || property.NameEquals("error_description"))
                {
                    return false;
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private Task<(GrokTokenResponse Response, DateTimeOffset ReceivedAt)> RequestTokenAsync(
        Dictionary<string, string> values,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, GrokProtocol.RequireAuthEndpoint(GrokProtocol.TokenEndpoint))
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

    internal static TokenCredentials WithGrant(TokenCredentials credentials, string subject, string nonce)
    {
        var metadata = JsonSerializer.Serialize(
            new GrokGrant { Subject = subject, Nonce = nonce },
            GrokJsonContext.Default.GrokGrant);
        return new TokenCredentials
        {
            AccessToken = credentials.AccessToken,
            RefreshToken = credentials.RefreshToken,
            IdToken = credentials.IdToken,
            ExpiresAt = credentials.ExpiresAt,
            Metadata = metadata
        };
    }

    internal static GrokGrant? ReadGrant(string? metadata)
    {
        if (string.IsNullOrEmpty(metadata))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(metadata, GrokJsonContext.Default.GrokGrant);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
