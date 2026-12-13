using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal sealed class GrokAuthHttpHandler(AuthenticationSession session, long? expectedLifetime)
    : AuthenticationHttpHandler(session, expectedLifetime, allowBodyReplay: true)
{
    protected override void ValidateDestination(Uri? uri)
    {
        if (!GrokProtocol.IsSubscriptionApi(uri))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(AuthenticationRecovery.PermissionDenied, "endpoint_not_allowed"));
        }
    }

    protected override Exception CreateMissingSessionException() =>
        new AuthenticationException(new AuthenticationFailure(AuthenticationRecovery.SignIn, "session_missing"));

    protected override bool ShouldRethrowRefreshFailure(AuthenticationException exception) =>
        exception.Failure.Recovery is AuthenticationRecovery.SignIn or AuthenticationRecovery.Storage;
}
