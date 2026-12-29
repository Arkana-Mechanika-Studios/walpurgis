using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;

namespace Darklands.Persistence;

/// <summary>
/// The quest journal (<see cref="QuestJournal"/>) in the companion file beside a save (<c>DKSAVEn.MODS.JSON</c>), as its
/// <c>journal</c> object (docs/SAVES.md):
/// <code>
/// "journal": { "version": 1, "entries": [ { "kind": "robber-knight", "subject": { "tag": 3, "place": 211, "giver": 17, "owner": 10, "type": 5 },
///   "group": "tasks", "until": 12345678, "tellings": [ { "hour": 12340000, "at": 17, "card": "$Raubi00", "block": 1, "text": "…",
///   "language": "", "conditions": [true, false], "values": { "PlaceName": { "shown": "Erfurt", "parts": [ { "key": "loc:017.name", "text": "Erfurt" } ] } } } ] } ] }
/// </code>
/// A newer version than this program reads is ignored, with a note; an entry or a telling that cannot be read is left out.
/// <para>
/// What was heard on a mod's map has <c>"land": "my-mod:northland"</c>, and its places are named, not numbered (<see cref="MapPlaces"/>).
/// The entries about a map are in the companion file's part for that map (<see cref="MapSaves"/>), so that they wait there with it.
/// </para>
/// </summary>
/// <remarks>New code (no original): the 1992 game has no quest journal.</remarks>
public static class QuestJournalSaves
{
    /// <summary>The journal format this program writes and reads.</summary>
    public const int Version = 1;

    private static readonly Dictionary<QuestKind, string> KindWords = new()
    {
        [QuestKind.RobberKnight] = "robber-knight",
        [QuestKind.Errand] = "errand",
        [QuestKind.Dragon] = "dragon",
        [QuestKind.Mine] = "mine",
        [QuestKind.Sabbat] = "sabbat",
        [QuestKind.Politics] = "politics",
        [QuestKind.WildHunt] = "wild-hunt",
    };

    private static readonly Dictionary<QuestGroup, string> GroupWords = new()
    {
        [QuestGroup.Tasks] = "tasks",
        [QuestGroup.Rumours] = "rumours",
        [QuestGroup.RewardsWaiting] = "waiting",
        [QuestGroup.Done] = "done",
    };

    private static readonly Dictionary<QuestEnding, string> EndingWords = new()
    {
        [QuestEnding.TaskLapsed] = "task-lapsed",
        [QuestEnding.RewardLapsed] = "reward-lapsed",
        [QuestEnding.RumourLapsed] = "rumour-lapsed",
    };

    /// <summary>The <c>journal</c> object of a journal: all but what is about a mod's map.</summary>
    public static JsonObject ToJson(QuestJournal journal) => ToJson(journal, MapPlaces.None);

    /// <inheritdoc cref="ToJson(QuestJournal)"/>
    internal static JsonObject ToJson(QuestJournal journal, MapPlaces names)
    {
        ArgumentNullException.ThrowIfNull(journal);
        return new JsonObject
        {
            ["version"] = Version,
            ["entries"] = EntriesToJson(journal.Entries.Where(e => IsOfALand(e, null)), names),
        };
    }

    /// <summary>Whether an entry is about that land (null: the game's own). The Wild Hunt follows the party everywhere, and counts as the game's own.</summary>
    internal static bool IsOfALand(JournalEntry entry, string? map) => (entry.Kind == QuestKind.WildHunt ? null : entry.Subject.Land) == map;

    /// <summary>The entries one by one, as a list.</summary>
    internal static JsonArray EntriesToJson(IEnumerable<JournalEntry> entries, MapPlaces names) => new([.. entries.Select(e => (JsonNode)EntryToJson(e, names))]);

    // a place of the land a part belongs to: a number of the game's own, a name of a map's
    private static JsonNode PlaceToJson(string? land, int place, MapPlaces names) =>
        land is not null && names.IdOf(land, place) is { } id ? JsonValue.Create(id) : JsonValue.Create(land is null ? place : -1);

    // reads what PlaceToJson wrote; false: the map or its place is not there now
    private static bool PlaceFromJson(string? land, JsonNode? saved, MapPlaces names, out int place)
    {
        place = Int(saved) ?? -1;
        if (land is null || Word(saved) is not { } id)
        {
            return true;
        }
        place = names.NumberOf(land, id) ?? -1;
        return place >= 0;
    }

    private static JsonObject EntryToJson(JournalEntry entry, MapPlaces names)
    {
        var one = new JsonObject
        {
            ["kind"] = KindWords[entry.Kind],
            ["subject"] = SubjectToJson(entry.Subject, names),
            ["group"] = GroupWords[entry.Group],
        };
        if (EndingWords.TryGetValue(entry.Ending, out var ending))
        {
            one["ending"] = ending;
        }
        if (entry.Until >= 0)
        {
            one["until"] = entry.Until;
        }
        one["tellings"] = new JsonArray([.. entry.Tellings.Select(t => (JsonNode)TellingToJson(t, names))]);
        return one;
    }

    // only the numbers the subject has (a sabbat's day and year, a task's giver, owner and type)
    private static JsonObject SubjectToJson(QuestSubject s, MapPlaces names)
    {
        var subject = new JsonObject { ["tag"] = s.Tag, ["place"] = PlaceToJson(s.Land, s.Place, names) };
        void Add(string name, int value)
        {
            if (value != -1)
            {
                subject[name] = value;
            }
        }
        if (s.Land is null)
        {
            Add("giver", s.Giver);
        }
        else
        {
            subject["land"] = s.Land;
            if (s.Giver != -1)
            {
                subject["giver"] = PlaceToJson(s.Land, s.Giver, names);
            }
        }
        Add("owner", s.Owner);
        Add("type", s.Type);
        Add("day", s.Day);
        Add("year", s.Year);
        return subject;
    }

    private static JsonObject TellingToJson(QuestTelling t, MapPlaces names)
    {
        // (heard in a mod's new place, whose number another run may give to another: the file says on the road)
        var one = new JsonObject { ["hour"] = t.Hour, ["at"] = PlaceToJson(t.Land, t.At < Core.World.Location.GameCount ? t.At : -1, names) };
        if (t.Land is not null)
        {
            one["land"] = t.Land;
        }
        if (t.IsPlain)
        {
            one["item"] = t.PlainItem;
            one["place"] = PlaceToJson(t.Land, t.PlainPlace, names);
        }
        else
        {
            one["card"] = t.Card;
            one["block"] = t.Block;
            one["text"] = t.Text;
            one["language"] = t.Language;
            one["conditions"] = new JsonArray([.. t.Conditions.Select(c => (JsonNode)JsonValue.Create(c))]);
            var values = new JsonObject();
            foreach (var (name, value) in t.Values.OrderBy(v => v.Key, StringComparer.Ordinal))
            {
                values[name] = new JsonObject
                {
                    ["shown"] = value.Shown,
                    ["parts"] = new JsonArray([.. value.Parts.Select(PartToJson)]),
                };
            }
            one["values"] = values;
        }
        if (t.Recovered)
        {
            one["recovered"] = true;
        }
        MapPlaces.WriteKept(t, one);
        return one;
    }

    private static JsonNode PartToJson(TellingPart part) =>
        part.Key is null ? JsonValue.Create(part.Text) : new JsonObject { ["key"] = part.Key, ["text"] = part.Text };

    /// <summary>
    /// The journal of a companion file's <c>journal</c> object, or null when it is not one this program reads (a newer version: one
    /// line in <paramref name="notes"/>). An entry or telling that cannot be read is left out, with one line.
    /// </summary>
    public static QuestJournal? FromJson(JsonNode? node, List<string> notes) => FromJson(node, MapPlaces.None, notes);

    /// <inheritdoc cref="FromJson(JsonNode?, List{string})"/>
    internal static QuestJournal? FromJson(JsonNode? node, MapPlaces names, List<string> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        if (node is not JsonObject journal || Int(journal["version"]) is not { } version)
        {
            notes.Add("the quest journal in the companion file cannot be read; the game goes on without it");
            return null;
        }
        if (version > Version)
        {
            notes.Add("the quest journal was written by a newer version; the game goes on without it");
            return null;
        }
        var result = new QuestJournal();
        foreach (var item in journal["entries"] as JsonArray ?? [])
        {
            if (EntryFromJson(item, names, notes) is { } entry)
            {
                result.Entries.Add(entry);
            }
        }
        return result;
    }

    /// <summary>
    /// Adds the entries about a mod's map to the journal, each where it was heard in the order of time. One whose place is not there now
    /// goes to <paramref name="sleep"/>.
    /// </summary>
    internal static void AddEntries(GameState state, JsonArray saved, MapPlaces names, Action<JsonObject> sleep, List<string> notes)
    {
        foreach (var one in saved.OfType<JsonObject>())
        {
            var subject = one["subject"] as JsonObject;
            var land = Word(subject?["land"]);
            if (!PlaceFromJson(land, subject?["place"], names, out _) || !PlaceFromJson(land, subject?["giver"], names, out _))
            {
                sleep(one);
                continue;
            }
            if (EntryFromJson(one, names, notes) is not { } entry)
            {
                continue;
            }
            if (QuestJournals.Find(state) is not { } journal)
            {
                QuestJournals.Set(state, journal = new QuestJournal());
            }
            var after = journal.Entries.FindIndex(e => HeardFirst(e) > HeardFirst(entry));
            journal.Entries.Insert(after < 0 ? journal.Entries.Count : after, entry);
        }
    }

    private static int HeardFirst(JournalEntry entry) => entry.Tellings.Count > 0 ? entry.Tellings[0].Hour : int.MaxValue;

    private static JournalEntry? EntryFromJson(JsonNode? node, MapPlaces names, List<string> notes)
    {
        if (node is not JsonObject one || Word(one["kind"]) is not { } kindWord || !TryKey(KindWords, kindWord, out var kind)
            || one["subject"] is not JsonObject subject || Int(subject["tag"]) is not { } tag || (Int(subject["place"]) is null && Word(subject["place"]) is null))
        {
            notes.Add("a quest journal entry cannot be read; it is left out");
            return null;
        }
        int Opt(string name) => Int(subject[name]) ?? -1;
        var land = Word(subject["land"]);
        PlaceFromJson(land, subject["place"], names, out var place);
        PlaceFromJson(land, subject["giver"], names, out var giver);
        var entry = new JournalEntry(kind, new QuestSubject(tag, place, giver, Opt("owner"), Opt("type"), Opt("day"), Opt("year"), land));
        if (Word(one["group"]) is { } groupWord && TryKey(GroupWords, groupWord, out var group))
        {
            entry.Group = group;
        }
        if (Word(one["ending"]) is { } endingWord && TryKey(EndingWords, endingWord, out var ending))
        {
            entry.Ending = ending;
        }
        entry.Until = Int(one["until"]) ?? -1;
        foreach (var item in one["tellings"] as JsonArray ?? [])
        {
            if (TellingFromJson(item, names) is { } telling)
            {
                entry.Add(telling);
            }
            else
            {
                notes.Add($"a telling of the quest journal's {kindWord} entry cannot be read; it is left out");
            }
        }
        return entry;
    }

    private static QuestTelling? TellingFromJson(JsonNode? node, MapPlaces names)
    {
        if (node is not JsonObject one)
        {
            return null;
        }
        var land = Word(one["land"]);
        var (hasAt, hasPlace) = (PlaceFromJson(land, one["at"], names, out var at), PlaceFromJson(land, one["place"], names, out var place));
        var telling = TellingFromJson(one, land, at, place);
        if (telling is not null && !(hasAt && hasPlace))
        {
            // its place, or the whole map, is not there now: every save says again where it was
            var said = new JsonObject();
            foreach (var name in new[] { "at", "place" }.Where(one.ContainsKey))
            {
                said[name] = one[name]!.DeepClone();
            }
            MapPlaces.Keep(telling, said);
        }
        return telling;
    }

    private static QuestTelling? TellingFromJson(JsonObject one, string? land, int at, int place)
    {
        if (Int(one["hour"]) is not { } hour)
        {
            return null;
        }
        var recovered = one["recovered"]?.GetValueKind() == JsonValueKind.True;
        if (Word(one["card"]) is not { Length: > 0 } card)
        {
            return new QuestTelling { Hour = hour, At = at, Land = land, Recovered = recovered, PlainItem = Int(one["item"]) ?? -1, PlainPlace = place };
        }
        var values = new Dictionary<string, TellingValue>(StringComparer.Ordinal);
        foreach (var (name, value) in one["values"] as JsonObject ?? [])
        {
            if (value is JsonObject v && Word(v["shown"]) is { } shown)
            {
                var parts = (v["parts"] as JsonArray ?? []).Select(PartFromJson).OfType<TellingPart>().ToList();
                values[name] = new TellingValue(shown, parts);
            }
        }
        var text = Word(one["text"]) ?? "";
        return new QuestTelling
        {
            Hour = hour,
            At = at,
            Land = land,
            Card = card,
            Block = Int(one["block"]) ?? -1,
            Text = text.Length > QuestTelling.MaxText ? text[..QuestTelling.MaxText] : text,
            Language = Word(one["language"]) ?? "",
            Conditions = [.. (one["conditions"] as JsonArray ?? []).Select(c => c?.GetValueKind() == JsonValueKind.True)],
            Values = values,
            Recovered = recovered,
        };
    }

    private static TellingPart? PartFromJson(JsonNode? node) => node switch
    {
        JsonObject keyed when Word(keyed["key"]) is { } key => new TellingPart(Word(keyed["text"]) ?? "", key),
        JsonValue when Word(node) is { } text => new TellingPart(text),
        _ => null,
    };

    private static bool TryKey<T>(Dictionary<T, string> words, string word, out T key)
        where T : struct
    {
        foreach (var (k, w) in words)
        {
            if (w == word)
            {
                key = k;
                return true;
            }
        }
        key = default;
        return false;
    }

    private static string? Word(JsonNode? node) => node?.GetValueKind() == JsonValueKind.String ? (string?)node : null;

    private static int? Int(JsonNode? node) =>
        node?.GetValueKind() == JsonValueKind.Number && int.TryParse(node.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : null;
}
