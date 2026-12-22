using System.Text.Json.Nodes;
using Darklands.Core.Battles.Dungeons;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// A dungeon page's <c>dungeon</c> as the form changes it and says it in words (docs/MODS.md "Dungeons"): every change gives a new
/// object, with what is as the game takes it anyway left out of mod.json. Nothing here draws.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class DungeonForm
{
    /// <summary>The kinds of dungeon as the form's tiles: the word mod.json writes, its name, what it is, and the game's picture shown on it.</summary>
    public static readonly IReadOnlyList<(string Value, string Name, string Says, string Picture)> Kinds =
    [
        ("castle", "A castle", "Entered at the gate; halls, towers and cellars joined by stairs.", "xcastle2"),
        ("mine", "A mine", "Entered at its mouth; galleries and caves joined by ladders.", "xcave3"),
    ];

    /// <summary>The sizes of a kind, as its builder makes them: the word mod.json writes, its name, what it is.</summary>
    public static IReadOnlyList<(string Value, string Name, string Says)> Sizes(string kind) => kind == "mine"
        ? [("small", "Small", "One level, no chests"), ("medium", "Medium", "Seven levels"), ("large", "Large", "Eight levels")]
        : [("small", "Small", "Two or three floors"), ("medium", "Medium", "Four floors"), ("large", "Large", "Five floors")];

    /// <summary>How many of the places where the builder posts foes are held.</summary>
    public static readonly IReadOnlyList<HelpOption> Guards =
        [new("few", "few of the rooms (a third)"), new("some", "most rooms (two thirds)"), new("many", "every room it can")];

    /// <summary>A new dungeon page's dungeon: a small castle held by two or three of an enemy together.</summary>
    public static JsonObject New(string enemy) => new()
    {
        ["kind"] = "castle",
        ["foes"] = new JsonArray(new JsonObject { ["enemy"] = enemy, ["count"] = new JsonObject { ["from"] = 2, ["to"] = 3 } }),
    };

    public static string Kind(JsonObject dungeon) => CardPhrases.Str(dungeon["kind"]) == "mine" ? "mine" : "castle";

    public static string Size(JsonObject dungeon) => CardPhrases.Str(dungeon["size"]) ?? "small";

    /// <summary>Whether the dungeon has chests (a small mine has none).</summary>
    public static bool HasChests(JsonObject dungeon) =>
        DungeonPlan.HasChests(Kind(dungeon) == "mine" ? DungeonKind.Mine : DungeonKind.Castle, Size(dungeon) == "small" ? DungeonSize.Small : DungeonSize.Large);

    /// <summary>Whether the quest object is the leader's to carry.</summary>
    public static bool ObjectOnLeader(JsonObject dungeon) => CardPhrases.Str(dungeon["object"]?["in"]) == "leader";

    /// <summary>The dungeon with one key set; null, or the value the game takes when the key is left out, takes the key out.</summary>
    public static JsonObject With(JsonObject dungeon, string key, JsonNode? value)
    {
        var changed = (JsonObject)dungeon.DeepClone();
        if (value is null || JsonNode.DeepEquals(value, LeftOut(key)))
        {
            changed.Remove(key);
        }
        else
        {
            changed[key] = value.DeepClone();
        }
        // the object follows: where there are no chests the leader carries it, and with no leader it lies in a chest
        if (changed["object"] is JsonObject thing)
        {
            if (!HasChests(changed) && changed["leader"] is not null)
            {
                thing["in"] = "leader";
            }
            else if (HasChests(changed) && changed["leader"] is null)
            {
                thing.Remove("in");
            }
        }
        return changed;
    }

    // what the game takes for a key left out
    private static JsonNode? LeftOut(string key) => key switch
    {
        "size" => "small",
        "guard" => "some",
        "usualLoot" => true,
        "newEachTime" => false,
        _ => null,
    };

    /// <summary>The dungeon with one entry of a list (<c>foes</c>, <c>loot</c>) put in place, or taken out (null); one past the end adds it.</summary>
    public static JsonObject WithEntry(JsonObject dungeon, string list, int at, JsonObject? entry)
    {
        var changed = (JsonObject)dungeon.DeepClone();
        if (changed[list] is not JsonArray entries)
        {
            changed[list] = entries = [];
        }
        if (entry is null)
        {
            entries.RemoveAt(at);
        }
        else if (at < entries.Count)
        {
            entries[at] = entry;
        }
        else
        {
            entries.Add(entry);
        }
        if (entries.Count == 0)
        {
            changed.Remove(list);
        }
        return changed;
    }

    /// <summary>When the page goes on at "won", in a sentence.</summary>
    public static string WonWhen(JsonObject dungeon) => "It is won when " + ((dungeon["leader"] is not null, dungeon["object"] is not null) switch
    {
        (true, true) => "the leader is beaten and the party has the object",
        (true, false) => "the leader is beaten",
        (false, true) => "the party has the object",
        _ => "no foe is left in it",
    }) + ". A party that walks out before that has left early.";

    /// <summary>A dungeon in words: "a small castle held by 2 to 3 Road robbers, led by a Robber knight, with a Candle to find".</summary>
    public static string Words(JsonNode? dungeon, CardWords.Names? names = null)
    {
        if (dungeon is not JsonObject o)
        {
            return "a dungeon";
        }
        string Name(JsonNode? id) => CardPhrases.Str(id) is { } text ? names?.Invoke(text) ?? text : "?";
        var foes = o["foes"] is JsonArray list ? string.Join(" and ", list.OfType<JsonObject>().Select(f => Name(f["enemy"]))) : "foes";
        return $"a {Size(o)} {Kind(o)} held by {foes}"
            + (o["leader"] is JsonObject leader ? $", led by {Name(leader["enemy"])}" : "")
            + (o["object"] is JsonObject thing ? $", with {Name(thing["item"])} to find" : "");
    }

    // ---- the sentences of the form ----

    /// <summary>"They hold [most rooms]."</summary>
    public static IReadOnlyList<HelpPiece> GuardPieces(JsonObject dungeon) =>
        [new HelpWords("They hold"), Pick("guard", Guards, CardPhrases.Str(dungeon["guard"]) ?? "some")];

    /// <summary>The leader's sentence: "[Robber knight] of quality [3]", a foe without a number.</summary>
    public static IReadOnlyList<HelpPiece> LeaderPieces(JsonObject leader, PhraseNames names) => [.. CardPhrases.FoePieces(leader, names).Skip(2)];

    /// <summary>"The leader waits [deep inside]."</summary>
    public static IReadOnlyList<HelpPiece> LeaderPlacePieces(JsonObject leader) =>
        [new HelpWords("The leader waits"), Pick("waits", LeaderPlaces, CardPhrases.Str(leader["waits"]) ?? "deep")];

    private static readonly IReadOnlyList<HelpOption> LeaderPlaces =
        [new("deep", "deep inside, far from the way in"), new("anywhere", "anywhere, even near the way in")];

    /// <summary>The leader with one field set; the place the game takes anyway is left out.</summary>
    public static JsonObject ChangeLeader(JsonObject leader, string field, JsonNode? value)
    {
        var changed = CardPhrases.ChangeFoe(leader, field, value);
        if (CardPhrases.Str(changed["waits"]) == "deep")
        {
            changed.Remove("waits");
        }
        return changed;
    }

    /// <summary>A treasure's sentence: "[2] × [Candle]".</summary>
    public static IReadOnlyList<HelpPiece> LootPieces(JsonObject loot, PhraseNames names) =>
        [new HelpNumber("count", CardPhrases.Int(loot["count"]) ?? 1, (1, 99)), new HelpWords("×"), Pick("item", names.Items, CardPhrases.Str(loot["item"]) ?? "")];

    /// <summary>The quest object's sentence: "[Candle], in [the deepest chest]".</summary>
    public static IReadOnlyList<HelpPiece> ObjectPieces(JsonObject dungeon, PhraseNames names)
    {
        var places = new List<HelpOption>();
        if (HasChests(dungeon))
        {
            places.Add(new HelpOption("chest", "in the deepest chest"));
        }
        if (dungeon["leader"] is not null || ObjectOnLeader(dungeon))
        {
            places.Add(new HelpOption("leader", "carried by the leader"));
        }
        return [Pick("item", names.Items, CardPhrases.Str(dungeon["object"]?["item"]) ?? ""), Pick("in", places, ObjectOnLeader(dungeon) ? "leader" : "chest")];
    }

    /// <summary>"In the chests: [what such chests hold, and yours]."</summary>
    public static IReadOnlyList<HelpPiece> UsualLootPieces(JsonObject dungeon) =>
    [
        new HelpWords("The chests hold"),
        Pick("usualLoot", [new HelpOption("yes", "what the game puts in them, and yours"), new HelpOption("no", "only what you put in them")], UsualLoot(dungeon) ? "yes" : "no"),
    ];

    /// <summary>"When the party comes back, [what it did stays done]."</summary>
    public static IReadOnlyList<HelpPiece> AgainPieces(JsonObject dungeon) =>
    [
        new HelpWords("When the party comes back,"),
        Pick("newEachTime", [new HelpOption("no", "what it did stays done (dead foes, emptied chests)"), new HelpOption("yes", "the dungeon is new each time")], NewEachTime(dungeon) ? "yes" : "no"),
    ];

    /// <summary>"The rooms are [different in each game]": the example shown kept for every game, or not.</summary>
    public static IReadOnlyList<HelpPiece> RoomsPieces(JsonObject dungeon) =>
    [
        new HelpWords("The rooms are"),
        Pick("rooms", [new HelpOption("own", "different in each game"), new HelpOption("shown", "always the ones shown here")], dungeon["example"] is null ? "own" : "shown"),
    ];

    private static bool UsualLoot(JsonObject dungeon) => dungeon["usualLoot"] is not JsonValue v || !v.TryGetValue<bool>(out var said) || said;

    private static bool NewEachTime(JsonObject dungeon) => dungeon["newEachTime"] is JsonValue v && v.TryGetValue<bool>(out var said) && said;

    // a list whose value now is one of its options (what is written, when it is none of them, stands as it is)
    private static HelpChoice Pick(string field, IReadOnlyList<HelpOption> options, string now) =>
        new(field, options.Any(o => o.Value == now) ? options : [.. options, new HelpOption(now, now.Length == 0 ? "…" : now)], now);
}
