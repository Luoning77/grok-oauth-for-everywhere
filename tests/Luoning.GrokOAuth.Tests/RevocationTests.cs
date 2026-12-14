using System.Net;
using System.Reflection;
using System.Text;
using CommunityMods.LuoningGrokOauth.Auth;
using Everywhere.Authentication;
using Xunit;

namespace Luoning.GrokOAuth.Tests;

public class RevocationTests
{
    [Theory]
    [InlineData(HttpStatusCode.OK, "", true)]
    [InlineData(HttpStatusCode.OK, " \r\n\t", true)]
    [InlineData(HttpStatusCode.OK, "{}", true)]
    [InlineData(HttpStatusCode.OK, " { } ", true)]
    [InlineData(HttpStatusCode.NoContent, "", true)]
    [InlineData(HttpStatusCode.NoContent, "ignored", true)]
    [InlineData(HttpStatusCode.OK, "{\"revoked\":true}", true)]
    [InlineData(HttpStatusCode.OK, "{\"error\":\"invalid_token\"}", false)]
    [InlineData(HttpStatusCode.OK, "{\"error_description\":\"nope\"}", false)]
    [InlineData(HttpStatusCode.OK, "<html>no</html>", false)]
    [InlineData(HttpStatusCode.OK, "[]", false)]
    [InlineData(HttpStatusCode.BadRequest, "{}", false)]
    public void AcceptsEmptyOkJsonObjectAndNoContent(HttpStatusCode status, string body, bool accepted)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        Assert.Equal(accepted, GrokSession.IsConfirmedRevocation(status, bytes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevokeTreatsEmptyObjectAsSuccessUnlessRenewalIsPending(bool renewalPending)
    {
        using var http = new HttpClient(new RevokeHandler());
        using var session = new GrokSession(new MemoryCredentials(), http, new GrokIdentityValidator(http));
        var revoke = typeof(GrokSession).GetMethod("RevokeCoreAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (Task<bool>)revoke!.Invoke(session, [Credentials(renewalPending), CancellationToken.None])!;
        Assert.Equal(!renewalPending, await pending);
    }

    private static TokenCredentials Credentials(bool renewalPending) => new()
    {
        AccessToken = "access-token",
        RefreshToken = "refresh-token",
        ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
        RenewalPending = renewalPending
    };

    private sealed class RevokeHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post &&
                request.RequestUri?.AbsolutePath.EndsWith("/oauth2/revoke", StringComparison.Ordinal) == true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class MemoryCredentials : ICredentialPersistence
    {
        public Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IAsyncDisposable>(new Lease());

        public Task<TokenCredentials?> ReadAsync(CancellationToken cancellationToken) =>
            Task.FromResult<TokenCredentials?>(null);

        public Task WriteAsync(TokenCredentials credentials, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task DeleteAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        private sealed class Lease : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
