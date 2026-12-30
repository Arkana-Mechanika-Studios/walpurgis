using System.Globalization;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// A land whose places the mod's cards may name: a map of the mod (docs/MODS.md "Naming a land and a place").
/// </summary>
/// <param name="Id">The map's code, as <c>world(northland)</c> names it.</param>
/// <param name="Name">What the player reads as its name.</param>
/// <param name="Places">Its towns and then its places by name; each value is what mod.json writes (<c>northland:isle</c>), or, for a
/// place its author gave no code yet, a word of the Workshop's own (<see cref="WithoutCode"/>).</param>
/// <param name="Towns">Its towns alone, each value the town's code by itself, as a voyage's <c>to</c> has it (or
/// <see cref="WithoutCode"/>).</param>
/// <param name="ShipsCome">Ships of the map's own sail to it, so a voyage need not say where the party lands.</param>
// Not in the original: the Workshop's card editor.
internal sealed record PlaceLand(string Id, string Name, IReadOnlyList<HelpOption> Places, IReadOnlyList<HelpOption> Towns, bool ShipsCome)
{
    /// <summary>The word for the game's own lands, and what the Workshop calls them.</summary>
    public const string Home = LandWords.Home, HomeName = "The game's lands";

    /// <summary>What follows the name of a place that has no code: it is given one when it is picked.</summary>
    public const string CodeToCome = ", gets a code when picked";

    /// <summary>The value that stands for a place without a code in a list of places; never written into a file.</summary>
    public static string WithoutCode(string map, int number) => $"{map}:#{number.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// The map and the number of a place without a code (<see cref="WithoutCode"/>), or null: the value is what a file has.
    /// </summary>
    public static (string Map, int Number)? CodelessOf(string value) =>
        value.IndexOf(":#", StringComparison.Ordinal) is > 0 and var at && int.TryParse(value[(at + 2)..], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? (value[..at], number) : null;

    /// <summary>
    /// The town a voyage to this map must name, as no ships of its own sail to it: the first that has a code, or null: ships come, or no town
    /// has one yet.
    /// </summary>
    public string? TownToName => ShipsCome ? null : Towns.FirstOrDefault(t => CodelessOf(t.Value) is null)?.Value;

    /// <summary>
    /// The map of <paramref name="maps"/> a place's word names (<c>northland:isle</c>, also with the mod's own id before it), or null: it is
    /// a place at home, or one on a map of another mod.
    /// </summary>
    public static PlaceLand? Of(IReadOnlyList<PlaceLand> maps, string value) =>
        value.Split(':') is { Length: 2 or 3 } parts ? maps.FirstOrDefault(m => m.Id == parts[^2] && (parts.Length == 2 || m.Mod == parts[0])) : null;

    /// <summary>The id of the mod whose map it is.</summary>
    public string Mod { get; init; } = "";

    /// <summary>How many of <see cref="Places"/> are towns: they come first.</summary>
    public int TownCount { get; init; }

    /// <summary>The land for a list that only looks a place up, as the Try's: a place without a code gets none there.</summary>
    public PlaceLand NoCodesGiven => this with { Places = [.. Places.Select(p => p with { Words = p.Words.Replace(CodeToCome, "", StringComparison.Ordinal) })] };

    /// <summary>The word the list of its places has for <paramref name="value"/>, which may be written with the mod's id before it.</summary>
    public static string Shortened(PlaceLand? land, string value) => land is not null && value.Split(':') is { Length: 3 } parts ? $"{parts[1]}:{parts[2]}" : value;
}

/// <summary>
/// A place in a phrase: a button that says it and opens the list of every land's places, and their map (<see cref="PlaceChoice"/>). Only in a
/// mod with a map of its own; any other mod keeps the plain list (<see cref="HelpChoice"/>).
/// </summary>
/// <param name="Field">The field its value goes to.</param>
/// <param name="Home">The places of the game's lands that may be named here, and before them the words that are no place ("here").</param>
/// <param name="Maps">The maps whose places may be named here.</param>
/// <param name="Selected">The value now ("" when nothing is picked).</param>
internal sealed record PhraseSpot(string Field, IReadOnlyList<HelpOption> Home, IReadOnlyList<PlaceLand> Maps, string Selected) : HelpPiece
{
    /// <summary>Said under the list: why some land's places are not offered here; or null.</summary>
    public string? Note { get; init; }

    /// <summary>What the button says while nothing is picked.</summary>
    public string Prompt { get; init; } = "Choose a place…";

    /// <summary>Whether something must be picked: the prompt is lit as something still missing.</summary>
    public bool Needed { get; init; } = true;
}
