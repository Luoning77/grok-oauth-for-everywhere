namespace CommunityMods.LuoningGrokOauth.Auth;

internal static class GrokDiagnostics
{
    public static string? Identifier(string? value)
    {
        if (value is not { Length: > 0 and <= 128 } || value.Contains("eyJ", StringComparison.Ordinal))
        {
            return null;
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('_' or '-' or '.' or '[' or ']'))
            {
                return null;
            }
        }

        return value;
    }

    public static string? Message(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Contains("Bearer ", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("sk-", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("eyJ", StringComparison.Ordinal))
        {
            return null;
        }

        const int maxLength = 256;
        Span<char> buffer = stackalloc char[Math.Min(trimmed.Length, maxLength)];
        var count = 0;
        var previousWasWhitespace = false;
        foreach (var character in trimmed)
        {
            if (char.IsControl(character) || char.IsWhiteSpace(character))
            {
                if (!previousWasWhitespace && count > 0)
                {
                    if (count >= maxLength)
                    {
                        break;
                    }

                    buffer[count++] = ' ';
                    previousWasWhitespace = true;
                }

                continue;
            }

            if (count >= maxLength)
            {
                break;
            }

            buffer[count++] = character;
            previousWasWhitespace = false;
        }

        return count == 0 ? null : new string(buffer[..count]).TrimEnd();
    }
}
