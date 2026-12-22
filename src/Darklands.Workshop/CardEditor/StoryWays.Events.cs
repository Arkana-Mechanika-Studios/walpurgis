using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <content>The edits of mod.json's <c>events</c>: the cards that start by themselves on a date (docs/MODS.md "Events on a date").</content>
internal static partial class StoryWays
{
    /// <summary>The kinds of moment an event may wait for, as the form's first list names them.</summary>
    public static readonly IReadOnlyList<(string Kind, string Words)> EventKinds =
    [
        ("day", "on a day of the year"),
        ("feast", "on a saint's day"),
        ("easter", "around Easter"),
        ("quest", "some days after a quest is started"),
        ("deadline", "when the deadline of a quest passes"),
        ("asked", "when another card asks for it"),
    ];

    /// <summary>The events on a date that start card <paramref name="card"/>, each with its place in the list.</summary>
    public static IReadOnlyList<(int Index, JsonObject Event)> Events(JsonObject story, int card) => Of(story, "events", card);

    /// <summary>Every event on a date of the mod, each with its place in the list.</summary>
    public static IReadOnlyList<(int Index, JsonObject Event)> AllEvents(JsonObject story) =>
        [.. (story["events"] as JsonArray ?? []).Select((e, i) => (Index: i, Event: e as JsonObject)).Where(p => p.Event is not null).Select(p => (p.Index, p.Event!))];

    /// <summary>What event <paramref name="e"/> waits for: one of <see cref="EventKinds"/>.</summary>
    public static string EventKind(JsonObject e) =>
        e.ContainsKey("after") ? "quest" : e.ContainsKey("deadline") ? "deadline" : e["on"] is not JsonObject on ? "asked" : on.ContainsKey("feast") ? "feast" : on.ContainsKey("easter") ? "easter" : "day";

    /// <summary>
    /// An event added that starts card <paramref name="card"/>: on Midsummer Day, 24 June, wherever the party is; or, with
    /// <paramref name="asked"/>, when a card asks for it. The editor gives it its id (<c>card366</c>, <c>card366-2</c>), which a saved game
    /// remembers it by; none of <paramref name="used"/>, those of events taken out.
    /// </summary>
    public static StoryEdit AddEvent(JsonObject story, int card, bool asked = false, IEnumerable<string>? used = null)
    {
        if (card < CardWords.FirstNewCard)
        {
            return StoryEdit.No("Only a new card of the mod (366 and up) can start by itself.");
        }
        if (AllEvents(story).Count >= ModFolder.MaxEvents)
        {
            return StoryEdit.No($"A mod has at most {N(ModFolder.MaxEvents)} events on a date.");
        }
        var made = new JsonObject { ["id"] = FreeEventId(story, card, used) };
        if (!asked)
        {
            made["on"] = new JsonObject { ["day"] = 24, ["month"] = 6 };
        }
        made["card"] = card;
        return Changed(story, asked ? $"Card {N(card)} comes some days later" : $"Card {N(card)} on a date", s => List(s, "events").Add(made));
    }

    /// <summary>The id the next event of card <paramref name="card"/> takes: none that an event has, or had before it was taken out (<paramref name="used"/>).</summary>
    public static string FreeEventId(JsonObject story, int card, IEnumerable<string>? used = null) => FreeId(card, AllEvents(story).Select(e => CardPhrases.Str(e.Event["id"])), used);

    // "card366", "card366-2", …: the first that is not taken
    private static string FreeId(int card, IEnumerable<string?> now, IEnumerable<string>? used)
    {
        var taken = now.Concat(used ?? []).ToHashSet(StringComparer.Ordinal);
        var id = "card" + N(card);
        for (var n = 2; taken.Contains(id); n++)
        {
            id = $"card{N(card)}-{N(n)}";
        }
        return id;
    }

    /// <summary>
    /// One field of event <paramref name="index"/> set. <c>~kind</c>: what it waits for (<see cref="EventKinds"/>); <c>~day</c>: a day and a
    /// month (1 to 12) picked on the calendar; <c>feast</c>: a saint; <c>easter</c>: the days after Easter Sunday; <c>hour</c>; <c>year</c> (0:
    /// every year); <c>quest</c> and <c>days</c> after its start; <c>where</c>; <c>~within</c> (days, hours, or "" for the game's own) and
    /// <c>~withinNumber</c>. What is the game's default is left out of the file.
    /// </summary>
    public static StoryEdit SetEvent(JsonObject story, int index, string field, JsonNode? value)
    {
        if ((story["events"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject now)
        {
            return StoryEdit.No("There is no such event.");
        }
        var word = CardPhrases.Str(value);
        var number = CardPhrases.Int(value);
        var firstQuest = (story["quests"] as JsonObject)?.Select(q => q.Key).FirstOrDefault();
        switch (field)
        {
            case "~kind" when EventKinds.All(k => k.Kind != word):
                return StoryEdit.No("An event waits for a day, a quest, or a card that asks for it.");
            case "~kind" when word is "quest" or "deadline" && firstQuest is null:
                return StoryEdit.No("The mod declares no quest yet: make one first (Story › Quests and state).");
            case "~day" when value is not JsonArray { Count: 2 }:
                return StoryEdit.No("Pick a day on the calendar.");
            case "easter" when number is not (>= -EventDay.AroundEaster.Most and <= EventDay.AroundEaster.Most):
                return StoryEdit.No($"At most {N(EventDay.AroundEaster.Most)} days before or after Easter.");
            case "hour" when number is not (>= 0 and <= 23):
                return StoryEdit.No("An hour is 0 (midnight) to 23.");
            case "year" when number is not (0 or (>= 1400 and <= 1600)):
                return StoryEdit.No("A year is 1400 to 1600.");
            case "days" when number is not (>= 1 and <= EventEntry.MaxDays):
                return StoryEdit.No($"1 to {N(EventEntry.MaxDays)} days after the quest is started.");
            case "where" when word is not ("anywhere" or "road" or "city" or "village"):
                return StoryEdit.No("An event starts anywhere, on the travel map, in a city or in a village.");
            case "~withinNumber" when number is not >= 1:
                return StoryEdit.No("A whole number from 1.");
        }
        return Changed(story, field switch
        {
            "where" => "Where a dated card starts",
            "~within" or "~withinNumber" => "How long a dated card still comes",
            "~kind" => "What a dated card waits for",
            _ => "Date of a card",
        }, s =>
        {
            var e = (JsonObject)((JsonArray)s["events"]!)[index]!;
            switch (field)
            {
                case "~kind":
                    SetKind(e, EventKind(now), word!, firstQuest);
                    break;
                case "~day":
                    var on = On(e);
                    (on["day"], on["month"]) = (value![0]!.DeepClone(), value[1]!.DeepClone());
                    break;
                case "feast" or "easter":
                    On(e)[field] = value!.DeepClone();
                    break;
                case "hour":
                    Put(On(e), field, value, number == EventEntry.DefaultHour);
                    break;
                case "year":
                    Put(On(e), field, value, number == 0);
                    break;
                case "quest" when e.ContainsKey("deadline"):
                    e["deadline"] = word;
                    break;
                case "quest" or "days":
                    ((JsonObject)e["after"]!)[field] = value!.DeepClone();
                    break;
                case "where":
                    Put(e, field, value, word == "anywhere");
                    break;
                case "~within":
                    Put(e, "within", new JsonObject { [word is { Length: > 0 } ? word : "days"] = word == "hours" ? 12 : 3 }, string.IsNullOrEmpty(word));
                    break;
                case "~withinNumber":
                    e["within"] = new JsonObject { [(e["within"] as JsonObject)?.ContainsKey("hours") == true ? "hours" : "days"] = number };
                    break;
            }
        });

        static JsonObject On(JsonObject e) => e["on"] as JsonObject ?? (JsonObject)(e["on"] = new JsonObject());
    }

    /// <summary>Event <paramref name="index"/> taken out.</summary>
    public static StoryEdit RemoveEvent(JsonObject story, int index) =>
        (story["events"] as JsonArray)?.ElementAtOrDefault(index) is JsonObject
            ? Changed(story, "Date of a card taken out", s => ((JsonArray)s["events"]!).RemoveAt(index))
            : StoryEdit.No("There is no such event.");

    /// <summary>The card that starts when quest <paramref name="quest"/>'s deadline passes, or null: none does.</summary>
    public static int? DeadlineCard(JsonObject story, string quest) =>
        AllEvents(story).Where(e => CardPhrases.Str(e.Event["deadline"]) == quest).Select(e => CardPhrases.Int(e.Event["card"])).FirstOrDefault();

    /// <summary>Card <paramref name="card"/> starts when quest <paramref name="quest"/>'s deadline passes (null: none does any more).</summary>
    public static StoryEdit SetDeadlineCard(JsonObject story, string quest, int? card, IEnumerable<string>? used = null)
    {
        if (card is < CardWords.FirstNewCard)
        {
            return StoryEdit.No("Only a new card of the mod (366 and up) can start by itself.");
        }
        return Changed(story, $"What the deadline of quest “{quest}” brings", s =>
        {
            var events = List(s, "events");
            var held = events.OfType<JsonObject>().Where(e => CardPhrases.Str(e["deadline"]) == quest).ToList();
            if (card is not { } starts)
            {
                held.ForEach(e => events.Remove(e));
            }
            else if (held.Count > 0)
            {
                held[0]["card"] = starts;
            }
            else
            {
                events.Add(new JsonObject { ["id"] = FreeEventId(story, starts, used), ["deadline"] = quest, ["card"] = starts });
            }
        });
    }

    // the event made to wait for something else: the hour and the year are kept from one kind of day to another
    private static void SetKind(JsonObject e, string from, string to, string? firstQuest)
    {
        if (from == to)
        {
            return;
        }
        var quest = CardPhrases.Str(e["deadline"]) ?? CardPhrases.Str((e["after"] as JsonObject)?["quest"]) ?? firstQuest;
        var on = e["on"] as JsonObject;
        e.Remove("on");
        e.Remove("after");
        e.Remove("deadline");
        switch (to)
        {
            case "quest":
                e["after"] = new JsonObject { ["quest"] = quest, ["days"] = 7 };
                break;
            case "deadline":
                e["deadline"] = quest;
                break;
            case "day" or "feast" or "easter":
                // no saint is chosen for the modder: the list says "Choose a saint…" until one is
                var day = to switch
                {
                    "day" => new JsonObject { ["day"] = 24, ["month"] = 6 },
                    "feast" => new JsonObject { ["feast"] = "" },
                    _ => new JsonObject { ["easter"] = 0 },
                };
                foreach (var kept in new[] { "hour", "year" }.Where(k => on?.ContainsKey(k) == true))
                {
                    day[kept] = on![kept]!.DeepClone();
                }
                e["on"] = day;
                break;
        }
    }

    // a field written, or left out when it is what the game takes without it
    private static void Put(JsonObject o, string field, JsonNode? value, bool isDefault)
    {
        if (isDefault)
        {
            o.Remove(field);
        }
        else
        {
            o[field] = value!.DeepClone();
        }
    }
}
