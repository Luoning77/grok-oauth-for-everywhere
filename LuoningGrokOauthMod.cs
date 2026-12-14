using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityMods.LuoningGrokOauth.Auth;
using Everywhere.Authentication;
using Everywhere.Configuration;
using Everywhere.I18N;
using Everywhere.Interop;
using Everywhere.Modding.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CommunityMods.LuoningGrokOauth;

public sealed class LuoningGrokOauthMod : IMod, IAsyncDisposable
{
    public const string ModId = "luoning.grok-oauth";

    private IModContext? _context;
    private GrokAuthenticationProvider? _provider;
    private IAsyncDisposable? _registration;
    private IAsyncDisposable? _settingsRegistration;

    public ValueTask InitializeAsync(IModContext context, CancellationToken cancellationToken)
    {
        _context = context;
        context.Register(
            LocaleManager.RegisterProvider(
                typeof(LuoningGrokOauthMod).Assembly,
                static () => new ResourceManagerLocaleResourceProvider(
                    "CommunityMods.LuoningGrokOauth.I18N.Strings",
                    typeof(LuoningGrokOauthMod).Assembly)));

        var httpHandlerFactory = context.Services.GetRequiredService<IAuthenticationHttpHandlerFactory>();
        var launcher = context.Services.GetService<ILauncher>() ?? BetterBclLauncher.Shared;
        var storage = context.CreateProtectedStorage("grok-oauth");
        var http = new HttpClient(httpHandlerFactory.CreateHandler())
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        var accounts = new GrokAccountClient(storage, http, (uri, token) => OpenBrowserAsync(launcher, uri, token));
        var catalog = new GrokModelCatalog(accounts, httpHandlerFactory);
        _provider = new GrokAuthenticationProvider(accounts, catalog);
        var authRegistry = context.Services.GetRequiredService<IAuthenticationProviderRegistry>();
        _registration = authRegistry.Register(context, _provider);
        if (context.Services.GetService<IModSettingsRegistry>() is { } settingsRegistry)
        {
            var settings = new GrokOAuthSettings(authRegistry, context.Services.GetRequiredService<Settings>());
            _settingsRegistration = settingsRegistry.Register(context, () => settings.SettingsItems);
        }

        return new ValueTask(RestoreAsync(accounts, catalog, cancellationToken));
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_settingsRegistration is { } settingsRegistration)
            {
                if (_context?.StopReason == ModStopReason.Exit)
                {
                    await settingsRegistration.DisposeAsync().ConfigureAwait(false);
                }
                else
                {
                    await Dispatcher.UIThread.InvokeAsync(() => settingsRegistration.DisposeAsync().AsTask()).ConfigureAwait(false);
                }
            }

            if (_registration is { } registration)
            {
                await registration.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _provider?.Dispose();
            _settingsRegistration = null;
            _registration = null;
            _provider = null;
            _context = null;
        }
    }

    internal static async Task RestoreAsync(
        GrokAccountClient accounts,
        GrokModelCatalog catalog,
        CancellationToken cancellationToken)
    {
        try
        {
            await accounts.RestoreAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return;
        }

        foreach (var account in accounts.ListAccounts())
        {
            if (account.Connected)
            {
                catalog.RefreshInBackground(account.Id);
            }
        }
    }

    private static async Task OpenBrowserAsync(ILauncher launcher, Uri uri, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!await launcher.LaunchUriAsync(uri).ConfigureAwait(false))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(AuthenticationRecovery.RetryLater, "browser_launch_failed"));
        }
    }
}
