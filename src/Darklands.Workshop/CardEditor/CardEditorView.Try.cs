using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// "Try from this page" (WORKSHOP-1 step 4): the game started on the card shown at the page shown, with the mod's state as the
/// modder picks it (each value, each quest's status, days left and journal), at a city picked from the list, by day or night, as
/// if the party came from the map or from one of the places the game's menus take a line, the first member carrying the items
/// and knowing the saints picked. It is the Records page's Try (saved first, checked, a scenario for the game: RecordsTry), so
/// its saved games go to the Workshop's own folder. The choices stay while the editor is open.
/// </summary>
internal sealed partial class CardEditorView
{
    // the Try panel is open under the page's head
    private bool _trying;

    // the Try's choices, kept while the editor is open
    private int _tryCity;
    // the town or place on a map of the mod the Try starts in, as the lists have it (PlaceLand); null: in the city at home
    private string? _trySpot;
    private string? _tryFrom;
    private bool _tryNight;
    private readonly Dictionary<string, int> _tryValues = new(StringComparer.Ordinal);

    // what the Try can set: the mod's values, and its city states, each kept as a yes or no of its place
    private List<StateName> TryableState => [.. _names.State, .. _names.CityStates.Select(s => new StateName(s.Value, "flag", true))];
    private readonly Dictionary<string, (string? Status, int? DaysLeft, string? Entry)> _tryQuests = new(StringComparer.Ordinal);
    // where a quest leads in the Try, once chosen (TryDestination: a place, the one the Try starts in, or null: drawn); no entry: as the
    //   card asks (LeadsIn)
    private readonly Dictionary<string, string?> _tryDestinations = new(StringComparer.Ordinal);
    private readonly List<string> _tryItems = [];
    private readonly List<string> _trySaints = [];

    /// <summary>Starts the game at a scenario (saved and checked first): the shell's Try, which says what happened. Null: no game (the tests).</summary>
    internal Func<Func<GameScenario>, string>? Tryer { get; set; }

    /// <summary>The Try panel is open (the tests).</summary>
    internal bool Trying => _trying;

    /// <summary>
    /// The toolbar's "Try in the game ▾" has a Try here: on a card's board, the page open (else the card's first page); on the story map,
    /// a card of the modder's choice (trip 12: it was greyed on the map and until a page was open).
    /// </summary>
    internal bool HasTry => _map ? _project.ModCardList.Any(c => c.Pages.Count > 0) : TryTarget() is not null;

    /// <summary>
    /// Why the toolbar's Try is greyed here, in a sentence for its tip (the mod has no card to try yet), or null when it is not.
    /// </summary>
    internal string? TryWhyNot => HasTry ? null
        : "The mod has no card to try yet: press New card on this page, and Try starts the game on it, where you choose.";

    /// <summary>The page's Try, for the toolbar's "Try in the game ▾" on the card editor, or null when none applies.</summary>
    internal Control? TryContent() =>
        _map ? MapTry() : TryTarget() is { } target ? TryPanel(target.Card, target.Page) : null;

    // the card and page the Try starts on from a card's board: the page open in the drawer, else the card's first page
    private (ModCard Card, ModPage Page)? TryTarget() =>
        Current is { } card && (_page is not null ? card.Page(_page) : card.Pages.FirstOrDefault()) is { } page ? (card, page) : null;

    // the card the toolbar's Try starts on the story map (kept while the editor is open)
    private int? _mapTryCard;

    // the Try of the story map: a card chosen from a list, then that card's Try panel at its first page
    private Control? MapTry()
    {
        var cards = _project.ModCardList.Where(c => c.Pages.Count > 0).ToList();
        if (cards.Count == 0)
        {
            return null;
        }
        if (cards.All(c => c.Number != _mapTryCard))
        {
            _mapTryCard = cards[0].Number;
        }
        var holder = new ContentControl();
        void Fill()
        {
            var card = cards.First(c => c.Number == _mapTryCard);
            holder.Content = TryPanel(card, card.Pages[0]);
        }
        var list = new ComboBox
        {
            ItemsSource = cards.Select(c => $"{c.Display(40)} (card {Num(c.Number)})").ToList(),
            SelectedIndex = cards.FindIndex(c => c.Number == _mapTryCard),
            MinWidth = 260,
        };
        ToolTip.SetTip(list, "The card the Try starts the game on, at its first page. Open a card to try it from another page.");
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0)
            {
                _mapTryCard = cards[list.SelectedIndex].Number;
                Fill();
            }
        };
        Fill();
        return new StackPanel { Spacing = 10, Children = { TryRow("Try the card", list), holder } };
    }

    /// <summary>Opens or closes the Try panel (the tests).</summary>
    internal void ShowTry(bool open)
    {
        _trying = open;
        Refresh();
    }

    /// <summary>Sets the Try's choices (the tests): the city, where the party came from (null: as the card is reached), by night.</summary>
    internal void TryAt(int city, string? from, bool night)
    {
        _tryCity = city;
        _trySpot = null;
        _tryFrom = from;
        _tryNight = night;
    }

    /// <summary>
    /// Where the Trys start: a city at home (<c>city:12</c>), or a town or place on a map of the mod (<c>northland:isle</c>). The city at
    /// home chosen last is kept, for what counts at home only.
    /// </summary>
    internal void TryIn(string place)
    {
        if (_project.StartOf(place) is not { } start)
        {
            return;
        }
        _trySpot = start.IsHome ? null : place;
        _tryCity = start.IsHome ? start.Place : _tryCity;
    }

    /// <summary>Where the Trys start as chosen; at home when the place chosen on a map is not there any more.</summary>
    internal TryStart TryStarts => _trySpot is { } spot && _project.StartOf(spot) is { } there ? there : TryStart.AtHome(_tryCity);

    // its name: "Ulm", "Isleham (The Northland)"
    private string TryStartWords => TryStarts is { IsHome: false } there ? _project.StartWords(there)
        : _names.Cities.ElementAtOrDefault(_tryCity)?.Words ?? "city " + Num(_tryCity);

    /// <summary>Sets a value of the mod's state for the Try (the tests and the panel).</summary>
    internal void TryValue(string name, int value) => _tryValues[name] = value;

    /// <summary>
    /// Sets a quest for the Try (the tests and the panel): its status (null: not started), days left (null: the quest's own deadline; 0: no
    /// deadline), journal entry.
    /// </summary>
    internal void TryQuest(string id, string? status, int? daysLeft = null, string? entry = null) => _tryQuests[id] = (status, daysLeft, entry);

    /// <summary>
    /// Where a quest leads in the Try (the tests and the panel): a place as the lists have it, <see cref="TryDestination.Here"/>, or null:
    /// drawn.
    /// </summary>
    internal void TryQuestDestination(string id, string? destination) => _tryDestinations[id] = destination;

    // where quest id leads in a Try of card: as chosen; until then right where the party stands on a card the party can only come to at the
    //   quest's destination (its line, encounter or date asks for it, or it waits at the quest's spot), else drawn as in the game
    private string? LeadsIn(string id, int? card) =>
        _tryDestinations.TryGetValue(id, out var chosen) ? chosen : card is { } number && ArrivalOf(number, id) ? TryDestination.Here : null;

    // card is where quest id is arrived at: a way into it asks for the quest's destination
    private bool ArrivalOf(int card, string id)
    {
        var story = _project.Story;
        var ways = StoryWays.Lines(story, card).Select(w => w.Line).Concat(StoryWays.Encounters(story, card).Select(w => w.Encounter))
            .Concat(StoryWays.Events(story, card).Select(w => w.Event));
        return ways.Any(w => CardPhrases.DestinationsAsked(w["if"]).Contains(id)) || StoryWays.MapEvents(story, card).Any(w => QuestOf(w.Event) == id);
    }

    // the days left a quest has in the Try: as typed, until then the quest's own deadline (0: none)
    private int TryDaysLeft(string id) =>
        Math.Clamp(_tryQuests.GetValueOrDefault(id).DaysLeft ?? QuestEdits.DeadlineDays(_project.Story, _project.ModCardList, id) ?? 0, 0, 365);

    /// <summary>The items the first member carries in the Try (the ids: <c>item:58</c>, a mod's new item's).</summary>
    internal List<string> TryItems => _tryItems;

    /// <summary>The saints the first member knows in the Try.</summary>
    internal List<string> TrySaints => _trySaints;

    // where the party may come from, with the card the game was at before (by day, by night) and whether it was met on the road
    private static readonly IReadOnlyList<(string Key, string Words)> Froms =
    [
        ("map", "the travel map (met on the road)"),
        .. WayIn.All.Select(w => (w.Name, CardWords.WayWords(w.Name))),
    ];

    // the way in the party comes from by default: the card's first line on a menu, the road for an encounter or a spot on the map, else the city gate
    private string DefaultFrom(int card) =>
        StoryWays.Lines(_project.Story, card) is [var first, ..] && CardPhrases.Str(first.Line["at"]) is { } at ? at
        : StoryWays.Encounters(_project.Story, card).Count > 0 || StoryWays.MapEvents(_project.Story, card).Count > 0
            || StoryWays.Events(_project.Story, card) is { Count: > 0 } dates && dates.All(d => CardPhrases.Str(d.Event["where"]) == "road")
            // (a place on a map of the mod that is no town has no gate)
            || TryStarts is { IsHome: false, Place: >= Core.World.Location.CityCount } ? "map" : "cityGate";

    /// <summary>The scenario the Try starts: card <paramref name="card"/> at its page <paramref name="page"/> with the choices made.</summary>
    internal GameScenario TryScenario(ModCard card, ModPage page)
    {
        var from = _tryFrom ?? DefaultFrom(card.Number);
        var way = WayIn.All.FirstOrDefault(w => w.Name == from);
        int? previous = from == "map" ? CardWords.TravelMap : way is null ? null : _tryNight && way.NightCard is { } night ? night : way.DayCard;
        return WithTryChoices(RecordsTry.On(TryStarts, _project, new GameScenario
        {
            Title = $"card {Num(card.Number)} of the mod {_project.Id}, page \"{page.Id}\", at {TryStartWords} by {(_tryNight ? "night" : "day")}",
            Card = card.Number,
            CardPage = page.Index == 0 ? null : page.Id,
            Hour = _tryNight ? 22 : 12,
            PreviousCard = previous,
            ModEncounter = from == "map" ? true : null,
            Notes = ["Started by the Workshop's card editor (Try from this page): the mod's card at the page chosen, its state as chosen; the cards and pages before were skipped."],
        }), card: card.Number);
    }

    /// <summary>
    /// <paramref name="scenario"/> with the Try's choices of the mod's state: its values, its quests, the items the first member
    /// carries and the saints the member knows. "Try from this page" and the Trys of a card's lines and encounters (rough spot S1
    /// of the 1.3 tutorial: a line that asks for an item or a quest never showed in its Try) start with them alike. <paramref name="card"/>: the
    /// mod's card tried, itself or by its line; null: none in particular. <paramref name="place"/>: where values kept per place are set, by
    /// its number in the land the scenario opens in; null: where the scenario starts.
    /// </summary>
    internal GameScenario WithTryChoices(GameScenario scenario, int? place = null, int? card = null)
    {
        var state = TryableState;
        var here = place ?? scenario.Place ?? _tryCity;
        var quests = _tryQuests.Where(q => q.Value.Status is not null && _names.Quests.Any(d => d.Id == q.Key)).Select(q => TryDestination.Leading(new ScenarioQuest
        {
            Mod = _project.Id,
            Id = q.Key,
            Status = q.Value.Status!,
            DaysLeft = q.Value.Status == "active" && TryDaysLeft(q.Key) is > 0 and var left ? left : null,
            Entries = q.Value.Entry is { } entry ? [entry] : [],
        }, _names.Quests.First(d => d.Id == q.Key) is { HasDestination: true, LeadsToSpot: false } ? LeadsIn(q.Key, card) : null,
            scenario with { Place = here }, _project)).ToList();
        var values = _tryValues.Where(v => v.Value != 0 && state.Any(s => s.Name == v.Key)).Select(v => new ScenarioValue
        {
            Mod = _project.Id,
            Name = v.Key,
            Value = v.Value,
            Place = state.First(s => s.Name == v.Key).PerPlace ? here : null,
        }).ToList();
        var items = _tryItems.Select(id => Number(id, "item") is { } n ? new ScenarioItem { Item = n } : new ScenarioItem { NewItem = id }).ToList();
        var saints = _trySaints.Select(id => Number(id, "saint")).OfType<int>().ToList();
        scenario = scenario with
        {
            ModQuests = quests.Count == 0 ? null : quests,
            ModValues = values.Count == 0 ? null : values,
            Items = items.Count == 0 ? null : items,
            Saints = saints.Count == 0 ? null : saints,
            NewSaint = _trySaints.FirstOrDefault(id => Number(id, "saint") is null),
        };
        // a quest whose spot is right where the party stands: only on a card, for the map has a Try of its own beside the spot
        foreach (var quest in quests.Where(q => scenario.MapSquare is null && LeadsIn(q.Id, card) == TryDestination.Here
                     && _names.Quests.First(d => d.Id == q.Id).LeadsToSpot))
        {
            scenario = TryDestination.AtTheSpot(scenario, quest.Id, RecordsTry.PlacesOf(scenario, _project)[here]);
        }
        return scenario;
    }

    /// <summary>
    /// What the Trys of a card's lines and encounters start with, in a sentence (the city, the values, quests and items picked in
    /// "Try from this page"), so a line that asks for something can be tried with it.
    /// </summary>
    internal string TryChoicesWords()
    {
        var picked = new List<string>();
        var values = _tryValues.Count(v => v.Value != 0 && TryableState.Any(s => s.Name == v.Key));
        var quests = _tryQuests.Count(q => q.Value.Status is not null && _names.Quests.Any(d => d.Id == q.Key));
        if (values > 0)
        {
            picked.Add($"{Counted.Of(values, "value")} of the mod set");
        }
        if (quests > 0)
        {
            picked.Add($"{Counted.Of(quests, "quest")} under way or ended");
        }
        if (_tryItems.Count > 0)
        {
            picked.Add($"{Counted.Of(_tryItems.Count, "item")} carried");
        }
        if (_trySaints.Count > 0)
        {
            picked.Add($"{Counted.Of(_trySaints.Count, "saint")} known");
        }
        // (in a mod with a map the entry beside the ▶ may be on it, and then so is its Try)
        return (_names.Maps.Count == 0 ? $"▶ starts the game in {TryStartWords}" : $"▶ starts the game at the place its line names, on a map too, and in {TryStartWords} if it names none")
            + (picked.Count == 0 ? ", with none of the mod's values, quests or items: a line or an encounter that asks for one does not show. "
                : $", with {string.Join(", ", picked)}. ")
            + "One that asks for a city or village starts there, and a line at a place the city does not have (the docks, a castle …) starts at the nearest one; a spot on the map starts a few steps beside it, and a date starts on its day. Pick them with Try from this page… (the toolbar's Try in the game).";
    }

    // "item:58" → 58; a mod's own id → null
    private static int? Number(string id, string kind) =>
        id.StartsWith(kind + ":", StringComparison.Ordinal) && int.TryParse(id[(kind.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>Starts the Try of the card and page shown (saved and checked first); returns what happened, in words.</summary>
    internal string PlayFromPage()
    {
        if (Current is not { } card || _page is null || card.Page(_page) is not { } page)
        {
            return "No page is shown.";
        }
        if (Tryer is not { } start)
        {
            return "The game cannot be started from here.";
        }
        var said = start(() => TryScenario(card, page));
        Changed?.Invoke();
        return said;
    }

    // the panel: where, the state, the quests, what the party carries, Play
    private Control TryPanel(ModCard card, ModPage page)
    {
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(new TextBlock { Text = $"Try card {Num(card.Number)} from page “{page.Id}”", FontSize = 15, FontWeight = FontWeight.SemiBold });
        body.Children.Add(Words("Saves the mod, checks it and starts the game here, as if what you pick below had happened before. Its saved games go to the Workshop's own folder.", 12.5, WorkshopTheme.Muted));
        // where and when
        var where = TryWhere();
        var from = _tryFrom ?? DefaultFrom(card.Number);
        var came = new ComboBox { ItemsSource = Froms.Select(f => f.Words).ToList(), SelectedIndex = Math.Max(0, Froms.ToList().FindIndex(f => f.Key == from)), MinWidth = 200 };
        ToolTip.SetTip(came, "Where the party was before the card: where \"back where the party came from\" leads. From the map, leading back puts the party in the open country, as after an encounter.");
        came.SelectionChanged += (_, _) => _tryFrom = came.SelectedIndex >= 0 ? Froms[came.SelectedIndex].Key : null;
        var day = Choices([("day", "by day"), ("night", "by night")], _tryNight ? "night" : "day", key => _tryNight = key == "night",
            "The hour the game starts at: noon, or ten at night (a line shown by night, the night cards).");
        body.Children.Add(TryRow("Where", where, Words("from", 13), came, day));
        // the mod's state

        var all = TryableState;
        if (all.Count > 0)
        {
            var values = new StackPanel { Spacing = 4 };
            foreach (var value in all)
            {
                var name = value.Name;
                var now = _tryValues.GetValueOrDefault(name);
                Control control = value.Kind == "flag"
                    ? Choices([("0", "no"), ("1", "yes")], now != 0 ? "1" : "0", key => _tryValues[name] = key == "1" ? 1 : 0, $"Whether “{name}” is set as the game starts.")
                    : NumberBox(now, value.Kind == "date" ? (0, 999999) : (-999999, 999999), n =>
                    {
                        _tryValues[name] = n;
                        return null;
                    });
                values.Children.Add(TryRow($"“{name}”", control, Words(value.Kind switch
                {
                    "flag" => value.PerPlace ? $"at the {TryPlaceWord} chosen" : "",
                    "date" => "a day number, as today gives it (0: never)",
                    _ => value.PerPlace ? $"a whole number, at the {TryPlaceWord} chosen" : "a whole number",
                }, 12, WorkshopTheme.Helper)));
            }
            body.Children.Add(Section("The mod's values", values));
        }
        // the quests
        if (_names.Quests.Count > 0)
        {
            var quests = new StackPanel { Spacing = 6 };
            foreach (var quest in _names.Quests)
            {
                var id = quest.Id;
                var (status, _, entry) = _tryQuests.GetValueOrDefault(id);
                var statuses = Choices([("", "not started"), ("active", "under way"), ("expired", "past its deadline"), ("done", "done"), ("failed", "failed")], status ?? "",
                    key =>
                    {
                        var (_, l, e) = _tryQuests.GetValueOrDefault(id);
                        _tryQuests[id] = (key.Length == 0 ? null : key, l, e);
                        Refresh();
                    }, $"Where the quest “{quest.Title}” stands as the game starts.");
                var row = new StackPanel { Spacing = 3, Children = { TryRow($"“{quest.Title}”", statuses) } };
                if (status is not null)
                {
                    var days = NumberBox(TryDaysLeft(id), (0, 365), n =>
                    {
                        var (s, _, e) = _tryQuests[id];
                        _tryQuests[id] = (s, n, e);
                        return null;
                    });
                    var entries = new ComboBox { ItemsSource = quest.Entries.Select(e => $"“{e}”").ToList(), SelectedIndex = Math.Max(0, quest.Entries.ToList().IndexOf(entry ?? quest.Entries.FirstOrDefault() ?? "")), MinWidth = 120 };
                    ToolTip.SetTip(entries, "The journal entry the quest is at.");
                    entries.SelectionChanged += (_, _) =>
                    {
                        var (s, l, _) = _tryQuests[id];
                        _tryQuests[id] = (s, l, entries.SelectedIndex >= 0 ? quest.Entries[entries.SelectedIndex] : null);
                    };
                    Control[] parts = status == "active" ? [Words("journal at", 13), entries, Words("days left", 13), days, Words("(0: no deadline)", 12, WorkshopTheme.Helper)] : [Words("journal at", 13), entries];
                    row.Children.Add(TryRow("", parts));
                    if (quest.HasDestination)
                    {
                        row.Children.Add(TryRow("", Words("leads to", 13),
                            new TryDestination(_project, () => Places, LeadsIn(id, card.Number), place => TryQuestDestination(id, place), quest.LeadsToSpot)));
                    }
                }
                quests.Children.Add(row);
            }
            body.Children.Add(Section("The mod's quests", quests));
        }
        // what the first member carries and knows
        body.Children.Add(Section("The first member also carries and knows", new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Chips(_tryItems, _names.Items, "Give", "Gives the item picked to the first member as the game starts (for a page that asks what the party carries)."),
                Chips(_trySaints, _names.Saints, "Teach", "Teaches the saint picked to the first member as the game starts (for a page that asks what a member knows)."),
            },
        }));
        var play = WorkshopTheme.Primary(WorkshopTheme.IconText("play", $"Play from page “{page.Id}”", 14));
        play.HorizontalAlignment = HorizontalAlignment.Left;
        var said = Words("", 12.5, WorkshopTheme.Muted);
        play.Click += (_, _) => said.Text = PlayFromPage();
        Tips.Set(play, "Saves the mod, checks it and starts the game on this card at this page with what is picked above. The game opens beside the Workshop.");
        body.Children.Add(play);
        body.Children.Add(said);
        return new Border
        {
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(WorkshopTheme.Accent),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12),
            Child = body,
        };
    }

    // where the Try starts: the game's cities by name (rough spot S8 of the 1.3 tutorial), each read back by its number; in a mod with a map
    // of its own the towns and places of its maps too
    private Control TryWhere()
    {
        const string What = ": the place the card's texts name ($PlaceName), and where values kept per place are set.";
        if (_names.Maps.Count == 0)
        {
            var city = new CityBox(_names.Cities.Select((c, i) => (i, c.Words)), _tryCity);
            city.SelectionChanged += (_, _) => _tryCity = city.City;
            return Tips.Set(city, $"The city the game starts at{What} Listed by name.");
        }
        List<HelpOption> cities = [.. _names.Cities.Select((c, i) => new HelpOption($"city:{Num(i)}", c.Words)).OrderBy(c => c.Words, StringComparer.CurrentCultureIgnoreCase)];
        var choice = new PlaceChoice(new PhraseSpot("tryAt",
            cities, [.. _names.Maps.Select(m => m.NoCodesGiven)], TryStarts.IsHome ? $"city:{Num(_tryCity)}" : _trySpot!), Places, place =>
        {
            TryIn(place);
            // (another land may have another usual way in)
            Dispatch(Refresh);
        });
        return Tips.Set(choice, $"The town or place the game starts at{What} It may be on a map of the mod.");
    }

    // what the Try's place is called beside a value kept per place
    private string TryPlaceWord => _names.Maps.Count == 0 ? "city" : "place";

    // a row of the Try: its label, then its controls, wrapping
    private static Control TryRow(string label, params Control[] controls)
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        if (label.Length > 0)
        {
            row.Children.Add(new TextBlock { Text = label, FontSize = 13, MinWidth = 90, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        }
        foreach (var control in controls)
        {
            control.Margin = new Thickness(0, 2, 8, 2);
            control.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(control);
        }
        return row;
    }

    // a row of toggle buttons, one of them on: a choice seen at once (the user's rule: visual building preferred)
    private static Control Choices(IReadOnlyList<(string Key, string Words)> choices, string selected, Action<string> pick, string tip)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var buttons = new List<ToggleButton>();
        foreach (var (key, words) in choices)
        {
            var button = new ToggleButton
            {
                Content = words,
                IsChecked = key == selected,
                Padding = new Thickness(10, 3),
                CornerRadius = new CornerRadius(6),
                FontSize = 12.5,
                Background = key == selected ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            };
            var chosen = key;
            button.Click += (_, _) =>
            {
                foreach (var other in buttons)
                {
                    other.IsChecked = other == button;
                    other.Background = other == button ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent;
                }
                pick(chosen);
            };
            buttons.Add(button);
            row.Children.Add(Tips.Set(button, tip));
        }
        return row;
    }

    // what is picked, each a chip with ✕, then a list and a button to add one
    private Control Chips(List<string> picked, IReadOnlyList<HelpOption> options, string verb, string tip)
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var id in picked.ToList())
        {
            var name = options.FirstOrDefault(o => o.Value == id)?.Words ?? id;
            var chip = Small(name + "  ✕", $"Takes {name} out of the Try.", () =>
            {
                picked.Remove(id);
                Refresh();
            });
            chip.Background = B(WorkshopTheme.AccentSoft);
            chip.Margin = new Thickness(0, 0, 4, 4);
            row.Children.Add(chip);
        }
        // the list is searchable and starts with the mod's own things (trip 7); the button adds what was chosen in it
        var chosen = "";
        var list = new SearchPick(options, "", verb == "Give" ? "Choose an item…" : "Choose a saint…", value => chosen = value);
        ToolTip.SetTip(list, tip);
        var add = Small(verb, tip, () =>
        {
            if (chosen.Length > 0 && !picked.Contains(chosen))
            {
                picked.Add(chosen);
                Refresh();
            }
        });
        list.Margin = new Thickness(0, 0, 4, 4);
        row.Children.Add(list);
        row.Children.Add(add);
        return row;
    }
}
