using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Lands;
using Darklands.Core.Time;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Persistence;

/// <summary>Why a game saved on a mod's map goes on at home.</summary>
public enum LeftAbroad
{
    /// <summary>The companion file, which holds the map, is not there.</summary>
    NoFile,

    /// <summary>It is there but cannot be read.</summary>
    FileNotRead,

    /// <summary>A newer version of this program wrote it.</summary>
    FileNewer,

    /// <summary>It belongs to an earlier game saved under this name.</summary>
    FileOfAnother,

    /// <summary>The map's mod is not played now.</summary>
    ModNotPlayed,

    /// <summary>The mod is played, but no longer has the map.</summary>
    MapGone,

    /// <summary>The map cannot be made.</summary>
    MapNotUsable,

    /// <summary>The rules the game was played with cannot be read, so it goes on with the Original rules, which know one world.</summary>
    RulesNotRead,
}

/// <summary>What became of the map a game was saved on.</summary>
/// <param name="Why">Null: the party is on the map. Else it is at home, in the harbour it sailed from, and the map waits in the companion file.</param>
/// <param name="Map">The map's full name; null when only the .SAV's mark tells of one.</param>
/// <param name="Name">Its name as its author wrote it.</param>
/// <param name="Mod">Its mod as it was when the game was saved.</param>
/// <param name="MovedTo">The city the party was put in, as the place it was in is no longer there; else null.</param>
public sealed record MapLoaded(LeftAbroad? Why, string? Map = null, string? Name = null, ModMark? Mod = null, Location? MovedTo = null);

/// <summary>
/// The mods' maps in a saved game (docs/SAVES.md "A second map"). The .SAV has room for one land and always holds the game's own, with the
/// party in the harbour it sailed from (<see cref="AsAtHome"/>). The companion file's <c>maps</c> keeps the rest:
/// <code>
/// "maps": {
///   "on": { "map": "my-mod:northland", "name": "Northland", "place": "Harbour", "card": 6, "homeLeftOn": [1402, 5, 10, 9],
///           "battle": { "leader": 0, "members": [ "…", … ], "dungeon": { … } } },
///   "lands": { "my-mod:northland": {
///     "party": { "at": "harbour", "square": [40, 112], "leftTheMap": 0 }, "harbour": 0, "leftOn": [1402, 5, 10, 9],
///     "places": { "harbour": { "kind": "city", "reputation": 12, "store": [ … ] } },
///     "events": [ { "record": "…", "location": "harbour" } ], "characters": [ … ], "values": { … }, "journal": [ … ],
///     "lastDungeon": { "at": "old-mine", "levels": 1 }, "lastCastle": 0, "field": { … } } },
///   "moreEvents": [ "…" ]
/// }
/// </code>
/// Places go by their authors' names (<see cref="MapPlaces"/>), and only what differs from the map's own file is written, so the next version
/// of a mod may change everything the party has not touched.
/// <para>
/// What is there of a map, a place or a person that is not there now is kept as it was read and written into every later save: it comes back
/// with the mod, or with the next version that has the place again.
/// </para>
/// </summary>
/// <remarks>New code (no original): the 1.3 mods' second map. A game that has been to no map writes none of this.</remarks>
internal static class MapSaves
{
    // ---- the mark in the .SAV ----

    /// <summary>The bytes of the mark.</summary>
    public const int MarkSize = 2;

    /// <summary>
    /// Where the mark stands: the last two of the header's spare bytes, after the rules record. The original reads and discards them. It is
    /// written only into a game saved on a map, so that the player can be told where the party was when the companion file is lost.
    /// </summary>
    private const int MarkAt = SaveFile.HeaderSize - MarkSize;

    private static ReadOnlySpan<byte> MarkBytes => "MP"u8;

    /// <summary>Marks the bytes of a .SAV as a game saved on a map.</summary>
    public static void Mark(byte[] sav) => MarkBytes.CopyTo(sav.AsSpan(MarkAt));

    /// <summary>Whether the header has the mark.</summary>
    public static bool IsMarked(ReadOnlySpan<byte> header) => header.Length >= SaveFile.HeaderSize && header.Slice(MarkAt, MarkSize).SequenceEqual(MarkBytes);

    // ---- what waits for its mod ----

    // of a map that is not there, its whole entry; of one that is, the parts that have no place in it now. By full name, as JSON text
    private static readonly ConditionalWeakTable<GameState, Dictionary<string, string>> Asleep = new();

    // the lists and objects of a land's entry of which single parts can sleep
    private const string Places = "places", Events = "events", Values = "values", Journal = "journal";

    /// <summary>The game remembers a map: its companion file needs <c>maps</c>.</summary>
    public static bool Has(GameState state) =>
        state.Data.Map is not null || state.Lands.All.Any(l => l.Map is not null) || state.Lands.EventsWaiting.Count > 0 || Asleep.TryGetValue(state, out var kept) && kept.Count > 0;

    // ---- writing ----

    /// <summary>
    /// The first half, taken while the game is still on the map: where the party is there, and the battle under way (its battlefield is
    /// among the land's own things). Null at home.
    /// </summary>
    public static JsonObject? OnToJson(GameState state, Battle? battle, SaveMods? mods)
    {
        if (state.Data.Map is not { } map)
        {
            return null;
        }
        mods ??= new SaveMods();
        var on = new JsonObject
        {
            ["map"] = map.FullName, ["name"] = map.Name, ["place"] = OriginalSaves.PlaceName(state), ["card"] = mods.CardToJson(state.CurrentCard), ["homeLeftOn"] = DateToJson(state.Lands.Home!.LeftOn),
        };
        // in the cards a mod's encounter on the road or its event on a date started
        if (ModStates.EncounterUnderWay(state))
        {
            on["encounterUnderWay"] = true;
        }
        if (ModStates.CameByShip(state))
        {
            on["byShip"] = true;
        }
        // the river pirates came first: a mod's arrival is still to come
        if (ModStates.ArrivalToCome(state))
        {
            on["arrivalToCome"] = true;
        }
        if (ModStates.Interrupted(state) is { } menu)
        {
            on["interrupted"] = new JsonObject { ["card"] = mods.CardToJson(menu.Card), ["previous"] = mods.CardToJson(menu.Previous) };
        }
        if (battle is not null && state.BattleFile is { } file)
        {
            // the order the party marches in is the battle's while it runs, as in a battle at home (OriginalSaves.Write)
            file.Variables.AsSpan(BattleVariables.MarchingOrder, state.MarchingOrder.Length).CopyTo(state.MarchingOrder);
            on["battle"] = new JsonObject
            {
                ["leader"] = battle.Leader,
                ["members"] = new JsonArray([.. Enumerable.Range(0, Combatant.PartySlots).Select(slot => slot < state.Party.Slots.Count
                    && battle[slot].Member is { } member && member == state.Party.Slots[slot]
                        ? (JsonNode)JsonValue.Create(Convert.ToHexString(OriginalSaves.PartyRecordInBattle(member, battle[slot]).AsSpan(0, CombatantRecords.Size)))! : null)]),
            };
            // sent into it by a card of a mod
            if (DungeonSaves.VisitToJson(state, mods) is { } visit)
            {
                visit.Remove("field");
                on["battle"]!["dungeon"] = visit;
            }
        }
        return on;
    }

    /// <summary>Where the party is in a companion file this program would use, for the list of saved games: the names of the place and the map, null: at home.</summary>
    public static (string Place, string Map, string Name)? WhereIn(string json) =>
        JsonNode.Parse(json) is JsonObject file && CompanionShape.Fault(file) is null && file["maps"]?["on"] is JsonObject on && on["map"] is { } map
            ? ((string?)on["place"] ?? "", (string)map!, (string?)on["name"] ?? (string)map!) : null;

    /// <summary>
    /// The <c>maps</c> of a game being saved, or null when it remembers none. The state is at home, or shown as at home by
    /// <paramref name="away"/>; <paramref name="on"/> is what <see cref="OnToJson"/> gave before.
    /// </summary>
    public static JsonObject? ToJson(GameState state, AsAtHome? away, JsonObject? on, SaveMods? mods, MapPlaces names)
    {
        mods ??= new SaveMods();
        var kept = Asleep.GetValue(state, _ => new(StringComparer.Ordinal));
        var lands = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var land in state.Lands.All.Append(away?.Here).OfType<LandAway>().Where(l => l.Map is not null))
        {
            var one = LandToJson(state, land, mods, names);
            // the land the party is in has it too, left today for the harbour where the .SAV has the party: without its mod the game goes on
            //   from there, and whoever was left on the map is looked for there, wherever the party is when the mod is back
            (one["leftOn"], one["harbour"]) = land == away?.Here ? (DateToJson(state.Date), state.CurrentLocation) : (DateToJson(land.LeftOn), land.Harbour);
            if (kept.TryGetValue(land.Map!, out var parts))
            {
                AddKept(one, JsonNode.Parse(parts)!.AsObject());
            }
            lands[land.Map!] = one;
        }
        foreach (var (map, json) in kept)
        {
            lands.TryAdd(map, JsonNode.Parse(json)!.AsObject());
        }
        var maps = new JsonObject();
        if (on is not null)
        {
            maps["on"] = on;
        }
        if (lands.Count > 0)
        {
            maps["lands"] = new JsonObject(lands.Select(l => KeyValuePair.Create(l.Key, (JsonNode?)l.Value)));
        }
        // the party's own events the .SAV has no room for
        if ((away?.NotFitting ?? state.Lands.EventsWaiting) is { Count: > 0 } more)
        {
            var brews = new List<BrewOfNewPotion>();
            var putBack = NewFormulaSaves.BrewsAsBase(more, mods.NewPotions, brews);
            maps["moreEvents"] = new JsonArray([.. more.Select(e => (JsonNode)JsonValue.Create(Convert.ToHexString(EventRecords.Write(e)))!)]);
            putBack();
            if (brews.Count > 0)
            {
                maps["moreBrews"] = NewFormulaSaves.BrewsToJson(brews);
            }
        }
        return maps.Count > 0 ? maps : null;
    }

    // everything of a map the party has been to
    private static JsonObject LandToJson(GameState state, LandAway land, SaveMods mods, MapPlaces names)
    {
        var map = land.Data.Map!;
        var party = new JsonObject { ["square"] = new JsonArray(land.Square.X, land.Square.Y), ["leftTheMap"] = land.OnTheMap.LeaveMode };
        if (map.IdOf(land.Place) is { } at)
        {
            party["at"] = at;
            party["standsAt"] = SquareOf(land.Places[land.Place]);
        }
        var one = new JsonObject { ["party"] = party };
        var stores = new ItemStores();
        stores.PutBack(land.Stores);
        var places = new JsonObject();
        foreach (var place in land.Places)
        {
            if (map.IdOf(place.Index) is { } id && PlaceToJson(stores, place, map.Places[place.Index].Kind, mods) is { } changed)
            {
                places[id] = changed;
            }
        }
        Add(one, Places, places);
        Add(one, Events, new JsonArray([.. land.Events.OrderBy(e => e.Slot).Select(e => (JsonNode)EventToJson(state, map, e.Event))]));
        Add(one, "characters", new JsonArray([.. state.Roster.Characters.Select((c, i) => (Who: c, At: i))
            .Where(c => c.Who.RosterMap == map.FullName && !state.Roster.PartySlots.Contains(c.At) && map.IdOf(c.Who.RosterLocation) is not null)
            .Select(c => (JsonNode)new JsonObject
            {
                ["at"] = c.At, ["in"] = map.IdOf(c.Who.RosterLocation), ["square"] = SquareOf(land.Places[c.Who.RosterLocation]), ["name"] = c.Who.Name, ["short"] = c.Who.ShortName,
            })]));
        Add(one, Values, ValuesToJson(state, map, land));
        if (QuestJournals.Find(state) is { } journal)
        {
            Add(one, Journal, QuestJournalSaves.EntriesToJson(journal.Entries.Where(e => QuestJournalSaves.IsOfALand(e, map.FullName)), names));
        }
        if (land.Battlefield is not { LastLocation: 0, ClearedLevels: 0 } || land.BattleFile is not null)
        {
            var dungeon = new JsonObject { ["levels"] = land.Battlefield.ClearedLevels };
            if (map.IdOf(land.Battlefield.LastLocation) is { } last)
            {
                dungeon["at"] = last;
            }
            one["lastDungeon"] = dungeon;
        }
        if (land.LastCastleFlags != 0)
        {
            one["lastCastle"] = land.LastCastleFlags;
        }
        if (land.BattleFile is { Levels.Count: > 0 } field)
        {
            one["field"] = DungeonSaves.FieldToJson(field, mods);
        }
        return one;
    }

    private static void Add(JsonObject one, string name, JsonNode part)
    {
        if (part is JsonArray { Count: > 0 } or JsonObject { Count: > 0 })
        {
            one[name] = part;
        }
    }

    private static JsonArray SquareOf(Location place) => new(place.X, place.Y);

    private static JsonArray DateToJson(GameDate date) => new(date.Year, date.Month, date.Day, date.Hour);

    // the fields of a place's record that the game changes: name in the file, value
    private static IEnumerable<(string Name, int Value)> Fields(Location p) =>
        [("icon", p.Icon), ("noticed", p.NoticeRange), ("reputation", p.Reputation), ("flags", p.Flags), ("mark", p.Mark)];

    /// <summary>What differs from the place as the map's own file has it (its record as it was read), or null: nothing.</summary>
    private static JsonObject? PlaceToJson(ItemStores stores, Location place, string kind, SaveMods mods)
    {
        var file = LocationRecords.Read(place.Index, place.OriginalRecord ?? throw new InvalidOperationException($"place {place.Index} of a map has no record of its file"));
        var one = new JsonObject();
        foreach (var ((name, now), (_, then)) in Fields(place).Zip(Fields(file)))
        {
            if (now != then)
            {
                one[name] = now;
            }
        }
        if (place.ArrivalCard != file.ArrivalCard)
        {
            one["arrivalCard"] = mods.CardToJson(place.ArrivalCard);
        }
        if (place.EncounterCard != file.EncounterCard)
        {
            one["encounterCard"] = mods.CardToJson(place.EncounterCard);
        }
        if (!place.LocalValues.SequenceEqual(file.LocalValues))
        {
            one["localValues"] = Numbers(place.LocalValues);
        }
        if (!place.Recorded.SequenceEqual(file.Recorded))
        {
            one["recorded"] = Numbers(place.Recorded);
        }
        if (NewPlaceStores.ToJson(stores, place, mods.NewItems) is { } things)
        {
            one["store"] = things;
        }
        if (one.Count == 0)
        {
            return null;
        }
        one["kind"] = kind;
        return one;
    }

    private static JsonArray Numbers(int[] values) => new([.. values.Select(v => (JsonNode)JsonValue.Create(v))]);

    // the event's record, and beside it the name of every place in it and the person its number means: these win over the numbers
    private static JsonObject EventToJson(GameState state, MapInfo map, TimedEvent e)
    {
        var one = new JsonObject { ["record"] = Convert.ToHexString(EventRecords.Write(e)) };
        foreach (var word in EventPlaces.Of(e))
        {
            if (map.IdOf(EventPlaces.Read(e, word)) is { } id)
            {
                one[NameOf(word)] = id;
            }
        }
        if (TravellingEvents.NamesACharacter(e) && e.Type >= 0 && e.Type < state.Roster.Characters.Count)
        {
            var who = state.Roster.Characters[e.Type];
            one["who"] = new JsonObject { ["name"] = who.Name, ["short"] = who.ShortName };
        }
        return one;
    }

    private static string NameOf(EventPlaceWord word) => word switch
    {
        EventPlaceWord.Location => "location",
        EventPlaceWord.Value => "value",
        EventPlaceWord.Data1 => "data1",
        _ => "data2",
    };

    // the mods' values per place, by mod: { "my-mod": { "places": { "harbour": { "met": 1 } }, "until": { "harbour/met": hour } } }
    private static JsonObject ValuesToJson(GameState state, MapInfo map, LandAway land)
    {
        var all = new JsonObject();
        var now = ModStates.HourNumber(state.Date);
        foreach (var (mod, values) in land.ModValues.OrderBy(v => v.Key, StringComparer.Ordinal))
        {
            var (places, until) = (new JsonObject(), new JsonObject());
            foreach (var (number, held) in values.Places.OrderBy(p => p.Key))
            {
                var one = new JsonObject();
                foreach (var (name, value) in held.OrderBy(h => h.Key, StringComparer.Ordinal))
                {
                    var ends = values.Until.TryGetValue(ModState.Key(name, number), out var hour);
                    if (map.IdOf(number) is not { } id || (ends && hour <= now))
                    {
                        continue;
                    }
                    one[name] = value;
                    if (ends)
                    {
                        until[$"{id}/{name}"] = hour;
                    }
                }
                if (one.Count > 0)
                {
                    places[map.IdOf(number)!] = one;
                }
            }
            if (places.Count > 0)
            {
                all[mod] = new JsonObject { ["places"] = places, ["until"] = until };
            }
        }
        return all;
    }

    // A name may have stood for places of several kinds, one after another ("village", then "castle"): the entry is what the game remembers of
    //   the newest, and its "was" the older ones, each a whole entry.
    private const string Was = "was";

    private static List<JsonObject> Versions(JsonObject entry)
    {
        var newest = (JsonObject)entry.DeepClone();
        newest.Remove(Was);
        return [newest, .. (entry[Was] as JsonArray ?? []).Select(v => (JsonObject)v!.DeepClone())];
    }

    private static JsonObject Together(List<JsonObject> versions)
    {
        if (versions.Count > 1)
        {
            versions[0][Was] = new JsonArray([.. versions.Skip(1)]);
        }
        return versions[0];
    }

    // puts the sleeping parts of a map that is there beside what was just written of it; what is there now is not overwritten
    private static void AddKept(JsonObject one, JsonObject kept)
    {
        foreach (var name in new[] { Events, Journal })
        {
            if (kept[name] is JsonArray more)
            {
                var list = one[name] as JsonArray ?? [];
                one[name] = list;
                foreach (var part in more)
                {
                    list.Add(part?.DeepClone());
                }
            }
        }
        foreach (var name in new[] { Places, Values })
        {
            if (kept[name] is JsonObject more)
            {
                var all = one[name] as JsonObject ?? [];
                one[name] = all;
                foreach (var (key, part) in more)
                {
                    if (!all.ContainsKey(key))
                    {
                        all[key] = part?.DeepClone();
                    }
                    else if (name == Places)
                    {
                        // its author made another place of it, and the party has changed that one as well
                        all[key] = Together([.. Versions((JsonObject)all[key]!), .. Versions((JsonObject)part!)]);
                    }
                }
            }
        }
    }

    /// <summary>
    /// A party member's record in the .SAV of a game saved in a battle on a map: what the fight has changed, but on the feet and out of the
    /// fight, as the .SAV has the party in its harbour. The record of the fight itself is in the companion file.
    /// </summary>
    public static byte[] GotAway(Character member, Combatant c)
    {
        var record = OriginalSaves.PartyRecordInBattle(member, c);
        // where it waits, for where it stands on the screen; the action and the target are cleared as at the end of any battle
        RecordBytes.PutWord(record, CharacterRecords.RosterLocationAt, member.RosterLocation);
        record[ActionAt] = record[ActionAt + 1] = 0;
        record[TargetAt] = 0xFF;
        if (c.Status is CharacterStatus.Unconscious or CharacterStatus.Dead)
        {
            record[StatusAt] = (byte)CharacterStatus.Able;
            record[AttributesAt + (int)Core.Characters.Attribute.Endurance] = Math.Max((byte)1, record[AttributesAt + (int)Core.Characters.Attribute.Endurance]);
            record[AttributesAt + (int)Core.Characters.Attribute.Strength] = Math.Max((byte)1, record[AttributesAt + (int)Core.Characters.Attribute.Strength]);
        }
        return record;
    }

    // offsets in a member's record (CombatantRecords)
    private const int ActionAt = 0x10, StatusAt = 0x14, TargetAt = 0x4A, AttributesAt = 0x5D;

    // ---- reading ----

    /// <summary>
    /// Gives a game just read from its .SAV, and with all else of its companion file put back, its maps; and puts the party onto the one it
    /// was saved on. Null: the game was saved at home.
    /// </summary>
    /// <param name="savedWith">The mods the game was saved with.</param>
    /// <param name="cardNow">The number a saved card runs under now, or null.</param>
    /// <param name="rules">The rules the game goes on with, or null when they do not matter (a tester's program, which records none).</param>
    public static MapLoaded? Restore(JsonObject saved, GameState state, SaveMods? mods, IReadOnlyList<ModMark> savedWith, Func<JsonNode?, int?> cardNow,
        OriginalBehaviour? rules, List<string> notes)
    {
        mods ??= new SaveMods();
        var kept = Asleep.GetValue(state, _ => new(StringComparer.Ordinal));
        var on = saved["on"] as JsonObject;
        var onMap = (string?)on?["map"];
        LeftAbroad? why = null;
        LandAway? there = null;
        Location? movedTo = null;
        foreach (var (map, node) in saved["lands"] as JsonObject ?? [])
        {
            if (node is not JsonObject one)
            {
                continue;
            }
            var (files, problem) = FilesOf(map, mods, notes);
            // the Original rules know one world, and they are what a game goes on with whose own cannot be read
            if (map == onMap && files is not null && rules is not null && !LandChange.AllowedWith(rules))
            {
                (files, problem) = (null, LeftAbroad.RulesNotRead);
            }
            if (files is null)
            {
                kept[map] = one.ToJsonString();
                notes.Add($"the map {map} is not there now ({problem}): what the game remembers of it is kept, and comes back with it");
                why = map == onMap ? problem : why;
                continue;
            }
            var (land, asleep, moved) = LandFromJson(one, state, files, mods, cardNow, notes);
            if (asleep.Count > 0)
            {
                kept[map] = asleep.ToJsonString();
            }
            if (map == onMap)
            {
                (there, movedTo) = (land, moved);
            }
            else
            {
                state.Lands.Put(land);
            }
        }
        if (on is not null && onMap is not null)
        {
            if (there is not null)
            {
                LandChange.TakeUp(state, there, DateFromJson(on["homeLeftOn"]) ?? state.Date);
                state.CurrentCard = movedTo is not null ? AsAtHome.MenuOf(state, movedTo.Index, docks: false)
                    : cardNow(on["card"]) ?? state.Here?.ArrivalCard ?? OriginalSaves.MapCard;
                if (movedTo is null)
                {
                    TakeUpCards(on, state, cardNow);
                    TakeUpBattle(on["battle"] as JsonObject, state, mods, [.. savedWith.Select(m => m.Id)], notes);
                }
            }
        }
        WaitingEvents(saved, state, mods, notes);
        state.Lands.PutWaitingEvents(state);
        return onMap is null ? null
            : new(there is null ? why ?? LeftAbroad.FileNotRead : null, onMap, (string?)on!["name"], savedWith.FirstOrDefault(m => onMap.StartsWith(m.Id + ":", StringComparison.Ordinal)), movedTo);
    }

    // the map's files, or why there are none
    private static (LandFiles? Files, LeftAbroad? Why) FilesOf(string map, SaveMods mods, List<string> notes)
    {
        if (!mods.Maps.TryGetValue(map, out var make))
        {
            return (null, mods.Active.Any(m => map.StartsWith(m.Id + ":", StringComparison.Ordinal)) ? LeftAbroad.MapGone : LeftAbroad.ModNotPlayed);
        }
        try
        {
            return (make(), null);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // (the player's notice sends to the log for the reason)
            notes.Add($"the map {map} cannot be made: {e.GetType().Name}: {e.Message}");
            return (null, LeftAbroad.MapNotUsable);
        }
    }

    // one map as it was left, the parts of it that have no place there now, and the city the party is put in when its own place is gone
    private static (LandAway Land, JsonObject Asleep, Location? MovedTo) LandFromJson(JsonObject saved, GameState state, LandFiles files, SaveMods mods,
        Func<JsonNode?, int?> cardNow, List<string> notes)
    {
        var map = files.Data.Map!;
        var places = files.Places();
        var asleep = new JsonObject();
        void Sleep(string list, string? key, JsonNode part)
        {
            if (key is null)
            {
                var all = asleep[list] as JsonArray ?? [];
                asleep[list] = all;
                all.Add(part.DeepClone());
            }
            else
            {
                var all = asleep[list] as JsonObject ?? [];
                asleep[list] = all;
                all[key] = part.DeepClone();
            }
        }

        var stores = new ItemStores();
        foreach (var (id, node) in saved[Places] as JsonObject ?? [])
        {
            if (node is not JsonObject entry)
            {
                continue;
            }
            // a place of another kind is another place, whatever its name
            var others = Versions(entry);
            var one = map.NumberOf(id) is { } there ? others.Find(v => (string?)v["kind"] == map.Places[there].Kind) : null;
            if (one is not null)
            {
                others.Remove(one);
            }
            if (others.Count > 0)
            {
                notes.Add($"the map {map.FullName} has no {string.Join(" or ", others.Select(v => (string?)v["kind"]))} \"{id}\" now: what the game remembers of it is kept, and comes back with it");
                Sleep(Places, id, Together(others));
            }
            if (one is null || map.NumberOf(id) is not { } number)
            {
                continue;
            }
            PlaceFromJson(one, places[number], cardNow);
            if (one["store"] is { } things)
            {
                NewPlaceStores.PutBack(stores, places, places[number], id, things, mods.NewItems, notes);
            }
        }

        // the slots the party's own events do not have: they keep theirs, so the next saved game has them in the same order
        var taken = state.Events.All().Where(e => TravellingEvents.Travels(e.Event)).Select(e => e.Slot).ToHashSet();
        var free = Enumerable.Range(0, EventLog.Capacity).Where(s => !taken.Contains(s)).GetEnumerator();
        var events = new List<(int, TimedEvent)>();
        foreach (var node in saved[Events] as JsonArray ?? [])
        {
            var record = (JsonObject)node!;
            var e = EventRecords.Read(Convert.FromHexString((string)record["record"]!));
            if (!PlaceEvent(e, record, map))
            {
                Sleep(Events, null, record);
                notes.Add($"an event of the map {map.FullName} (kind 0x{e.Kind:X2}) is about a place it does not have now: it is kept, and comes back with the place");
            }
            else if (TravellingEvents.NamesACharacter(e) && !FindPerson(e, record["who"] as JsonObject, state))
            {
                notes.Add($"an event of the map {map.FullName} (kind 0x{e.Kind:X2}) is about somebody who is no longer in the game: it is over");
            }
            else if (free.MoveNext())
            {
                events.Add((free.Current, e));
            }
        }

        MapQuests.OpenStoryPlaces(map, places, events.Any(e => e.Item2 is { Kind: EventKinds.Quest, Tag: Quests.Sabbat }));

        var harbour = Whole(saved["harbour"]) ?? state.CurrentLocation;
        foreach (var node in saved["characters"] as JsonArray ?? [])
        {
            CharacterFromJson((JsonObject)node!, state, map, places, harbour, notes);
        }
        if (saved[Journal] is JsonArray journal)
        {
            QuestJournalSaves.AddEntries(state, journal, mods.MapPlaces, entry => Sleep(Journal, null, entry), notes);
        }
        var values = ValuesFromJson(saved[Values] as JsonObject ?? [], map, mods, ModStates.HourNumber(state.Date), (mod, one) => Sleep(Values, mod, one), notes);

        var party = saved["party"] as JsonObject ?? [];
        var (place, square, movedTo) = PartyFromJson(party, map, places, files);
        var dungeon = saved["lastDungeon"] as JsonObject;
        var last = map.NumberOf((string?)dungeon?["at"]);
        var land = new LandAway
        {
            Data = files.Data, Places = places, Events = events, Stores = stores.Contents(), ModValues = values,
            // (its cleared levels are of a place that is there)
            Battlefield = (last ?? (dungeon is null ? 0 : GameState.Wilderness), dungeon is not null && last is null ? 0 : Whole(dungeon?["levels"]) ?? 0, 0),
            BattleFile = saved["field"] is { } field ? DungeonSaves.FieldFromJson(field, mods) : null,
            LastCastleFlags = Whole(saved["lastCastle"]) ?? 0, OnTheMap = (0, Whole(party["leftTheMap"]) ?? 0),
            Place = place, Square = square, LeftOn = DateFromJson(saved["leftOn"]) ?? state.Date, Harbour = harbour,
        };
        return (land, asleep, movedTo);
    }

    private static void PlaceFromJson(JsonObject saved, Location place, Func<JsonNode?, int?> cardNow)
    {
        place.Icon = Whole(saved["icon"]) ?? place.Icon;
        place.NoticeRange = Whole(saved["noticed"]) ?? place.NoticeRange;
        place.Reputation = Whole(saved["reputation"]) ?? place.Reputation;
        place.Flags = Whole(saved["flags"]) & 0xFF ?? place.Flags;
        place.Mark = Whole(saved["mark"]) ?? place.Mark;
        // (a card no mod played now has leaves the place's own)
        place.ArrivalCard = cardNow(saved["arrivalCard"]) ?? place.ArrivalCard;
        place.EncounterCard = cardNow(saved["encounterCard"]) ?? place.EncounterCard;
        for (var k = 0; k < 3; k++)
        {
            place.LocalValues[k] = Whole((saved["localValues"] as JsonArray)?[k]) ?? place.LocalValues[k];
            place.Recorded[k] = Whole((saved["recorded"] as JsonArray)?[k]) ?? place.Recorded[k];
        }
    }

    // gives the event the numbers its places have now; false: one of them is not there
    private static bool PlaceEvent(TimedEvent e, JsonObject saved, MapInfo map)
    {
        foreach (var word in EventPlaces.Of(e).ToList())
        {
            if ((string?)saved[NameOf(word)] is not { } id)
            {
                continue;
            }
            if (map.NumberOf(id) is not { } now)
            {
                return false;
            }
            EventPlaces.Write(e, word, now);
        }
        return true;
    }

    // the roster's number of the person an event names: as saved while it is still that person, else whoever has the names, if only one has
    private static bool FindPerson(TimedEvent e, JsonObject? who, GameState state)
    {
        if (who is null)
        {
            return true;
        }
        var number = PersonOf(who, e.Type, state);
        e.Type = number ?? e.Type;
        return number is not null;
    }

    private static int? PersonOf(JsonObject who, int number, GameState state)
    {
        bool Is(int i) => i >= 0 && i < state.Roster.Characters.Count && state.Roster.Characters[i] is var c && c.Name == (string?)who["name"] && c.ShortName == (string?)who["short"];
        if (Is(number))
        {
            return number;
        }
        var all = Enumerable.Range(0, state.Roster.Characters.Count).Where(Is).ToList();
        return all.Count == 1 ? all[0] : null;
    }

    // somebody left on the map waits there again: only if it is the same person, still in the harbour where the .SAV had them, and not in the
    //   party. Where the place is gone they wait in the city nearest to it
    private static void CharacterFromJson(JsonObject saved, GameState state, MapInfo map, List<Location> places, int harbour, List<string> notes)
    {
        if (PersonOf(saved, Whole(saved["at"]) ?? -1, state) is not { } number || state.Roster.PartySlots.Contains(number)
            || state.Roster.Characters[number] is not { RosterMap: null } who || who.RosterLocation != harbour)
        {
            notes.Add($"a character left on the map {map.FullName} has gone elsewhere since, and stays there");
            return;
        }
        who.RosterMap = map.FullName;
        who.RosterLocation = map.NumberOf((string?)saved["in"]) ?? NearestCity(places, map, SquareFromJson(saved["square"]) ?? default);
    }

    // the mods' values per place: of a mod not played now, and of a place that is not there, they sleep; a value no longer declared is dropped
    private static Dictionary<string, ModPlaceValues> ValuesFromJson(JsonObject saved, MapInfo map, SaveMods mods, int hour, Action<string, JsonObject> sleep, List<string> notes)
    {
        var all = new Dictionary<string, ModPlaceValues>(StringComparer.Ordinal);
        foreach (var (mod, node) in saved)
        {
            if (node is not JsonObject one)
            {
                continue;
            }
            if (mods.Active.All(m => m.Id != mod))
            {
                sleep(mod, one);
                continue;
            }
            var declared = mods.State.GetValueOrDefault(mod) ?? [];
            // (a mod's state has the ways to write a value and its end)
            var values = new ModState();
            foreach (var (id, held) in one["places"] as JsonObject ?? [])
            {
                foreach (var (name, value) in held as JsonObject ?? [])
                {
                    if (map.NumberOf(id) is not { } number || !declared.Any(d => d.Name == name && d.PerPlace) || Whole(value) is not { } now)
                    {
                        notes.Add($"{mod}: its value \"{name}\" of the place \"{id}\" of {map.FullName} has no place now, or is no longer declared; it is dropped");
                    }
                    else if (Whole(one["until"]?[$"{id}/{name}"]) is not { } end || end > hour)
                    {
                        values.Write(name, number, Math.Clamp(now, -ModState.MaxCounter, ModState.MaxCounter), Whole(one["until"]?[$"{id}/{name}"]));
                    }
                }
            }
            if (values.Places.Count > 0)
            {
                all[mod] = new(values.Places, values.Until);
            }
        }
        return all;
    }

    // where the party is: in its place, wherever that stands now, or on its square of the travel map; else in the city nearest to it
    private static (int Place, MapPosition Square, Location? MovedTo) PartyFromJson(JsonObject saved, MapInfo map, List<Location> places, LandFiles files)
    {
        var square = SquareFromJson(saved["square"]) ?? default;
        if (saved["at"] is { } at)
        {
            if (map.NumberOf((string?)at) is { } number)
            {
                return (number, SquareFromJson(saved["standsAt"]) == places[number].Position ? square : places[number].Position, null);
            }
        }
        else if (square.X >= 0 && square.Y >= 0 && square.X < map.Columns && square.Y < map.Rows && files.CanStand?.Invoke(square.X, square.Y) != false)
        {
            return (GameState.Wilderness, square, null);
        }
        var city = places[NearestCity(places, map, square)];
        return (city.Index, city.Position, city);
    }

    private static int NearestCity(List<Location> places, MapInfo map, MapPosition square) =>
        places.Take(map.CityCount).MinBy(c => Math.Max(Math.Abs(c.X - square.X), Math.Abs(c.Y - square.Y)))!.Index;

    // the cards of a mod's encounter or event go on, when the card the game was saved at still runs
    private static void TakeUpCards(JsonObject on, GameState state, Func<JsonNode?, int?> cardNow)
    {
        var card = cardNow(on["card"]);
        // an arrival by ship goes on at the game's own cards too: the river pirates' (0x11A), and the wharf's (0x5A) after it
        ModStates.SetArrivalToCome(state, card is 0x11A or 0x5A && on["arrivalToCome"]?.GetValueKind() == JsonValueKind.True);
        ModStates.SetCameByShip(state, card is > OriginalSaves.LastOriginalCard or 0x5A && on["byShip"]?.GetValueKind() == JsonValueKind.True);
        if (card is not > OriginalSaves.LastOriginalCard)
        {
            return;
        }
        ModStates.SetEncounterUnderWay(state, on["encounterUnderWay"]?.GetValueKind() == JsonValueKind.True);
        if (on["interrupted"] is JsonObject menu)
        {
            ModStates.SetInterrupted(state, new InterruptedMenu(cardNow(menu["card"]) ?? OriginalSaves.MapCard, cardNow(menu["previous"]) ?? OriginalSaves.MapCard));
        }
    }

    // the battle goes on: as a game saved in a battle at home is read (OriginalSaves.Read), from the companion file
    private static void TakeUpBattle(JsonObject? saved, GameState state, SaveMods mods, IReadOnlyList<string> savedWith, List<string> notes)
    {
        if (saved is null)
        {
            return;
        }
        if (state.BattleFile is not { } field)
        {
            notes.Add("the battle the game was saved in cannot be read: the party has got away from it");
            return;
        }
        var variables = field.Variables.AsSpan();
        state.Battlefield.ClearedLevels = RecordBytes.Word(variables, BattleVariables.ClearedLevels);
        variables.Slice(BattleVariables.MarchingOrder, state.MarchingOrder.Length).CopyTo(state.MarchingOrder);
        state.LastCastleFlags = RecordBytes.Word(variables, BattleVariables.LastCastleFlags);
        state.Party.LeaderIndex = Whole(saved["leader"]) ?? state.Party.LeaderIndex;
        var members = saved["members"] as JsonArray ?? [];
        for (var slot = 0; slot < members.Count && slot < state.Party.Slots.Count; slot++)
        {
            if ((string?)members[slot] is not { } hex || state.Party.Slots[slot] is not { OriginalRecord: { } record } member)
            {
                continue;
            }
            var fighting = Convert.FromHexString(hex);
            member.OriginalRecord = [.. fighting, .. record.AsSpan(fighting.Length)];
            // the fields GotAway wrote otherwise into the .SAV, and the roster's word, which is the screen's column in a battle
            member.Status = (CharacterStatus)fighting[StatusAt];
            member.RosterLocation = RecordBytes.Word(fighting, 0);
            for (var k = 0; k < Character.AttributeCount; k++)
            {
                member.Attributes[k] = fighting[AttributesAt + k];
            }
        }
        state.ResumeBattle = true;
        DungeonSaves.RestoreVisit(saved["dungeon"], state, mods, savedWith, notes);
    }

    private static void WaitingEvents(JsonObject saved, GameState state, SaveMods mods, List<string> notes)
    {
        var more = (saved["moreEvents"] as JsonArray ?? []).Select(hex => EventRecords.Read(Convert.FromHexString((string)hex!))).ToList();
        NewFormulaSaves.RestoreBrews(saved["moreBrews"] as JsonArray, more, mods.NewPotions, mods.Active, notes);
        state.Lands.EventsWaiting.AddRange(more);
    }

    // ---- small parts ----

    private static int? Whole(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    private static MapPosition? SquareFromJson(JsonNode? node) => node is JsonArray { Count: 2 } at && Whole(at[0]) is { } x && Whole(at[1]) is { } y ? new(x, y) : null;

    private static GameDate? DateFromJson(JsonNode? node) =>
        node is JsonArray { Count: 4 } d && Whole(d[0]) is { } year && Whole(d[1]) is { } month && Whole(d[2]) is { } day && Whole(d[3]) is { } hour ? new((short)hour, (short)day, (short)month, (short)year) : null;
}
