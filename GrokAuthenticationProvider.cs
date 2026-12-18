using System.Net;
using Everywhere.AI;
using Everywhere.Authentication;
using Everywhere.Common;
using Everywhere.Harness;
using Everywhere.I18N;
using CommunityMods.LuoningGrokOauth.Auth;
using CommunityMods.LuoningGrokOauth.I18N;
using Tabler.Avalonia;

namespace CommunityMods.LuoningGrokOauth;

internal sealed class GrokAuthenticationProvider(GrokAccountClient accounts, GrokModelCatalog catalog) : IAuthenticationProvider, IAccountModelCatalogProvider, IDisposable
{
    private static readonly ColoredIcon GrokIcon = new(ColoredIconType.Tabler) { Kind = TablerIconKind.Sparkles };

    public string Id => LuoningGrokOauthMod.ModId;

    public IDynamicLocaleKey DisplayNameKey { get; } = new DynamicLocaleKey(LocaleKey.Provider_DisplayName);

    public IDynamicLocaleKey DescriptionKey { get; } = new DynamicLocaleKey(LocaleKey.Provider_Description);

    public ColoredIcon Icon => GrokIcon;

    public bool SupportsCustomRequestHeaders => false;

    public event EventHandler? Changed
    {
        add => accounts.AccountsChanged += value;
        remove => accounts.AccountsChanged -= value;
    }

    public event EventHandler? CatalogChanged
    {
        add => catalog.CatalogChanged += value;
        remove => catalog.CatalogChanged -= value;
    }

    public AccountModelCatalogState GetCatalog(string? accountId) => catalog.GetCatalog(accountId);

    public Task RefreshCatalogAsync(string? accountId, CancellationToken cancellationToken = default) =>
        catalog.RefreshCatalogAsync(accountId, cancellationToken);

    public IReadOnlyList<AuthenticationAccountInfo> ListAccounts() =>
        [.. accounts.ListAccounts().Select(Project)];

    public async Task<AuthenticationAccountInfo?> SignInAsync(CancellationToken cancellationToken = default)
    {
        var account = await accounts.SignInAsync(null, cancellationToken).ConfigureAwait(false);
        catalog.RefreshInBackground(account.Id);
        return Project(account);
    }

    public async Task<AuthenticationAccountInfo?> ReauthorizeAsync(string accountId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(accountId, out var id))
        {
            throw new AuthenticationException(new AuthenticationFailure(AuthenticationRecovery.SignIn, "account_missing"));
        }

        var account = await accounts.SignInAsync(id, cancellationToken).ConfigureAwait(false);
        catalog.RefreshInBackground(account.Id);
        return Project(account);
    }

    public Task SignOutAsync(string accountId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(accountId, out var id))
        {
            return Task.CompletedTask;
        }

        return accounts.SignOutAsync(id, cancellationToken);
    }

    public bool SupportsEndpoint(ModelProviderSchema schema, string? endpoint)
    {
        if (schema is not (ModelProviderSchema.OpenAI or ModelProviderSchema.OpenAIResponses) ||
            string.IsNullOrWhiteSpace(endpoint) ||
            !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        return GrokProtocol.IsSubscriptionApi(uri) &&
            uri.Query.Length == 0 &&
            (path.Length == 0 || path.Equals("/v1", StringComparison.OrdinalIgnoreCase));
    }

    public HttpMessageHandler CreateHttpHandler(ExternalAuthentication authentication, HttpMessageHandler innerHandler)
    {
        if (!Guid.TryParse(authentication.AccountId, out var accountId) ||
            !accounts.TryBind(accountId, out var session, out var lifetime))
        {
            throw new HandledChatException.AuthenticationFailure.LoginRequired(
                new AuthenticationException(new AuthenticationFailure(AuthenticationRecovery.SignIn, FailureCode(accountId))),
                new DynamicLocaleKey(LocaleKey.Error_SignInRequired));
        }

        return GrokResourceHandler.Create(session, lifetime, innerHandler);
    }

    private string FailureCode(Guid accountId)
    {
        if (accounts.GetFailure(accountId) is { } failure &&
            GrokDiagnostics.Identifier(failure.Code) is { Length: > 0 and <= 96 } reason)
        {
            return $"session_{reason}";
        }

        return "session_missing";
    }

    public void EnrichExceptionEvidence(ChatExceptionEvidence evidence)
    {
        var failure = Enumerate(evidence.OriginalException).OfType<AuthenticationException>().FirstOrDefault()?.Failure;
        evidence.ResponseBody = null;
        if (failure is null)
        {
            evidence.ErrorCode = GrokDiagnostics.Identifier(evidence.ErrorCode);
            evidence.ErrorType = GrokDiagnostics.Identifier(evidence.ErrorType);
            evidence.RequestId = GrokDiagnostics.Identifier(evidence.RequestId);
            evidence.Parameter = GrokDiagnostics.Identifier(evidence.Parameter);
            evidence.ErrorMessage = GrokDiagnostics.Message(evidence.ErrorMessage);
            return;
        }

        evidence.StatusCode ??= failure.Status;
        evidence.ErrorCode = GrokDiagnostics.Identifier(failure.Code) ?? "unknown_error";
        evidence.ErrorType = GrokDiagnostics.Identifier(evidence.ErrorType);
        evidence.RequestId = GrokDiagnostics.Identifier(failure.RequestId);
        evidence.Parameter = GrokDiagnostics.Identifier(failure.Parameter);
        evidence.ErrorMessage = GrokDiagnostics.Message(failure.Detail) ?? evidence.ErrorCode;
    }

    public HandledChatException? NormalizeException(ChatExceptionEvidence evidence)
    {
        if (evidence.StatusCode is HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests)
        {
            return new HandledChatException.QuotaExceeded(
                evidence.OriginalException,
                new DynamicLocaleKey(LocaleKey.Error_UsageLimit));
        }

        if (evidence.StatusCode == HttpStatusCode.Forbidden)
        {
            return new HandledChatException.PermissionDenied(
                evidence.OriginalException,
                new DynamicLocaleKey(LocaleKey.Error_PermissionDenied));
        }

        var failure = Enumerate(evidence.OriginalException).OfType<AuthenticationException>().FirstOrDefault()?.Failure;
        return failure?.Recovery switch
        {
            AuthenticationRecovery.SignIn or AuthenticationRecovery.RequestConsent =>
                new HandledChatException.AuthenticationFailure.LoginRequired(
                    evidence.OriginalException,
                    new DynamicLocaleKey(LocaleKey.Error_SignInRequired)),
            AuthenticationRecovery.PermissionDenied or AuthenticationRecovery.Ineligible =>
                new HandledChatException.PermissionDenied(
                    evidence.OriginalException,
                    new DynamicLocaleKey(LocaleKey.Error_PermissionDenied)),
            AuthenticationRecovery.UsageLimit =>
                new HandledChatException.QuotaExceeded(
                    evidence.OriginalException,
                    new DynamicLocaleKey(LocaleKey.Error_UsageLimit)),
            AuthenticationRecovery.Configuration =>
                new HandledChatException.InvalidConfiguration(
                    evidence.OriginalException,
                    new DynamicLocaleKey(LocaleKey.Error_Configuration)),
            AuthenticationRecovery.UnsupportedCapability =>
                new HandledChatException.UnsupportedCapability(
                    evidence.OriginalException,
                    new DynamicLocaleKey(LocaleKey.Error_UnsupportedCapability)),
            AuthenticationRecovery.Storage =>
                new HandledChatException.ServiceUnavailable(
                    evidence.OriginalException,
                    new DynamicLocaleKey(LocaleKey.Error_Storage)),
            _ => null
        };
    }

    public void Dispose()
    {
        catalog.Dispose();
        accounts.Dispose();
    }

    private static AuthenticationAccountInfo Project(GrokAccountSnapshot account)
    {
        var status = account.Connected
            ? AuthenticationAccountStatus.Connected
            : account.Failure?.Recovery == AuthenticationRecovery.Storage
                ? AuthenticationAccountStatus.Error
                : AuthenticationAccountStatus.SignInRequired;
        IDynamicLocaleKey? message = status == AuthenticationAccountStatus.SignInRequired
            ? new DynamicLocaleKey(LocaleKey.Error_SignInRequired)
            : null;
        return new AuthenticationAccountInfo(account.Id.ToString("D"), account.DisplayName, account.Email, status, message);
    }

    private static IEnumerable<Exception> Enumerate(Exception? root)
    {
        if (root is null)
        {
            yield break;
        }

        var pending = new Queue<Exception>();
        var seen = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        pending.Enqueue(root);
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            if (!seen.Add(current))
            {
                continue;
            }

            yield return current;
            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Enqueue(inner);
                }
            }
            else if (current.InnerException is { } inner)
            {
                pending.Enqueue(inner);
            }
        }
    }
}
