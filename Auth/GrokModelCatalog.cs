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

    private static readonly string[] ModelListEndpoints =
    [
        $"{GrokProtocol.ApiBase}/models",
        $"{GrokProtocol.ProxyApiBase}/models"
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

        if (_live.TryGetValue(id, out var live) && live.Count > 0)
        {
            return new AccountModelCatalogState(live, IsAuthoritative: true, IsSignInRequired: false, _refreshing.ContainsKey(id));
        }

        return new AccountModelCatalogState(StaticModels, IsAuthoritative: false, IsSignInRequired: false, _refreshing.ContainsKey(id));
    }

    public void RefreshInBackground(Guid accountId)
    {
        var task = RefreshCatalogAsync(accountId.ToString("D"), _shutdown.Token);
        _refreshing[accountId] = task;
        task.ContinueWith(
            finished =>
            {
                _refreshing.TryRemove(new KeyValuePair<Guid, Task>(accountId, finished));
                if (finished.IsFaulted)
                {
                    _ = finished.Exception;
                }

                CatalogChanged?.Invoke(this, EventArgs.Empty);
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
        CatalogChanged?.Invoke(this, EventArgs.Empty);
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
            using var http = new HttpClient(GrokResourceHandler.Create(session, lifetime, inner), disposeHandler: true)
            {
                Timeout = TimeSpan.FromSeconds(20)
            };
            foreach (var endpoint in ModelListEndpoints)
            {
                try
                {
                    if (await TryStoreCatalogAsync(http, endpoint, id, linked.Token).ConfigureAwait(false))
                    {
                        return;
                    }
                }
                catch (Exception) when (linked.Token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                }
            }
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

    private async Task<bool> TryStoreCatalogAsync(
        HttpClient http,
        string endpoint,
        Guid id,
        CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(endpoint, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        var body = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var list = JsonSerializer.Deserialize(body, GrokJsonContext.Default.GrokModelList);
        var entries = list?.Data?
            .Select(item => item.Id)
            .Where(modelId => !string.IsNullOrWhiteSpace(modelId))
            .Distinct(StringComparer.Ordinal)
            .Select(modelId => Model(modelId!, modelId!, modelId == "grok-4.7"))
            .ToArray();
        if (entries is not { Length: > 0 })
        {
            return false;
        }

        _live[id] = entries;
        CatalogChanged?.Invoke(this, EventArgs.Empty);
        return true;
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
