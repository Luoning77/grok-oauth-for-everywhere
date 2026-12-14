using System.Net;
using System.Text;
using System.Text.Json;
using CommunityMods.LuoningGrokOauth;
using CommunityMods.LuoningGrokOauth.Auth;
using Everywhere.Authentication;
using Everywhere.Common;
using Everywhere.Harness;
using Xunit;

namespace Luoning.GrokOAuth.Tests;

public class ReviewFixTests
{
    [Fact]
    public async Task StaticCatalogIsNotAuthoritative()
    {
        var id = SeedAccount();
        using var fixture = Fixture(id, new ScriptedHandler());
        await fixture.Accounts.RestoreAsync(CancellationToken.None);
        var state = fixture.Catalog.GetCatalog(id.ToString("D"));
        Assert.False(state.IsAuthoritative);
        Assert.False(state.IsSignInRequired);
        Assert.Contains(state.Models, model => model.ModelId == "grok-4.7");
    }

    [Fact]
    public async Task CatalogRefreshFallsBackWhenApiHostRejectsThePlan()
    {
        var id = SeedAccount();
        var handler = new ScriptedHandler
        {
            Respond = request => request.RequestUri?.Host.Equals("api.x.ai", StringComparison.OrdinalIgnoreCase) == true
                ? Json(HttpStatusCode.Forbidden, """{"error":{"code":"forbidden","message":"plan rejected"}}""")
                : Json(HttpStatusCode.OK, """{"data":[{"id":"grok-4.7"},{"id":"grok-from-proxy"}]}""")
        };
        using var fixture = Fixture(id, handler);
        await fixture.Accounts.RestoreAsync(CancellationToken.None);
        await fixture.Catalog.RefreshCatalogAsync(id.ToString("D"), CancellationToken.None);

        Assert.Contains(handler.Requests, uri => uri.Host.Equals("api.x.ai", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(handler.Requests, uri => uri.Host.Equals("cli-chat-proxy.grok.com", StringComparison.OrdinalIgnoreCase));
        var state = fixture.Catalog.GetCatalog(id.ToString("D"));
        Assert.True(state.IsAuthoritative);
        Assert.Contains(state.Models, model => model.ModelId == "grok-from-proxy");
    }

    [Fact]
    public async Task CatalogRefreshStopsAfterTheApiHostSucceeds()
    {
        var id = SeedAccount();
        var handler = new ScriptedHandler
        {
            Respond = _ => Json(HttpStatusCode.OK, """{"data":[{"id":"grok-live"}]}""")
        };
        using var fixture = Fixture(id, handler);
        await fixture.Accounts.RestoreAsync(CancellationToken.None);
        await fixture.Catalog.RefreshCatalogAsync(id.ToString("D"), CancellationToken.None);

        Assert.Single(handler.Requests);
        Assert.Equal("api.x.ai", handler.Requests[0].Host);
        var state = fixture.Catalog.GetCatalog(id.ToString("D"));
        Assert.True(state.IsAuthoritative);
        Assert.Equal("grok-live", Assert.Single(state.Models).ModelId);
    }

    [Fact]
    public async Task RestoredAccountRefreshesInTheBackground()
    {
        var id = SeedAccount();
        var handler = new ScriptedHandler
        {
            Respond = _ => Json(HttpStatusCode.OK, """{"data":[{"id":"grok-restored"}]}""")
        };
        using var fixture = Fixture(id, handler);
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Catalog.CatalogChanged += (_, _) =>
        {
            if (fixture.Catalog.GetCatalog(id.ToString("D")).IsAuthoritative)
            {
                changed.TrySetResult();
            }
        };

        await fixture.Accounts.RestoreAsync(CancellationToken.None);
        foreach (var account in fixture.Accounts.ListAccounts())
        {
            if (account.Connected)
            {
                fixture.Catalog.RefreshInBackground(account.Id);
            }
        }

        await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains(fixture.Catalog.GetCatalog(id.ToString("D")).Models, model => model.ModelId == "grok-restored");
    }

    [Fact]
    public async Task DisposingDuringBrowserWaitDoesNotThrowFromTheSignInLock()
    {
        GrokAccountClient client = null!;
        var opened = false;
        client = new GrokAccountClient(
            new MemoryStorage(),
            new HttpClient(new HttpClientHandler()),
            (_, _) =>
            {
                opened = true;
                client.Dispose();
                return Task.CompletedTask;
            });

        var error = await Record.ExceptionAsync(() => client.SignInAsync(null, CancellationToken.None));
        Assert.True(opened);
        Assert.NotNull(error);
        Assert.IsNotType<ObjectDisposedException>(error);
    }

    [Theory]
    [InlineData(AuthenticationRecovery.PermissionDenied, "endpoint_not_allowed", typeof(HandledChatException.PermissionDenied))]
    [InlineData(AuthenticationRecovery.Configuration, "redirect_uri_unavailable", typeof(HandledChatException.InvalidConfiguration))]
    [InlineData(AuthenticationRecovery.Storage, "registry_write_failed", typeof(HandledChatException.ServiceUnavailable))]
    [InlineData(AuthenticationRecovery.SignIn, "session_missing", typeof(HandledChatException.AuthenticationFailure.LoginRequired))]
    public void LocalFailuresKeepTheirCategoryWithoutAnHttpStatus(
        AuthenticationRecovery recovery,
        string code,
        Type expected)
    {
        using var provider = Provider(new ScriptedHandler());
        var evidence = new ChatExceptionEvidence(
            new AuthenticationException(new AuthenticationFailure(recovery, code)));
        var handled = provider.NormalizeException(evidence);
        Assert.IsType(expected, handled);
    }

    [Fact]
    public void StatusCodesStillWinOverRecovery()
    {
        using var provider = Provider(new ScriptedHandler());
        var evidence = new ChatExceptionEvidence(new InvalidOperationException("quota"));
        evidence.StatusCode = HttpStatusCode.PaymentRequired;
        Assert.IsType<HandledChatException.QuotaExceeded>(provider.NormalizeException(evidence));

        evidence.StatusCode = HttpStatusCode.Forbidden;
        Assert.IsType<HandledChatException.PermissionDenied>(provider.NormalizeException(evidence));
        Assert.Null(provider.NormalizeException(new ChatExceptionEvidence(new InvalidOperationException("plain"))));
    }

    private static Guid SeedAccount()
    {
        return Guid.NewGuid();
    }

    private static CatalogFixture Fixture(Guid id, ScriptedHandler handler)
    {
        var storage = new MemoryStorage();
        var registry = new GrokRegistry
        {
            Accounts =
            [
                new GrokAccountRecord
                {
                    Id = id,
                    Subject = "user-1",
                    DisplayName = "Ada",
                    Email = "ada@example.com"
                }
            ]
        };
        storage.WriteAsync(
            "registry",
            JsonSerializer.Serialize(registry, GrokJsonContext.Default.GrokRegistry),
            CancellationToken.None).GetAwaiter().GetResult();
        var credentials = new TokenCredentials
        {
            AccessToken = "access-token",
            RefreshToken = "refresh-token",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(2)
        };
        storage.WriteAsync(
            $"acct-{id:N}",
            JsonSerializer.Serialize(credentials, CredentialJsonContext.Default.TokenCredentials),
            CancellationToken.None).GetAwaiter().GetResult();
        return new CatalogFixture(storage, handler);
    }

    private static GrokAuthenticationProvider Provider(ScriptedHandler handler)
    {
        var storage = new MemoryStorage();
        var accounts = new GrokAccountClient(storage, new HttpClient(new HttpClientHandler()), (_, _) => Task.CompletedTask);
        var catalog = new GrokModelCatalog(accounts, new ScriptedHandlerFactory(handler));
        return new GrokAuthenticationProvider(accounts, catalog);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class CatalogFixture : IDisposable
    {
        public CatalogFixture(MemoryStorage storage, ScriptedHandler handler)
        {
            Accounts = new GrokAccountClient(storage, new HttpClient(new HttpClientHandler()), (_, _) => Task.CompletedTask);
            Catalog = new GrokModelCatalog(Accounts, new ScriptedHandlerFactory(handler));
        }

        public GrokAccountClient Accounts { get; }

        public GrokModelCatalog Catalog { get; }

        public void Dispose()
        {
            Catalog.Dispose();
            Accounts.Dispose();
        }
    }

    private sealed class MemoryStorage : IProtectedStorage
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public Task<IAsyncDisposable> AcquireAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult<IAsyncDisposable>(new Lease());

        public Task<string?> ReadAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);

        public Task WriteAsync(string key, string value, CancellationToken cancellationToken)
        {
            _values[key] = value;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string key, CancellationToken cancellationToken)
        {
            _values.Remove(key);
            return Task.CompletedTask;
        }

        private sealed class Lease : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class ScriptedHandler : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } =
            static _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(Respond(request));
        }
    }

    private sealed class ScriptedHandlerFactory(ScriptedHandler handler) : IAuthenticationHttpHandlerFactory
    {
        public HttpMessageHandler CreateHandler(bool allowAutoRedirect = false, bool useCookies = false) => handler;
    }
}
