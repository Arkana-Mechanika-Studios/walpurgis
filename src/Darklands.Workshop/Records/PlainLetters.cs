using System.Globalization;
using System.Text;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// A name in the letters a code may have: "Köln" is koeln and "Straße" strasse, as one writes them where these letters are missing; other
/// letters lose their marks ("Élan" is elan).
/// </summary>
// Not in the original: the Workshop.
internal static class PlainLetters
{
    private static readonly Dictionary<char, string> Written = new()
    {
        ['ä'] = "ae", ['ö'] = "oe", ['ü'] = "ue", ['ß'] = "ss", ['æ'] = "ae", ['œ'] = "oe", ['ø'] = "o", ['ł'] = "l", ['đ'] = "d", ['ð'] = "d", ['þ'] = "th", ['ı'] = "i",
    };

    // the names Windows keeps for its devices, whatever stands behind a full stop after them: no folder may have one
    private static readonly HashSet<string> Devices = new(["con", "prn", "aux", "nul", .. Enumerable.Range(0, 10).SelectMany(n =>
        new[] { "com", "lpt" }.Select(d => d + n.ToString(CultureInfo.InvariantCulture)))], StringComparer.OrdinalIgnoreCase);

    /// <summary><paramref name="name"/> in small letters without marks; what is no letter or digit stays as it is.</summary>
    public static string Of(string name)
    {
        var plain = new StringBuilder();
        // (a mark may stand behind its letter as a character of its own)
        foreach (var letter in name.Normalize(NormalizationForm.FormC).ToLowerInvariant())
        {
            if (Written.TryGetValue(letter, out var written))
            {
                plain.Append(written);
                continue;
            }
            foreach (var part in letter.ToString().Normalize(NormalizationForm.FormD).Where(p => CharUnicodeInfo.GetUnicodeCategory(p) != UnicodeCategory.NonSpacingMark))
            {
                plain.Append(part);
            }
        }
        return plain.ToString();
    }

    /// <summary>Whether Windows lets no folder have this name.</summary>
    public static bool IsDevice(string name) => Devices.Contains(name);
}
