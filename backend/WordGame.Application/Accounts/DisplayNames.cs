using System.Text;

namespace WordGame.Application.Accounts;

// Public display names (player-identity.md §2). The reserved list lives only here.
public static class DisplayNames
{
    private static readonly string[] Reserved = ["ADMIN", "ADMINISTRATOR", "MODERATOR", "MOD", "SYSTEM", "SUPPORT", "WORDGAME", "GUEST"];
    private static readonly string[] ReservedPrefixes = ["ADMIN", "MODERATOR", "SYSTEM", "SUPPORT", "WORDGAME", "GUEST"];

    public static string Clean(string value) => value.Trim().Normalize(NormalizationForm.FormKC);

    public static string Normalize(string value) => Clean(value).ToUpperInvariant();

    public static bool IsValid(string? value)
    {
        if (value is null) { return false; }
        var name = Clean(value);
        if (name.Length is < 3 or > 20 || !char.IsLetterOrDigit(name[0]) || !char.IsLetterOrDigit(name[^1])) { return false; }
        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            if (character == ' ' && name[index - 1] == ' ') { return false; }
            if (!char.IsLetterOrDigit(character) && character is not ('_' or '-' or '.' or ' ')) { return false; }
        }
        var compact = new string(Normalize(name).Where(char.IsLetterOrDigit).ToArray());
        return !Reserved.Contains(compact, StringComparer.Ordinal) &&
            !ReservedPrefixes.Any(prefix => compact.StartsWith(prefix, StringComparison.Ordinal));
    }
}
