using System.Net;
using System.Text.Json;
using Everywhere.Authentication;

namespace CommunityMods.LuoningGrokOauth.Auth;

internal readonly record struct SanitizedServerError(string Code, string? Detail, string? RequestId);

internal static class GrokErrors
{
    public static SanitizedServerError Sanitize(HttpStatusCode status, ReadOnlySpan<byte> body, string? requestId)
    {
        var failure = FromBody(status, body, requestId);
        return new SanitizedServerError(failure.Code, failure.Detail, failure.RequestId);
    }

    public static AuthenticationFailure FromBody(HttpStatusCode status, ReadOnlySpan<byte> body, string? requestId)
    {
        string? code = null;
        string? message = null;
        try
        {
            using var document = JsonDocument.Parse(body.ToArray());
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                code = ReadString(root, "code");
                message = ReadString(root, "message");
                if (root.TryGetProperty("error", out var error))
                {
                    if (error.ValueKind == JsonValueKind.String)
                    {
                        var text = error.GetString();
                        if (GrokDiagnostics.Identifier(text) is not null)
                        {
                            code ??= text;
                        }
                        else
                        {
                            message ??= text;
                        }
                    }
                    else if (error.ValueKind == JsonValueKind.Object)
                    {
                        code = ReadString(error, "code") ?? ReadString(error, "type") ?? code;
                        message = ReadString(error, "message") ?? message;
                    }
                }
            }
        }
        catch (JsonException)
        {
        }

        return FromCode(code, status, requestId, message);
    }

    public static AuthenticationFailure FromCode(string? code, HttpStatusCode status, string? requestId, string? detail)
    {
        var safeCode = GrokDiagnostics.Identifier(code) ?? $"http_{(int)status}";
        var recovery = safeCode switch
        {
            "invalid_grant" or "invalid_token" or "invalid_refresh_token" or
                "refresh_token_expired" or "refresh_token_invalidated" or "refresh_token_reused" => AuthenticationRecovery.SignIn,
            _ when status is HttpStatusCode.Unauthorized => AuthenticationRecovery.SignIn,
            _ when status is HttpStatusCode.Forbidden => AuthenticationRecovery.PermissionDenied,
            _ when status is HttpStatusCode.PaymentRequired or HttpStatusCode.TooManyRequests => AuthenticationRecovery.UsageLimit,
            _ => AuthenticationRecovery.RetryLater
        };

        return new AuthenticationFailure(
            recovery,
            safeCode,
            status,
            GrokDiagnostics.Identifier(requestId),
            Detail: GrokDiagnostics.Message(detail));
    }

    public static string? ReadOAuthErrorCode(ReadOnlySpan<byte> body)
    {
        try
        {
            using var document = JsonDocument.Parse(body.ToArray());
            if (!document.RootElement.TryGetProperty("error", out var error))
            {
                return null;
            }

            if (error.ValueKind == JsonValueKind.String)
            {
                return error.GetString();
            }

            if (error.ValueKind == JsonValueKind.Object)
            {
                return ReadString(error, "code") ?? ReadString(error, "type");
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }
}
