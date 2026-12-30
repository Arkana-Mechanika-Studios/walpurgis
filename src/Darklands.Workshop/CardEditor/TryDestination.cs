using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Simulation;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// Where a quest leads in a Try: drawn as the game draws it, the place the Try starts in (to try the arrival), or one picked by name, in any
/// land of the mod. For a quest that leads to a spot on the map: drawn, or right where the party stands.
/// </summary>
// Not in the original: the Workshop's Try.
internal sealed class TryDestination : StackPanel
{
    /// <summary>The value for "the place the Try starts in".</summary>
    public const string Here = "here";

    private readonly ComboBox _way = new() { MinWidth = 150 };

    /// <param name="project">The mod.</param>
    /// <param name="maps">The lands to pick a place on; asked only in a mod with a map of its own.</param>
    /// <param name="chosen">Null: drawn; <see cref="Here"/>; or a place as the lists have it (<c>city:12</c>, <c>northland:isle</c>).</param>
    /// <param name="changed">Called with the new choice.</param>
    /// <param name="spot">The quest leads to a spot on the map, not to a place.</param>
    public TryDestination(RecordsProject project, Func<PlaceMaps> maps, string? chosen, Action<string?> changed, bool spot = false)
    {
        _way.ItemsSource = spot ? new[] { "as in the game", "a spot right where the party stands, on the road" }
            : new[] { "drawn, as in the game", "the place the game starts in", "a place I choose" };
        chosen = spot && chosen != Here ? null : chosen;
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        // the place picked, kept while another way is looked at
        var place = chosen is null or Here ? "" : chosen;
        void Picked(string value)
        {
            place = value;
            changed(value);
        }
        const string Prompt = "Choose a place…";
        List<PlaceLand> lands = spot ? [] : [.. project.Lands().Select(l => l.NoCodesGiven)];
        Button pick = lands.Count > 0
            ? new PlaceChoice(new PhraseSpot("destination", project.QuestPlaces(), lands, place) { Prompt = Prompt, Needed = false }, maps(), Picked)
            : new SearchPick(project.QuestPlaces(), place, Prompt, Picked);
        pick.IsVisible = place.Length > 0;
        _way.SelectedIndex = chosen switch { null => 0, Here => 1, _ => 2 };
        _way.SelectionChanged += (_, _) =>
        {
            pick.IsVisible = _way.SelectedIndex == 2;
            // until a place is picked, the destination is drawn
            changed(_way.SelectedIndex == 1 ? Here : _way.SelectedIndex == 2 && place.Length > 0 ? place : null);
        };
        ToolTip.SetTip(_way, spot
            ? "Where the quest leads in this Try. “Right where the party stands” tries the arrival: the party is on the road beside the city, at the destination at once."
            : "Where the quest leads in this Try. “The place the game starts in” tries the arrival: the party stands at the destination at once.");
        Children.Add(_way);
        Children.Add(pick);
    }

    /// <summary>
    /// <paramref name="quest"/> of a Try leading where it was <paramref name="chosen"/>, null: drawn. <paramref name="start"/>: the scenario
    /// it is for, whose numbers of places count in the land it opens in.
    /// </summary>
    public static ScenarioQuest Leading(ScenarioQuest quest, string? chosen, GameScenario start, RecordsProject project)
    {
        if (chosen is null or Here)
        {
            return chosen is null ? quest : quest with { Destination = start.Place };
        }
        return project.StartOf(chosen) switch
        {
            null => quest,
            { IsHome: true } home => quest with { Destination = home.Place, DestinationMap = start.Map is null ? null : PlaceLand.Home },
            // by the name a saved game has for it, which a place without a code has too
            var there => project.Maps.First(m => m.Id == there.Land).Sound?.PlaceNames()[there.Place].Id is { Length: > 0 } name
                ? quest with { DestinationAt = $"{project.Id}:{there.Land}:{name}" } : quest,
        };
    }

    /// <summary>
    /// <paramref name="scenario"/>, the start of a Try in place <paramref name="start"/>, with quest <paramref name="quest"/> leading to a spot
    /// right where the party stands. At a spot the party is on the road, so the game starts as in a meeting on the road.
    /// </summary>
    public static GameScenario AtTheSpot(GameScenario scenario, string quest, Core.World.Location start) => scenario with
    {
        ModEncounter = true,
        // a step beside the city, so that the spot is said from it ("a short walk south of ...")
        ModQuests = [.. (scenario.ModQuests ?? []).Select(q => q.Id == quest ? q with { Destination = null, DestinationSquare = [start.X, start.Y + 4] } : q)],
    };
}
