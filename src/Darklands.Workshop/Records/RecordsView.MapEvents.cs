using Avalonia.Controls;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The spots on the travel map where the mod's cards come up (docs/MODS.md "Map events"), on "On the road, at gates" and "Quests and
/// state": each in a sentence, the spot said by the city nearest to it, with the check's lines and a Try that stands the party beside it.
/// The card editor makes and changes them.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>The words of an empty list of spots: how to make one, in the Workshop.</summary>
    internal const string NoMapEventsWords = "The mod has no spot on the travel map. To make a card come up where the party walks to, open the card (Story › Cards), then Card settings › "
        + "Where the player finds it › + At a spot on the map.";

    // the spots, one block each, or a line saying how to add one
    private Control MapEventsPanel(RecordsProject project)
    {
        const string Title = "At spots on the map";
        var (events, notes) = project.MapEvents();
        var body = new StackPanel { Spacing = 10 };
        if (events.Count == 0 && notes.Count == 0)
        {
            body.Children.Add(Words(NoMapEventsWords, 12, WorkshopTheme.Muted));
        }
        else
        {
            body.Children.Add(Words("A card here comes up when the party walks near its spot, before the game's own dangers of the road are thrown.", 11.5, WorkshopTheme.Muted));
        }
        // the mod's own places are asked for only when there is a spot to say
        var game = events.Count == 0 ? null : project.Layered;
        foreach (var entry in events)
        {
            var block = new StackPanel { Spacing = 3, Children = { Words(MapEventLine(entry, game!, project), 12.5) } };
            var play = WorkshopTheme.Outline(new TextBlock { Text = entry.When == EncounterTime.Night ? "Try it, by night" : "Try it, by day" });
            play.Click += (_, _) => TryMapEvent(entry);
            block.Children.Add(Row(play));
            if (entry.If is not null)
            {
                block.Children.Add(Words(ConditionTryNote, 11.5, WorkshopTheme.Helper));
            }
            body.Children.Add(block);
        }
        foreach (var note in notes)
        {
            body.Children.Add(Words(PlainNotes.Of(note), 11.5, WorkshopTheme.Bad));
        }
        body.Children.Add(AddWayButton("Put a card on the map…", "Makes one of the mod's cards come up at a spot of the travel map."));
        return Panel(Title, body);
    }

    /// <summary>
    /// One spot in words: <c>card 366: Woods, about a day north-east of Ulm; within 2 squares, by day, once in a game</c>. One on a map of
    /// <paramref name="project"/> with the map's name.
    /// </summary>
    internal static string MapEventLine(MapEventEntry entry, GameData game, RecordsProject? project = null)
    {
        var spot = entry.At is MapSpot.Square { Map: { } map } there ? LandOf(map) is var land && project?.GroundOf(land) is { } ground
                    ? $"{ground.Words(there.Column, there.Row)}, on {project.NameOnMaps(map) ?? land}" : $"column {there.Column}, row {there.Row} of the map {map}"
            : entry.At is MapSpot.Square(var column, var row) ? SpotWords.Of(SpotWords.Squares(game), game, column, row)
            : entry.At is MapSpot.OnAMap { Place: var place } ? project?.NameOnMaps($"{place.Map}:{place.Id}") ?? $"{place.Map}:{place.Id}"
            : entry.At is MapSpot.QuestDestination { Quest: var quest } ? $"where the quest “{quest}” leads, while it is under way" : "";
        var near = entry.Within switch { 0 => "on the very square", 1 => "within 1 square", _ => $"within {entry.Within} squares" };
        var when = entry.When switch { EncounterTime.Day => ", by day", EncounterTime.Night => ", by night", _ => "" };
        var chance = entry.Chance < 100 ? $", {entry.Chance} times in 100" : "";
        var again = entry.AgainDays is { } days ? $", again after {days} day{(days == 1 ? "" : "s")}" : ", once in a game";
        return $"card {entry.Card}: {spot}; {near}{when}{chance}{again}{(entry.Mark ? ", with a mark on the map" : "")}{(entry.If is null ? "" : ", with an if")}";
    }

    // the code of a map within its mod: the last part of its full name; null is the game's own land
    private static string LandOf(string? fullName) => fullName is null ? PlaceLand.Home : fullName[(fullName.LastIndexOf(':') + 1)..];

    /// <summary>
    /// Saves the mod, checks it, and starts the game on the travel map a few steps beside the spot of <paramref name="entry"/> (the tests and Try).
    /// One where a quest leads: the quest is under way, its spot drawn as if it had started in the city of the quests' examples.
    /// </summary>
    internal string TryMapEvent(MapEventEntry entry)
    {
        if (Project is not { } project)
        {
            return "";
        }
        var night = entry.When == EncounterTime.Night;
        var onItsPlace = entry.At is MapSpot.OnAMap { Place: var place } && project.SpotNamed($"{place.Map}:{place.Id}") is { Spot.At: var (x, y) } named
            ? (named.Map.Id, x, y) : ((string, int, int)?)null;
        var written = entry.At is MapSpot.Square square ? (LandOf(square.Map), square.Column, square.Row) : onItsPlace;
        if (written is var (land, column, row))
        {
            return project.GroundOf(land) is null ? NoLand : Try(() => RecordsTry.MapEventIn(project, land, (column, row), entry.Within, night, 0)!);
        }
        if (entry.At is not MapSpot.QuestDestination { Quest: var quest } || project.StoryQuests().FirstOrDefault(q => q.Id == quest)?.Destination is not { } leads
            || QuestExample.In(project.Layered, _exampleCity, QuestExample.NewSeed())?.SpotOf(leads) is not var (map, c, r))
        {
            return "The quest leads to no spot now, so there is nothing to walk to.";
        }
        return project.GroundOf(LandOf(map)) is null ? NoLand
            : Try(() => RecordsTry.Leading(RecordsTry.MapEventIn(project, LandOf(map), (c, r), entry.Within, night, _exampleCity)!, project.Id, quest, (c, r)));
    }

    // what is said when the land of a spot cannot be read, or is another mod's
    private const string NoLand = "The spot is on a map whose land cannot be read here, so it cannot be tried.";
}
