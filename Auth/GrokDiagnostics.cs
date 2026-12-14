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
        if (ContainsSecret(trimmed))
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

    private static bool ContainsSecret(string value)
    {
        if (value.Contains("Bearer ", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("eyJ", StringComparison.Ordinal))
        {
            return true;
        }

        const string tokenPrefix = "sk-";
        var index = 0;
        while (index <= value.Length - tokenPrefix.Length)
        {
            var found = value.IndexOf(tokenPrefix, index, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                return false;
            }

            if (found == 0 || !char.IsAsciiLetterOrDigit(value[found - 1]))
            {
                return true;
            }

            index = found + 1;
        }

        return false;
    }
}
