using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal static class GrokProtocol
{
    public const string ClientId = "b1a00492-073a-47ea-816f-4c329264a828";
    public const string Scope = "openid profile email offline_access grok-cli:access api:access";
    public const string Issuer = "https://auth.x.ai";
    public const string AuthorizeEndpoint = "https://auth.x.ai/oauth2/authorize";
    public const string TokenEndpoint = "https://auth.x.ai/oauth2/token";
    public const int CallbackPort = 56121;
    public const string CallbackPath = "/callback";
    public const string RedirectUri = "http://127.0.0.1:56121/callback";
    public const string UserInfoEndpoint = "https://auth.x.ai/oauth2/userinfo";
    public const string RevokeEndpoint = "https://auth.x.ai/oauth2/revoke";
    public const string DiscoveryEndpoint = "https://auth.x.ai/.well-known/openid-configuration";
    public const string JwksEndpoint = "https://auth.x.ai/.well-known/jwks.json";
    public const string ApiBase = "https://api.x.ai/v1";
    public const string ProxyApiBase = "https://cli-chat-proxy.grok.com/v1";

    public static bool IsSubscriptionHost(string host) =>
        host.Equals("api.x.ai", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("cli-chat-proxy.grok.com", StringComparison.OrdinalIgnoreCase);

    public static bool IsSubscriptionApi(Uri? uri)
    {
        if (uri is null ||
            !uri.IsAbsoluteUri ||
            !uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
            uri.Port != 443 ||
            uri.HostNameType != UriHostNameType.Dns ||
            uri.UserInfo.Length != 0 ||
            uri.Fragment.Length != 0)
        {
            return false;
        }

        return IsSubscriptionHost(uri.Host);
    }

    public static bool IsAllowedApiRequest(HttpMethod? method, Uri? uri)
    {
        if (method is null || !TryGetNormalizedApiPath(uri, out var path))
        {
            return false;
        }

        if (string.Equals(method.Method, "GET", StringComparison.Ordinal))
        {
            return string.Equals(path, "/v1/models", StringComparison.Ordinal);
        }

        if (string.Equals(method.Method, "POST", StringComparison.Ordinal))
        {
            return string.Equals(path, "/v1/responses", StringComparison.Ordinal) ||
                string.Equals(path, "/v1/chat/completions", StringComparison.Ordinal);
        }

        return false;
    }

    public static bool IsAuthOrigin(Uri? uri)
    {
        if (!IsAuthHost(uri) || !TryNormalizePath(uri!.AbsolutePath, out var path))
        {
            return false;
        }

        return path.StartsWith("/.well-known/", StringComparison.Ordinal) ||
            path.StartsWith("/oauth2/", StringComparison.Ordinal);
    }

    public static bool IsAuthEndpoint(Uri? uri) =>
        IsAuthOrigin(uri) && uri!.Query.Length == 0;

    public static Uri RequireAuthEndpoint(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !IsAuthEndpoint(uri))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(AuthenticationRecovery.Configuration, "untrusted_auth_destination"));
        }

        return uri;
    }

    public static bool TryNormalizePath(string absolutePath, out string normalized)
    {
        normalized = "";
        if (absolutePath.Length == 0 || absolutePath[0] != '/')
        {
            return false;
        }

        foreach (var character in absolutePath)
        {
            if (character > 127 || char.IsControl(character) || character is '%' or '\\' or '?' or '#' or ';')
            {
                return false;
            }
        }

        var segments = absolutePath.Split('/');
        var kept = new List<string>(segments.Length);
        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];
            if (index == 0)
            {
                if (segment.Length != 0)
                {
                    return false;
                }

                continue;
            }

            if (segment.Length == 0)
            {
                if (index == segments.Length - 1)
                {
                    continue;
                }

                return false;
            }

            if (segment is "." or "..")
            {
                return false;
            }

            kept.Add(segment);
        }

        normalized = "/" + string.Join('/', kept);
        return true;
    }

    private static bool TryGetNormalizedApiPath(Uri? uri, out string path)
    {
        path = "";
        if (!IsSubscriptionApi(uri) || uri!.Query.Length != 0 || HasPathTrick(uri))
        {
            return false;
        }

        return TryNormalizePath(uri.AbsolutePath, out path);
    }

    private static bool IsAuthHost(Uri? uri)
    {
        if (uri is null ||
            !uri.IsAbsoluteUri ||
            !uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
            uri.Port != 443 ||
            uri.HostNameType != UriHostNameType.Dns ||
            uri.UserInfo.Length != 0 ||
            uri.Fragment.Length != 0 ||
            !uri.Host.Equals("auth.x.ai", StringComparison.OrdinalIgnoreCase) ||
            HasPathTrick(uri))
        {
            return false;
        }

        return true;
    }

    private static bool HasPathTrick(Uri uri)
    {
        var original = uri.OriginalString;
        var end = original.Length;
        var query = original.IndexOf('?', StringComparison.Ordinal);
        var fragment = original.IndexOf('#', StringComparison.Ordinal);
        if (query >= 0)
        {
            end = Math.Min(end, query);
        }

        if (fragment >= 0)
        {
            end = Math.Min(end, fragment);
        }

        var path = original[..end];
        return path.Contains('%', StringComparison.Ordinal) ||
            path.Contains('\\', StringComparison.Ordinal) ||
            path.Contains("..", StringComparison.Ordinal) ||
            path.Contains("/./", StringComparison.Ordinal);
    }
}
