namespace CommunityMods.LuoningGrokOauth.Auth;

internal static class GrokProtocol
{
    public const string ClientId = "b1a00492-073a-47ea-816f-4c329264a828";
    public const string Scope = "openid profile email offline_access grok-cli:access api:access";
    public const string AuthorizeEndpoint = "https://auth.x.ai/oauth2/authorize";
    public const string TokenEndpoint = "https://auth.x.ai/oauth2/token";
    public const int CallbackPort = 56121;
    public const string CallbackPath = "/callback";
    public const string RedirectUri = "http://127.0.0.1:56121/callback";
    public const string UserInfoEndpoint = "https://auth.x.ai/oauth2/userinfo";
    public const string RevokeEndpoint = "https://auth.x.ai/oauth2/revoke";
    public const string ApiBase = "https://api.x.ai/v1";

    public static bool IsSubscriptionHost(string host) =>
        host.Equals("api.x.ai", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("cli-chat-proxy.grok.com", StringComparison.OrdinalIgnoreCase);

    public static bool IsSubscriptionApi(Uri? uri)
    {
        if (uri is null ||
            uri.Scheme != "https" ||
            uri.Port != 443 ||
            uri.UserInfo.Length != 0 ||
            uri.Fragment.Length != 0)
        {
            return false;
        }

        return IsSubscriptionHost(uri.Host);
    }
}
