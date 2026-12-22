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

    /// <summary>The <c>journal</c> object of a journal.</summary>
    public static JsonObject ToJson(QuestJournal journal)
    {
        ArgumentNullException.ThrowIfNull(journal);
        return new JsonObject
        {
            ["version"] = Version,
            ["entries"] = new JsonArray([.. journal.Entries.Select(e => (JsonNode)EntryToJson(e))]),
        };
    }

    private static JsonObject EntryToJson(JournalEntry entry)
    {
        var one = new JsonObject
        {
            ["kind"] = KindWords[entry.Kind],
            ["subject"] = SubjectToJson(entry.Subject),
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
        one["tellings"] = new JsonArray([.. entry.Tellings.Select(t => (JsonNode)TellingToJson(t))]);
        return one;
    }

    // only the numbers the subject has (a sabbat's day and year, a task's giver, owner and type)
    private static JsonObject SubjectToJson(QuestSubject s)
    {
        var subject = new JsonObject { ["tag"] = s.Tag, ["place"] = s.Place };
        void Add(string name, int value)
        {
            if (value != -1)
            {
                subject[name] = value;
            }
        }
        Add("giver", s.Giver);
        Add("owner", s.Owner);
        Add("type", s.Type);
        Add("day", s.Day);
        Add("year", s.Year);
        return subject;
    }

    private static JsonObject TellingToJson(QuestTelling t)
    {
        // (heard in a mod's new place, whose number another run may give to another: the file says on the road)
        var one = new JsonObject { ["hour"] = t.Hour, ["at"] = t.At < Core.World.Location.GameCount ? t.At : -1 };
        if (t.IsPlain)
        {
            one["item"] = t.PlainItem;
            one["place"] = t.PlainPlace;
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
        return one;
    }

    private static JsonNode PartToJson(TellingPart part) =>
        part.Key is null ? JsonValue.Create(part.Text) : new JsonObject { ["key"] = part.Key, ["text"] = part.Text };

    /// <summary>
    /// The journal of a companion file's <c>journal</c> object, or null when it is not one this program reads (a newer version: one
    /// line in <paramref name="notes"/>). An entry or telling that cannot be read is left out, with one line.
    /// </summary>
    public static QuestJournal? FromJson(JsonNode? node, List<string> notes)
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
            if (EntryFromJson(item, notes) is { } entry)
            {
                result.Entries.Add(entry);
            }
        }
        return result;
    }

    private static JournalEntry? EntryFromJson(JsonNode? node, List<string> notes)
    {
        if (node is not JsonObject one || Word(one["kind"]) is not { } kindWord || !TryKey(KindWords, kindWord, out var kind)
            || one["subject"] is not JsonObject subject || Int(subject["tag"]) is not { } tag || Int(subject["place"]) is not { } place)
        {
            notes.Add("a quest journal entry cannot be read; it is left out");
            return null;
        }
        int Opt(string name) => Int(subject[name]) ?? -1;
        var entry = new JournalEntry(kind, new QuestSubject(tag, place, Opt("giver"), Opt("owner"), Opt("type"), Opt("day"), Opt("year")));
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
            if (TellingFromJson(item) is { } telling)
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

    private static QuestTelling? TellingFromJson(JsonNode? node)
    {
        if (node is not JsonObject one || Int(one["hour"]) is not { } hour)
        {
            return null;
        }
        var at = Int(one["at"]) ?? GameState.Wilderness;
        var recovered = one["recovered"]?.GetValueKind() == JsonValueKind.True;
        if (Word(one["card"]) is not { Length: > 0 } card)
        {
            return new QuestTelling { Hour = hour, At = at, Recovered = recovered, PlainItem = Int(one["item"]) ?? -1, PlainPlace = Int(one["place"]) ?? -1 };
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
