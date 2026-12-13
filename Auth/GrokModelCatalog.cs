using System.Collections.Concurrent;
using System.Text.Json;
using Everywhere.AI;
using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal sealed class GrokModelCatalog(GrokAccountClient accounts, IAuthenticationHttpHandlerFactory httpHandlerFactory) : IDisposable
{
    private static readonly AccountModelCatalogEntry[] StaticModels =
    [
        Model("grok-4.7", "Grok 4.7", isDefault: true),
        Model("grok-4.6", "Grok 4.6", isDefault: false),
        Model("grok-4.5", "Grok 4.5", isDefault: false),
        Model("grok-4.3", "Grok 4.3", isDefault: false),
        Model("grok-build-0.1", "Grok Build", isDefault: false)
    ];

    private readonly ConcurrentDictionary<Guid, IReadOnlyList<AccountModelCatalogEntry>> _live = new();
    private readonly ConcurrentDictionary<Guid, Task> _refreshing = new();
    private readonly CancellationTokenSource _shutdown = new();

    public event EventHandler? CatalogChanged;

    public AccountModelCatalogState GetCatalog(string? accountId)
    {
        if (!Guid.TryParse(accountId, out var id) ||
            accounts.ListAccounts().FirstOrDefault(account => account.Id == id) is not { Connected: true })
        {
            return new AccountModelCatalogState([], IsAuthoritative: false, IsSignInRequired: true);
        }

        var models = _live.TryGetValue(id, out var live) && live.Count > 0 ? live : StaticModels;
        return new AccountModelCatalogState(models, IsAuthoritative: true, IsSignInRequired: false, _refreshing.ContainsKey(id));
    }

    public void RefreshInBackground(Guid accountId)
    {
        var task = RefreshCatalogAsync(accountId.ToString("D"), _shutdown.Token);
        _refreshing[accountId] = task;
        task.ContinueWith(
            finished =>
            {
                _refreshing.TryRemove(accountId, out _);
                if (finished.IsFaulted)
                {
                    _ = finished.Exception;
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
    }

    public async Task RefreshCatalogAsync(string? accountId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(accountId, out var id) ||
            !accounts.TryBind(id, out var session, out var lifetime))
        {
            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdown.Token);
        try
        {
            var inner = httpHandlerFactory.CreateHandler();
            using var http = new HttpClient(new GrokAuthHttpHandler(session, lifetime) { InnerHandler = inner }, disposeHandler: true)
            {
                Timeout = TimeSpan.FromSeconds(20)
            };
            using var response = await http.GetAsync($"{GrokProtocol.ApiBase}/models", linked.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var body = await response.Content.ReadAsByteArrayAsync(linked.Token).ConfigureAwait(false);
            var list = JsonSerializer.Deserialize(body, GrokJsonContext.Default.GrokModelList);
            var entries = list?.Data?
                .Select(item => item.Id)
                .Where(modelId => !string.IsNullOrWhiteSpace(modelId))
                .Distinct(StringComparer.Ordinal)
                .Select(modelId => Model(modelId!, modelId!, modelId == "grok-4.7"))
                .ToArray();
            if (entries is not { Length: > 0 })
            {
                return;
            }

            _live[id] = entries;
            CatalogChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception) when (linked.Token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
        }
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
    }

    private static AccountModelCatalogEntry Model(string modelId, string displayName, bool isDefault) =>
        new(
            modelId,
            displayName,
            new ModelDefinitionTemplate
            {
                ModelId = modelId,
                Name = displayName,
                SupportsToolCall = true,
                InputModalities = Modalities.Text | Modalities.Image,
                OutputModalities = Modalities.Text,
                ContextLimit = 1_000_000,
                OutputLimit = 64_000,
                IsDefault = isDefault
            });
}
