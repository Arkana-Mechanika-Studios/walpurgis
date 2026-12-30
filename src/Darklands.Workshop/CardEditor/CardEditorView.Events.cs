using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card's dates ("+ On a date", DATES-1): each is a sentence (what it waits for, at what hour, where the party must be, how long it
/// still comes), a calendar to click the day on, and its own Try, which starts the game on that day with the card due. Written into
/// mod.json's "events" (docs/MODS.md "Events on a date"). Here too: "Another card comes some days later", the effect that asks for one.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed partial class CardEditorView
{
    // the month a calendar was left on, by the event's id: the form is drawn anew at every change
    private readonly Dictionary<string, int> _monthShown = new(StringComparer.Ordinal);

    // the names of the saints by the day of the year, from the player's own game with the mod's changes
    private ILookup<int, string>? _saintDays;

    private ILookup<int, string> SaintDays() =>
        _saintDays ??= _names.Saints.Select(s => (s.Words, Day: FeastDay(s.Value))).Where(s => s.Day is not null).ToLookup(s => s.Day!.Value, s => s.Words);

    // the game's records with the mod's changes, read once for each time the form is drawn
    private GameData? _layered;

    // the day of the year a saint is remembered on, or null for no saint, or the mod's own (the check names those)
    private int? FeastDay(string saint) =>
        Number(saint, "saint") is { } n && (_layered ??= _project.Layered).Saints is var saints && n < saints.Count ? saints[n].FeastDay : null;

    // "+ On a date": the card starts by itself on 24 June at once, the day to pick on the calendar
    private Button AddEventButton(int card) => Small("+ On a date", "Makes this card start by itself: on a day of the year, a saint's day, around Easter, some days after a quest is started, or when a quest's deadline passes.", () => AddEvent(card));

    /// <summary>Makes card <paramref name="card"/> start by itself on a date (its button, and the tests).</summary>
    internal string? AddEvent(int card) => EditStory(s => StoryWays.AddEvent(s, card, used: _project.UsedBefore(UsedIds.Events)));

    // the event in words: "on 24 June, in a city"
    private string EventInWords(JsonObject e) => EventWords.When(e, QuestTitle, SaintName) + EventWords.Where(e);

    private string? QuestTitle(string id) => _names.Quests.FirstOrDefault(q => q.Id == id)?.Title;

    private string? SaintName(string id) => _names.Saints.FirstOrDefault(s => s.Value == id)?.Words;

    // "Starts by itself [on a day of the year ▾] 24 June at [6 o'clock ▾], [every year ▾]"  ▶ ✕, the calendar, "The party must be …", "Only if…"
    private Control EventPhrase(int index, JsonObject e)
    {
        var id = CardPhrases.Str(e["id"]) ?? "";
        var kind = StoryWays.EventKind(e);
        List<HelpPiece> pieces = [new HelpWords("Starts by itself"), new HelpChoice("~kind", [.. StoryWays.EventKinds.Select(k => new HelpOption(k.Kind, k.Words))], kind), .. TimePieces(e, kind)];
        string? Set(string field, JsonNode? value) => EditStory(s => StoryWays.SetEvent(s, index, field, field switch
        {
            // lists give words; the file writes numbers
            "hour" or "year" or "easter" when CardPhrases.Int(value) is null => int.TryParse(CardPhrases.Str(value), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null,
            _ => value,
        }));
        var tries = kind == "asked" ? "Try: saves, checks and starts the game with this card due now, as if the time another card gave had passed, with the values, quests and items picked in Try from this page."
            : "Try: saves, checks and starts the game on that day with this card due, with the values, quests and items picked in Try from this page.";
        var whole = new StackPanel { Spacing = 4, Children = { Phrase(pieces, Set, PhraseTools(("▶", tries, () => TryEvent(id)), ("✕", "Takes the date out. Ctrl+Z puts it back.", () => EditStory(s => StoryWays.RemoveEvent(s, index))))) } };
        if (kind == "day" && e["on"] is JsonObject on)
        {
            whole.Children.Add(new DayCalendar(CardPhrases.Int(on["day"]) ?? 1, CardPhrases.Int(on["month"]) ?? 1, _monthShown.TryGetValue(id, out var month) ? month : null, SaintDays(),
                (day, m) => Dispatch(() => EditStory(s => StoryWays.SetEvent(s, index, "~day", new JsonArray(day, m)))), m => _monthShown[id] = m)
            {
                Margin = new Thickness(18, 0, 0, 0),
            });
        }
        if (EventNote(e, kind) is { } note)
        {
            whole.Children.Add(SpotNote(note));
        }
        // a new place of the mod is no city of the game's, nor the open map
        if (_project.PlaceOfEvent(id) is { } own && CardPhrases.Str(e["where"]) is { } ground && ground != "anywhere"
            && !(ground == "village" && ModEvents.CountsAsVillage(own.Kind.Word)))
        {
            whole.Children.Add(SpotNote($"It never comes like this: it waits for {own.Name}, which does not count as “{EventWords.Where(e).TrimStart(',', ' ')}”. Choose “anywhere” below."));
        }
        foreach (var sentence in new[] { WherePieces(e), WithinPieces(e, kind) })
        {
            var said = Phrase(sentence, Set);
            said.Margin = new Thickness(18, 0, 0, 0);
            whole.Children.Add(said);
        }
        whole.Children.Add(StoryCondition("events", index, e["if"]));
        return whole;
    }

    // what follows the first list: the day, or the quest, or nothing for one a card asks for
    private List<HelpPiece> TimePieces(JsonObject e, string kind)
    {
        var quests = _names.Quests.Select(q => new HelpOption(q.Id, $"“{q.Title}”")).ToList();
        switch (kind)
        {
            case "quest":
                var after = e["after"] as JsonObject;
                return [new HelpNumber("days", CardPhrases.Int(after?["days"]) ?? 7, (1, EventEntry.MaxDays)), new HelpWords("days after"), CardPhrases.Choice("quest", quests, CardPhrases.Str(after?["quest"]) ?? "")];
            case "deadline":
                return [CardPhrases.Choice("quest", quests, CardPhrases.Str(e["deadline"]) ?? "")];
            case "asked":
                return [];
        }
        var on = e["on"] as JsonObject ?? [];
        var pieces = new List<HelpPiece>();
        if (kind == "day")
        {
            pieces.Add(new HelpWords($"{CardPhrases.Str(on["day"])} {EventWords.Month(CardPhrases.Int(on["month"]) ?? 0)}"));
        }
        else if (kind == "feast")
        {
            pieces.Add(new HelpChoice("feast", _names.Saints, CardPhrases.Str(on["feast"]) ?? ""));
        }
        else
        {
            // the feasts by name; any other day as a number before or after
            var days = CardPhrases.Int(on["easter"]) ?? 0;
            var named = EventWords.AroundEaster.Any(d => d.Days == days);
            pieces.Add(new HelpChoice("easter", [.. EventWords.AroundEaster.Select(d => new HelpOption(CardPhrases.N(d.Days), d.Words)), new(named ? "10" : CardPhrases.N(days), "another day …")], CardPhrases.N(days)));
            if (!named)
            {
                pieces.Add(new HelpNumber("easter", days, (-EventDay.AroundEaster.Most, EventDay.AroundEaster.Most)));
                pieces.Add(new HelpWords("days after Easter (below 0: before)"));
            }
        }
        pieces.Add(new HelpWords("at"));
        pieces.Add(new HelpChoice("hour", [.. Enumerable.Range(0, 24).Select(h => new HelpOption(CardPhrases.N(h), CardPhrases.HourWords(h)))], CardPhrases.N(CardPhrases.Int(on["hour"]) ?? EventEntry.DefaultHour)));
        var year = CardPhrases.Int(on["year"]) ?? 0;
        pieces.Add(new HelpChoice("year", [new("0", "every year"), new(CardPhrases.N(year > 0 ? year : 1401), "only in the year")], CardPhrases.N(year)));
        if (year > 0)
        {
            pieces.Add(new HelpNumber("year", year, (1400, 1600)));
        }
        return pieces;
    }

    // "The party must be [anywhere ▾]"
    private static List<HelpPiece> WherePieces(JsonObject e) =>
    [
        new HelpWords("The party must be"),
        new HelpChoice("where", [new("anywhere", "anywhere"), new("road", "on the travel map"), new("city", "in a city"), new("village", "in a village")], CardPhrases.Str(e["where"]) ?? "anywhere"),
    ];

    // "If the card cannot start then, it still comes [within a week ▾]"
    private static List<HelpPiece> WithinPieces(JsonObject e, string kind)
    {
        var yearly = kind is "day" or "feast" or "easter" && (e["on"] as JsonObject)?.ContainsKey("year") != true;
        var within = e["within"] as JsonObject;
        var unit = within is null ? "" : within.ContainsKey("hours") ? "hours" : "days";
        List<HelpPiece> pieces =
        [
            new HelpWords("If the card cannot start then, it still comes"),
            new HelpChoice("~within", [new("", yearly ? "within a week" : "however late"), new("days", "within a number of days"), new("hours", "within a number of hours")], unit),
        ];
        if (unit.Length > 0)
        {
            pieces.Add(new HelpNumber("~withinNumber", CardPhrases.Int(within![unit]) ?? 1, (1, unit == "days" ? EventEntry.MaxDays : QuestDeclaration.MaxDeadlineHours)));
            pieces.Add(new HelpWords(unit));
        }
        return pieces;
    }

    // what to know about the moment: the date in the player's game, or who asks for the card
    private string? EventNote(JsonObject e, string kind)
    {
        const string Inn = " If the party is lodging or camping then, the stay ends that day and the card starts.";
        switch (kind)
        {
            case "feast":
                return FeastDay(CardPhrases.Str((e["on"] as JsonObject)?["feast"]) ?? "") is { } feast ? $"In the game, that is {EventWords.Day(feast)}." + Inn : null;
            case "easter":
                var days = CardPhrases.Int((e["on"] as JsonObject)?["easter"]) ?? 0;
                string In(int year) => $"{EventWords.Day(EventDay.AroundEaster.EasterOf(year) + days)} {CardPhrases.N(year)}";
                return $"The day moves each year with Easter: {In(1400)}, {In(1401)}, {In(1402)}." + Inn;
            case "asked":
                var asked = EventWords.Asked(_project.ModCardList, CardPhrases.Str(e["id"])).Select(a => $"card {CardPhrases.N(a.Card.Number)} asks for it, {a.In} later (page “{a.Page.Id}”)").ToList();
                return asked.Count > 0 ? char.ToUpperInvariant(asked[0][0]) + string.Join("; ", asked)[1..] + "." + Inn
                    : "No card asks for it yet: on the page where the time should start to run, choose Add an effect › Later › A card comes some days later.";
            case "deadline":
                return "It comes only if the quest is still under way when its time is up; the quest is lost then." + Inn;
            case "quest":
                return "It comes even if the quest has ended by then: to ask that it is still under way, add “Only if…”." + Inn;
            default:
                return Inn.TrimStart();
        }
    }

    /// <summary>
    /// The Try of the event named <paramref name="id"/>: the game on its day and at its hour, where it may start, with the card due. The mod
    /// is saved first, so the event is the one the game would read.
    /// </summary>
    internal void TryEvent(string id)
    {
        if (Tryer is not { } start || StoryWays.AllEvents(_project.Story).All(e => CardPhrases.Str(e.Event["id"]) != id))
        {
            _refused = "The game cannot be started from here.";
            Refresh();
            return;
        }
        _refused = Said(start(() =>
        {
            var entry = _project.Events().Events.First(e => e.Id == id);
            var there = _project.StartForEvent(id, TryStarts, _tryCity);
            return RecordsTry.QuestOf(WithTryChoices(RecordsTry.EventIn(_project, entry, there), there.Place, entry.Card), entry);
        }));
        Changed?.Invoke();
        Refresh();
    }

    // ---- "Another card comes some days later" ----

    // the mod's own new cards, as a list to choose the one that comes later from
    private List<HelpOption> LaterCards() =>
        [.. _project.ModCardList.Where(c => c.Number >= CardWords.FirstNewCard).Select(c => new HelpOption(CardPhrases.N(c.Number), $"“{c.Display(40)}” (card {CardPhrases.N(c.Number)})"))];

    /// <summary>
    /// Makes an event for card <paramref name="card"/> that waits to be asked for, and adds the effect that asks for it in a week to the page, or
    /// to its choice, in one step (the inline form, and the tests).
    /// </summary>
    internal string? AddLater(ModPage page, int? option, int card)
    {
        var used = _project.UsedBefore(UsedIds.Events);
        var id = StoryWays.FreeEventId(_project.Story, card, used);
        var refused = _project.Together($"Card {CardPhrases.N(card)} comes some days later",
            () => _project.EditStory(s => StoryWays.AddEvent(s, card, asked: true, used)),
            () =>
            {
                // the names the effect chooses from, the new event among them
                _names = _project.PhraseNames();
                return WriteEffects(page, option, CardPhrases.AddEffect(PartOf(page, option, "do"), "later", _names, id), "Effect added to ");
            });
        if (refused is null)
        {
            _declaring = null;
        }
        _refused = refused;
        Changed?.Invoke();
        Refresh();
        return refused;
    }

    // the inline form: which card comes later
    private Border LaterForm(ModPage page, int? option)
    {
        var cards = LaterCards();
        var list = new ComboBox { ItemsSource = cards.Select(c => c.Words).ToList(), PlaceholderText = "Choose a card…", MinWidth = 220 };
        ToolTip.SetTip(list, "The card that starts by itself once the time has passed: one of the mod's own new cards.");
        var make = WorkshopTheme.Outline(new TextBlock { Text = "Add it" });
        make.Click += (_, _) =>
        {
            if (list.SelectedIndex >= 0)
            {
                AddLater(page, option, int.Parse(cards[list.SelectedIndex].Value, System.Globalization.CultureInfo.InvariantCulture));
            }
        };
        Tips.Set(make, "Adds the effect: the card comes 7 days after this page or choice; change the time in the sentence. Where the party must be is on that card's settings, Where the player finds it.");
        var cancel = Small("Cancel", "Closes this without adding anything.", () =>
        {
            _declaring = null;
            Refresh();
        });
        return DeclareBox(Words("The card that comes later", 13), list, make, cancel);
    }
}
