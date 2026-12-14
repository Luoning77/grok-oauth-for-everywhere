using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal sealed class GrokAuthHttpHandler(AuthenticationSession session, long? expectedLifetime)
    : AuthenticationHttpHandler(session, expectedLifetime, allowBodyReplay: true)
{
    protected override void ValidateDestination(Uri? uri)
    {
        if (!GrokProtocol.IsSubscriptionApi(uri) ||
            uri!.Query.Length != 0 ||
            !GrokProtocol.TryNormalizePath(uri.AbsolutePath, out var path) ||
            path is not ("/v1/models" or "/v1/responses" or "/v1/chat/completions"))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(AuthenticationRecovery.PermissionDenied, "endpoint_not_allowed"));
        }
    }

    protected override void ApplyCredentials(HttpRequestMessage request, CredentialLease lease)
    {
        if (!GrokProtocol.IsAllowedApiRequest(request.Method, request.RequestUri))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(AuthenticationRecovery.PermissionDenied, "endpoint_not_allowed"));
        }

        base.ApplyCredentials(request, lease);
    }

    protected override Exception CreateMissingSessionException() =>
        new AuthenticationException(new AuthenticationFailure(AuthenticationRecovery.SignIn, "session_missing"));

    protected override bool ShouldRethrowRefreshFailure(AuthenticationException exception) =>
        exception.Failure.Recovery is AuthenticationRecovery.SignIn or AuthenticationRecovery.Storage;
}

internal sealed class GrokResourceHandler : DelegatingHandler
{
    internal static HttpMessageHandler Create(AuthenticationSession session, long? lifetime, HttpMessageHandler inner) =>
        new GrokResourceHandler
        {
            InnerHandler = new GrokAuthHttpHandler(session, lifetime) { InnerHandler = inner }
        };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!GrokProtocol.IsAllowedApiRequest(request.Method, request.RequestUri))
        {
            throw new AuthenticationException(
                new AuthenticationFailure(AuthenticationRecovery.PermissionDenied, "endpoint_not_allowed"));
        }

        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            var bytes = await ReadErrorAsync(response.Content, cancellationToken).ConfigureAwait(false);
            var requestId = response.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null;
            throw new AuthenticationException(GrokErrors.FromBody(response.StatusCode, bytes, requestId));
        }
    }

    private static async Task<byte[]> ReadErrorAsync(HttpContent content, CancellationToken cancellationToken)
    {
        const int maximumLength = 262_144;
        if (content.Headers.ContentLength > maximumLength)
        {
            return [];
        }

        try
        {
            await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            while (true)
            {
                var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    return output.ToArray();
                }

                if (output.Length + read > maximumLength)
                {
                    return [];
                }

                output.Write(buffer, 0, read);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return [];
        }
    }
}
