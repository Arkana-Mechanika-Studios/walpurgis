using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <content>
/// What a card's ways in have only in a mod with a map of its own: "on coming to a place of a map" (mod.json's <c>arrivals</c>), and the
/// chips that say in which lands a line, an encounter or a date counts.
/// </content>
// Not in the original: the Workshop's card editor.
internal sealed partial class CardEditorView
{
    // "+ On coming to a place of a map…": the button is the list of places itself, so one click more makes the way in
    private Control AddArrivalButton(int card) =>
        new PlaceChoice(new PhraseSpot("at", [], _names.Maps, "") { Prompt = "+ On coming to a place of a map…", Needed = false }, Places,
            place => Dispatch(() => AddArrival(card, place)));

    /// <summary>Shows card <paramref name="card"/> on coming to <paramref name="place"/> (its button, and the tests).</summary>
    internal string? AddArrival(int card, string place) => _project.WithCode(place, picked => EditStory(s => StoryWays.AddArrival(s, card, picked)));

    // "On coming to [Isleham, The Northland]"  ▶ ↑ ↓ ✕, which of several it is, "Only if…"
    private Control ArrivalPhrase(int index, JsonObject arrival)
    {
        var at = CardPhrases.Str(arrival["at"]) ?? "";
        var here = StoryWays.ArrivalsAt(_project.Story, at, _project.Id);
        var turn = here.Select(a => a.Index).ToList().IndexOf(index);
        List<(string, string, Action?)> tools =
        [
            ("▶", "Try: saves, checks and starts the game on this map a few steps from the place; walk onto it to arrive.", () => TryArrival(index)),
        ];
        if (here.Count > 1)
        {
            tools.Add(("↑", "Asks it before the one above, of the cards of this place.", turn == 0 ? null : () => EditStory(s => StoryWays.MoveArrival(s, index, -1, _project.Id))));
            tools.Add(("↓", "Asks it after the one below, of the cards of this place.", turn == here.Count - 1 ? null : () => EditStory(s => StoryWays.MoveArrival(s, index, 1, _project.Id))));
        }
        tools.Add(("✕", "Takes the way in out: the place shows itself. Ctrl+Z puts it back.", () => EditStory(s => StoryWays.RemoveArrival(s, index))));
        var phrase = Phrase([new HelpWords("On coming to"), new PhraseSpot("at", [], _names.Maps, at), new HelpWords("from the road or by ship")],
            (field, value) => EditStory(s => StoryWays.SetArrival(s, index, field, value!)), PhraseTools([.. tools]));
        var whole = new StackPanel { Spacing = 4, Children = { phrase } };
        if (here.Count > 1)
        {
            whole.Children.Add(SpotNote($"Number {Num(turn + 1)} of the {Num(here.Count)} cards of this place: "
                + (here.Take(turn).Any(a => a.Arrival["if"] is null) ? "never shown, for one before it has no condition and is always shown."
                    : "the first one whose condition holds is shown.")));
        }
        whole.Children.Add(StoryCondition("arrivals", index, arrival["if"]));
        return whole;
    }

    /// <summary>The Try of arrival <paramref name="index"/>: the travel map of its land, the party a few steps from the place.</summary>
    internal void TryArrival(int index)
    {
        var arrival = (_project.Story["arrivals"] as JsonArray)?.ElementAtOrDefault(index) as JsonObject;
        if (Tryer is not { } start || _project.SpotNamed(CardPhrases.Str(arrival?["at"]) ?? "") is not { Spot.At: { } at } place || _project.GroundOf(place.Map.Id) is null)
        {
            _refused = Tryer is null ? "The game cannot be started from here." : "The place is not on the map, so the party cannot come to it.";
            Refresh();
            return;
        }
        _refused = Said(start(() => RecordsTry.Arrival(_project, place.Map, place.Spot, at) is var there
            ? WithTryChoices(there, place.Spot.Number, _card) : there));
        Changed?.Invoke();
        Refresh();
    }

    // "Counts in [the game's lands] [The Northland]": the lands of a line, an encounter or a date, in a mod with a map; null: there is no
    // such choice
    private Control? LandChips(string key, int index, JsonNode? condition)
    {
        if (_names.Maps.Count == 0 || key is not ("attachments" or "encounters" or "events"))
        {
            return null;
        }
        var on = StoryWays.LandsOf(condition, _names.Maps).Lands;
        if (on.Count == 0)
        {
            return SpotNote("In which land it counts is said in its condition here.");
        }
        var chips = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0) };
        chips.Children.Add(new TextBlock
        {
            Text = key switch { "encounters" => "Met in", "events" => "Starts in", _ => "Shown in" }, FontSize = 13, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 3),
        });
        foreach (var (id, name) in new[] { (PlaceLand.Home, "the game's lands") }.Concat(_names.Maps.Select(m => (m.Id, m.Name))))
        {
            var chosen = on.Contains(id);
            var chip = new ToggleButton
            {
                Content = name, IsChecked = chosen, Tag = id, Padding = new Thickness(8, 2), Margin = new Thickness(0, 0, 3, 3), CornerRadius = new CornerRadius(10), FontSize = 12.5,
                Background = chosen ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            };
            chip.Click += (_, _) => Dispatch(() => SwitchLand(key, index, id));
            chips.Children.Add(Tips.Set(chip, chosen ? $"It counts in {name}: click to leave this land out (at least one stays)." : $"It does not count in {name}: click to make it count there too."));
        }
        return chips;
    }

    /// <summary>Makes a line, encounter or date count in a land, or no more (its chip, and the tests).</summary>
    internal string? SwitchLand(string key, int index, string land) => EditStory(s => StoryWays.SwitchLand(s, key, index, land, _names.Maps));
}
