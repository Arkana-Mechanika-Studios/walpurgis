using System.Text.Json;
using Darklands.Cards;
using Darklands.Core.Time;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>events</c> (docs/MODS.md "Events on a date").</content>
public sealed partial class ModFolder
{
    /// <summary>The mod's events on a date, in the order written.</summary>
    public IReadOnlyList<EventEntry> Events { get; private init; } = [];

    /// <summary>The most events on a date one mod may have.</summary>
    public const int MaxEvents = 64;

    private const string EventExample = "[{ \"id\": \"midsummer\", \"on\": { \"day\": 24, \"month\": 6 }, \"card\": 366 }]";

    private static readonly string[] EventKeys = ["id", "on", "after", "deadline", "card", "where", "within", "if", "//"];

    /// <summary>The keys that say when an event comes; one without any waits for a card's <c>later</c>.</summary>
    private static readonly string[] EventTriggers = ["on", "after", "deadline"];

    /// <summary>
    /// The ids of the mod's events that wait for a card to ask for them: read before the cards, whose <c>later</c> names them. What is
    /// wrong with an event is said by <see cref="ReadEvents"/>.
    /// </summary>
    private static HashSet<string> ReadAskedEvents(JsonElement root) =>
        root.TryGetProperty("events", out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object && !EventTriggers.Any(t => e.TryGetProperty(t, out _))).Select(e => Text(e, "id")).OfType<string>()]
            : [];

    /// <summary>
    /// The mod's <c>events</c>: a list of <c>{ "id": "midsummer", "on": { "day": 24, "month": 6 }, "card": 366, "where": "city",
    /// "within": { "days": 3 }, "if": ... }</c>, where <c>after</c> or <c>deadline</c> may stand for <c>on</c>, or none of them. A problem line
    /// for each one that cannot be used; a card of the road that saves as anything but the map is a warning, as an encounter's.
    /// </summary>
    private static List<EventEntry> ReadEvents(JsonElement root, string id, IReadOnlyList<DataCardDefinition> cards,
        IReadOnlyDictionary<string, QuestDeclaration> quests, CardReader values, List<string> problems, List<string> warnings)
    {
        var events = new List<EventEntry>();
        if (!root.TryGetProperty("events", out var list))
        {
            return events;
        }
        if (list.ValueKind != JsonValueKind.Array)
        {
            problems.Add($"{id}: \"events\" in {ManifestName} must be a list, e.g. {EventExample}");
            return events;
        }
        if (list.GetArrayLength() > MaxEvents)
        {
            problems.Add($"{id}: a mod has at most {MaxEvents} events");
        }
        var index = 0;
        foreach (var e in list.EnumerateArray().Take(MaxEvents))
        {
            var where = $"{id}: event #{++index}";
            if (e.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"{where} must be an object");
                continue;
            }
            if (Text(e, "id") is not { } name || !QuestDeclaration.IsEntryName(name))
            {
                problems.Add($"{where} needs an \"id\", the name a saved game remembers it by: a letter, then letters, digits, - and _, at most {QuestDeclaration.MaxNameLength}");
                continue;
            }
            where = $"{id}: event \"{name}\"";
            if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => !EventKeys.Contains(n)) is { } unknown)
            {
                problems.Add($"{where} knows id, on, after, deadline, card, where, within and if, not \"{unknown}\"");
                continue;
            }
            if (events.Any(other => other.Id == name))
            {
                problems.Add($"{where} is written twice; every event of a mod needs its own id");
                continue;
            }
            var before = values.Problems.Count;
            if (values.Event(e, name, id, where, quests, cards) is { } read)
            {
                events.Add(read);
                if (read.Where == EventGround.Road && cards.First(d => d.Number == read.Card) is { SavedCard: not CardDispatcher.OverlandMap } card)
                {
                    warnings.Add($"{where}: card {card.Number} saves as card {card.SavedCard}; a game saved in it and loaded without the mod wakes there, "
                        + $"away from the road: \"savesAs\": {CardDispatcher.OverlandMap} (the map) wakes it where the party stood");
                }
            }
            problems.AddRange(values.Problems.Skip(before));
        }
        return events;
    }

    private sealed partial class CardReader
    {
        /// <summary>The mod's events that wait for a card's <c>later</c>, by id.</summary>
        public IReadOnlySet<string> AskedEvents { get; init; } = new HashSet<string>();

        /// <summary>The events the cards read so far ask for with <c>later</c> (shared by the mod's cards).</summary>
        public ISet<string> EventsAskedFor { get; init; } = new HashSet<string>();

        /// <summary>One entry of <c>events</c>, its id and keys already checked; null with its problem in <see cref="Problems"/>.</summary>
        public EventEntry? Event(JsonElement e, string name, string id, string where, IReadOnlyDictionary<string, QuestDeclaration> known, IReadOnlyList<DataCardDefinition> cards)
        {
            if (EventTriggers.Count(t => e.TryGetProperty(t, out _)) > 1)
            {
                return Fail<EventEntry>($"{where} comes \"on\" a date, some days \"after\" a quest's start, or at a quest's \"deadline\": one of them");
            }
            EventTrigger? trigger = e.TryGetProperty("on", out var on) ? OnDate(on, $"{where}: \"on\"")
                : e.TryGetProperty("after", out var after) ? AfterQuest(after, $"{where}: \"after\"", known)
                : e.TryGetProperty("deadline", out var deadline) ? AtDeadline(deadline, $"{where}: \"deadline\"", known)
                : new EventTrigger.WhenAsked();
            if (trigger is null)
            {
                return null;
            }
            if (!e.TryGetProperty("card", out var c) || OwnCard(c, cards) is not { } card)
            {
                return Fail<EventEntry>($"{where} needs a \"card\": the number or the name of one of the mod's own cards");
            }
            var number = card.Number;
            if (number <= CardRegistry.LastOriginalCard)
            {
                return Fail<EventEntry>($"{where}: card {number} is a game card; an event starts one of the mod's new cards ({CardRegistry.LastOriginalCard + 1} and up)");
            }
            EventGround? ground = !e.TryGetProperty("where", out _) ? EventGround.Anywhere : Text(e, "where") switch
            {
                "anywhere" => EventGround.Anywhere,
                "road" => EventGround.Road,
                "city" => EventGround.City,
                "village" => EventGround.Village,
                _ => null,
            };
            if (ground is null)
            {
                return Fail<EventEntry>($"{where}: \"where\" is \"anywhere\", \"road\" (the travel map), \"city\" or \"village\"");
            }
            // a yearly event missed still comes for a week; the others wait however long
            int? within = trigger is EventTrigger.OnDay { Year: null } ? EventEntry.YearlyWithinDays * GameDate.HoursPerDay : null;
            if (e.TryGetProperty("within", out var w) && (within = ReadDeadline(w, $"{where}: \"within\"")) is null)
            {
                return null;
            }
            CardCondition? condition = null;
            if (e.TryGetProperty("if", out var asked) && (condition = ReadCondition(asked, $"{where}, \"if\"")) is null)
            {
                return null;
            }
            return new EventEntry(id, name, number, trigger, ground.Value, within, condition);
        }

        // { "day": 24, "month": 6 }, { "feast": "saint:22" } or { "easter": -2 }, each with "hour" and "year" if wanted
        private EventTrigger.OnDay? OnDate(JsonElement on, string where)
        {
            if (DayOfTheYear(on, ["hour", "year"], where, "with an \"hour\" (0 to 23) and a \"year\" if wanted") is not { } day)
            {
                return null;
            }
            var hour = EventEntry.DefaultHour;
            if (on.TryGetProperty("hour", out var h) && (!WholeNumber(h, out hour) || hour is < 0 or > 23))
            {
                return Fail<EventTrigger.OnDay>($"{where}: \"hour\" is a whole number from 0 to 23");
            }
            return TheYear(on, where, "the event comes", out var year) ? new EventTrigger.OnDay(day, year, hour) : null;
        }

        /// <summary>The <c>year</c> of a day, null when it has none; false with the problem said when it is no year of the game.</summary>
        /// <param name="comes">What there is in that year: "the event comes".</param>
        private bool TheYear(JsonElement on, string where, string comes, out int? year)
        {
            year = null;
            if (!on.TryGetProperty("year", out var y))
            {
                return true;
            }
            if (!WholeNumber(y, out var once) || once is < 1400 or > 1600)
            {
                Fail<EventDay>($"{where}: \"year\" is the one year {comes} in, from 1400 to 1600; without it, it comes every year");
                return false;
            }
            year = once;
            return true;
        }

        /// <summary>
        /// A day of the year: <c>{ "day": 24, "month": 6 }</c>, <c>{ "feast": "saint:22" }</c> or <c>{ "easter": -2 }</c>, which may stand with the keys
        /// <paramref name="others"/> (<paramref name="with"/> says so in words).
        /// </summary>
        private EventDay? DayOfTheYear(JsonElement on, string[] others, string where, string with)
        {
            var keys = on.ValueKind == JsonValueKind.Object ? on.EnumerateObject().Select(p => p.Name).ToList() : [];
            var kinds = keys.Where(k => !others.Contains(k)).Order(StringComparer.Ordinal).ToList();
            switch (kinds)
            {
                case ["day", "month"]:
                    if (!WholeNumber(on.GetProperty("month"), out var month) || month is < 1 or > 12
                        || !WholeNumber(on.GetProperty("day"), out var n) || n < 1 || n > GameDate.DaysInMonth(month - 1))
                    {
                        return Fail<EventDay>($"{where}: \"month\" is 1 (January) to 12 (December) and \"day\" a day of that month; the game's February always has 28");
                    }
                    return new EventDay.Fixed(n, month);
                case ["feast"]:
                    if (ReadId(on.GetProperty("feast"), "saint", SaintCount, $"{where}: \"feast\"") is not { } saint)
                    {
                        return null;
                    }
                    return new EventDay.Feast(saint);
                case ["easter"]:
                    if (!WholeNumber(on.GetProperty("easter"), out var days) || Math.Abs(days) > EventDay.AroundEaster.Most)
                    {
                        return Fail<EventDay>($"{where}: \"easter\" is the days after Easter Sunday, from -{EventDay.AroundEaster.Most} to {EventDay.AroundEaster.Most} (0: Easter Sunday, -2: Good Friday)");
                    }
                    return new EventDay.AroundEaster(days);
                default:
                    return Fail<EventDay>($"{where} is {{ \"day\": 24, \"month\": 6 }}, {{ \"feast\": \"saint:22\" }} or {{ \"easter\": -2 }}, {with}");
            }
        }

        // { "quest": "delivery", "days": 5 }
        private EventTrigger? AfterQuest(JsonElement after, string where, IReadOnlyDictionary<string, QuestDeclaration> known)
        {
            if (after.ValueKind != JsonValueKind.Object || after.EnumerateObject().Count() != 2 || Text(after, "quest") is not { } quest
                || !after.TryGetProperty("days", out var d) || !WholeNumber(d, out var days) || days is < 1 or > EventEntry.MaxDays)
            {
                return Fail<EventTrigger>($"{where} is {{ \"quest\": \"delivery\", \"days\": 5 }}: 1 to {EventEntry.MaxDays} days after that quest was started");
            }
            return known.ContainsKey(quest) ? new EventTrigger.AfterQuest(quest, days * GameDate.HoursPerDay)
                : Fail<EventTrigger>($"{where} names the quest \"{quest}\", which is not in the mod's \"quests\"");
        }

        private EventTrigger? AtDeadline(JsonElement deadline, string where, IReadOnlyDictionary<string, QuestDeclaration> known) =>
            deadline.ValueKind == JsonValueKind.String && known.ContainsKey(deadline.GetString()!) ? new EventTrigger.Deadline(deadline.GetString()!)
                : Fail<EventTrigger>($"{where} must name a quest the mod declares in its \"quests\"");

        /// <summary><c>later</c> (with <c>in</c>) or <c>cancelLater</c>: an event of the mod that waits to be asked for.</summary>
        private CardAction? ReadLaterAction(JsonElement effects, JsonElement value, string key, string where, string at)
        {
            var name = value.ValueKind == JsonValueKind.String ? value.GetString()! : null;
            if (name is null || !AskedEvents.Contains(name))
            {
                return Fail<CardAction>(AskedEvents.Count == 0
                    ? $"{at} names one of the mod's \"events\" that has no \"on\", \"after\" or \"deadline\", and this mod has none"
                    : $"{at} must name one of the mod's \"events\" that has no \"on\", \"after\" or \"deadline\" ({string.Join(", ", AskedEvents)})");
            }
            if (key == "cancelLater")
            {
                return new CardAction.CancelLater(mod, name);
            }
            if (!effects.TryGetProperty("in", out var time))
            {
                return Fail<CardAction>($"{where}: \"later\" needs \"in\", how long until the event comes: {{ \"days\": 5 }} or {{ \"hours\": 12 }}");
            }
            EventsAskedFor.Add(name);
            return ReadDeadline(time, $"{where}: \"in\"") is { } hours ? new CardAction.Later(mod, name, hours) : null;
        }
    }
}
