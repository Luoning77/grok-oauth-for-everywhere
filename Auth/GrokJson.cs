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

internal sealed class GrokOAuthError
{
    [JsonPropertyName("error")]
    public string? Error { get; set; }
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
[JsonSerializable(typeof(GrokOAuthError))]
[JsonSerializable(typeof(GrokIdentity))]
[JsonSerializable(typeof(GrokRegistry))]
[JsonSerializable(typeof(GrokModelList))]
internal partial class GrokJsonContext : JsonSerializerContext;
