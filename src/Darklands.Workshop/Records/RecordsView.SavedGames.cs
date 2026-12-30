using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Workshop.Maps;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <content>
/// What the list of the Try's saved games says of the mod's own maps: where the party is there, what the mod remembers at its towns and
/// places, and which codes of the saved game the map does not have any more.
/// </content>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>Raised to show a town or place of a map of the mod by its number, or a square of it, on the page of maps.</summary>
    internal event Action<string, int?, (int Column, int Row)?>? ShowOnMap;

    // "saved in Isleham (The Northland)", "Show it"; the values by land; the codes that fit no more
    private IEnumerable<Control> SavedOnMaps(RecordsProject project, SavedMaps saved)
    {
        if (saved.On is { } on)
        {
            var row = Row(Words($"saved {WhereSaved(project, on)}", 12, WorkshopTheme.Muted));
            if (OwnMapOf(project, on.Map) is { } map && (map.Spots.FirstOrDefault(s => on.At is not null && CodeOf(s) == on.At)?.Number, on.Square) is var (number, square)
                && (number ?? square?.Column) is not null)
            {
                row.Children.Add(ShellUi.Link("Show it", () => ShowOnMap?.Invoke(map.Id, number, number is null ? square : null), "Shows where the party is on the page of maps."));
            }
            yield return row;
        }
        foreach (var land in saved.Values.GroupBy(v => v.Map))
        {
            yield return Words($"On {MapName(project, land.Key)}: " + string.Join(", ", land.Select(v =>
                $"{v.Name} at {PlaceName(project, v)} = {v.Value.ToString(CultureInfo.InvariantCulture)}{(v.Ahead ? " (set before the party came there)" : "")}")), 11.5, WorkshopTheme.Muted);
        }
        foreach (var words in NotFitting(project, saved))
        {
            yield return Words(words, 11.5, WorkshopTheme.Warn);
        }
    }

    /// <summary>
    /// Where the party is, in words: "in Isleham (The Northland)", "in The Northland, on the road: woods, about a day north of Isleham".
    /// </summary>
    internal static string WhereSaved(RecordsProject project, SavedOnMap on)
    {
        var name = MapName(project, on.Map);
        if (on.At is { } code)
        {
            return $"in {OwnMapOf(project, on.Map)?.Spots.FirstOrDefault(s => CodeOf(s) == code)?.Name ?? on.Place} ({name})";
        }
        var words = on.Square is var (column, row) && OwnMapOf(project, on.Map) is { } map && map.Land?.Has(column, row) == true
            ? project.GroundOf(map.Id)?.Words(column, row) : null;
        return $"in {name}, on the road" + (words is { Length: > 0 } ? $": {char.ToLowerInvariant(words[0])}{words[1..]}" : "");
    }

    /// <summary>
    /// What of a saved game the mod's maps have no place for as they are now: it is not lost, and wakes when a place or map with the code is
    /// there again.
    /// </summary>
    internal static IReadOnlyList<string> NotFitting(RecordsProject project, SavedMaps saved)
    {
        var said = new List<string>();
        foreach (var (full, codes) in saved.Codes.Where(c => c.Key.StartsWith(project.Id + ":", StringComparison.Ordinal)))
        {
            var id = full[(project.Id.Length + 1)..];
            if (OwnMapOf(project, full) is not { } map)
            {
                said.Add($"The mod has no map “{id}” any more: what the saved game knows of it waits there, and is back with a map of that code.");
                continue;
            }
            if (map.Json is null)
            {
                // (its file cannot be read just now: nothing is known of its places)
                continue;
            }
            var now = map.Spots.Select(CodeOf).ToHashSet(StringComparer.Ordinal);
            said.AddRange(codes.Where(c => !now.Contains(c)).Select(c => c.Split('@') is [var kind, var square]
                ? $"No {MapWords.Kind(kind)} without a code stands at {square.Replace(",", ", ", StringComparison.Ordinal)} on {map.Name} any more: what was left there waits in the saved game."
                : $"“{c}”: no place of {map.Name} has this code any more. What was left there waits in the saved game."));
        }
        return said;
    }

    // what a saved game calls a town or place: its code, or its kind and square while it has none (ModMap.PlaceNames)
    private static string CodeOf(OwnSpot spot) => spot.Id is { Length: > 0 } id ? id
        : spot.At is var (column, row) ? string.Create(CultureInfo.InvariantCulture, $"{(spot.IsTown ? "city" : spot.Kind)}@{column},{row}") : "";

    private static OwnMap? OwnMapOf(RecordsProject project, string full) =>
        full.StartsWith(project.Id + ":", StringComparison.Ordinal) ? project.Maps.FirstOrDefault(m => m.Id == full[(project.Id.Length + 1)..]) : null;

    private static string MapName(RecordsProject project, string full) => OwnMapOf(project, full)?.Name ?? $"the map “{full[(full.IndexOf(':', StringComparison.Ordinal) + 1)..]}”";

    private static string PlaceName(RecordsProject project, SavedMapValue value) =>
        OwnMapOf(project, value.Map)?.Spots.FirstOrDefault(s => CodeOf(s) == value.Place)?.Name ?? $"“{value.Place}”";
}
