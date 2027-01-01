using System.Text.Json.Nodes;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.Maps;

/// <summary>
/// A border with another land as one of its two sides sees it (docs/MODS.md "Borders between the lands"). It is written once, in the file of
/// one of the two maps, and the page shows it on both.
/// </summary>
/// <param name="File">The map whose world.json has it, by its code.</param>
/// <param name="Index">Its place in that file's list.</param>
/// <param name="At">Its square on the land it is looked at from.</param>
/// <param name="Beyond">
/// The land beyond: <see cref="PlaceLand.Home"/>, a map of the mod by its code, or another mod's map as the file names it
/// (<c>other-mod:land</c>).
/// </param>
/// <param name="BeyondAt">Its square there, or null: none is written.</param>
/// <param name="Back">It is looked at from the side that the file calls <c>to</c>.</param>
/// <param name="Json">Its object in the file; never changed here.</param>
// Not in the original: the Workshop's page of maps.
internal sealed record OwnBorder(string File, int Index, (int Column, int Row) At, string Beyond, (int Column, int Row)? BeyondAt, bool Back, JsonObject Json)
{
    /// <summary>The list of a map's file the borders are in.</summary>
    public const string List = "borders";

    /// <summary>The file's word for what the player is asked on the side it is looked at from, and on the other.</summary>
    public string CardWord => Back ? "cardBack" : "card";

    /// <inheritdoc cref="CardWord"/>
    public string OtherCardWord => Back ? "card" : "cardBack";

    /// <summary>The land beyond is a map of another mod: its land is not at hand here.</summary>
    public bool LeadsToAnotherMod => Beyond.Contains(':', StringComparison.Ordinal);

    /// <summary>
    /// Every border of a land, those of its own file first; <paramref name="land"/> is a map's code or <see cref="PlaceLand.Home"/>.
    /// </summary>
    /// <param name="maps">The maps of the mod.</param>
    /// <param name="land">The land they are looked at from.</param>
    /// <param name="mod">The mod's id, which its own maps may have before their code.</param>
    public static IReadOnlyList<OwnBorder> On(IReadOnlyList<OwnMap> maps, string land, string mod) =>
        [.. maps.OrderBy(m => m.Id == land ? 0 : 1).SelectMany(m => In(m, mod)).SelectMany(b => new[] { b, b.FromBeyond(land) }.OfType<OwnBorder>())
            .Where(b => (b.Back ? land : b.File) == land)];

    /// <summary>The squares of a land that have a border, but for <paramref name="but"/>.</summary>
    public static HashSet<(int Column, int Row)> SquaresOn(IReadOnlyList<OwnMap> maps, string land, string mod, OwnBorder? but = null) =>
        [.. On(maps, land, mod).Where(b => but is null || (b.File, b.Index) != (but.File, but.Index)).Select(b => b.At)];

    /// <summary>The borders a map's own file has, as far as their squares can be read.</summary>
    public static IEnumerable<OwnBorder> In(OwnMap map, string mod)
    {
        if (map.Json?[List] is not JsonArray all)
        {
            yield break;
        }
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i] is JsonObject json && SquareOf(json["at"]) is { } at)
            {
                var to = json["to"];
                var word = to is JsonArray ? PlaceLand.Home : CardPhrases.Str((to as JsonObject)?["world"]) ?? "";
                yield return new OwnBorder(map.Id, i, at, word.StartsWith(mod + ":", StringComparison.Ordinal) ? word[(mod.Length + 1)..] : word,
                    SquareOf(to is JsonObject there ? there["square"] : to), Back: false, json);
            }
        }
    }

    /// <summary>What the file writes as <c>to</c> for a square of a land.</summary>
    public static JsonNode To(string land, (int Column, int Row) at) => land == PlaceLand.Home ? new JsonArray(at.Column, at.Row)
        : new JsonObject { ["world"] = land, ["square"] = new JsonArray(at.Column, at.Row) };

    // the same border from the other side, when that is the land asked for
    private OwnBorder? FromBeyond(string land) => Beyond == land && BeyondAt is { } there ? this with { At = there, Beyond = File, BeyondAt = At, Back = true } : null;

    private static (int Column, int Row)? SquareOf(JsonNode? square) =>
        square is JsonArray { Count: 2 } at && CardPhrases.Int(at[0]) is int column && CardPhrases.Int(at[1]) is int row ? (column, row) : null;
}
