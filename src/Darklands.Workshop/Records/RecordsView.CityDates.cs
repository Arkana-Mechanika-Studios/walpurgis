using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Darklands.Core.Time;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <content>
/// The row "By the calendar" of a city state's form (docs/MODS.md "City states", <c>dates</c> and <c>in</c>): the places as chips, picked as
/// everywhere else, and each span of days as a sentence with a calendar, "From the day 1 May until the day 24 September, every year".
/// </content>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    // the row: without days a button that asks for the first place; with days the places and the spans
    private Grid CalendarRow(RecordsProject project, CityStateName state, JsonObject json, Action<Func<JsonObject, StoryEdit>> edit, TextBlock why)
    {
        var names = project.PhraseNames();
        var spans = StoryWays.CitySpans(json);
        if (spans.Count == 0)
        {
            return FormRow("By the calendar",
                FormLine(StatePlacePick(project, names, [], "+ Let it come by itself in…", why, (s, place) => StoryWays.StartCityDates(s, state.Id, place))),
                Words("The state can come and go on days of the year, without a card, wherever the party is then: a fair every summer, a siege in 1410.", 12.5,
                    WorkshopTheme.Helper));
        }
        var saints = new SaintsYear(names.Saints, project.Layered);
        var lines = new List<Control> { PlacesLine(project, names, state.Id, json, edit, why) };
        lines.AddRange(spans.Select((span, i) => SpanLine(names, saints, state.Id, span, i, edit)));
        var more = WorkshopTheme.Outline(new TextBlock { Text = "+ More days…", FontSize = 13 });
        more.Click += (_, _) => edit(s => StoryWays.AddCitySpan(s, state.Id));
        lines.Add(FormLine(Tips.Set(more, "Adds a second time of the year, at the same places.")));
        lines.Add(Words("A card can still begin the state on other days, or end it before its time: it then comes back with the next of these days.", 12.5, WorkshopTheme.Helper));
        return FormRow("By the calendar", [.. lines]);
    }

    // "In [Ulm ✕] [Ashham, The Northland ✕] [+ Another place…]"; the last place has no ✕
    private WrapPanel PlacesLine(RecordsProject project, PhraseNames names, string id, JsonObject json, Action<Func<JsonObject, StoryEdit>> edit, TextBlock why)
    {
        var places = StoryWays.CityStatePlaces(json);
        var parts = new List<Control> { FormWords("In") };
        foreach (var place in places)
        {
            var said = names.Maps.Count > 0 ? PlaceChoice.Said(new PhraseSpot("in", names.StatePlaces, names.Maps, place))
                : names.StatePlaces.FirstOrDefault(p => p.Value == place)?.Words ?? place;
            var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            words.Children.Add(new TextBlock { Text = said, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
            if (places.Count > 1)
            {
                words.Children.Add(TakeOut($"Takes {said} out: the state no longer comes there by itself.", () => edit(s => StoryWays.RemoveCityStatePlace(s, id, place))));
            }
            parts.Add(new Border
            {
                Child = words, Tag = "state-place", BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, places.Count > 1 ? 1 : 4, places.Count > 1 ? 2 : 8, places.Count > 1 ? 1 : 4),
            });
        }
        parts.Add(StatePlacePick(project, names, places, "+ Another place…", why, (s, place) => StoryWays.AddCityStatePlace(s, id, place)));
        return FormLine([.. parts]);
    }

    // the list of places the state is not on at yet: every land's, with their maps, in a mod that has a map of its own
    private Button StatePlacePick(RecordsProject project, PhraseNames names, IReadOnlyList<string> taken, string prompt, TextBlock why,
        Func<JsonObject, string, StoryEdit> use)
    {
        void Picked(string value) => Dispatcher.UIThread.Post(() => Change(project.WithCode(value, place => project.EditStory(s => use(s, place))), why));
        Button pick = names.Maps.Count > 0
            ? new PlaceChoice(new PhraseSpot("in", names.StatePlaces, names.Maps, "") { Prompt = prompt, Needed = false }, QuestLands(project), Picked)
            : new SearchPick([.. names.StatePlaces.Where(p => !taken.Contains(p.Value))], "", prompt, Picked, optional: true);
        pick.Tag = "state-place-pick";
        return pick;
    }

    // "From [the day ▾] [1 May ▾] [until ▾] [the day ▾] [24 September ▾], [every year ▾] ✕" and what it comes to
    private StackPanel SpanLine(PhraseNames names, SaintsYear saints, string id, JsonObject span, int index, Action<Func<JsonObject, StoryEdit>> edit)
    {
        // (the year it is over in, where it lasts longer than until the first such day)
        var later = CitySpanDays.LaterEnd(span, saints);
        void Day(string key, JsonObject day) => edit(s => StoryWays.SetCitySpanDay(s, id, index, key, day, later));
        var (from, until, year) = (span["from"] as JsonObject ?? [], span["until"] as JsonObject, StoryWays.CitySpanYear(span));
        // the days as the game reckons them, in its first year when they come every year
        var (first, lasts) = CitySpanDays.In(span, year ?? 1400, saints);
        var parts = new List<Control> { FormWords("From") };
        parts.AddRange(DayParts(names, saints, from, until, first, day => Day("from", day)));
        // until a day, or for so many days: the one gone over to says the same days as far as it can
        // the day it is over, of whatever year that is
        int? over = first is { } day1 && lasts is > 0 and var length ? (day1 + length - 1) % GameDate.DaysPerYear + 1 : null;
        var kinds = new List<(string, string)> { ("until", "until"), ("days", "for") };
        if (over is null || lasts > CityStateSpan.MaxDays)
        {
            // the same days cannot be said the other way while one of them is not known, nor can more than a year: nothing is offered that
            // would write an invented number
            kinds.RemoveAll(k => k.Item1 == (until is null ? "until" : "days"));
        }
        parts.Add(FormChoice(kinds, until is null ? "days" : "until", kind =>
        {
            if (kind == "days")
            {
                edit(s => StoryWays.SetCitySpanDays(s, id, index, lasts!.Value));
            }
            else
            {
                Day("until", DayJson(over!.Value));
            }
        }, "Whether the days end on a day of the year, or after a number of days."));
        if (until is null)
        {
            parts.Add(FormNumber(lasts ?? 1, (1, CityStateSpan.MaxDays), n => edit(s => StoryWays.SetCitySpanDays(s, id, index, n))));
            parts.Add(FormWords(lasts == 1 ? "day" : "days"));
        }
        else
        {
            parts.AddRange(DayParts(names, saints, until, from, over, day => Day("until", day)));
        }
        // "every year", "only once, in [1401]" or "only once, from [1401] to [1404]"
        parts.Add(FormChoice([("0", "every year"), ("1", "only once")], year is null ? "0" : "1",
            once => edit(s => StoryWays.SetCitySpanYear(s, id, index, once == "0" ? null : 1401)), "Whether these days come back every year. The game begins in 1400."));
        if (year is { } only)
        {
            var least = CitySpanDays.FirstEnd(span, only, saints);
            // what is wrong is shown as it is written. (days of the last year that go over New Year end in one that cannot be written)
            var ends = CitySpanDays.Wrong(span, saints) is not null ? CardPhrases.Int(until?["year"]) : least is > LastYear ? null : later ?? least;
            parts.Add(FormWords(ends is null ? "in" : "from"));
            // the number of years stays, as far as the last one goes
            int? Moved(int first) => later is { } end && Math.Min(end + first - only, LastYear) is var moved && moved > (CitySpanDays.FirstEnd(span, first, saints) ?? first)
                ? moved : null;
            parts.Add(FormNumber(only, (FirstYear, LastYear), n => edit(s => StoryWays.SetCitySpanYear(s, id, index, n, Moved(n)))));
            if (ends is { } last)
            {
                parts.Add(FormWords("to"));
                parts.Add(FormNumber(last, (least ?? only, LastYear), n => edit(s => StoryWays.SetCitySpanYear(s, id, index, only, n == least ? null : n))));
            }
        }
        parts.Add(TakeOut("Takes these days out. Ctrl+Z brings them back.", () => edit(s => StoryWays.RemoveCitySpan(s, id, index))));
        return new StackPanel
        {
            Spacing = 1, Margin = new Thickness(0, 0, 0, 5), Tag = "state-days",
            Children = { FormLine([.. parts]), Words(SpanInWords(span, first, lasts, year, CitySpanDays.Wrong(span, saints)), 12.5, WorkshopTheme.Helper) },
        };
    }

    // the years a span of days may be given
    private const int FirstYear = 1400, LastYear = 1600;

    // what the days come to: the last one, since the day "until" is no longer part of them
    private static string SpanInWords(JsonObject span, int? first, int? known, int? year, string? wrong)
    {
        if (span["from"] is not JsonObject || span["until"] is not JsonObject && CardPhrases.Int(span["days"]) is null)
        {
            // (written by hand: the form makes none like it)
            return $"The {(span["from"] is JsonObject ? "last" : "first")} day is not written, so the game does not play the mod: choose when these days "
                + $"{(span["from"] is JsonObject ? "end" : "begin")}.";
        }
        if (wrong is not null)
        {
            return $"This {wrong}.";
        }
        if (first is not { } start || known is not { } lasts)
        {
            return "Which days these are is not known here: the saint is neither the game's nor one of this mod's.";
        }
        // (longer than a year, the years are said too: the days alone would be read as the few between them)
        var overAYear = lasts > GameDate.DaysPerYear;
        string OfDay(int day) => EventWords.Day((day - 1) % GameDate.DaysPerYear + 1)
            + (overAYear && year is { } begins ? $" {Num(begins + (day - 1) / GameDate.DaysPerYear)}" : "");
        var days = lasts == 1 ? $"One day alone, {OfDay(start)}" : $"{Num(lasts)} days, {OfDay(start)} to {OfDay(start + lasts - 1)}";
        // the days around Easter differ from year to year
        return !overAYear && (StoryWays.DayKind(span["from"] as JsonObject) == "easter" || StoryWays.DayKind(span["until"] as JsonObject) == "easter")
            ? $"The days move with Easter. In {Num(year ?? 1400)}: {char.ToLowerInvariant(days[0])}{days[1..]}, the last one included."
            : days + (lasts == 1 ? "." : ", the last one included.");
    }

    // a day in three ways: [the day ▾] and its calendar, [the day of a saint ▾] and the saints, [around Easter ▾] and the feasts by name.
    // "falls" is the day of the year it is in the year the form speaks of, which another way begins with; null: not known
    private static IEnumerable<Control> DayParts(PhraseNames names, SaintsYear saints, JsonObject day, JsonObject? other, int? falls, Action<JsonObject> set)
    {
        var kind = StoryWays.DayKind(day);
        var now = falls ?? 1;
        yield return FormChoice(StoryWays.DayKinds, kind, chosen =>
        {
            switch (chosen)
            {
                case "feast" when saints.NextFrom(now) is { } saint:
                    set(new JsonObject { ["feast"] = saint });
                    break;
                case "easter":
                    // not on the very day the span's other end is
                    set(new JsonObject { ["easter"] = CardPhrases.Int(other?["easter"]) is 0 ? 1 : 0 });
                    break;
                default:
                    set(DayJson(now));
                    break;
            }
        }, "A day of a month, the day a saint is remembered on, or a day that moves with Easter.");
        if (kind == "feast")
        {
            yield return new SearchPick(names.Saints, CardPhrases.Str(day["feast"]) ?? "", "Choose a saint…",
                saint => Dispatcher.UIThread.Post(() => set(new JsonObject { ["feast"] = saint })));
        }
        else if (kind == "easter")
        {
            var days = CardPhrases.Int(day["easter"]) ?? 0;
            void Easter(int from) => set(new JsonObject { ["easter"] = from });
            var named = EventWords.AroundEaster.Any(d => d.Days == days);
            yield return FormChoice([.. EventWords.AroundEaster.Select(d => (Num(d.Days), d.Words)), (named ? "10" : Num(days), "another day …")], Num(days),
                key => Easter(int.Parse(key, System.Globalization.CultureInfo.InvariantCulture)), "The days around Easter that have a name.");
            if (!named)
            {
                // (the box takes whole numbers from 0 up: before or after is chosen beside it)
                yield return FormNumber(Math.Abs(days), (0, EventDay.AroundEaster.Most), n => Easter(days < 0 ? -n : n));
                yield return FormChoice([("before", "days before Easter"), ("after", "days after Easter")], days < 0 ? "before" : "after",
                    way => Easter(way == "before" ? -Math.Abs(days) : Math.Abs(days)), "Before Easter Sunday or after it.");
            }
        }
        else
        {
            yield return CalendarButton(day, saints, set);
        }
    }

    // [1 May ▾]: opens the calendar to click the day on
    private static Button CalendarButton(JsonObject day, SaintsYear saints, Action<JsonObject> set)
    {
        var (n, month) = (CardPhrases.Int(day["day"]) ?? 1, CardPhrases.Int(day["month"]) ?? 1);
        var button = WorkshopTheme.Outline(new TextBlock { Text = $"{Num(n)} {EventWords.Month(month)}", FontSize = 13 });
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        flyout.Content = new DayCalendar(n, month, null, saints.Names, (d, m) =>
        {
            flyout.Hide();
            Dispatcher.UIThread.Post(() => set(new JsonObject { ["day"] = d, ["month"] = m }));
        }, _ => { });
        button.Flyout = flyout;
        button.Tag = "state-day";
        return Tips.Set(button, "Opens the calendar: click the day.");
    }

    // a small ✕ with words for who cannot see it
    private static Button TakeOut(string tip, Action click)
    {
        var button = WorkshopTheme.Ghost(new TextBlock { Text = "✕", FontSize = 12 });
        button.Padding = new Thickness(5, 2);
        AutomationProperties.SetName(button, tip);
        button.Click += (_, _) => click();
        return Tips.Set(button, tip);
    }

    // a day of the year (1: 1 January) as mod.json writes it
    private static JsonObject DayJson(int dayOfYear)
    {
        var (day, month) = EventWords.DayAndMonth(dayOfYear);
        return new JsonObject { ["day"] = day, ["month"] = month };
    }
}
