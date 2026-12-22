using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Simulation;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// Where a quest leads in a Try: drawn as the game draws it, the place the Try starts in (to try the arrival), or one picked by name. For a
/// quest that leads to a spot on the map: drawn, or right where the party stands.
/// </summary>
// Not in the original: the Workshop's Try.
internal sealed class TryDestination : StackPanel
{
    /// <summary>The value for "the place the Try starts in".</summary>
    public const int Here = -1;

    private readonly ComboBox _way = new() { MinWidth = 150 };

    /// <param name="places">The places to pick from (RecordsProject.QuestPlaces): <c>city:12</c>, <c>place:128</c>.</param>
    /// <param name="chosen">Null: drawn; <see cref="Here"/>; or a place's number.</param>
    /// <param name="changed">Called with the new choice.</param>
    /// <param name="spot">The quest leads to a spot on the map, not to a place.</param>
    public TryDestination(IReadOnlyList<HelpOption> places, int? chosen, Action<int?> changed, bool spot = false)
    {
        _way.ItemsSource = spot ? new[] { "as in the game", "a spot right where the party stands, on the road" }
            : new[] { "drawn, as in the game", "the place the game starts in", "a place I choose" };
        chosen = spot && chosen != Here ? null : chosen;
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        var at = places.FirstOrDefault(p => NumberOf(p.Value) == chosen)?.Value ?? "";
        var pick = new SearchPick(places, at, "Choose a place…", value => changed(NumberOf(value))) { IsVisible = chosen >= 0 };
        _way.SelectedIndex = chosen switch { null => 0, Here => 1, _ => 2 };
        _way.SelectionChanged += (_, _) =>
        {
            pick.IsVisible = _way.SelectedIndex == 2;
            // until a place is picked, the destination is drawn
            changed(_way.SelectedIndex == 1 ? Here : _way.SelectedIndex == 2 ? NumberOf(pick.Selected) : null);
        };
        ToolTip.SetTip(_way, spot ? "Where the quest leads in this Try. “Right where the party stands” tries the arrival: the party is on the road beside the city, at the destination at once."
            : "Where the quest leads in this Try. “The place the game starts in” tries the arrival: the party stands at the destination at once.");
        Children.Add(_way);
        Children.Add(pick);
    }

    /// <summary>The place a Try's scenario names: the chosen one, the Try's own (<paramref name="start"/>), or null: drawn.</summary>
    public static int? PlaceOf(int? chosen, int start) => chosen == Here ? start : chosen;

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

    // "city:12" and "place:128" both number the game's list of places
    private static int? NumberOf(string id) =>
        int.TryParse(id[(id.IndexOf(':', StringComparison.Ordinal) + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
}
