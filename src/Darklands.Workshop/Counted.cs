using System.Globalization;

namespace Darklands.Workshop;

/// <summary>A number with its word, as a person writes it: "1 quest", "3 quests". Never "1 quest(s)".</summary>
internal static class Counted
{
    /// <summary>
    /// <paramref name="n"/> and <paramref name="one"/>, or <paramref name="many"/> (null: <paramref name="one"/> with an s) unless
    /// <paramref name="n"/> is 1. A verb that follows goes into both: <c>Of(n, "text is", "texts are")</c>.
    /// </summary>
    public static string Of(int n, string one, string? many = null) => n.ToString(CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many ?? one + "s");
}
