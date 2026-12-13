using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using Everywhere.Authentication;
using Everywhere.Configuration;
using Everywhere.I18N;
using Everywhere.Views;
using ModLocaleKey = CommunityMods.LuoningGrokOauth.I18N.LocaleKey;

namespace CommunityMods.LuoningGrokOauth;

[GeneratedSettingsItems]
public sealed partial class GrokOAuthSettings(
    IAuthenticationProviderRegistry authRegistry,
    Settings hostSettings
) : ObservableObject
{
    [JsonIgnore]
    [DynamicLocaleKey(
        ModLocaleKey.Settings_Accounts_Header,
        ModLocaleKey.Settings_Accounts_Description)]
    [SettingsItem(Group = "_")]
    public SettingsControl<ManageAuthenticationAccountsForm> AccountsControl => new(() =>
        new ManageAuthenticationAccountsForm(authRegistry, hostSettings)
        {
            ProviderId = LuoningGrokOauthMod.ModId,
            ShowProviderHeader = false
        });
}
