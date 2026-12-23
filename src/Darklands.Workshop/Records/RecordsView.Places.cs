using Avalonia.Controls;
using Avalonia.Media;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.World;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;
using static Darklands.Workshop.CardsPage.CardsUi;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's place form (release 1.3 step R6). Above a place's fields: the travel map (<see cref="WorldMapPicker"/>), where a
/// click sets where the place stands, with the check of that square as the game reads it (land, not a city's, not the map's edge;
/// a place next to it shares its arrivals); a city and a dragon lair say why they do not move. Try starts a new game with the mod
/// at the place, on its arrival card: a place's changes reach new games only.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>The kind shown is the places.</summary>
    private bool PlacesShown => _kind.Word == "place";

    /// <summary>Where place <paramref name="index"/> stands: as the mod leaves it (the page's values), or the game's.</summary>
    internal (int X, int Y) PlaceSquare(int index, bool withMod)
    {
        var kind = RecordCatalogue.Kind("place")!;
        long Read(string name) => (withMod ? Project?.Value(kind, index, kind.Field(name)!) : null) ?? Project?.GameValue(kind, index, kind.Field(name)!)
            ?? kind.Read(_data.Original, index, kind.Field(name)!, null);
        return ((int)Read("x"), (int)Read("y"));
    }

    /// <summary>The check of place <paramref name="index"/> as the page leaves it, the lines the picker shows (empty: it stands well).</summary>
    internal IReadOnlyList<string> PlaceCheck(int index)
    {
        var kind = RecordCatalogue.Kind("place")!;
        var changed = kind.Fields.Where(f => f.CanPatch && Project?.Value(kind, index, f) is not null).Select(f => f.Name).ToList();
        long Read(string name) => Project?.Value(kind, index, kind.Field(name)!) ?? kind.Read(_data.Original, index, kind.Field(name)!, null);
        var lines = PlaceRules.Problems(_data.Original, index, changed, Read).Select(p => $"{p.Field}: {p.Message}").ToList();
        if (lines.Count == 0 && (changed.Contains("x") || changed.Contains("y")))
        {
            var (x, y) = PlaceSquare(index, withMod: true);
            var places = Layer(withMod: true).World.CreateLocations();
            lines.AddRange(PlaceRules.Near(places, index, x, y).Select(n => $"stands next to place {n.Index}, {n.Name}: arriving at either, the party may enter the first by number"));
        }
        return lines;
    }

    /// <summary>Sets where place <paramref name="index"/> (the one shown) stands, as a click on the picker does (the tests). Returns why it was refused, or null.</summary>
    internal string? PickSquare(int x, int y) => Set("x", x.ToString(System.Globalization.CultureInfo.InvariantCulture))
        ?? Set("y", y.ToString(System.Globalization.CultureInfo.InvariantCulture));

    // the travel map: the game's square outlined, the mod's picked; a click puts the place where it is clicked
    private Control PlacePickerPanel(int index)
    {
        var game = PlaceSquare(index, withMod: false);
        var now = PlaceSquare(index, withMod: true);
        var fixedWhy = index < Core.World.Location.CityCount ? "A city's square is part of the world map itself: a city does not move."
            : index is >= PlaceRules.FirstLair and <= PlaceRules.LastLair ? "The dragon lairs are the game's own: no mod changes them."
            : null;
        var moves = fixedWhy is null && Project is not null;
        var data = Layer(withMod: true);
        var places = data.World.CreateLocations();
        var picker = new WorldMapPicker(data, new MapPick
        {
            Picked = now,
            Standing = places[index].Name,
            Check = (column, row) => PlaceSquareCheck(data, places, index, column, row),
            OnPicked = moves
                ? (column, row) =>
                {
                    PickSquare(column, row);
                    // after the click is done with: the form, and the map with it, is drawn anew
                    Avalonia.Threading.Dispatcher.UIThread.Post(ShowSelected);
                }
                : null,
            Marks = now == game ? [] : [new MapMark(game.X, game.Y, Colors.White, Filled: false)],
            Hint = moves ? "Click a square to put the place there (new games only). Drag the map to move it, turn the wheel to zoom. The pin: where the place stands; outlined in white: where the game has it. Dark squares cannot be picked." : null,
        });
        var check = PlaceCheck(index);
        var said = Words(fixedWhy ?? (check.Count == 0 ? $"Stands at ({now.X}, {now.Y}){(now == game ? ", as in the game" : $"; in the game at ({game.X}, {game.Y})")}." : string.Join("\n", check)),
            11.5, fixedWhy is null && check.Count > 0 ? WorkshopTheme.Bad : WorkshopTheme.Muted);
        return Panel("On the map", new StackPanel { Spacing = 6, Children = { picker, said } });
    }

    // the check of a square for the place: the place rules, and that the party can come to it at all; a warning beside another place
    private static SquareCheck PlaceSquareCheck(GameData data, IReadOnlyList<Location> places, int index, int column, int row)
    {
        var squares = SpotWords.Squares(data);
        if (PlaceRules.SquareProblem(squares.Map.Data, column, row) is { } problem)
        {
            return new(problem, null);
        }
        if (squares.Circle(column, row, 1).All(s => squares.WayTo(s.Column, s.Row) == SquareWay.None))
        {
            return new("where the party cannot come (an island, or behind deep water)", null);
        }
        return PlaceRules.Near(places, index, column, row).FirstOrDefault() is { } near
            ? new(null, $"it is right beside {near.Name}: arriving at either, the party may enter the first by number")
            : SquareCheck.Good;
    }

    // try the place in a new game: the game starts with the mod at the place, on its arrival card as the mod leaves it
    private Control PlaceTryPanel(int index)
    {
        var start = WorkshopTheme.Outline(new TextBlock { Text = "New game at this place" });
        start.Click += (_, _) => TryPlace(index);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("Starts a new game with the mod (saved first), the party standing at the place by day, on its arrival card: a place's changes reach new games only. Its saved games go to the Workshop's own folder.", 11.5, WorkshopTheme.Muted),
                start,
            },
        };
        return Panel("Try in the game", body);
    }

    /// <summary>Saves the mod, checks it, and starts a new game at place <paramref name="index"/> (the tests and Try). Returns what happened.</summary>
    internal string TryPlace(int index) => Try(() => RecordsTry.Place(index, Layer(withMod: true), Project!.Id));
}
