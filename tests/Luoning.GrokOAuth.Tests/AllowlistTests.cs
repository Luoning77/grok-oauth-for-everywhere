using CommunityMods.LuoningGrokOauth.Auth;
using Xunit;

namespace Luoning.GrokOAuth.Tests;

public class AllowlistTests
{
    [Theory]
    [InlineData("GET", "https://api.x.ai/v1/models", true)]
    [InlineData("GET", "https://api.x.ai/v1/models/", true)]
    [InlineData("GET", "https://API.X.AI/v1/models", true)]
    [InlineData("GET", "https://api.x.ai:443/v1/models", true)]
    [InlineData("GET", "https://cli-chat-proxy.grok.com/v1/models", true)]
    [InlineData("POST", "https://api.x.ai/v1/responses", true)]
    [InlineData("POST", "https://cli-chat-proxy.grok.com/v1/responses/", true)]
    [InlineData("POST", "https://api.x.ai/v1/chat/completions", true)]
    [InlineData("POST", "https://cli-chat-proxy.grok.com/v1/chat/completions", true)]
    [InlineData("POST", "https://api.x.ai/v1/models", false)]
    [InlineData("GET", "https://api.x.ai/v1/responses", false)]
    [InlineData("GET", "https://api.x.ai/v1/chat/completions", false)]
    [InlineData("PUT", "https://api.x.ai/v1/models", false)]
    [InlineData("GET", "https://api.x.ai/v1/models?limit=1", false)]
    [InlineData("GET", "https://api.x.ai/v1/models#frag", false)]
    [InlineData("GET", "http://api.x.ai/v1/models", false)]
    [InlineData("GET", "https://api.x.ai:8443/v1/models", false)]
    [InlineData("GET", "https://user:pass@api.x.ai/v1/models", false)]
    [InlineData("GET", "https://evil.example/v1/models", false)]
    [InlineData("GET", "https://api.x.ai.evil.example/v1/models", false)]
    [InlineData("GET", "https://auth.x.ai/v1/models", false)]
    [InlineData("POST", "https://auth.x.ai/oauth2/token", false)]
    [InlineData("GET", "https://api.x.ai/v1/models/extra", false)]
    [InlineData("GET", "https://api.x.ai/v1/Models", false)]
    [InlineData("GET", "https://api.x.ai/v1//models", false)]
    [InlineData("GET", "https://api.x.ai/v1/models/../models", false)]
    [InlineData("GET", "https://api.x.ai/v1/%2e%2e/models", false)]
    [InlineData("GET", "https://api.x.ai/v1/models%2fextra", false)]
    [InlineData("POST", "https://api.x.ai/v1/chat/completions?x=1", false)]
    [InlineData("Get", "https://api.x.ai/v1/models", false)]
    public void AllowsOnlyTheThreeSubscriptionRoutes(string method, string url, bool allowed)
    {
        var actual = GrokProtocol.IsAllowedApiRequest(new HttpMethod(method), new Uri(url));
        Assert.Equal(allowed, actual);
    }

    [Fact]
    public void RejectsAMissingRequest()
    {
        Assert.False(GrokProtocol.IsAllowedApiRequest(null, new Uri("https://api.x.ai/v1/models")));
        Assert.False(GrokProtocol.IsAllowedApiRequest(HttpMethod.Get, null));
    }

    [Theory]
    [InlineData("https://auth.x.ai/oauth2/token", true, true)]
    [InlineData("https://auth.x.ai/oauth2/revoke", true, true)]
    [InlineData("https://auth.x.ai/oauth2/userinfo", true, true)]
    [InlineData("https://auth.x.ai/oauth2/authorize", true, true)]
    [InlineData("https://auth.x.ai/.well-known/openid-configuration", true, true)]
    [InlineData("https://auth.x.ai/.well-known/jwks.json", true, true)]
    [InlineData("https://auth.x.ai/oauth2/authorize?client_id=abc", true, false)]
    [InlineData("https://auth.x.ai/oauth2/token?extra=1", true, false)]
    [InlineData("https://auth.x.ai/oauth2/../oauth2/token", false, false)]
    [InlineData("http://auth.x.ai/oauth2/token", false, false)]
    [InlineData("https://api.x.ai/oauth2/token", false, false)]
    [InlineData("https://auth.x.ai.evil.example/oauth2/token", false, false)]
    public void AuthEndpointsStayOnAuthHost(string url, bool origin, bool endpoint)
    {
        var uri = new Uri(url);
        Assert.Equal(origin, GrokProtocol.IsAuthOrigin(uri));
        Assert.Equal(endpoint, GrokProtocol.IsAuthEndpoint(uri));
    }
}
