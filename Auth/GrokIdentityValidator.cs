using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal static class GrokIdTokenCodes
{
    public const string Missing = "id_token_missing";
    public const string TooLarge = "id_token_too_large";
    public const string Malformed = "id_token_malformed";
    public const string AlgorithmRejected = "id_token_alg_rejected";
    public const string KidUnknown = "id_token_kid_unknown";
    public const string SignatureInvalid = "id_token_signature_invalid";
    public const string JwksUnavailable = "id_token_jwks_unavailable";
    public const string IssuerMismatch = "id_token_issuer_mismatch";
    public const string SubjectMissing = "id_token_subject_missing";
    public const string AudienceMismatch = "id_token_aud_mismatch";
    public const string Expired = "id_token_expired";
    public const string IssuedAtInvalid = "id_token_iat_invalid";
    public const string NotBeforeInvalid = "id_token_nbf_invalid";
    public const string NonceMismatch = "id_token_nonce_mismatch";
    public const string AuthorizedPartyMismatch = "id_token_azp_mismatch";
    public const string SubjectMismatch = "id_token_subject_mismatch";
}

internal readonly record struct GrokIdTokenHeader(string? KeyId);

internal static class GrokIdToken
{
    public const int MaximumTokenBytes = 131_072;
    public const long ClockSkewSeconds = 300;

    public static GrokIdTokenHeader InspectHeader(string? token)
    {
        var headerBytes = ReadHeaderBytes(token);
        return new GrokIdTokenHeader(ReadKeyId(headerBytes));
    }

    public static bool HasEligibleKey(JsonWebKeySetDocument jwks, string keyId)
    {
        foreach (var key in jwks.Keys)
        {
            if (IsEligible(key) && string.Equals(key.KeyId, keyId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static GrokIdentity Validate(
        string? token,
        string? expectedNonce,
        JsonWebKeySetDocument jwks,
        DateTimeOffset utcNow)
    {
        var parts = Split(token);
        var headerBytes = DecodePart(parts[0]);
        var payloadBytes = DecodePart(parts[1]);
        var signatureBytes = DecodePart(parts[2]);
        var keyId = ReadKeyId(headerBytes);
        if (!VerifySignature(jwks, keyId, parts[0] + "." + parts[1], signatureBytes))
        {
            throw Fail(GrokIdTokenCodes.SignatureInvalid);
        }

        return ReadClaims(payloadBytes, expectedNonce, utcNow);
    }

    public static AuthenticationException Fail(string code) =>
        new(new AuthenticationFailure(AuthenticationRecovery.SignIn, code));

    private static byte[] ReadHeaderBytes(string? token)
    {
        var parts = Split(token);
        return DecodePart(parts[0]);
    }

    private static string[] Split(string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            throw Fail(GrokIdTokenCodes.Missing);
        }

        if (Encoding.UTF8.GetByteCount(token) > MaximumTokenBytes)
        {
            throw Fail(GrokIdTokenCodes.TooLarge);
        }

        if (token.IndexOfAny([' ', '\t', '\r', '\n']) >= 0)
        {
            throw Fail(GrokIdTokenCodes.Malformed);
        }

        var parts = token.Split('.');
        if (parts.Length != 3 || parts[0].Length == 0 || parts[1].Length == 0 || parts[2].Length == 0)
        {
            throw Fail(GrokIdTokenCodes.Malformed);
        }

        return parts;
    }

    private static byte[] DecodePart(string part)
    {
        try
        {
            return Base64Url.DecodeFromChars(part);
        }
        catch (FormatException)
        {
            throw Fail(GrokIdTokenCodes.Malformed);
        }
    }

    private static string? ReadKeyId(byte[] headerBytes)
    {
        try
        {
            using var document = JsonDocument.Parse(headerBytes);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw Fail(GrokIdTokenCodes.Malformed);
            }

            if (!document.RootElement.TryGetProperty("alg", out var algorithm) ||
                algorithm.ValueKind != JsonValueKind.String ||
                algorithm.GetString() != "ES256")
            {
                throw Fail(GrokIdTokenCodes.AlgorithmRejected);
            }

            if (!document.RootElement.TryGetProperty("kid", out var keyId))
            {
                return null;
            }

            if (keyId.ValueKind != JsonValueKind.String)
            {
                throw Fail(GrokIdTokenCodes.Malformed);
            }

            var value = keyId.GetString();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        catch (AuthenticationException)
        {
            throw;
        }
        catch (JsonException)
        {
            throw Fail(GrokIdTokenCodes.Malformed);
        }
    }

    private static bool VerifySignature(
        JsonWebKeySetDocument jwks,
        string? keyId,
        string signed,
        ReadOnlySpan<byte> signatureBytes)
    {
        if (signatureBytes.Length != 64)
        {
            return false;
        }

        var signedBytes = Encoding.ASCII.GetBytes(signed);
        var sawEligibleKey = false;
        foreach (var key in jwks.Keys)
        {
            if (!IsEligible(key))
            {
                continue;
            }

            if (keyId is not null && !string.Equals(key.KeyId, keyId, StringComparison.Ordinal))
            {
                continue;
            }

            sawEligibleKey = true;
            if (TryVerify(key, signedBytes, signatureBytes))
            {
                return true;
            }
        }

        if (keyId is not null && !sawEligibleKey)
        {
            throw Fail(GrokIdTokenCodes.KidUnknown);
        }

        return false;
    }

    private static bool IsEligible(JsonWebKeyDocument key)
    {
        if (!string.Equals(key.KeyType, "EC", StringComparison.Ordinal))
        {
            return false;
        }

        if (key.Curve is not null && !string.Equals(key.Curve, "P-256", StringComparison.Ordinal))
        {
            return false;
        }

        if (key.Use is not null && !string.Equals(key.Use, "sig", StringComparison.Ordinal))
        {
            return false;
        }

        if (key.Algorithm is not null && !string.Equals(key.Algorithm, "ES256", StringComparison.Ordinal))
        {
            return false;
        }

        return !string.IsNullOrEmpty(key.X) && !string.IsNullOrEmpty(key.Y);
    }

    private static bool TryVerify(JsonWebKeyDocument key, ReadOnlySpan<byte> signedBytes, ReadOnlySpan<byte> signatureBytes)
    {
        try
        {
            if (key.X is not { Length: > 0 } xText || key.Y is not { Length: > 0 } yText)
            {
                return false;
            }

            var x = Base64Url.DecodeFromChars(xText);
            var y = Base64Url.DecodeFromChars(yText);
            if (x.Length != 32 || y.Length != 32)
            {
                return false;
            }

            using var ecdsa = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = x, Y = y }
            });
            return ecdsa.VerifyData(
                signedBytes,
                signatureBytes,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (AuthenticationException)
        {
            throw;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static GrokIdentity ReadClaims(ReadOnlyMemory<byte> payloadBytes, string? expectedNonce, DateTimeOffset utcNow)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadBytes);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Fail(GrokIdTokenCodes.Malformed);
            }

            if (!root.TryGetProperty("iss", out var issuer) ||
                issuer.ValueKind != JsonValueKind.String ||
                issuer.GetString() != GrokProtocol.Issuer)
            {
                throw Fail(GrokIdTokenCodes.IssuerMismatch);
            }

            if (!root.TryGetProperty("sub", out var subjectElement) ||
                subjectElement.ValueKind != JsonValueKind.String ||
                subjectElement.GetString() is not { Length: > 0 } subject)
            {
                throw Fail(GrokIdTokenCodes.SubjectMissing);
            }

            if (!AudienceContainsClient(root))
            {
                throw Fail(GrokIdTokenCodes.AudienceMismatch);
            }

            var now = utcNow.ToUnixTimeSeconds();
            if (!root.TryGetProperty("exp", out var expires) ||
                !TryUnix(expires, out var expiresAt) ||
                expiresAt <= now - GrokIdToken.ClockSkewSeconds)
            {
                throw Fail(GrokIdTokenCodes.Expired);
            }

            if (!root.TryGetProperty("iat", out var issued) ||
                !TryUnix(issued, out var issuedAt) ||
                issuedAt > now + GrokIdToken.ClockSkewSeconds)
            {
                throw Fail(GrokIdTokenCodes.IssuedAtInvalid);
            }

            if (root.TryGetProperty("nbf", out var notBefore))
            {
                if (!TryUnix(notBefore, out var notBeforeAt) || notBeforeAt > now + GrokIdToken.ClockSkewSeconds)
                {
                    throw Fail(GrokIdTokenCodes.NotBeforeInvalid);
                }
            }

            if (root.TryGetProperty("nonce", out var nonce))
            {
                if (nonce.ValueKind != JsonValueKind.String ||
                    nonce.GetString() is not { Length: > 0 } returnedNonce ||
                    expectedNonce is not { Length: > 0 } ||
                    !AuthorizationAttempt.FixedEquals(expectedNonce, returnedNonce))
                {
                    throw Fail(GrokIdTokenCodes.NonceMismatch);
                }
            }

            if (root.TryGetProperty("azp", out var authorizedParty))
            {
                if (authorizedParty.ValueKind != JsonValueKind.String ||
                    authorizedParty.GetString() != GrokProtocol.ClientId)
                {
                    throw Fail(GrokIdTokenCodes.AuthorizedPartyMismatch);
                }
            }

            return new GrokIdentity
            {
                Subject = subject,
                Email = OptionalString(root, "email"),
                Name = OptionalString(root, "name"),
                PreferredUsername = OptionalString(root, "preferred_username")
            };
        }
        catch (AuthenticationException)
        {
            throw;
        }
        catch (JsonException)
        {
            throw Fail(GrokIdTokenCodes.Malformed);
        }
    }

    private static bool AudienceContainsClient(JsonElement root)
    {
        if (!root.TryGetProperty("aud", out var audience))
        {
            return false;
        }

        if (audience.ValueKind == JsonValueKind.String)
        {
            return audience.GetString() == GrokProtocol.ClientId;
        }

        if (audience.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var item in audience.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() == GrokProtocol.ClientId)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryUnix(JsonElement element, out long seconds)
    {
        seconds = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out seconds);
    }

    private static string? OptionalString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = value.GetString();
        return string.IsNullOrEmpty(text) ? null : text;
    }
}

internal sealed class GrokIdentityValidator(HttpClient client)
{
    private const int MaximumMetadataBytes = 524_288;

    private readonly SemaphoreSlim _metadataLock = new(1, 1);
    private OidcDiscoveryDocument? _discovery;
    private JsonWebKeySetDocument? _jwks;
    private DateTimeOffset _jwksFetchedAt;

    internal async Task<Uri> GetRevocationEndpointAsync(CancellationToken cancellationToken)
    {
        try
        {
            var discovery = await GetDiscoveryAsync(cancellationToken).ConfigureAwait(false);
            if (Uri.TryCreate(discovery.RevocationEndpoint, UriKind.Absolute, out var uri) &&
                GrokProtocol.IsAuthEndpoint(uri))
            {
                return uri;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
        }

        return GrokProtocol.RequireAuthEndpoint(GrokProtocol.RevokeEndpoint);
    }

    internal async Task<GrokIdentity> ValidateAsync(string? token, string? expectedNonce, CancellationToken cancellationToken)
    {
        var header = GrokIdToken.InspectHeader(token);
        var jwks = await GetJwksAsync(forceRefresh: false, cancellationToken).ConfigureAwait(false);
        if (header.KeyId is { Length: > 0 } keyId && !GrokIdToken.HasEligibleKey(jwks, keyId))
        {
            jwks = await GetJwksAsync(forceRefresh: true, cancellationToken).ConfigureAwait(false);
            if (!GrokIdToken.HasEligibleKey(jwks, keyId))
            {
                throw GrokIdToken.Fail(GrokIdTokenCodes.KidUnknown);
            }
        }

        return GrokIdToken.Validate(token, expectedNonce, jwks, DateTimeOffset.UtcNow);
    }

    internal async Task WarmupAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await GetJwksAsync(forceRefresh: false, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception) when (attempt == 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception)
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(
                        AuthenticationRecovery.RetryLater,
                        "identity_keys_unavailable",
                        ExchangeOutcome: TokenExchangeOutcome.NotDispatched));
            }
        }
    }

    private async Task<OidcDiscoveryDocument> GetDiscoveryAsync(CancellationToken cancellationToken)
    {
        await _metadataLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_discovery is not null)
            {
                return _discovery;
            }

            var bytes = await FetchTrustedDocumentAsync(GrokProtocol.DiscoveryEndpoint, cancellationToken).ConfigureAwait(false);
            var discovery = JsonSerializer.Deserialize(bytes, GrokJsonContext.Default.OidcDiscoveryDocument);
            if (discovery is null ||
                discovery.Issuer != GrokProtocol.Issuer ||
                discovery.JwksUri != GrokProtocol.JwksEndpoint)
            {
                throw GrokIdToken.Fail(GrokIdTokenCodes.JwksUnavailable);
            }

            _discovery = discovery;
            return discovery;
        }
        finally
        {
            _metadataLock.Release();
        }
    }

    private async Task<JsonWebKeySetDocument> GetJwksAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        await _metadataLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!forceRefresh &&
                _jwks is not null &&
                DateTimeOffset.UtcNow - _jwksFetchedAt < TimeSpan.FromHours(1))
            {
                return _jwks;
            }

            var bytes = await FetchTrustedDocumentAsync(GrokProtocol.JwksEndpoint, cancellationToken).ConfigureAwait(false);
            var jwks = JsonSerializer.Deserialize(bytes, GrokJsonContext.Default.JsonWebKeySetDocument);
            if (jwks?.Keys is not { Length: > 0 })
            {
                throw GrokIdToken.Fail(GrokIdTokenCodes.JwksUnavailable);
            }

            _jwks = jwks;
            _jwksFetchedAt = DateTimeOffset.UtcNow;
            return jwks;
        }
        finally
        {
            _metadataLock.Release();
        }
    }

    private async Task<byte[]> FetchTrustedDocumentAsync(string address, CancellationToken cancellationToken)
    {
        if (address is not (GrokProtocol.DiscoveryEndpoint or GrokProtocol.JwksEndpoint))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(AuthenticationRecovery.Configuration, "untrusted_identity_document"));
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw GrokIdToken.Fail(GrokIdTokenCodes.JwksUnavailable);
        }

        if (response.Content.Headers.ContentLength > MaximumMetadataBytes)
        {
            throw GrokIdToken.Fail(GrokIdTokenCodes.JwksUnavailable);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return buffer.ToArray();
            }

            if (buffer.Length + read > MaximumMetadataBytes)
            {
                throw GrokIdToken.Fail(GrokIdTokenCodes.JwksUnavailable);
            }

            buffer.Write(chunk, 0, read);
        }
    }
}
