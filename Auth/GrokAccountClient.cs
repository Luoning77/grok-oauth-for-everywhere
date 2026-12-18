using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal sealed record GrokAccountSnapshot(
    Guid Id,
    string DisplayName,
    string? Email,
    bool Connected,
    AuthenticationFailure? Failure);

internal sealed class GrokAccountClient(
    IProtectedStorage storage,
    HttpClient transport,
    Func<Uri, CancellationToken, Task> openBrowser) : IDisposable
{
    private const string RegistryKey = "registry";

    private readonly GrokIdentityValidator _identity = new(transport);
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _registryLock = new(1, 1);
    private readonly SemaphoreSlim _signInLock = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Dictionary<Guid, AccountRuntime> _accounts = [];
    private bool _disposed;

    public event EventHandler? AccountsChanged;

    public IReadOnlyList<GrokAccountSnapshot> ListAccounts()
    {
        AccountRuntime[] accounts;
        lock (_gate)
        {
            accounts = [.. _accounts.Values];
        }

        return [.. accounts.Select(Project)];
    }

    public bool TryBind(Guid accountId, out GrokSession session, out long lifetime)
    {
        lock (_gate)
        {
            if (_accounts.TryGetValue(accountId, out var runtime) && runtime.Session.Snapshot.Connected)
            {
                session = runtime.Session;
                lifetime = runtime.Session.Snapshot.Lifetime;
                return true;
            }
        }

        session = null!;
        lifetime = 0;
        return false;
    }

    public AuthenticationFailure? GetFailure(Guid accountId)
    {
        lock (_gate)
        {
            return _accounts.TryGetValue(accountId, out var runtime) ? runtime.Session.Snapshot.Failure : null;
        }
    }

    public async Task RestoreAsync(CancellationToken cancellationToken)
    {
        var registry = await ReadRegistryAsync(cancellationToken).ConfigureAwait(false);
        foreach (var record in registry.Accounts)
        {
            var runtime = GetOrCreate(record);
            if (runtime.Session.Snapshot.Connected)
            {
                continue;
            }

            try
            {
                await runtime.Session.RestoreAsync(runtime.Session.Snapshot.Lifetime, cancellationToken).ConfigureAwait(false);
            }
            catch (AuthenticationException)
            {
            }
        }

        AccountsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<GrokAccountSnapshot> SignInAsync(Guid? accountId, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _signInLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdown.Token);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));
        try
        {
            using var receiver = LoopbackAuthorizationReceiver.Start(
                [GrokProtocol.CallbackPort],
                GrokProtocol.CallbackPath);
            var attempt = receiver.Attempt;
            if (!string.Equals(attempt.RedirectUri.AbsoluteUri, GrokProtocol.RedirectUri, StringComparison.Ordinal))
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.Configuration, "redirect_uri_unavailable"));
            }

            var parameters = new Dictionary<string, string>
            {
                ["client_id"] = GrokProtocol.ClientId,
                ["response_type"] = "code",
                ["redirect_uri"] = attempt.RedirectUri.AbsoluteUri,
                ["scope"] = GrokProtocol.Scope,
                ["state"] = attempt.State,
                ["nonce"] = attempt.Nonce,
                ["code_challenge"] = attempt.Challenge,
                ["code_challenge_method"] = "S256",
                ["plan"] = "generic"
            };
            var authorizeUri = new Uri(
                GrokProtocol.AuthorizeEndpoint + "?" + string.Join(
                    "&",
                    parameters.Select(pair =>
                        Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value))));
            if (!GrokProtocol.IsAuthOrigin(authorizeUri) ||
                !GrokProtocol.TryNormalizePath(authorizeUri.AbsolutePath, out var authorizePath) ||
                authorizePath != "/oauth2/authorize")
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.Configuration, "untrusted_auth_destination"));
            }

            await openBrowser(authorizeUri, timeout.Token).ConfigureAwait(false);

            var callback = await receiver.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            if (callback.ContainsKey("error"))
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.RequestConsent, "authorization_denied"));
            }

            if (!callback.TryGetValue("code", out var code) || string.IsNullOrEmpty(code))
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.SignIn, "authorization_code_missing"));
            }

            var token = await ExchangeCodeAsync(code, attempt, timeout.Token).ConfigureAwait(false);
            var identity = await ReadIdentityAsync(token, attempt.Nonce, timeout.Token).ConfigureAwait(false);
            if (identity.Subject is not { Length: > 0 } subject)
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.SignIn, "identity_missing"));
            }

            var record = await UpsertRecordAsync(accountId, subject, identity, timeout.Token).ConfigureAwait(false);
            var runtime = GetOrCreate(record);
            var credentials = GrokSession.WithGrant(
                GrokSession.Normalize(token, null, DateTimeOffset.UtcNow),
                subject,
                attempt.Nonce);
            var committed = await runtime.Session
                .ReplaceAsync(credentials, runtime.Session.Snapshot.Lifetime, timeout.Token)
                .ConfigureAwait(false);
            if (committed is null)
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.SignIn, "session_changed"));
            }

            AccountsChanged?.Invoke(this, EventArgs.Empty);
            return Project(runtime);
        }
        finally
        {
            Release(_signInLock);
        }
    }

    public async Task SignOutAsync(Guid accountId, CancellationToken cancellationToken)
    {
        AccountRuntime? runtime;
        lock (_gate)
        {
            _accounts.TryGetValue(accountId, out runtime);
        }

        if (runtime is null)
        {
            return;
        }

        var stopped = runtime.Session.Stop(new AuthenticationFailure(AuthenticationRecovery.SignIn, "signed_out"));
        var result = await runtime.Session.FinishSignOutAsync(stopped, cancellationToken).ConfigureAwait(false);
        if (!result.LocalCleanupConfirmed)
        {
            AccountsChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        try
        {
            await UpdateRegistryAsync(
                    registry => registry.Accounts.RemoveAll(account => account.Id == accountId) > 0,
                    CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            AccountsChanged?.Invoke(this, EventArgs.Empty);
            return;
        }
        lock (_gate)
        {
            if (_accounts.Remove(accountId, out var removed))
            {
                removed.Session.Changed -= HandleSessionChanged;
                removed.Session.Dispose();
            }
        }

        AccountsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shutdown.Cancel();
        lock (_gate)
        {
            foreach (var runtime in _accounts.Values)
            {
                runtime.Session.Changed -= HandleSessionChanged;
                runtime.Session.Dispose();
            }

            _accounts.Clear();
        }

        transport.Dispose();
        _shutdown.Dispose();
        _registryLock.Dispose();
        _signInLock.Dispose();
    }

    private async Task<GrokTokenResponse> ExchangeCodeAsync(
        string code,
        AuthorizationAttempt attempt,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, GrokProtocol.RequireAuthEndpoint(GrokProtocol.TokenEndpoint))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = GrokProtocol.ClientId,
                ["code"] = code,
                ["redirect_uri"] = attempt.RedirectUri.AbsoluteUri,
                ["code_verifier"] = attempt.Verifier
            })
        };
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await transport.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            return JsonSerializer.Deserialize(body, GrokJsonContext.Default.GrokTokenResponse) ??
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.SignIn, "malformed_token_response"));
        }

        var error = GrokDiagnostics.Identifier(GrokErrors.ReadOAuthErrorCode(body));
        throw new AuthenticationException(
            new AuthenticationFailure(
                error is "access_denied" or "authorization_denied"
                    ? AuthenticationRecovery.RequestConsent
                    : AuthenticationRecovery.SignIn,
                error ?? "authorization_code_failed",
                response.StatusCode));
    }

    private async Task<GrokIdentity> ReadIdentityAsync(
        GrokTokenResponse token,
        string nonce,
        CancellationToken cancellationToken)
    {
        var verified = await _identity.ValidateAsync(token.IdToken, nonce, cancellationToken).ConfigureAwait(false);
        return await MergeUserInfoAsync(token.AccessToken, verified, cancellationToken).ConfigureAwait(false);
    }

    private async Task<GrokIdentity> MergeUserInfoAsync(
        string? accessToken,
        GrokIdentity identity,
        CancellationToken cancellationToken)
    {
        if (accessToken is not { Length: > 0 })
        {
            return identity;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, GrokProtocol.RequireAuthEndpoint(GrokProtocol.UserInfoEndpoint));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await transport.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return identity;
            }

            var body = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var remote = JsonSerializer.Deserialize(body, GrokJsonContext.Default.GrokIdentity);
            if (remote is null)
            {
                return identity;
            }

            return new GrokIdentity
            {
                Subject = identity.Subject,
                Email = remote.Email ?? identity.Email,
                Name = remote.Name ?? identity.Name,
                PreferredUsername = remote.PreferredUsername ?? identity.PreferredUsername
            };
        }
        catch (HttpRequestException)
        {
            return identity;
        }
    }

    private async Task<GrokAccountRecord> UpsertRecordAsync(
        Guid? requestedId,
        string subject,
        GrokIdentity identity,
        CancellationToken cancellationToken)
    {
        GrokAccountRecord? saved = null;
        await UpdateRegistryAsync(registry =>
        {
            var existing = requestedId is { } id
                ? registry.Accounts.FirstOrDefault(account => account.Id == id)
                : registry.Accounts.FirstOrDefault(account => account.Subject == subject);
            if (requestedId is not null && existing is null)
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.SignIn, "account_missing"));
            }

            if (existing is not null &&
                existing.Subject.Length > 0 &&
                !string.Equals(existing.Subject, subject, StringComparison.Ordinal))
            {
                throw new AuthenticationException(
                    new AuthenticationFailure(AuthenticationRecovery.SignIn, "profile_identity_mismatch"));
            }

            saved = existing ?? new GrokAccountRecord { Id = Guid.NewGuid() };
            saved.Subject = subject;
            saved.Email = identity.Email;
            saved.DisplayName = identity.Name ?? identity.PreferredUsername ?? identity.Email ?? "Grok";
            if (existing is null)
            {
                registry.Accounts.Add(saved);
            }

            return true;
        }, cancellationToken).ConfigureAwait(false);

        return saved ?? throw new AuthenticationException(
            new AuthenticationFailure(AuthenticationRecovery.Storage, "registry_write_failed"));
    }

    private AccountRuntime GetOrCreate(GrokAccountRecord record)
    {
        lock (_gate)
        {
            if (_accounts.TryGetValue(record.Id, out var existing))
            {
                existing.Record.Subject = record.Subject;
                existing.Record.Email = record.Email;
                existing.Record.DisplayName = record.DisplayName;
                return existing;
            }

            var session = new GrokSession(
                new ProtectedCredentialPersistence(storage, $"acct-{record.Id:N}"),
                transport,
                _identity);
            var runtime = new AccountRuntime(record, session);
            session.Changed += HandleSessionChanged;
            _accounts.Add(record.Id, runtime);
            return runtime;
        }
    }

    private async Task<GrokRegistry> ReadRegistryAsync(CancellationToken cancellationToken)
    {
        await _registryLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var lease = await storage.AcquireAsync(RegistryKey, cancellationToken).ConfigureAwait(false);
            var json = await storage.ReadAsync(RegistryKey, cancellationToken).ConfigureAwait(false);
            if (json is null)
            {
                return new GrokRegistry();
            }

            return JsonSerializer.Deserialize(json, GrokJsonContext.Default.GrokRegistry) ?? new GrokRegistry();
        }
        finally
        {
            Release(_registryLock);
        }
    }

    private async Task UpdateRegistryAsync(Func<GrokRegistry, bool> mutate, CancellationToken cancellationToken)
    {
        await _registryLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var lease = await storage.AcquireAsync(RegistryKey, cancellationToken).ConfigureAwait(false);
            var json = await storage.ReadAsync(RegistryKey, cancellationToken).ConfigureAwait(false);
            var registry = json is null
                ? new GrokRegistry()
                : JsonSerializer.Deserialize(json, GrokJsonContext.Default.GrokRegistry) ?? new GrokRegistry();
            if (!mutate(registry))
            {
                return;
            }

            await storage.WriteAsync(
                RegistryKey,
                JsonSerializer.Serialize(registry, GrokJsonContext.Default.GrokRegistry),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Release(_registryLock);
        }
    }

    private static void Release(SemaphoreSlim gate)
    {
        try
        {
            gate.Release();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void HandleSessionChanged(object? sender, EventArgs e) =>
        AccountsChanged?.Invoke(this, EventArgs.Empty);

    private static GrokAccountSnapshot Project(AccountRuntime runtime)
    {
        var snapshot = runtime.Session.Snapshot;
        var name = string.IsNullOrWhiteSpace(runtime.Record.DisplayName) ? "Grok" : runtime.Record.DisplayName;
        return new GrokAccountSnapshot(
            runtime.Record.Id,
            name,
            runtime.Record.Email,
            snapshot.Connected,
            snapshot.Failure);
    }

    private sealed class AccountRuntime(GrokAccountRecord record, GrokSession session)
    {
        public GrokAccountRecord Record { get; } = record;

        public GrokSession Session { get; } = session;
    }
}
