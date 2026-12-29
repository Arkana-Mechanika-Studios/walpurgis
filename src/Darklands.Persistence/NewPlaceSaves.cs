using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Persistence;

/// <summary>
/// The played mods' new places in a saved game (docs/MODS.md "New places"). The .SAV holds the game's 414 places and names no other: a
/// party inside a new place is written as standing on the map at the place's square, which is where the game goes on without the mod. The
/// companion file's <c>newPlaces</c> keeps the rest, by the places' own ids, so an updated mod may change their order:
/// <code>
/// "newPlaces": {
///   "party": "old-mill:mill", "atArrival": true, "battle": "old-mill:mill",
///   "places": { "old-mill:mill": { "reputation": 5, "flags": 0, "mark": 0, "localValues": [25, 25, 25], "recorded": [0, 0, 0],
///     "cacheHandle": 3, "store": [ … ], "events": [ "…" ], "characters": [ { "at": 7, "in": 31, "name": "…", "short": "…" } ] } }
/// }
/// </code>
/// A character left there is named by the roster's number, the city the .SAV has the character in, and the names: only somebody who is still
/// that person, still there and not in the party goes back to the place. Older files have the number alone.
/// Only a place with something to remember is listed. What the place is (its name, its square, its cards) always comes from the mod.
/// </summary>
/// <remarks>
/// New code (no original). Without a new place the .SAV and the companion file are written exactly as before. What is kept for a place no
/// loaded mod adds is written again by every save and comes back with the mod. The things left in a new place are listed too
/// (<see cref="NewPlaceStores"/>): the .SAV's stores hold them, but lose a store no place of the game names.
/// </remarks>
internal static class NewPlaceSaves
{
    // what the companion file kept for places no loaded mod adds, as JSON text by place id, per game
    private static readonly ConditionalWeakTable<GameState, Dictionary<string, string>> Kept = new();

    // ---- what the .SAV holds ----

    /// <summary>The number is a mod's new place in this game.</summary>
    public static bool IsNew(GameState state, int place) => place >= Location.GameCount && place < state.Locations.Count && state.Locations[place].ModPlace is not null;

    /// <summary>The party is in a mod's new place, and the card is the one the place opens with.</summary>
    public static bool OpensThePlace(GameState state, int card) => IsNew(state, state.CurrentLocation) && state.Here!.ModPlace!.ArrivalCard == card;

    /// <summary>Where the .SAV says the party is, and the card it shows: on the map at the square of the new place it is in.</summary>
    public static (int Location, MapPosition At, int Card) PartyInSave(GameState state, int card) =>
        IsNew(state, state.CurrentLocation) ? (GameState.Wilderness, state.Locations[state.CurrentLocation].Position, OriginalSaves.MapCard)
            : (state.CurrentLocation, state.MapPosition, card);

    /// <summary>
    /// A character's record as the .SAV holds it: one left at a new place waits in the city nearest to it, for a game without the mod.
    /// One left on a mod's map waits in the harbour the party sailed from (<see cref="Core.Lands.LandsAway.HarbourOf"/>).
    /// The record is changed in place and given back; every other is left alone.
    /// </summary>
    public static byte[] InSave(GameState state, byte[] record, Core.Characters.Character who)
    {
        if (who.RosterMap is { } map)
        {
            RecordBytes.PutWord(record, CharacterRecords.RosterLocationAt, state.Lands.HarbourOf(map));
        }
        else if (IsNew(state, who.RosterLocation))
        {
            RecordBytes.PutWord(record, CharacterRecords.RosterLocationAt, WaitsIn(state, state.Locations[who.RosterLocation]));
        }
        return record;
    }

    // the city where the .SAV has the characters left at a new place
    private static int WaitsIn(GameState state, Location place) => LocationRules.NearestCity(state, place.X, place.Y);

    // ---- the companion file ----

    /// <summary>A place as the companion file names it: the game's by number, a mod's new one by its id.</summary>
    public static JsonNode PlaceToJson(GameState state, int place) =>
        IsNew(state, place) ? JsonValue.Create(state.Locations[place].ModPlace!.Id) : JsonValue.Create(place);

    /// <summary>The place <see cref="PlaceToJson"/> wrote, or null: not one of the game's, nor one a loaded mod adds.</summary>
    public static int? PlaceFromJson(GameState state, JsonNode? node) => node?.GetValueKind() switch
    {
        JsonValueKind.Number when int.TryParse(node.ToJsonString(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n < Location.GameCount => n,
        JsonValueKind.String => NewPlaces.Find(state.Locations, (string)node!),
        _ => null,
    };

    /// <summary>The key of a place in an object of places: <c>"41"</c>, or <c>"old-mill:mill"</c>.</summary>
    public static string KeyOf(GameState state, int place) =>
        IsNew(state, place) ? state.Locations[place].ModPlace!.Id : place.ToString(CultureInfo.InvariantCulture);

    /// <summary>The place of a key <see cref="KeyOf"/> wrote, or null.</summary>
    public static int? FromKey(GameState state, string key) =>
        int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n < state.GamePlaceCount ? n : null : NewPlaces.Find(state.Locations, key);

    /// <summary>The <c>newPlaces</c> object of a game being saved, empty when there is nothing to remember.</summary>
    /// <param name="newItems">The played mods' new items (<see cref="SaveMods.NewItems"/>), of which a place's things may be.</param>
    /// <param name="newPotions">Their new potions, which may be brewing there.</param>
    /// <param name="events">The game's events as the .SAV was written from them (<see cref="Core.Events.EventLog.OfTheGame"/>): a save in a battle empties the table.</param>
    public static JsonObject ToJson(GameState state, IReadOnlyList<SavedNewItem> newItems, IReadOnlyList<SavedNewPotion> newPotions, IReadOnlyList<TimedEvent> events)
    {
        var all = new JsonObject();
        if (IsNew(state, state.CurrentLocation))
        {
            all["party"] = state.Here!.ModPlace!.Id;
            // on the place's arrival card: it opens again there, whatever number the card has then
            all["atArrival"] = OpensThePlace(state, state.CurrentCard);
        }
        if (IsNew(state, state.Battlefield.LastLocation))
        {
            all["battle"] = state.Locations[state.Battlefield.LastLocation].ModPlace!.Id;
        }
        var places = new JsonObject();
        for (var i = Location.GameCount; i < state.Locations.Count; i++)
        {
            if (state.Locations[i].ModPlace is { } added && ToJson(state, state.Locations[i], newItems, newPotions, events) is { } one)
            {
                places[added.Id] = one;
            }
        }
        foreach (var (id, json) in Kept.TryGetValue(state, out var kept) ? kept : [])
        {
            if (NewPlaces.Find(state.Locations, id) is null)
            {
                places[id] = JsonNode.Parse(json);
            }
        }
        if (places.Count > 0)
        {
            all["places"] = places;
        }
        return all;
    }

    // one place's own record, its events and the characters left there, or null when it is as a new game has it
    private static JsonObject? ToJson(GameState state, Location place, IReadOnlyList<SavedNewItem> newItems, IReadOnlyList<SavedNewPotion> newPotions,
        IReadOnlyList<TimedEvent> log)
    {
        // a brew of a mod's potion is written as its base's, and named by the potion's id beside it, as in the .SAV: its number may be another's later
        var here = log.Where(e => e.Location == place.Index).ToList();
        var brews = new List<BrewOfNewPotion>();
        var putBack = NewFormulaSaves.BrewsAsBase(here, newPotions, brews);
        var events = here.Select(e => (JsonNode)JsonValue.Create(Convert.ToHexString(EventRecords.Write(e)))!).ToArray();
        putBack();
        // (a member of the party is where the party is, whatever place the record still names)
        var characters = state.Roster.Characters.Select((c, i) => (c, i)).Where(p => p.c.RosterLocation == place.Index && !state.Roster.PartySlots.Contains(p.i))
            .Select(p => (JsonNode)new JsonObject { ["at"] = p.i, ["in"] = WaitsIn(state, place), ["name"] = p.c.Name, ["short"] = p.c.ShortName }).ToArray();
        if (events.Length == 0 && characters.Length == 0 && place is { Reputation: 0, Flags: 0, Mark: 0 } && !NewPlaceStores.HasThings(place)
            && place.LocalValues.All(v => v == 25) && place.Recorded.All(v => v == 0))
        {
            return null;
        }
        static JsonArray Numbers(int[] values) => new([.. values.Select(v => (JsonNode)JsonValue.Create(v))]);
        var one = new JsonObject
        {
            ["reputation"] = place.Reputation, ["flags"] = place.Flags, ["mark"] = place.Mark, ["localValues"] = Numbers(place.LocalValues),
            ["recorded"] = Numbers(place.Recorded), ["cacheHandle"] = place.CacheHandle,
        };
        if (NewPlaceStores.ToJson(state.ItemStores, place, newItems) is { } things)
        {
            one["store"] = things;
        }
        if (events.Length > 0)
        {
            one["events"] = new JsonArray(events);
        }
        if (brews.Count > 0)
        {
            one["brews"] = NewFormulaSaves.BrewsToJson(brews);
        }
        if (characters.Length > 0)
        {
            one["characters"] = new JsonArray(characters);
        }
        return one;
    }

    /// <summary>
    /// Puts back what the file remembers of the new places (the places themselves stand after the game's already,
    /// <see cref="SaveFolder.Load"/>); what belongs to a place no loaded mod adds is kept for the next save. The party is placed by
    /// <see cref="RestoreParty"/>, once the cards are read. What is returned puts back the things of the places whose store is gone; it is to
    /// be called once the new items are back.
    /// </summary>
    /// <param name="items">The file's <c>items</c>: the new items the .SAV's stores hold as their stand-ins.</param>
    /// <param name="newPotions">The loaded mods' new potions, which may have been brewing at a place.</param>
    /// <param name="active">The mods loaded now.</param>
    public static Action<IReadOnlyList<SavedNewItem>> Restore(JsonObject saved, JsonArray? items, GameState state, IReadOnlyList<SavedNewPotion> newPotions,
        IReadOnlyList<ModMark> active, List<string> notes)
    {
        Action<IReadOnlyList<SavedNewItem>> stores = _ => { };
        if (saved["battle"]?.GetValueKind() == JsonValueKind.String && NewPlaces.Find(state.Locations, (string)saved["battle"]!) is { } fought)
        {
            state.Battlefield.LastLocation = fought;
        }
        foreach (var (id, node) in saved["places"] as JsonObject ?? [])
        {
            if (node is not JsonObject one)
            {
                continue;
            }
            if (NewPlaces.Find(state.Locations, id) is not { } index)
            {
                // an older file: the things are in the .SAV's stores only, from which the next store closed without the mod would drop them
                if (one["store"] is null && NewPlaceStores.InOldFile(state, Number(one["cacheHandle"], -1), items) is { } things)
                {
                    one["store"] = things;
                }
                Kept.GetValue(state, _ => new(StringComparer.Ordinal))[id] = one.ToJsonString();
                notes.Add($"no mod loaded now adds the place {id}: what the game remembers of it is kept, and comes back with the mod");
                continue;
            }
            var place = state.Locations[index];
            place.Reputation = Number(one["reputation"], 0);
            place.Flags = Number(one["flags"], 0) & 0xFF;
            place.Mark = Number(one["mark"], 0);
            stores += NewPlaceStores.Restore(state, place, Number(one["cacheHandle"], -1), one["store"], notes);
            for (var k = 0; k < 3; k++)
            {
                place.LocalValues[k] = Number((one["localValues"] as JsonArray)?.ElementAtOrDefault(k), 25);
                place.Recorded[k] = Number((one["recorded"] as JsonArray)?.ElementAtOrDefault(k), 0);
            }
            var here = new List<TimedEvent?>();
            foreach (var text in one["events"] as JsonArray ?? [])
            {
                // the number of the place is the one it has now, which the record does not know
                var record = EventRecords.Read(Convert.FromHexString((string)text!));
                record.Location = index;
                here.Add(record);
                if (FreeSlot(state.Events) is { } slot)
                {
                    state.Events.Put(slot, record);
                }
            }
            // (an older file has no list: its brew of a mod's potion keeps the number it was saved with)
            NewFormulaSaves.RestoreBrews(one["brews"] as JsonArray, here, newPotions, active, notes);
            foreach (var who in one["characters"] as JsonArray ?? [])
            {
                if (StillWaits(state, place, who) is { } character)
                {
                    character.RosterLocation = index;
                }
                else
                {
                    notes.Add($"a character left in {id} has gone elsewhere since, and stays there");
                }
            }
        }
        return stores;
    }

    // the character the file says was left at the place, when still the same person, where the .SAV put them, and not in the party
    private static Core.Characters.Character? StillWaits(GameState state, Location place, JsonNode? saved)
    {
        var one = saved as JsonObject;
        var number = Number(one is null ? saved : one["at"], -1);
        if (number < 0 || number >= state.Roster.Characters.Count || state.Roster.PartySlots.Contains(number))
        {
            return null;
        }
        var character = state.Roster.Characters[number];
        // (an older file says neither where nor who: the city is the one nearest to the place)
        return character.RosterLocation == (one is null ? WaitsIn(state, place) : Number(one["in"], -1))
            && (one is null || (Text(one["name"]) == character.Name && Text(one["short"]) == character.ShortName)) ? character : null;
    }

    private static string? Text(JsonNode? node) => node?.GetValueKind() == JsonValueKind.String ? (string?)node : null;

    /// <summary>
    /// Puts the party back into the new place it was saved in: on the card it was on (<paramref name="card"/>, when it can run now), else on
    /// the place's arrival card. Without the place it stays where the .SAV has it, on the map at the place's square.
    /// </summary>
    public static void RestoreParty(JsonObject saved, GameState state, int? card, Func<int, bool> hasCard, List<string> notes)
    {
        if (saved["party"]?.GetValueKind() != JsonValueKind.String)
        {
            return;
        }
        var id = (string)saved["party"]!;
        if (NewPlaces.Find(state.Locations, id) is not { } index)
        {
            state.CurrentCard = OriginalSaves.MapCard;
            // no menu there for a mod's event on a date to go back to
            ModStates.SetInterrupted(state, null);
            notes.Add($"the game was saved in the place {id}, which no mod loaded now adds: the party stands on the map beside it");
            return;
        }
        var place = state.Locations[index];
        state.CurrentLocation = index;
        state.MapPosition = place.Position;
        state.CurrentCard = saved["atArrival"]?.GetValueKind() == JsonValueKind.False && card is { } number && hasCard(number) ? number : place.ModPlace!.ArrivalCard;
    }

    private static int? FreeSlot(EventLog events) => Enumerable.Range(0, EventLog.Capacity).Cast<int?>().FirstOrDefault(i => events[i!.Value] is null);

    private static int Number(JsonNode? node, int otherwise) => node?.GetValueKind() == JsonValueKind.Number
        && int.TryParse(node.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : otherwise;
}
