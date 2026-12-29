using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Dungeons;

namespace Darklands.Persistence;

/// <summary>What a saved game needs to know of a played mod's new enemy type: its id, its sheets' numbers now and the game's sheets they copy.</summary>
/// <param name="Id">Its id, <c>&lt;mod&gt;:&lt;name&gt;</c>.</param>
/// <param name="FirstSheet">The number of its first sheet now (71 and up).</param>
/// <param name="BaseSheets">The game's sheets it copies, in order: a saved battle holds them in its place.</param>
public sealed record SavedNewEnemy(string Id, int FirstSheet, IReadOnlyList<int> BaseSheets);

/// <summary>
/// The mods' dungeons in a saved game (docs/MODS.md "Dungeons"): the dungeons the party has been in, as it left them, and the visit under
/// way of a game saved inside one. Both live in the companion file only. The battle file beside the .SAV stays in the original's format
/// and names only the game's items and enemies, so the game saved inside a dungeon can be taken up without the mod: the party finishes it
/// as a battle of the game's own and comes out at the card's <c>savesAs</c>.
/// </summary>
/// <remarks>New code (no original). A game that has entered no mod's dungeon is written and read exactly as before.</remarks>
public static class DungeonSaves
{
    // an item's number is the low 12 bits of its word; an entry of an enemy's belongings or of the loot file is 6 bytes, its weight the last
    private const int CodeBits = 0x0FFF, StackSize = 6, WeightAt = 5;

    // a record of a level's .enm file, after its count byte: its size, the sheet in the high bytes of its two picture words, its belongings
    private const int KindSize = 0x122, SheetOfIdentity = 0xA1, SheetOfAppearance = 0xA3, ItemCount = 0x7E, Items = 0xC2, MostItems = (KindSize - Items) / StackSize;

    /// <summary>
    /// Writes the stand-ins of new items and enemies into the battle file of a game saved inside a mod's dungeon, for the time a save writes
    /// it: returns what puts it back. The loot file's items are <see cref="NewItemSaves.InBattleFile"/>'s.
    /// </summary>
    public static Action InBattleFile(GameState state, SaveMods? mods)
    {
        if (mods is null || state.BattleFile is not { } battle || ModStates.Dungeon(state) is not { Result: null })
        {
            return () => { };
        }
        var kept = battle.Levels.ToList();
        for (var i = 0; i < battle.Levels.Count; i++)
        {
            var enemies = (byte[])battle.Levels[i].Enemies.Clone();
            Renumber(enemies,
                code => mods.NewItems.FirstOrDefault(n => n.Code == code) is { } item ? (item.StandIn, item.StandInWeight) : null,
                sheet => EnemyOf(mods, sheet) is { } enemy ? enemy.BaseSheets[sheet - enemy.FirstSheet] : null);
            battle.Levels[i] = battle.Levels[i] with { Enemies = enemies };
        }
        return () =>
        {
            battle.Levels.Clear();
            battle.Levels.AddRange(kept);
        };
    }

    /// <summary>A mod's dungeons, by <see cref="DungeonVisit.Key"/>.</summary>
    public static JsonObject ToJson(ModState values, SaveMods mods) =>
        new(values.Dungeons.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => KeyValuePair.Create(d.Key, (JsonNode?)new JsonObject
        {
            ["definition"] = d.Value.Definition,
            ["found"] = d.Value.Found,
            ["leaderEndsTheVisit"] = d.Value.LeaderEndsTheVisit,
            ["field"] = FieldToJson(d.Value.Field, mods),
        })));

    /// <summary>Reads a mod's dungeons back; one that cannot be read is dropped with a note, and is made anew when the party goes in again.</summary>
    public static void FromJson(ModState values, string mod, JsonObject saved, SaveMods mods, List<string> notes)
    {
        foreach (var (key, node) in saved)
        {
            if (Read(() => node is JsonObject one && FieldFromJson(one["field"], mods) is { } field
                ? new DungeonMemory(field, (string?)one["definition"] ?? "", (bool?)one["found"] ?? false, (bool?)one["leaderEndsTheVisit"] ?? true) : null) is { } memory)
            {
                values.Dungeons[key] = memory;
            }
            else
            {
                notes.Add($"{mod}: the saved dungeon \"{key}\" cannot be read; it is made anew when the party goes in again");
            }
        }
    }

    /// <summary>The visit under way of a game saved inside a mod's dungeon, or null: the party is in none.</summary>
    public static JsonObject? VisitToJson(GameState state, SaveMods? mods)
    {
        if (mods is null || ModStates.Dungeon(state) is not { Result: null } visit || state.BattleFile is not { } battle)
        {
            return null;
        }
        var json = new JsonObject
        {
            ["mod"] = visit.Mod, ["card"] = visit.LocalCard ?? visit.Card, ["page"] = visit.Page, ["previous"] = mods.CardToJson(visit.PreviousCard), ["definition"] = visit.Definition,
            ["newEachTime"] = visit.NewEachTime, ["castle"] = visit.IsCastle, ["leader"] = visit.HasLeader, ["leaderEndsTheVisit"] = visit.LeaderEndsTheVisit,
            ["clearedLevels"] = visit.ClearedLevels, ["carried"] = visit.Carried,
        };
        if (visit.Object is { } item)
        {
            json["object"] = mods.NewItems.FirstOrDefault(n => n.Code == item) is { } added ? added.Id : item;
        }
        // the battle file holds stand-ins for the mods' items and enemies: only then the dungeon is written here too, with the real ones
        var field = FieldToJson(battle, mods);
        if (field.Count > 1)
        {
            json["field"] = field;
        }
        return json;
    }

    /// <summary>
    /// Takes the visit under way up again, when its mod is played and has the card. Else the battle goes on as one of the game's own.
    /// <paramref name="savedWith"/>: the ids of the mods the game was saved with.
    /// </summary>
    public static void RestoreVisit(JsonNode? saved, GameState state, SaveMods? mods, IReadOnlyList<string> savedWith, List<string> notes)
    {
        if (saved is not JsonObject json || !state.ResumeBattle)
        {
            return;
        }
        var visit = mods is null ? null : Read(() => new DungeonVisit
        {
            // (-1: no card has it, and the visit is given up below)
            Mod = (string)json["mod"]!, Card = mods.CardFromJson(json["card"], [(string)json["mod"]!]) ?? -1, LocalCard = (int)json["card"]!,
            Page = (string)json["page"]!, PreviousCard = mods.CardFromJson(json["previous"], savedWith) ?? OriginalSaves.MapCard,
            Definition = (string)json["definition"]!, NewEachTime = (bool)json["newEachTime"]!, IsCastle = (bool)json["castle"]!, HasLeader = (bool)json["leader"]!,
            LeaderEndsTheVisit = (bool)json["leaderEndsTheVisit"]!, ClearedLevels = (int)json["clearedLevels"]!, Carried = (int)json["carried"]!,
            // an object whose item is no longer added can no longer be found: 0 is no item a pack or a chest holds as a quest's
            Object = json["object"] is not JsonValue item ? null
                : item.TryGetValue<int>(out var code) ? code : mods.NewItems.FirstOrDefault(n => n.Id == (string?)item)?.Code ?? 0,
        });
        if (visit is null || mods!.Active.All(m => m.Id != visit.Mod) || visit.Card < 0 || !mods.HasCard(visit.Card))
        {
            notes.Add($"the game was saved inside a dungeon of {(json["mod"] is JsonValue v && v.TryGetValue<string>(out var id) ? id : "a mod")}, whose card is not played now; the party comes out of it on the travel map");
            return;
        }
        ModStates.SetDungeon(state, visit);
        if (state.BattleFile is { } battle && json["field"] is { } packed && Read(() => FieldFromJson(packed, mods)) is { } field)
        {
            battle.Levels.Clear();
            battle.Levels.AddRange(field.Levels);
            battle.Loot = field.Loot;
        }
    }

    /// <summary>
    /// A battlefield as the companion file keeps it: its bytes packed (<c>data</c>), and the ids of the mods' items and enemies in it under
    /// the numbers they had, with their stand-ins (<c>items</c>, <c>enemies</c>; left out when there are none).
    /// </summary>
    internal static JsonObject FieldToJson(BattleFile field, SaveMods mods)
    {
        var (items, sheets) = (new SortedSet<int>(), new SortedSet<int>());
        foreach (var enemies in field.Levels.Select(l => (byte[])l.Enemies.Clone()).Append(null))
        {
            (int, int)? Item(int code)
            {
                items.Add(code);
                return null;
            }
            if (enemies is not null)
            {
                Renumber(enemies, Item, sheet =>
                {
                    sheets.Add(sheet);
                    return null;
                });
            }
            else
            {
                RenumberStacks((byte[]?)field.Loot?.Clone() ?? [], Item);
            }
        }
        var json = new JsonObject { ["data"] = Pack(field) };
        var added = mods.NewItems.Where(n => items.Contains(n.Code)).Select(n => (JsonNode)new JsonObject
            { ["code"] = n.Code, ["id"] = n.Id, ["standIn"] = n.StandIn, ["weight"] = n.StandInWeight }).ToArray();
        if (added.Length > 0)
        {
            json["items"] = new JsonArray(added);
        }
        var types = sheets.Select(s => (Sheet: s, Enemy: EnemyOf(mods, s))).Where(s => s.Enemy is not null).Select(s => (JsonNode)new JsonObject
            { ["sheet"] = s.Sheet, ["id"] = s.Enemy!.Id, ["variant"] = s.Sheet - s.Enemy.FirstSheet, ["standIn"] = s.Enemy.BaseSheets[s.Sheet - s.Enemy.FirstSheet] }).ToArray();
        if (types.Length > 0)
        {
            json["enemies"] = new JsonArray(types);
        }
        return json;
    }

    /// <summary>Reads it back with the numbers the mods' items and enemies have now; one no mod adds now becomes its stand-in.</summary>
    internal static BattleFile? FieldFromJson(JsonNode? saved, SaveMods mods)
    {
        if (saved is not JsonObject json || Unpack((string?)json["data"] ?? "") is not { } field)
        {
            return null;
        }
        var items = new Dictionary<int, (int, int)>();
        foreach (var one in json["items"] as JsonArray ?? [])
        {
            var now = mods.NewItems.FirstOrDefault(n => n.Id == (string?)one!["id"]);
            items[(int)one!["code"]!] = now is null ? ((int)one["standIn"]!, (int)one["weight"]!) : (now.Code, now.Weight);
        }
        var sheets = new Dictionary<int, int>();
        foreach (var one in json["enemies"] as JsonArray ?? [])
        {
            var (now, variant) = (mods.NewEnemies.FirstOrDefault(n => n.Id == (string?)one!["id"]), (int)one!["variant"]!);
            sheets[(int)one["sheet"]!] = now is null || variant >= now.BaseSheets.Count ? (int)one["standIn"]! : now.FirstSheet + variant;
        }
        (int, int)? Item(int code) => items.TryGetValue(code, out var now) ? now : null;
        foreach (var level in field.Levels)
        {
            Renumber(level.Enemies, Item, sheet => sheets.TryGetValue(sheet, out var now) ? now : null);
        }
        RenumberStacks(field.Loot ?? [], Item);
        return field;
    }

    private static SavedNewEnemy? EnemyOf(SaveMods mods, int sheet) => mods.NewEnemies.FirstOrDefault(n => sheet >= n.FirstSheet && sheet < n.FirstSheet + n.BaseSheets.Count);

    /// <summary>Gives the items and the picture sheets of a level's enemies (its .enm file) other numbers; a null keeps the number.</summary>
    private static void Renumber(byte[] enemies, Func<int, (int Code, int Weight)?> item, Func<int, int?> sheet)
    {
        for (var k = 0; enemies.Length > 0 && k < enemies[0] && 1 + (k + 1) * KindSize <= enemies.Length; k++)
        {
            var kind = enemies.AsSpan(1 + k * KindSize, KindSize);
            foreach (var at in new[] { SheetOfIdentity, SheetOfAppearance })
            {
                kind[at] = (byte)(sheet(kind[at]) ?? kind[at]);
            }
            RenumberStacks(kind.Slice(Items, Math.Min((int)kind[ItemCount], MostItems) * StackSize), item);
        }
    }

    private static void RenumberStacks(Span<byte> stacks, Func<int, (int Code, int Weight)?> item)
    {
        for (var at = 0; at + StackSize <= stacks.Length; at += StackSize)
        {
            var word = stacks[at] | stacks[at + 1] << 8;
            if (item(word & CodeBits) is var (code, weight))
            {
                word = word & ~CodeBits | code;
                (stacks[at], stacks[at + 1], stacks[at + WeightAt]) = ((byte)word, (byte)(word >> 8), (byte)weight);
            }
        }
    }

    /// <summary>A battle file's content in one packed text: the variables, the levels' three files each, the terrain and the loot, each with its length.</summary>
    private static string Pack(BattleFile field)
    {
        using var packed = new MemoryStream();
        using (var writer = new BinaryWriter(new GZipStream(packed, CompressionLevel.SmallestSize)))
        {
            void Block(byte[]? bytes)
            {
                writer.Write(bytes?.Length ?? -1);
                writer.Write(bytes ?? []);
            }
            Block(field.Variables);
            writer.Write(field.Levels.Count);
            foreach (var level in field.Levels)
            {
                Block(level.Floor);
                Block(level.Activations);
                Block(level.Enemies);
            }
            Block(field.Terrain);
            Block(field.Loot);
        }
        return Convert.ToBase64String(packed.ToArray());
    }

    private static BattleFile? Unpack(string text)
    {
        using var reader = new BinaryReader(new GZipStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress));
        byte[]? Block()
        {
            var length = reader.ReadInt32();
            var bytes = length < 0 ? null : reader.ReadBytes(length);
            return bytes?.Length == length || length < 0 ? bytes : throw new EndOfStreamException();
        }
        var field = new BattleFile();
        if (Block() is not { Length: BattleFile.VariablesSize } variables)
        {
            return null;
        }
        field.Variables = variables;
        for (var n = reader.ReadInt32(); n > 0; n--)
        {
            if (Block() is not { } floor || Block() is not { Length: > 0 } activations || Block() is not { Length: > 0 } enemies)
            {
                return null;
            }
            field.Levels.Add(new LevelFiles(floor, activations, enemies));
        }
        field.Terrain = Block();
        field.Loot = Block();
        return field.Levels.Count > 0 ? field : null;
    }

    // a value somebody changed by hand, or a packed text cut short, is a dungeon that cannot be read, never a game that cannot be loaded
    private static T? Read<T>(Func<T?> read) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException or InvalidOperationException or JsonException or NullReferenceException
            or OverflowException or ArgumentException)
        {
            return null;
        }
    }
}
