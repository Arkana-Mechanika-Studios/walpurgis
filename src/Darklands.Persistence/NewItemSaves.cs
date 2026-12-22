using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Items;
using Darklands.Core.World;

namespace Darklands.Persistence;

/// <summary>What a saved game needs to know of a played mod's new item (release 1.3 step R5): its number now, its id and its stand-in.</summary>
/// <param name="Code">The number the game knows it by now (200 and up).</param>
/// <param name="Id">Its id, <c>&lt;mod&gt;:&lt;name&gt;</c>.</param>
/// <param name="StandIn">The game item a saved game holds in its place.</param>
/// <param name="StandInWeight">The stand-in's weight, which a pack stack's copy holds in the saved game.</param>
/// <param name="Weight">The new item's own weight, which the copy takes back when the game is loaded with the mod.</param>
public sealed record SavedNewItem(int Code, string Id, int StandIn, int StandInWeight, int Weight)
{
    /// <summary>
    /// The new item's type now (its kind's, STANDIN-1), which a pack stack's copy takes back when loaded: a mod that changed an item's
    /// kind between versions does not strand the copies its older saves hold. −1: unknown (the copy keeps the type it was saved with).
    /// </summary>
    public int Type { get; init; } = -1;
}

/// <summary>
/// One place of a saved game where a stand-in holds a new item: what the companion file lists (<c>items</c>), so the item comes back
/// when the game is loaded with its mod.
/// </summary>
/// <param name="In">The kind of place: <see cref="NewItemSaves.Character"/>, <see cref="NewItemSaves.Store"/> or <see cref="NewItemSaves.Loot"/>.</param>
/// <param name="At">Where in it: a character's record and pack entry; a place's store and its entry; the loot file's record.</param>
/// <param name="Id">The new item's id.</param>
/// <param name="StandIn">The stand-in written there.</param>
public sealed record StoodIn(string In, IReadOnlyList<int> At, string Id, int StandIn)
{
    /// <summary>
    /// How many of the items there are the new item, when its mod was not played as the game was saved (<c>"count"</c>): the others are the
    /// party's own. Null: all of them, as a game saved with the mod writes it.
    /// </summary>
    public int? Count { get; init; }
}

/// <summary>
/// The stand-ins of new items in a saved game (release 1.3 step R5; mod spec §7.3, design note D6). The .SAV stays in the original's
/// format, which knows only the game's 200 items: when a game is saved, every new item a pack, a place's store or the battle's loot holds
/// is written as its stand-in (a pack's copies of the type and weight as the stand-in's, so the original reads a consistent stack), and
/// the companion file lists each place. Loaded with the mod, each comes back; loaded without it, the party has the stand-in, which the game
/// remembers (<see cref="AbsentItems"/>) and every later save lists again, so what is left of them comes back with the mod.
/// </summary>
/// <remarks>
/// <para>
/// The places are those where the game keeps an item's number: the characters' records (the party's and the roster's, their 64 pack
/// entries), the places' stores (CACHE.TMP in the .SAV) and the last battlefield's loot file in the battle file. A new item is never in
/// the others (shops' stock, quest rewards, relics, enemies, chests): no rule of the game draws one (R5 question 3).
/// </para>
/// <para>Not in the original: the 1.3 mods' new items. A game without new items is written and read exactly as before.</para>
/// </remarks>
public static class NewItemSaves
{
    /// <summary>The kinds of place in the companion file's <c>items</c>.</summary>
    public const string Character = "character", Store = "store", Loot = "loot";

    /// <summary>
    /// The kind of place of a new item a character has equipped (KINDS-Q2): <c>"at": [record, slot]</c>, the slot numbered as the
    /// character sheet's (0 hand weapon, 1 body armour, 2 limb armour, 3 shield, 4 missile weapon). The member record keeps the item's
    /// type and quality, which are its plain item's; the number rides only here.
    /// </summary>
    public const string Equipped = "equipped";

    // an item's number is the low 12 bits of its word; the bits above are marks the game keeps with it
    private const int CodeBits = 0x0FFF;

    // a pack entry and a loot record: the item word, its type, quality, count and weight (6 bytes)
    private const int StackSize = 6, StackTypeAt = 2, StackWeightAt = 5;

    // a store's entry: the item word, its quality and count (4 bytes), after the store's count byte
    private const int StoredSize = 4;

    /// <summary>
    /// Writes the stand-ins into a saved game just written (<paramref name="sav"/>): its characters' pack entries and its places' stores.
    /// Returns the .SAV to write (the same bytes when it holds no new item) and adds each place to <paramref name="places"/>.
    /// </summary>
    public static byte[] InSave(byte[] sav, IReadOnlyList<SavedNewItem> items, List<StoodIn> places)
    {
        var file = SaveFile.Parse(sav);
        var before = places.Count;
        for (var r = 0; r < file.Characters.Count; r++)
        {
            for (var e = 0; e < Core.Characters.Character.PackSize; e++)
            {
                var at = CharacterRecords.PackAt + e * StackSize;
                if (at + StackSize <= file.Characters[r].Length && StandIn(file.Characters[r].AsSpan(at, StackSize), items, weight: true) is { } item)
                {
                    places.Add(new StoodIn(Character, [r, e], item.Id, item.StandIn));
                }
            }
        }
        var cache = file.Cache;
        for (var handle = 1; cache.Length > 1 && handle <= cache[1]; handle++)
        {
            foreach (var (entry, at) in StoreEntries(cache, handle))
            {
                if (StandIn(cache.AsSpan(at, StoredSize), items, weight: false) is { } item)
                {
                    places.Add(new StoodIn(Store, [handle, entry], item.Id, item.StandIn));
                }
            }
        }
        return places.Count > before ? file.ToBytes() : sav;
    }

    /// <summary>
    /// Writes the stand-ins into the battle file's loot (the last battlefield's piles, kept for a revisit) for the time a save writes it:
    /// returns what puts the new items back once it is written. Adds each record to <paramref name="places"/>.
    /// </summary>
    public static Action InBattleFile(BattleFile? battle, IReadOnlyList<SavedNewItem> items, List<StoodIn> places)
    {
        if (battle?.Loot is not { } loot)
        {
            return () => { };
        }
        var kept = (byte[])loot.Clone();
        var copy = (byte[])loot.Clone();
        var found = false;
        for (var r = 0; (r + 1) * StackSize <= copy.Length; r++)
        {
            if (StandIn(copy.AsSpan(r * StackSize, StackSize), items, weight: true) is { } item)
            {
                places.Add(new StoodIn(Loot, [r], item.Id, item.StandIn));
                found = true;
            }
        }
        if (!found)
        {
            return () => { };
        }
        battle.Loot = copy;
        return () => battle.Loot = kept;
    }

    // a new item's word (and a stack's weight) replaced by its stand-in's; the new item, or null for a game item
    private static SavedNewItem? StandIn(Span<byte> entry, IReadOnlyList<SavedNewItem> items, bool weight)
    {
        var word = entry[0] | entry[1] << 8;
        if (items.FirstOrDefault(i => i.Code == (word & CodeBits)) is not { } item)
        {
            return null;
        }
        word = word & ~CodeBits | item.StandIn;
        entry[0] = (byte)word;
        entry[1] = (byte)(word >> 8);
        if (weight)
        {
            entry[StackWeightAt] = (byte)item.StandInWeight;
        }
        return item;
    }

    // a place's store's entries in CACHE.TMP: the entry's number and its offset (store h's offset word is at 2h, then a count byte)
    private static IEnumerable<(int Entry, int At)> StoreEntries(byte[] cache, int handle)
    {
        if (2 * handle + 1 >= cache.Length)
        {
            yield break;
        }
        var start = cache[2 * handle] | cache[2 * handle + 1] << 8;
        if (start >= cache.Length)
        {
            yield break;
        }
        for (var e = 0; e < cache[start] && start + 1 + (e + 1) * StoredSize <= cache.Length; e++)
        {
            yield return (e, start + 1 + e * StoredSize);
        }
    }

    /// <summary>
    /// Lists the new items the characters have equipped (the party's and the roster's records, as the .SAV numbers them), each slot
    /// whose number is a played mod's new item (KINDS-Q2). Nothing is written into the .SAV: the record holds the item's type and
    /// quality, its plain item's, as the 1992 game expects.
    /// </summary>
    public static void EquippedIn(GameState state, IReadOnlyList<SavedNewItem> items, List<StoodIn> places)
    {
        for (var r = 0; r < state.Roster.Characters.Count; r++)
        {
            var slots = Slots(state.Roster.Characters[r]);
            for (var slot = 0; slot < slots.Length; slot++)
            {
                if (!slots[slot].IsEmpty && items.FirstOrDefault(i => i.Code == slots[slot].NewCode) is { } item)
                {
                    places.Add(new StoodIn(Equipped, [r, slot], item.Id, item.StandIn));
                }
            }
        }
    }

    // a character's equipment slots in the character sheet's order (Core.Rules.EquipmentSlot)
    private static EquippedItem[] Slots(Character c) => [c.Weapon, c.VitalArmor, c.LimbArmor, c.Shield, c.MissileWeapon];

    private static void SetSlot(Character c, int slot, EquippedItem item)
    {
        switch (slot)
        {
            case 0: c.Weapon = item; break;
            case 1: c.VitalArmor = item; break;
            case 2: c.LimbArmor = item; break;
            case 3: c.Shield = item; break;
            default: c.MissileWeapon = item; break;
        }
    }

    // a character's equipment slot takes the new item's number back while it still holds an item of the item's type
    private static bool InSlot(GameState state, int record, int slot, SavedNewItem item)
    {
        if (record < 0 || record >= state.Roster.Characters.Count || slot is < 0 or > 4)
        {
            return false;
        }
        var character = state.Roster.Characters[record];
        var held = Slots(character)[slot];
        if (held.IsEmpty || (item.Type >= 0 && held.Type != item.Type))
        {
            return false;
        }
        SetSlot(character, slot, held with { NewCode = item.Code });
        return true;
    }

    /// <summary>
    /// A game saved before equipped new items were listed (1.3.0-rc1): a slot whose type and quality match no game stack of the pack but
    /// a played mod's new item's takes that item's number, so the member keeps it equipped (KINDS-Q2).
    /// </summary>
    private static void EquippedFromPacks(GameState state, IReadOnlyList<SavedNewItem> items)
    {
        foreach (var character in state.Roster.Characters)
        {
            var slots = Slots(character);
            for (var slot = 0; slot < slots.Length; slot++)
            {
                var held = slots[slot];
                if (held.IsEmpty || held.NewCode != 0 || character.Pack.Any(s => held.IsStack(s)))
                {
                    continue;
                }
                var stacks = character.Pack.Where(s => s.Type == held.Type && s.Quality == held.Quality && items.Any(i => i.Code == (s.Code & CodeBits)))
                    .Select(s => s.Code & CodeBits).Distinct().ToList();
                if (stacks.Count == 1)
                {
                    SetSlot(character, slot, held with { NewCode = stacks[0] });
                }
            }
        }
    }

    /// <summary>The companion file's <c>items</c>: one object per place, <c>{ "in": "character", "at": [2, 5], "item": "…", "standIn": 60 }</c>.</summary>
    public static JsonArray ToJson(IEnumerable<StoodIn> places) =>
        new([.. places.Select(p =>
        {
            var one = new JsonObject
            {
                ["in"] = p.In,
                ["at"] = new JsonArray([.. p.At.Select(n => (JsonNode)JsonValue.Create(n))]),
                ["item"] = p.Id,
                ["standIn"] = p.StandIn,
            };
            if (p.Count is { } count)
            {
                one["count"] = count;
            }
            return (JsonNode)one;
        })]);

    // the last battlefield's loot as the game was loaded, with the stand-ins of mods not played in it: they are remembered while the piles
    //   lie as they were
    private sealed record AbsentLoot(byte[] Loot, List<StoodIn> Places);

    private static readonly ConditionalWeakTable<GameState, AbsentLoot> LootOf = [];

    /// <summary>
    /// Lists the stand-ins of new items whose mod is not played (<see cref="AbsentItems"/>) in the characters' packs, the places' stores and
    /// the last battlefield's loot, as the .SAV numbers them, so that they come back when the mod does.
    /// </summary>
    public static void AbsentIn(GameState state, List<StoodIn> places)
    {
        for (var r = 0; r < state.Roster.Characters.Count; r++)
        {
            var pack = state.Roster.Characters[r].Pack;
            for (var e = 0; e < pack.Count; e++)
            {
                if (pack[e].Absent is { } items)
                {
                    places.Add(new StoodIn(Character, [r, e], items.Id, pack[e].Code & CodeBits) { Count = items.Count });
                }
            }
        }
        var stores = state.ItemStores.All;
        for (var h = 0; h < stores.Count; h++)
        {
            for (var e = 0; e < stores[h].Count; e++)
            {
                if (stores[h][e].Absent is { } items)
                {
                    places.Add(new StoodIn(Store, [h + 1, e], items.Id, stores[h][e].Code & CodeBits) { Count = items.Count });
                }
            }
        }
        if (LootOf.TryGetValue(state, out var absent) && state.BattleFile?.Loot is { } loot && loot.AsSpan().SequenceEqual(absent.Loot))
        {
            places.AddRange(absent.Places);
        }
    }

    // a listed place whose item no played mod adds: the game item there is remembered as the mod's
    private static void KeepAbsent(GameState state, string? where, int[] at, string id, int savedAs, int? count, List<StoodIn> loot)
    {
        switch (where)
        {
            case Character when at.Length == 2 && at[0] >= 0 && at[0] < state.Roster.Characters.Count:
                var pack = state.Roster.Characters[at[0]].Pack;
                if (at[1] >= 0 && at[1] < pack.Count && (pack[at[1]].Code & CodeBits) == savedAs)
                {
                    var stack = pack[at[1]];
                    pack[at[1]] = stack with { Absent = new AbsentItems(id, Math.Min(count ?? stack.Count, stack.Count)) };
                }
                break;
            case Store when at.Length == 2:
                var stores = state.ItemStores.All;
                if (at[0] >= 1 && at[0] <= stores.Count && at[1] >= 0 && at[1] < stores[at[0] - 1].Count
                    && stores[at[0] - 1][at[1]] is var entry && (entry.Code & CodeBits) == savedAs)
                {
                    state.ItemStores.SetAbsent(at[0], at[1], new AbsentItems(id, count ?? entry.Count));
                }
                break;
            case Loot when at.Length == 1:
                loot.Add(new StoodIn(Loot, at, id, savedAs));
                break;
        }
    }

    // <paramref name="count"/> of a pack's stack are the item and the others the party's own: they become a stack of their own, when the pack
    //   has room for one (else they wait, remembered, for a load that finds room)
    private static bool PartOfStack(GameState state, int record, int entry, SavedNewItem item, int savedAs, int count)
    {
        // (record and entry are in the pack: HeldAt found the stack)
        var pack = state.Roster.Characters[record].Pack;
        var stack = pack[entry];
        if ((stack.Code & CodeBits) != savedAs)
        {
            return false;
        }
        if (pack.Stacks >= Pack.Size)
        {
            pack[entry] = stack with { Absent = new AbsentItems(item.Id, count) };
            return true;
        }
        pack[entry] = stack with { Count = stack.Count - count };
        pack.Add(stack with { Code = stack.Code & ~CodeBits | item.Code, Type = item.Type >= 0 ? item.Type : stack.Type, Count = count, Weight = item.Weight });
        return true;
    }

    // the same in a place's store, always in the safe layout of the stores' file, which takes one more entry without losing another place's
    //   (OriginalBehaviour.CompactCache; the game's own rules are not known yet while it loads); with no room there the items wait, remembered
    private static readonly OriginalBehaviour SafeStores = OriginalBehaviour.Of(RulePreset.Fixed);

    //   <paramref name="place"/>: whose store it is, null for a store no place has. Closing one store may give the others new numbers, so the
    //   store's number is asked of the place when its turn comes.
    private static bool PartOfStore(GameState state, Location? place, int saved, int entry, SavedNewItem item, int savedAs, int count)
    {
        var stores = state.ItemStores.All;
        var handle = place?.CacheHandle ?? saved;
        if (handle < 1 || handle > stores.Count || entry < 0 || entry >= stores[handle - 1].Count || (stores[handle - 1][entry].Code & CodeBits) != savedAs)
        {
            return false;
        }
        var held = stores[handle - 1][entry];
        if (place is null || !state.ItemStores.CanPut(place, state.Locations, StoreTable.Of(stores[handle - 1]), item.Code, held.Quality, SafeStores))
        {
            state.ItemStores.SetAbsent(handle, entry, new AbsentItems(item.Id, count));
            return true;
        }
        List<StoredItem> items = [.. stores[handle - 1], held with { Code = held.Code & ~CodeBits | item.Code, Count = count }];
        items[entry] = held with { Count = held.Count - count };
        state.ItemStores.Close(place, items, SafeStores, state.Locations);
        return true;
    }

    /// <summary>
    /// Puts back the new items a companion file's <c>items</c> lists into a game just loaded, for those a played mod adds now
    /// (<paramref name="items"/>): a place that still holds the game item the save wrote there (the entry's own <c>"standIn"</c>, which
    /// is the item's plain item or an older mod's stand-in) takes the new item's number, and a stack the item's weight and type now. So
    /// a mod that changed an item's kind between versions brings its older saves' items back (STANDIN-1, design note §2.4). A new item
    /// of a mod not played now stays the game item, remembered for when its mod is back (<see cref="AbsentIn"/>); of a stack the party has
    /// added its own to meanwhile, only the mod's come back. Returns the number put back; a place that no longer holds that item is a note.
    /// </summary>
    public static int Restore(JsonArray? saved, GameState state, IReadOnlyList<SavedNewItem> items, List<string> notes)
    {
        var restored = 0;
        var stores = state.ItemStores.File;
        var storesChanged = false;
        // what is done once the whole stacks are back: first what leaves every entry where the file says it is (the items of mods not
        //   played, and parts of a store no place has), then the stacks of which only a part is the item, which adds entries and lays the
        //   stores out again
        var remembered = new List<Action>();
        var parts = new List<Action>();
        var loot = new List<StoodIn>();
        var cameBack = false;
        foreach (var node in saved ?? [])
        {
            if (node is not JsonObject one || (string?)one["item"] is not { } id || one["at"] is not JsonArray at || at.Any(n => n?.GetValueKind() != JsonValueKind.Number))
            {
                continue;
            }
            var where = at.Select(n => (int)n!).ToArray();
            var kind = (string?)one["in"];
            int? count = one["count"] is JsonValue c && c.TryGetValue<int>(out var some) ? some : null;
            if (count <= 0)
            {
                continue;
            }
            if (items.FirstOrDefault(i => i.Id == id) is not { } item)
            {
                if (one["standIn"] is JsonValue plain && plain.TryGetValue<int>(out var held))
                {
                    remembered.Add(() => KeepAbsent(state, kind, where, id, held, count, loot));
                }
                continue;
            }
            cameBack |= count is not null;
            // the game item this place was saved as: the entry's own (a save of an older version of the mod may name another)
            var savedAs = one["standIn"] is JsonValue s && s.TryGetValue<int>(out var number) ? number : item.StandIn;
            if (count is { } part && part < HeldAt(state, kind, where))
            {
                var place = kind == Store ? state.Locations.FirstOrDefault(l => l.CacheHandle == where[0]) : null;
                (kind == Store && place is null ? remembered : parts).Add(() =>
                {
                    if (!(kind == Character ? PartOfStack(state, where[0], where[1], item, savedAs, part) : PartOfStore(state, place, where[0], where[1], item, savedAs, part)))
                    {
                        notes.Add(Gone(item, kind, where, savedAs));
                    }
                });
                continue;
            }
            var put = kind switch
            {
                Character when where.Length == 2 => InPack(state, where[0], where[1], item, savedAs, notes),
                Store when where.Length == 2 => InStore(stores, where[0], where[1], item, savedAs, ref storesChanged),
                Loot when where.Length == 1 => InLoot(state.BattleFile?.Loot, where[0], item, savedAs),
                Equipped when where.Length == 2 => InSlot(state, where[0], where[1], item),
                _ => false,
            };
            if (put)
            {
                restored++;
            }
            else
            {
                notes.Add(Gone(item, kind, where, savedAs));
            }
        }
        if (storesChanged)
        {
            state.ItemStores.Load(stores);
        }
        remembered.ForEach(act => act());
        parts.ForEach(act => act());
        if (loot.Count > 0 && state.BattleFile?.Loot is { } piles)
        {
            LootOf.AddOrUpdate(state, new AbsentLoot([.. piles], loot));
        }
        // items back from saves made without their mod are not listed as equipped: the pack tells
        if (cameBack || !(saved ?? []).Any(n => n is JsonObject o && (string?)o["in"] == Equipped))
        {
            EquippedFromPacks(state, items);
        }
        return restored;
    }

    private static string Gone(SavedNewItem item, string? kind, int[] where, int savedAs) =>
        $"the {item.Id} saved at {kind} {string.Join(" ", where)} is no longer item {savedAs} there; the game's item stays";

    // how many items the pack's stack or the store's entry at a listed place holds (0 for none, and for the loot, whose piles are whole)
    private static int HeldAt(GameState state, string? kind, int[] at)
    {
        if (at.Length != 2)
        {
            return 0;
        }
        if (kind == Character)
        {
            return at[0] >= 0 && at[0] < state.Roster.Characters.Count && at[1] >= 0 && at[1] < state.Roster.Characters[at[0]].Pack.Count
                ? state.Roster.Characters[at[0]].Pack[at[1]].Count : 0;
        }
        var stores = state.ItemStores.All;
        return kind == Store && at[0] >= 1 && at[0] <= stores.Count && at[1] >= 0 && at[1] < stores[at[0] - 1].Count ? stores[at[0] - 1][at[1]].Count : 0;
    }

    // a character's pack entry: its record is the roster's character of that number (the party's members are among them)
    private static bool InPack(GameState state, int record, int entry, SavedNewItem item, int savedAs, List<string> notes)
    {
        if (record < 0 || record >= state.Roster.Characters.Count || entry < 0 || entry >= Core.Characters.Character.PackSize)
        {
            return false;
        }
        var pack = state.Roster.Characters[record].Pack;
        var stack = pack[entry];
        if ((stack.Code & CodeBits) != savedAs)
        {
            return false;
        }
        var type = item.Type >= 0 ? item.Type : stack.Type;
        if (type != stack.Type)
        {
            // a member who wore the old type wears it until he equips the item again (the slot keeps the type it was saved with)
            notes.Add($"the {item.Id} saved at character {record} {entry} is now of another kind (type {type}, was {stack.Type}); "
                + "a member who had it equipped equips it again to use it as it is now");
        }
        pack[entry] = stack with { Code = stack.Code & ~CodeBits | item.Code, Type = type, Weight = item.Weight };
        return true;
    }

    private static bool InStore(byte[] stores, int handle, int entry, SavedNewItem item, int savedAs, ref bool changed)
    {
        foreach (var (e, at) in StoreEntries(stores, handle))
        {
            if (e == entry && PutBack(stores.AsSpan(at, StoredSize), item, savedAs, stack: false))
            {
                changed = true;
                return true;
            }
        }
        return false;
    }

    private static bool InLoot(byte[]? loot, int record, SavedNewItem item, int savedAs) =>
        loot is not null && record >= 0 && (record + 1) * StackSize <= loot.Length && PutBack(loot.AsSpan(record * StackSize, StackSize), item, savedAs, stack: true);

    // the saved item's word turned back into the new item's (and a stack's type and weight into the item's now), when the entry still
    //   holds the game item it was saved as
    private static bool PutBack(Span<byte> entry, SavedNewItem item, int savedAs, bool stack)
    {
        var word = entry[0] | entry[1] << 8;
        if ((word & CodeBits) != savedAs)
        {
            return false;
        }
        word = word & ~CodeBits | item.Code;
        entry[0] = (byte)word;
        entry[1] = (byte)(word >> 8);
        if (stack)
        {
            if (item.Type >= 0)
            {
                entry[StackTypeAt] = (byte)item.Type;
            }
            entry[StackWeightAt] = (byte)item.Weight;
        }
        return true;
    }
}
