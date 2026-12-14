using System.Text.Json.Serialization;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal sealed class GrokTokenResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; set; }

    [JsonPropertyName("id_token")]
    public string? IdToken { get; set; }

    [JsonPropertyName("expires_in")]
    public int? ExpiresIn { get; set; }

    [JsonPropertyName("token_type")]
    public string? TokenType { get; set; }
}

internal sealed class GrokIdentity
{
    [JsonPropertyName("sub")]
    public string? Subject { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("preferred_username")]
    public string? PreferredUsername { get; set; }
}

internal sealed class GrokAccountRecord
{
    public Guid Id { get; set; }

    public string Subject { get; set; } = "";

    public string? Email { get; set; }

    public string? DisplayName { get; set; }
}

internal sealed class GrokRegistry
{
    public int SchemaVersion { get; set; } = 1;

    public List<GrokAccountRecord> Accounts { get; set; } = [];
}

internal sealed class GrokGrant
{
    [JsonPropertyName("sub")]
    public string? Subject { get; set; }

    [JsonPropertyName("nonce")]
    public string? Nonce { get; set; }
}

internal sealed class OidcDiscoveryDocument
{
    [JsonPropertyName("issuer")]
    public string? Issuer { get; set; }

    [JsonPropertyName("jwks_uri")]
    public string? JwksUri { get; set; }

    [JsonPropertyName("revocation_endpoint")]
    public string? RevocationEndpoint { get; set; }
}

internal sealed class JsonWebKeySetDocument
{
    [JsonPropertyName("keys")]
    public JsonWebKeyDocument[] Keys { get; set; } = [];
}

internal sealed class JsonWebKeyDocument
{
    [JsonPropertyName("kty")]
    public string? KeyType { get; set; }

    [JsonPropertyName("crv")]
    public string? Curve { get; set; }

    [JsonPropertyName("use")]
    public string? Use { get; set; }

    [JsonPropertyName("alg")]
    public string? Algorithm { get; set; }

    [JsonPropertyName("kid")]
    public string? KeyId { get; set; }

    [JsonPropertyName("x")]
    public string? X { get; set; }

    [JsonPropertyName("y")]
    public string? Y { get; set; }
}

internal sealed class GrokModelList
{
    [JsonPropertyName("data")]
    public GrokModelItem[]? Data { get; set; }
}

internal sealed class GrokModelItem
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

[JsonSerializable(typeof(GrokTokenResponse))]
[JsonSerializable(typeof(GrokIdentity))]
[JsonSerializable(typeof(GrokRegistry))]
[JsonSerializable(typeof(GrokGrant))]
[JsonSerializable(typeof(GrokModelList))]
[JsonSerializable(typeof(OidcDiscoveryDocument))]
[JsonSerializable(typeof(JsonWebKeySetDocument))]
internal partial class GrokJsonContext : JsonSerializerContext;
