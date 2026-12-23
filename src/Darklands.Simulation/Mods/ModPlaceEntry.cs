using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Mods;

/// <summary>
/// A place of a mod's <c>places</c> (docs/MODS.md "New places") with what only the cards' rules can ask: when it is there.
/// </summary>
/// <param name="If">What must hold for the place to be on the map, or null: it always is. It draws nothing by chance.</param>
// Not in the original: the 1.3 mods' new places.
public sealed record ModPlaceEntry(string Id, string Kind, string Name, int Icon, int X, int Y, int NoticeRange, int ArrivalCard, CardCondition? If)
    : NewPlace(Id, Kind, Name, Icon, X, Y, NoticeRange, ArrivalCard)
{
    /// <summary>The arrival card of a place whose mod gives none, until the played mods are known (<see cref="ModSet"/> puts <see cref="QuietPlaceCard"/>).</summary>
    public const int NoCard = 0;

    /// <summary>
    /// The widest <see cref="NewPlace.NoticeRange"/>, and the one the Workshop proposes when a name is turned on. A place that says none has 0:
    /// its name is not shown.
    /// </summary>
    public const int MaxNotice = 20, UsualNotice = 3;

    /// <summary>The file of <see cref="NewPlace.Picture"/>, or null: it has none.</summary>
    public ModPicture? PictureFile { get; init; }

    /// <summary>The longest name: as long as the game's own places' (20 letters).</summary>
    public const int MaxName = 20;
}

/// <summary>
/// The played mods' new places in play: which of them stand on the map now, and the checks of where a mod may put one.
/// </summary>
/// <remarks>
/// New code (no original). A place whose <c>if</c> does not hold is closed as the game closes its own places (arrival card 0x62): it is
/// neither drawn nor entered. The question is asked when a game or a visit to the map begins, at each hour on the map and before a quest
/// draws its destination, never at each step; it draws no random number, and without a mod's place nothing is asked at all.
/// </remarks>
public static class ModNewPlaces
{
    /// <summary>Opens and closes the new places as their <c>if</c> says now. True when one changed (the travel map is then drawn anew).</summary>
    public static bool Refresh(CardContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var places = context.State.Locations;
        var changed = false;
        for (var i = Location.GameCount; i < places.Count; i++)
        {
            if (places[i].ModPlace is not ModPlaceEntry place)
            {
                continue;
            }
            var card = place.If is null || ModMapEvents.HoldsOnTheRoad(context, place.If) ? place.ArrivalCard : NewPlace.Closed;
            changed |= places[i].ArrivalCard != card;
            places[i].ArrivalCard = card;
        }
        return changed;
    }

    /// <summary>
    /// The new place whose name the travel map shows to a party standing on the square: the nearest open one whose notice range holds it,
    /// or null. Only shown: the game's own notice of places (an encounter's place, its danger) never sees a mod's.
    /// </summary>
    public static Location? NamedAt(IReadOnlyList<Location> places, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(places);
        Location? nearest = null;
        for (var i = Location.GameCount; i < places.Count; i++)
        {
            var place = places[i];
            if (place.ArrivalCard != NewPlace.Closed && place.NoticeRange > 0 && MapSquares.Within(place.X, place.Y, column, row, place.NoticeRange)
                && (nearest is null || Far(place) < Far(nearest)))
            {
                nearest = place;
            }
        }
        return nearest;

        int Far(Location place) => Core.Rules.LocationRules.Distance(place.X, place.Y, column, row);
    }

    /// <summary>
    /// What the check says of a mod's places on the game's map (<paramref name="game"/>: with the mod's changes to the game's own places,
    /// without its new ones): refusals for a place the party could not enter or leave, warnings for what the author should know.
    /// </summary>
    public static (IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings) Check(IReadOnlyList<ModPlaceEntry> places, GameData game)
    {
        var (problems, warnings) = (new List<string>(), new List<string>());
        var squares = MapSquares.For(game);
        foreach (var place in places)
        {
            if (Square(squares, place.X, place.Y).Problem is { } problem)
            {
                problems.Add($"{place.Mod}: place \"{place.Key}\": the square [{place.X}, {place.Y}] is {problem}");
            }
        }
        for (var i = 0; i < places.Count; i++)
        {
            foreach (var other in places.Skip(i + 1).Where(o => InTheWay(places[i], o)))
            {
                // two on one square, each with its "if", are how a place changes with the story (a mill, then its ruin)
                if ((places[i].X, places[i].Y) != (other.X, other.Y))
                {
                    problems.Add($"{places[i].Mod}: places \"{places[i].Key}\" and \"{other.Key}\" stand in each other's way: the party leaves a place one row "
                        + "below it, and the other must not stand there");
                }
                else if (places[i].If is null || other.If is null)
                {
                    problems.Add($"{places[i].Mod}: places \"{places[i].Key}\" and \"{other.Key}\" stand on the same square: give each an \"if\", so that only one "
                        + "of them is there at a time");
                }
            }
        }
        if (problems.Count == 0 && places.Count > 0)
        {
            // a place in a narrow way (a pass, a bridgehead) takes the party in and lets it out again on one side only
            var with = MapSquares.Of(GameData.With(game.Files, [.. game.Mods, new Content.Records.ModRecords(places[0].Mod, "", "", []) { NewPlaces = places }]));
            var before = squares.PlacesFrom(squares.MainLand);
            var after = with.PlacesFrom(with.MainLand);
            var lost = before.Except(after).Order().Select(i => with.Places[i].Name).ToList();
            if (lost.Count > 0)
            {
                warnings.Add($"{places[0].Mod}: with the mod's places the party can no longer walk to {string.Join(", ", lost)}: one of them bars the way");
            }
        }
        return (problems, warnings);
    }

    /// <summary>The check of one square for a new place: free land the party can walk to, as the row below it, where the party comes out again.</summary>
    public static SquareCheck Square(MapSquares squares, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(squares);
        var check = squares.ForSpot(column, row);
        return check.Problem is null && !squares.CanWalkTo(column, row + 1, squares.MainLand)
            ? new($"free land, but the party would come out one row below it, {MapSquares.Words(squares.KindOf(column, row + 1))}", null) : check;
    }

    /// <summary>One of two places stands on the other, or where the party comes out of the other (one row below it).</summary>
    public static bool InTheWay(NewPlace one, NewPlace other)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(other);
        return one.X == other.X && Math.Abs(one.Y - other.Y) <= 1;
    }
}

/// <summary>
/// The card of a new place whose mod gives it none: a picture of its kind from the player's own files, a line that names the place, and
/// the way back to the map. All such places share this one card.
/// </summary>
/// <param name="number">Its number: the highest one no played mod uses (<see cref="ModSet"/>).</param>
// Not in the original: the 1.3 mods' new places.
public sealed class QuietPlaceCard(int number) : Card
{
    /// <summary>The name its texts are found by: one empty block, whose place on the card the page below takes.</summary>
    public const string MessageName = "$ModPlace";

    /// <summary>The block's place in the card window (as a mod's own page has it).</summary>
    public static MessageFile Texts { get; } = new(MessageName, [new MessageBlock(ModFolder.DefaultX, ModFolder.DefaultY, ModFolder.DefaultWidth, [])]);

    /// <inheritdoc/>
    public override int Number => number;

    /// <inheritdoc/>
    public override int Run(CardContext c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var kind = NewPlaceKind.Of(c.State.Here?.ModPlace?.Kind ?? "") ?? NewPlaceKind.All[0];
        c.Screen.Show(MessageName, PictureNames.Of(kind.Picture));
        c.Screen.TextPage(new OwnPage(GameText.Of("id:rw.places.arrived", ("place", c.PlaceNameShown(c.Here))), [GameText.Of("id:rw.places.quiet")]));
        return CardDispatcher.OverlandMap;
    }
}
