namespace JobAgent.Application.Common;

/// <summary>
/// Token-aware keyword matching for exclusion lists.
/// Raw substring matching made "iOS" match inside "ambitious", "previous" and "obvious",
/// which silently rejected large parts of the catalog.
/// </summary>
public static class KeywordMatcher
{
    public static bool ContainsKeyword(string? text, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(keyword))
            return false;

        var haystack = text.ToLowerInvariant();
        var needle = keyword.Trim().ToLowerInvariant();
        if (needle.Length == 0)
            return false;

        // Only enforce a boundary on ends that are alphanumeric: "C#" has no word char after '#',
        // and ".NET" has none before '.', so those ends must stay unanchored.
        var checkStart = char.IsLetterOrDigit(needle[0]);
        var checkEnd = char.IsLetterOrDigit(needle[^1]);

        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            var startOk = !checkStart || index == 0 || !IsTokenChar(haystack[index - 1]);
            var endIndex = index + needle.Length;
            var endOk = !checkEnd || endIndex >= haystack.Length || !IsTokenChar(haystack[endIndex]);

            if (startOk && endOk)
                return true;

            index++;
        }

        return false;
    }

    public static bool ContainsAnyKeyword(string? text, IEnumerable<string> keywords) =>
        FindFirstKeyword(text, keywords) is not null;

    public static string? FindFirstKeyword(string? text, IEnumerable<string> keywords)
    {
        foreach (var keyword in keywords)
        {
            if (ContainsKeyword(text, keyword))
                return keyword;
        }

        return null;
    }

    private static bool IsTokenChar(char c) => char.IsLetterOrDigit(c) || c == '#' || c == '+';
}
