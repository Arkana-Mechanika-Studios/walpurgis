using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Maps;

/// <summary>
/// The check of a finished map: can the party enter its cities and places, leave them, and come from one to the other? It asks the squares as
/// the game's own step reads them (<see cref="MapSquares"/>), so it says what will happen in play.
/// </summary>
/// <remarks>
/// A problem is a city that would trap the party or could never be entered; it leaves the mod out. All else is a warning: the map can be
/// played, and its author may have meant it so. The sentences follow <c>my-mod: map "northland": </c>.
/// </remarks>
// Not in the original: the 1.3 mods' second map.
public sealed class ModMapCheck
{
    /// <summary>Up to this column the view cannot follow the party to the west, and the game puts it out a few squares further east.</summary>
    public const int WestEdge = 8;

    private readonly ModMap _map;
    private readonly MapSquares _squares;
    private readonly MapFindings _found = new();

    // the numbers of the cities and places that some square leads into
    private readonly HashSet<int> _entered = [];

    // the voyages the mods' cards order to this map ("sail"), and whether one leads home
    private readonly IReadOnlyList<CardAction.Sail> _voyages;
    private readonly bool _sailsHome;

    private ModMapCheck(ModMap map, MapSquares squares, IReadOnlyList<CardAction.Sail> voyages) =>
        (_map, _squares, _voyages, _sailsHome) = (map, squares, [.. voyages.Where(v => v.Map == map.FullName)], voyages.Any(v => v.Map is null));

    /// <summary>
    /// What there is to say of <paramref name="map"/>, whose finished world is <paramref name="world"/>; <paramref name="home"/> are the game's
    /// own lands, with the mod's changes, whose harbours its ships sail to; <paramref name="voyages"/> what the mods' cards say with <c>sail</c>.
    /// </summary>
    public static (IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings) Check(ModMap map, WorldData world, WorldData home, IReadOnlyList<CardAction.Sail>? voyages = null) =>
        Find(map, world, home, voyages).Words();

    /// <summary>The same with what each sentence is about, for the Workshop to show it there.</summary>
    /// <param name="map">The map as its file has it.</param>
    /// <param name="world">The map's finished world.</param>
    /// <param name="home">The game's own lands.</param>
    /// <param name="voyages">What the mods' cards say with <c>sail</c>.</param>
    /// <param name="goOn">Goes on after a problem with what can still be told of the others: the author mends them all in one go.</param>
    public static MapFindings Find(ModMap map, WorldData world, WorldData home, IReadOnlyList<CardAction.Sail>? voyages = null, bool goOn = false)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(home);
        var check = new ModMapCheck(map, MapSquares.OfMap(world), voyages ?? []);
        check.CheckCrossings(home);
        check.CheckSquares();
        // the ways between places that stand in the sea or off the map say nothing
        if (check._found.Problems == 0 || goOn)
        {
            check.CheckEntrances();
        }
        // (one place in the sea leaves the ways between the others as they are; a town with a mistake may be the way itself)
        if (check._found.Problems == 0 || goOn && check._found.All.All(f => !f.IsProblem || f.Place is >= Location.CityCount))
        {
            check.CheckWays();
        }
        check.CheckKinds();
        return check._found;
    }

    private static string Of(ModMapCity city) => $"city \"{city.Id}\"";

    // ---- the ships from the game's own lands ----

    private void CheckCrossings(WorldData home)
    {
        if (_map.Crossings.Count == 0)
        {
            if (_map.NewGame is null && _voyages.Count == 0)
            {
                _found.Topic = MapTopic.Unfinished;
                _found.Problem("nobody can come here: give the map a crossing in \"crossings\", a card that leads here with \"sail\", or a \"newGame\" in mod.json");
                _found.Topic = MapTopic.None;
            }
            else if (_voyages.Count > 0)
            {
                if (!_sailsHome)
                {
                    _found.Warning("a card's \"sail\" leads here, but nothing leads home again: the map has no \"crossings\", and no card says { \"sail\": \"home\" }");
                }
            }
            else
            {
                _found.Warning("no ship leads here or away: only a new game is played on this map, and it never comes to the game's own lands");
            }
            return;
        }
        foreach (var city in _map.Crossings.Select(c => c.HomeCity).Distinct().Where(c => (CityFile.Read(home, c, null)!.Contents & (int)CityContents.Docks) == 0))
        {
            _found.Problem($"a crossing leads to the game's city {city}, {home.CreateLocations()[city].Name}, which has no docks; choose a city with a harbour");
        }
        var harbours = _map.Crossings.Select(c => c.City).Distinct().ToList();
        // a party that is not welcome in the one harbour could not leave
        if (harbours is [var only] && !_map.Cities.Any(c => c.Docks.Contains(only)))
        {
            _found.Warning($"the party can leave this map from \"{_map.Cities[only].Id}\" only, and no ship of the map sails there; "
                + "a second crossing, or docks in another city, help a party that is not welcome there");
        }
    }

    // ---- where each one stands ----

    private void CheckSquares()
    {
        for (var i = 0; i < _map.Cities.Count; i++)
        {
            var city = _map.Cities[i];
            CheckSquare(i, Of(city), city.X, city.Y);
            // a party that leaves the city stands one row below its exit
            var (column, row) = (city.ExitX, city.ExitY + 1);
            var where = !_map.Terrain.Has(column, row) ? "off the map"
                : _squares.KindOf(column, row) is var kind && kind is SquareKind.Rim or SquareKind.Sea or SquareKind.GreatRiver ? MapSquares.Words(kind) : null;
            if (where is not null)
            {
                _found.Problem($"{Of(city)}: the exit [{city.ExitX}, {city.ExitY}] lets the party out one row below it, {where}; that square must be land", i);
            }
        }
        for (var i = 0; i < _map.Places.Count; i++)
        {
            var place = _map.Places[i];
            CheckSquare(Location.CityCount + i, $"place \"{place.Name}\"", place.X, place.Y);
        }
    }

    private void CheckSquare(int number, string what, int column, int row)
    {
        if (!_map.Terrain.Has(column, row))
        {
            _found.Problem($"{what}: the square [{column}, {row}] is off the map, which has {_map.Terrain.Columns} by {_map.Terrain.Rows} squares, counted from 0", number);
            return;
        }
        // (the author's land, not the finished map's, where the place's own icon covers it)
        switch (_map.Terrain[column, row])
        {
            case Terrain.Ocean:
                _found.Problem($"{what}: the square [{column}, {row}] is in the sea", number);
                return;
            case Terrain.MajorRiver:
                _found.Warning($"{what} stands in a great river", number);
                break;
            case Terrain.Ford:
                _found.Warning($"{what} stands on a ford", number);
                break;
            case Terrain.Bridge:
                _found.Warning($"{what} stands on a bridge", number);
                break;
        }
        if (column < WestEdge)
        {
            _found.Warning($"{what} stands in the first {WestEdge} columns: a party that leaves it stands a few squares further east, as in the original game", number);
        }
    }

    // ---- whether the party can go in ----

    private void CheckEntrances()
    {
        (int Column, int Row)? idle = null;
        var idleSquares = 0;
        for (var row = 0; row < _squares.Height; row++)
        {
            for (var column = 0; column < _squares.Width; column++)
            {
                if (_squares.PlaceEntered(column, row) is { } place)
                {
                    _entered.Add(place);
                }
                else if (column > WestEdge && _squares.Map.TerrainAt(column, row) == Terrain.City && !IsAPlace(column, row))
                {
                    idle ??= (column, row);
                    idleSquares++;
                }
            }
        }
        for (var i = 0; i < _map.Cities.Count; i++)
        {
            if (_entered.Contains(i) || IsWrong(i))
            {
                continue;
            }
            var city = _map.Cities[i];
            _found.Problem(GroundLeadsTo(city) is { } other
                ? $"{Of(city)}: a step onto its ground leads into \"{NameOf(other)}\", which stands too near"
                : $"{Of(city)}: there is no city ground (*) next to [{city.X}, {city.Y}], so the party could not enter", i);
        }
        for (var i = 0; i < _map.Places.Count; i++)
        {
            var place = _map.Places[i];
            var number = Location.CityCount + i;
            if (IsWrong(number))
            {
                continue;
            }
            // a place the game opens later (a dragon's lair) is closed now and takes nobody in: it is asked as it will be, open
            var into = IsClosed(number) ? _squares.PlaceEnteredFor(number, number) : _entered.Contains(number) ? number : _squares.PlaceEntered(place.X, place.Y);
            if (into != number)
            {
                _found.Warning(into is { } other
                    ? $"the party can never enter \"{place.Name}\": \"{NameOf(other)}\" stands too near and is entered first"
                    : $"the party can never enter \"{place.Name}\": no step leads into it", number);
            }
            // and the lair, open, may be the one that is entered first
            if (IsClosed(number) && place.Kind.Icon == Icons.DragonLair)
            {
                foreach (var hidden in Enumerable.Range(number + 1, _map.Places.Count - i - 1)
                    .Where(later => _entered.Contains(later) && _squares.PlaceEnteredFor(later, number) != later))
                {
                    _found.Warning($"once a dragon has come, the party can no longer enter \"{NameOf(hidden)}\": \"{place.Name}\" stands too near and is entered first", hidden);
                }
            }
        }
        if (idle is var (c, r))
        {
            _found.Warning($"terrain row {r}, column {c} is city ground (*) with no city beside it: nothing happens there"
                + (idleSquares > 1 ? $" ({idleSquares} such squares in all)" : ""), square: (c, r));
        }
    }

    // a problem with where it stands is told already: what else could be said of it only follows from that
    private bool IsWrong(int number) => _found.All.Any(f => f.IsProblem && f.Place == number);

    // a village's icon is drawn as city ground: such a square is the place's own
    private bool IsAPlace(int column, int row) => _map.Places.Any(p => p.X == column && p.Y == row);

    private bool IsClosed(int number) => _squares.Places[number].ArrivalCard == NewPlace.Closed;

    private string NameOf(int number) => _squares.Places[number].Name;

    // the place that takes the party in on the ground within a city's reach, or null without such ground
    private int? GroundLeadsTo(ModMapCity city)
    {
        const int Reach = 4;
        for (var row = Math.Max(0, city.Y - Reach - 1); row <= Math.Min(_squares.Height - 1, city.Y + Reach); row++)
        {
            for (var column = Math.Max(0, city.X - Reach - 1); column <= Math.Min(_squares.Width - 1, city.X + Reach); column++)
            {
                if (_squares.PlaceEntered(column, row) is { } place)
                {
                    return place;
                }
            }
        }
        return null;
    }

    // ---- the ways between them ----

    private void CheckWays()
    {
        foreach (var (city, number) in _map.Cities.Select((c, i) => (c, i)))
        {
            foreach (var port in city.Docks.Where(p => !_map.Cities[p].Docks.Contains(number)))
            {
                _found.Warning($"ships sail from \"{city.Id}\" to \"{_map.Cities[port].Id}\" but not back", number);
            }
        }
        // a new game must be able to go somewhere
        if (_map.NewGame is { } start)
        {
            foreach (var city in start.City is { } named ? [named] : Enumerable.Range(0, _map.Cities.Count))
            {
                // (one with a crossing leads to the game's own lands)
                if (Reached([city]).Cities.Count == 1 && !_map.Crossings.Any(c => c.City == city))
                {
                    var name = _map.Cities[city].Id;
                    if (start.City is not null)
                    {
                        _found.Problem($"\"newGame\" begins in \"{name}\", from which the party comes to no other city, on foot or by ship", city);
                    }
                    else
                    {
                        _found.Warning($"\"newGame\" may begin in \"{name}\", from which the party comes to no other city, on foot or by ship", city);
                    }
                }
            }
        }
        // from where the party first comes: the city a new game begins in, else the ports from the game's own lands, else the largest land
        var first = _map.NewGame?.City is { } begin ? [begin]
            : _map.Crossings.Count > 0 || Landings.Count > 0 ? _map.Crossings.Select(c => c.City).Concat(Landings).Distinct().ToList()
            : Enumerable.Range(0, _map.Cities.Count).Where(c => _squares.OutsideCity(c) is var (x, y) && _squares.CanWalkTo(x, y, _squares.MainLand)).ToList();
        var (cities, places, lands) = Reached(first);
        for (var i = 0; i < _map.Cities.Count; i++)
        {
            if (!cities.Contains(i))
            {
                _found.Warning($"the party can reach \"{_map.Cities[i].Name}\" neither on foot nor by ship", i);
            }
        }
        for (var i = 0; i < _map.Places.Count; i++)
        {
            var place = _map.Places[i];
            var number = Location.CityCount + i;
            if (IsWrong(number))
            {
                continue;
            }
            var reached = IsClosed(number)
                ? MapSquares.Beside(place.X, place.Y).Any(s => lands.Any(from => _squares.CanWalkTo(s.Column, s.Row, from)))
                : places.Contains(number) || !_entered.Contains(number);
            if (!reached)
            {
                _found.Warning($"the party cannot walk to \"{place.Name}\"", number);
            }
        }
    }

    // the towns the cards' voyages name
    private List<int> Landings => [.. _voyages.Select(v => v.Town is { } town ? _map.CityNumber(town.Id) : -1).Where(c => c >= 0)];

    // the cities and places the party comes to from the cities given, walking and sailing, and a square of each land it walks on
    private (HashSet<int> Cities, HashSet<int> Places, List<(int Column, int Row)> Lands) Reached(IReadOnlyList<int> from)
    {
        var cities = new HashSet<int>(from);
        var places = new HashSet<int>();
        var lands = new List<(int, int)>();
        var open = new Queue<int>(cities);
        while (open.TryDequeue(out var city))
        {
            // one walk for each land: a city walked to from another shares its walk
            IEnumerable<int> next = _map.Cities[city].Docks;
            // by way of the game's own lands, every harbour with a crossing leads to every other
            if (_map.Crossings.Any(c => c.City == city))
            {
                next = next.Concat(_map.Crossings.Select(c => c.City));
            }
            if (!places.Contains(city))
            {
                var outside = _squares.OutsideCity(city);
                lands.Add(outside);
                var walked = _squares.PlacesFrom(outside);
                places.UnionWith(walked);
                next = next.Concat(walked.Where(p => p < Location.CityCount));
            }
            foreach (var other in next)
            {
                if (cities.Add(other))
                {
                    open.Enqueue(other);
                }
            }
        }
        return (cities, places, lands);
    }

    // ---- the kinds of places ----

    private void CheckKinds()
    {
        _found.Topic = MapTopic.Quests;
        bool Has(int icon) => _map.Places.Any(p => p.Kind.Icon == icon);
        foreach (var (icon, quest, missing) in new[]
        {
            (Icons.RaubritterCastle, GameQuests.RobberKnights, "without a robber-castle, no robber knights give trouble here"),
            (Icons.DragonLair, GameQuests.Dragons, "without a dragon-lair, no dragon comes here"),
            (Icons.Mines, GameQuests.Mines, "without a mine, there is never trouble in one here"),
        })
        {
            if (!Has(icon) && !_map.SwitchedOff.HasFlag(quest))
            {
                _found.Warning(missing);
            }
        }
        if (Has(Icons.DragonLair))
        {
            _found.Warning(_map.SwitchedOff.HasFlag(GameQuests.Dragons) ? "a dragon-lair stays hidden: \"gameQuests\" lets no dragon come here"
                : "a dragon-lair is not seen on the map until a dragon comes");
        }
        CheckMainStory();
        _found.Topic = MapTopic.None;
    }

    // the witches' sabbat, the Templars' fortress and the last castle: all three, or none of them is of any use
    private void CheckMainStory()
    {
        const string Stone = "devils-stone";
        int Count(string kind) => _map.Places.Count(p => p.Kind.Word == kind);
        var there = MapInfo.StoryKinds.Where(k => Count(k) > 0).ToList();
        if (_map.SwitchedOff.HasFlag(GameQuests.Sabbat))
        {
            foreach (var kind in there.Append(Stone).Where(k => Count(k) > 0))
            {
                _found.Warning($"a {kind} stays hidden: \"gameQuests\" switches the game's main story off here");
            }
        }
        else if (!_map.HasMainStory)
        {
            var missing = MapInfo.StoryKinds.Except(there).ToList();
            _found.Warning($"the game's main story does not run here: the map has no {string.Join(" and no ", missing)}");
            foreach (var kind in there.Append(Stone).Where(k => Count(k) > 0))
            {
                _found.Warning($"a {kind} stays hidden: it is of the game's main story, which does not run here");
            }
        }
        else
        {
            // the sabbat moves from site to site by itself; the story has one fortress and one castle at a time
            foreach (var kind in MapInfo.StoryKinds.Skip(1).Where(k => Count(k) > 1))
            {
                _found.Warning($"the main story has one {kind} at a time, and the map has {Count(kind)}: the party may play through each of them");
            }
            _found.Warning(Count(Stone) > 0 ? $"a {Stone} is not seen on the map until the main story moves its fortress or its castle there"
                : $"without a {Stone}, the templar-fortress and the last-castle do not come back once the party has been through them");
        }
    }
}
