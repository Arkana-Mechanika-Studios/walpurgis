using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.World;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Mods;

/// <content>The check of the borders between the lands of the mods that are played together (docs/MODS.md "Borders between the
/// lands").</content>
public sealed partial class ModSet
{
    /// <summary>
    /// What the check of a mod's maps has to know of the other lands: the game's own as the mod changes them, with its new places, and its
    /// own maps. Another mod's map is looked at later, when it is known which mods are played (<see cref="BordersTogether"/>).
    /// </summary>
    public static LandsAround? BordersAround(ModFolder mod, IReadOnlyList<RecordPatch> patches, GameData withMaps, GameData game, IReadOnlyList<ModFolder> all)
    {
        var borders = all.SelectMany(m => m.Borders).ToList();
        if (borders.Count == 0)
        {
            return null;
        }
        var home = new Lazy<MapSquares>(() => MapSquares.For(mod.Places.Count == 0 ? withMaps
            : GameData.With(game.Files, [new ModRecords(mod.Source.Id, "", "", patches) { NewPlaces = PlacesClosedUntilOpened(mod) }])));
        var own = mod.Maps.ToDictionary(m => m.FullName, m => new Lazy<MapSquares>(() => MapSquares.OfMap(withMaps.MapWorld(m.FullName)!)));
        return new LandsAround(borders, [.. all.SelectMany(m => m.Maps)], land => land is null ? home.Value : own.GetValueOrDefault(land)?.Value);
    }

    // a place with an "if" counts as closed: a border may be on its square while it is not there
    private static List<NewPlace> PlacesClosedUntilOpened(ModFolder mod) =>
        [.. mod.Places.Select(p => p.If is null ? p : p with { ArrivalCard = NewPlace.Closed })];

    /// <summary>
    /// What is to be said of the borders of the mods that are played, once all are known: a border onto another mod's map that the land there
    /// does not allow, and a square that an earlier mod's border has already. The game goes on without that border.
    /// </summary>
    private static IEnumerable<(ModFolder Mod, string Warning)> BordersTogether(IReadOnlyList<ModFolder> mods, IReadOnlyDictionary<ModFolder, RecordFiles> changes, GameData game)
    {
        var all = mods.SelectMany(m => m.Borders).ToList();
        var ofMap = mods.SelectMany(m => m.Maps.Select(map => (Mod: m, Map: map))).ToDictionary(m => m.Map.FullName);
        var squares = new Dictionary<string, MapSquares>(StringComparer.Ordinal);
        MapSquares SquaresOf(string land)
        {
            if (!squares.TryGetValue(land, out var known))
            {
                var (mod, map) = ofMap[land];
                var made = GameData.With(game.Files, [new ModRecords(mod.Source.Id, "", "", changes[mod].Patches) { Maps = [map] }]);
                squares[land] = known = MapSquares.OfMap(made.MapWorld(land)!);
            }
            return known;
        }
        var taken = new Dictionary<(string?, int, int), ModFolder>();
        foreach (var mod in mods)
        {
            foreach (var border in mod.Borders)
            {
                string Of(string words) => $"{mod.Source.Id}: map \"{border.Here.Land!.Split(':')[1]}\": the border at [{border.Here.Column}, {border.Here.Row}]: {words}";
                foreach (var side in new[] { border.Here, border.There })
                {
                    if (!taken.TryAdd((side.Land, side.Column, side.Row), mod) && taken[(side.Land, side.Column, side.Row)] is var first && first != mod)
                    {
                        yield return (mod, Of($"the mod \"{first.Source.Id}\" has a border on {BorderSquare.Name(side.Land, side.Column, side.Row)} too, and the party crosses that one while it is open"));
                    }
                }
                var there = border.There;
                if (there.Land is { } land && ofMap.TryGetValue(land, out var other) && other.Mod != mod
                    && BorderSquare.WhyNot(SquaresOf(land), there.Column, there.Row, LandBorders.SquaresIn(all, land)) is { } why)
                {
                    yield return (mod, Of($"its other square, {BorderSquare.Name(land, there.Column, there.Row)}, is {why}; the border is closed"));
                }
            }
        }
    }
}
