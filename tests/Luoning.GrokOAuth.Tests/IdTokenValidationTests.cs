using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CommunityMods.LuoningGrokOauth.Auth;
using Xunit;

namespace Luoning.GrokOAuth.Tests;

public class IdTokenValidationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    [Fact]
    public void AcceptsASignedTokenWithoutNonce()
    {
        using var fixture = new KeyFixture("kid-1");
        var token = fixture.Sign(Payload());
        var identity = GrokIdToken.Validate(token, "sent-nonce", fixture.Jwks, Now);
        Assert.Equal("user-1", identity.Subject);
        Assert.Equal("ada@example.com", identity.Email);
    }

    [Fact]
    public void AcceptsAMatchingNonceAndAudienceArray()
    {
        using var fixture = new KeyFixture("kid-1");
        var token = fixture.Sign(Payload(nonce: "sent-nonce", audienceArray: true));
        var identity = GrokIdToken.Validate(token, "sent-nonce", fixture.Jwks, Now);
        Assert.Equal("user-1", identity.Subject);
    }

    [Fact]
    public void RejectsAlgorithmNoneAndEveryOtherAlgorithm()
    {
        using var fixture = new KeyFixture("kid-1");
        var none = fixture.Sign(Payload(), algorithm: "none");
        var rs256 = fixture.Sign(Payload(), algorithm: "RS256");
        Assert.Equal(GrokIdTokenCodes.AlgorithmRejected, Code(() => GrokIdToken.Validate(none, null, fixture.Jwks, Now)));
        Assert.Equal(GrokIdTokenCodes.AlgorithmRejected, Code(() => GrokIdToken.Validate(rs256, null, fixture.Jwks, Now)));
        Assert.Equal("id_token_alg_rejected", GrokIdTokenCodes.AlgorithmRejected);
    }

    [Fact]
    public void RejectsABadSignatureAndAnUnknownKey()
    {
        using var fixture = new KeyFixture("kid-1");
        using var other = new KeyFixture("kid-2");
        var forged = other.Sign(Payload(), keyId: "kid-1");
        Assert.Equal(GrokIdTokenCodes.SignatureInvalid, Code(() => GrokIdToken.Validate(forged, null, fixture.Jwks, Now)));

        var unknown = fixture.Sign(Payload(), keyId: "missing");
        Assert.Equal(GrokIdTokenCodes.KidUnknown, Code(() => GrokIdToken.Validate(unknown, null, fixture.Jwks, Now)));
    }

    [Theory]
    [InlineData("iss", "https://evil.example", "id_token_issuer_mismatch")]
    [InlineData("aud", "someone-else", "id_token_aud_mismatch")]
    [InlineData("nonce", "other-nonce", "id_token_nonce_mismatch")]
    [InlineData("azp", "someone-else", "id_token_azp_mismatch")]
    public void NamesTheClaimCheckThatFailed(string claim, string value, string expected)
    {
        using var fixture = new KeyFixture("kid-1");
        var token = claim switch
        {
            "iss" => fixture.Sign(Payload(issuer: value)),
            "aud" => fixture.Sign(Payload(audience: value)),
            "nonce" => fixture.Sign(Payload(nonce: value)),
            "azp" => fixture.Sign(Payload(authorizedParty: value)),
            _ => throw new InvalidOperationException(claim)
        };
        var expectedNonce = claim == "nonce" ? "sent-nonce" : null;
        Assert.Equal(expected, Code(() => GrokIdToken.Validate(token, expectedNonce, fixture.Jwks, Now)));
    }

    [Fact]
    public void ChecksExpiryIssuedAtAndNotBeforeWithSkew()
    {
        using var fixture = new KeyFixture("kid-1");
        var now = Now.ToUnixTimeSeconds();
        Assert.Equal(
            GrokIdTokenCodes.Expired,
            Code(() => GrokIdToken.Validate(fixture.Sign(Payload(exp: now - GrokIdToken.ClockSkewSeconds)), null, fixture.Jwks, Now)));
        GrokIdToken.Validate(fixture.Sign(Payload(exp: now - GrokIdToken.ClockSkewSeconds + 1)), null, fixture.Jwks, Now);

        Assert.Equal(
            GrokIdTokenCodes.IssuedAtInvalid,
            Code(() => GrokIdToken.Validate(fixture.Sign(Payload(iat: now + GrokIdToken.ClockSkewSeconds + 1)), null, fixture.Jwks, Now)));
        GrokIdToken.Validate(fixture.Sign(Payload(iat: now + GrokIdToken.ClockSkewSeconds)), null, fixture.Jwks, Now);

        Assert.Equal(
            GrokIdTokenCodes.NotBeforeInvalid,
            Code(() => GrokIdToken.Validate(fixture.Sign(Payload(nbf: now + GrokIdToken.ClockSkewSeconds + 1)), null, fixture.Jwks, Now)));
        GrokIdToken.Validate(fixture.Sign(Payload(nbf: now + GrokIdToken.ClockSkewSeconds)), null, fixture.Jwks, Now);
    }

    [Fact]
    public void RejectsAMissingOrMalformedToken()
    {
        using var fixture = new KeyFixture("kid-1");
        Assert.Equal(GrokIdTokenCodes.Missing, Code(() => GrokIdToken.Validate(null, null, fixture.Jwks, Now)));
        Assert.Equal(GrokIdTokenCodes.Malformed, Code(() => GrokIdToken.Validate("a.b", null, fixture.Jwks, Now)));
        Assert.Equal(GrokIdTokenCodes.TooLarge, Code(() => GrokIdToken.Validate(new string('a', GrokIdToken.MaximumTokenBytes + 1), null, fixture.Jwks, Now)));
        Assert.Equal("id_token_missing", GrokIdTokenCodes.Missing);
        Assert.Equal("id_token_too_large", GrokIdTokenCodes.TooLarge);
        Assert.Equal("id_token_malformed", GrokIdTokenCodes.Malformed);
        Assert.Equal("id_token_signature_invalid", GrokIdTokenCodes.SignatureInvalid);
        Assert.Equal("id_token_kid_unknown", GrokIdTokenCodes.KidUnknown);
        Assert.Equal("id_token_jwks_unavailable", GrokIdTokenCodes.JwksUnavailable);
        Assert.Equal("id_token_subject_missing", GrokIdTokenCodes.SubjectMissing);
        Assert.Equal("id_token_expired", GrokIdTokenCodes.Expired);
        Assert.Equal("id_token_iat_invalid", GrokIdTokenCodes.IssuedAtInvalid);
        Assert.Equal("id_token_nbf_invalid", GrokIdTokenCodes.NotBeforeInvalid);
        Assert.Equal("id_token_nonce_mismatch", GrokIdTokenCodes.NonceMismatch);
        Assert.Equal("id_token_azp_mismatch", GrokIdTokenCodes.AuthorizedPartyMismatch);
        Assert.Equal("id_token_subject_mismatch", GrokIdTokenCodes.SubjectMismatch);
        Assert.Equal("id_token_issuer_mismatch", GrokIdTokenCodes.IssuerMismatch);
        Assert.Equal("id_token_aud_mismatch", GrokIdTokenCodes.AudienceMismatch);
    }

    [Fact]
    public async Task RefreshesJwksOnceWhenTheKeyIdIsUnknown()
    {
        using var fixture = new KeyFixture("rotated");
        var token = fixture.Sign(Payload(clock: DateTimeOffset.UtcNow), keyId: "rotated");
        var handler = new ScriptHandler();
        handler.Enqueue(JwksJson("old", fixture));
        handler.Enqueue(JwksJson("rotated", fixture));
        using var http = new HttpClient(handler);
        var validator = new GrokIdentityValidator(http);
        var identity = await validator.ValidateAsync(token, "sent-nonce", CancellationToken.None);
        Assert.Equal("user-1", identity.Subject);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task DoesNotLoopWhenTheKeyStaysUnknown()
    {
        using var fixture = new KeyFixture("rotated");
        var token = fixture.Sign(Payload(), keyId: "rotated");
        var handler = new ScriptHandler();
        handler.Enqueue(JwksJson("other", fixture));
        handler.Enqueue(JwksJson("still-other", fixture));
        using var http = new HttpClient(handler);
        var validator = new GrokIdentityValidator(http);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => validator.ValidateAsync(token, null, CancellationToken.None));
        Assert.Equal(GrokIdTokenCodes.KidUnknown, Code(error));
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task RevocationUsesDiscoveryAndFallsBack()
    {
        var good = new ScriptHandler();
        good.Enqueue(
            """
            {"issuer":"https://auth.x.ai","jwks_uri":"https://auth.x.ai/.well-known/jwks.json","revocation_endpoint":"https://auth.x.ai/oauth2/revoke-v2"}
            """);
        using var goodHttp = new HttpClient(good);
        var goodValidator = new GrokIdentityValidator(goodHttp);
        var discovered = await goodValidator.GetRevocationEndpointAsync(CancellationToken.None);
        var cached = await goodValidator.GetRevocationEndpointAsync(CancellationToken.None);
        Assert.Equal("https://auth.x.ai/oauth2/revoke-v2", discovered.AbsoluteUri);
        Assert.Equal(discovered.AbsoluteUri, cached.AbsoluteUri);
        Assert.Equal(1, good.Calls);

        var evil = new ScriptHandler();
        evil.Enqueue(
            """
            {"issuer":"https://evil.example","jwks_uri":"https://auth.x.ai/.well-known/jwks.json","revocation_endpoint":"https://evil.example/revoke"}
            """);
        evil.Enqueue(
            """
            {"issuer":"https://auth.x.ai","jwks_uri":"https://evil.example/jwks.json","revocation_endpoint":"https://auth.x.ai/oauth2/revoke"}
            """);
        using var evilHttp = new HttpClient(evil);
        var validator = new GrokIdentityValidator(evilHttp);
        var first = await validator.GetRevocationEndpointAsync(CancellationToken.None);
        var second = await validator.GetRevocationEndpointAsync(CancellationToken.None);
        Assert.Equal(GrokProtocol.RevokeEndpoint, first.AbsoluteUri);
        Assert.Equal(GrokProtocol.RevokeEndpoint, second.AbsoluteUri);
        Assert.Equal(2, evil.Calls);
    }

    private static string Payload(
        DateTimeOffset? clock = null,
        string? nonce = null,
        string? audience = null,
        bool audienceArray = false,
        string? issuer = null,
        string? authorizedParty = null,
        long? exp = null,
        long? iat = null,
        long? nbf = null)
    {
        var now = (clock ?? Now).ToUnixTimeSeconds();
        var aud = audienceArray
            ? $"[\"{audience ?? GrokProtocol.ClientId}\",\"other\"]"
            : $"\"{audience ?? GrokProtocol.ClientId}\"";
        var json = new StringBuilder();
        json.Append('{');
        json.Append($"\"iss\":\"{issuer ?? GrokProtocol.Issuer}\",");
        json.Append("\"sub\":\"user-1\",");
        json.Append("\"email\":\"ada@example.com\",");
        json.Append($"\"aud\":{aud},");
        json.Append($"\"exp\":{exp ?? now + 3600},");
        json.Append($"\"iat\":{iat ?? now}");
        if (nbf is not null)
        {
            json.Append($",\"nbf\":{nbf.Value}");
        }

        if (nonce is not null)
        {
            json.Append($",\"nonce\":\"{nonce}\"");
        }

        if (authorizedParty is not null)
        {
            json.Append($",\"azp\":\"{authorizedParty}\"");
        }

        json.Append('}');
        return json.ToString();
    }

    private static string Code(Action action)
    {
        var error = Assert.ThrowsAny<Exception>(action);
        return Code(error);
    }

    private static string Code(Exception error)
    {
        const string prefix = "Authentication operation failed: ";
        Assert.StartsWith(prefix, error.Message);
        return error.Message[prefix.Length..].TrimEnd('.');
    }

    private static string JwksJson(string keyId, KeyFixture fixture)
    {
        var key = fixture.Jwks.Keys[0];
        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["keys"] = new object[]
            {
                new Dictionary<string, string?>
                {
                    ["kty"] = "EC",
                    ["crv"] = "P-256",
                    ["use"] = "sig",
                    ["alg"] = "ES256",
                    ["kid"] = keyId,
                    ["x"] = key.X,
                    ["y"] = key.Y
                }
            }
        });
    }

    private sealed class KeyFixture : IDisposable
    {
        private readonly ECDsa _key;

        public KeyFixture(string keyId)
        {
            _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var parameters = _key.ExportParameters(false);
            Jwks = new JsonWebKeySetDocument
            {
                Keys =
                [
                    new JsonWebKeyDocument
                    {
                        KeyType = "EC",
                        Curve = "P-256",
                        Use = "sig",
                        Algorithm = "ES256",
                        KeyId = keyId,
                        X = Base64Url.EncodeToString(parameters.Q.X!),
                        Y = Base64Url.EncodeToString(parameters.Q.Y!)
                    }
                ]
            };
        }

        public JsonWebKeySetDocument Jwks { get; }

        public string Sign(string payloadJson, string? algorithm = null, string? keyId = null)
        {
            var headerJson = JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["alg"] = algorithm ?? "ES256",
                ["kid"] = keyId ?? Jwks.Keys[0].KeyId!
            });
            var header = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(headerJson));
            var payload = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payloadJson));
            var signed = header + "." + payload;
            var signature = _key.SignData(
                Encoding.ASCII.GetBytes(signed),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            return signed + "." + Base64Url.EncodeToString(signature);
        }

        public void Dispose() => _key.Dispose();
    }

    private sealed class ScriptHandler : HttpMessageHandler
    {
        private readonly Queue<string> _bodies = new();

        public int Calls { get; private set; }

        public void Enqueue(string json) => _bodies.Enqueue(json);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (_bodies.Count == 0)
            {
                throw new HttpRequestException("no scripted response");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_bodies.Dequeue(), Encoding.UTF8, "application/json")
            });
        }
    }
}
