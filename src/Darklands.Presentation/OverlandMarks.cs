using Darklands.Content.Formats.Graphics;
using Darklands.Core.World;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Presentation;

/// <summary>What the played mods put over the squares of the travel map now: their own pictures of their places, then the marks of their
/// borders and events.</summary>
// Not in the original: the mods' map events and new places.
public static class OverlandMarks
{
    /// <summary>
    /// The marks in drawing order (the rows nearer the player later). A place that is closed, or whose picture <paramref name="picture"/> does not
    /// give, has none: the map shows the game's icon. A border or an event whose own picture cannot be shown has the pennant.
    /// </summary>
    public static IReadOnlyList<OverlandMark> Of(WorldMap map, IReadOnlyList<Location> places, ModMapEvents? events, Func<string, IndexedImage?> picture,
        LandBorders? borders = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(picture);
        List<OverlandMark>? marks = null;
        for (var i = Location.GameCount; i < places.Count; i++)
        {
            var place = places[i];
            if (place.ModPlace?.Picture is { } own && place.ArrivalCard != NewPlace.Closed && picture(own) is { } shown)
            {
                (marks ??= []).Add(new OverlandMark(place.X, place.Y, shown, map.TerrainCell(place.X, place.Y)));
            }
        }
        foreach (var (column, row, own) in (borders?.Marked() ?? []).Concat(events?.Marked() ?? []))
        {
            (marks ??= []).Add(new OverlandMark(column, row, own is null ? null : picture(own)));
        }
        return marks is null ? [] : [.. marks.OrderBy(m => m.Row)];
    }
}
