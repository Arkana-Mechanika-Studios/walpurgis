using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Persistence;

/// <summary>
/// The things the party has left in a mod's new place, in a saved game (docs/SAVES.md). They lie in the .SAV's item stores like any
/// place's, but no place of the .SAV names that store: without the mod nothing shows it, and the next store closed drops it and gives the
/// others new numbers. So the companion file keeps the things themselves, under the place's id:
/// <code>
/// "store": [ { "code": 58, "quality": 20, "count": 7 }, { "code": 60, "quality": 25, "count": 3, "item": "old-mill:badge", "items": 2 } ]
/// </code>
/// <c>code</c> is the item's word as the .SAV holds it (a mod's new item as its stand-in), <c>item</c> the new item's id, and <c>items</c>
/// how many of the <c>count</c> are it (left out when all are).
/// <para>
/// On load the place takes its saved store number back only while that store still holds exactly these things and no other place has it;
/// else the things are put into a new store of the place's own. So nothing is lost, and nothing can be taken twice.
/// </para>
/// </summary>
/// <remarks>New code (no original): a game without a mod's new place never comes here.</remarks>
internal static class NewPlaceStores
{
    // an item's number is the low 12 bits of its word; the bits above are marks the game keeps with it
    private const int CodeBits = 0x0FFF;

    // the most entries a store has (its count is a byte), and the most of one thing in an entry (a byte too)
    private const int MostEntries = 255, MostOfOne = 255;

    // a store the loader makes is laid out safely, whatever rules the game goes on with: no other place's store is lost
    private static readonly OriginalBehaviour SafeStores = OriginalBehaviour.Of(RulePreset.Fixed);

    // the things of a place for which the stores had no room when the game was loaded (64 KB in all), as JSON text: every save lists them
    //   again, so that they come back once there is room
    private static readonly ConditionalWeakTable<Location, string> Waiting = [];

    /// <summary>The place's things as the companion file lists them, or null for none.</summary>
    /// <param name="newItems">The played mods' new items, which the .SAV holds as their stand-ins.</param>
    public static JsonArray? ToJson(ItemStores stores, Location place, IReadOnlyList<SavedNewItem> newItems)
    {
        var things = stores.HasStore(place)
            ? new JsonArray([.. stores.All[place.CacheHandle - 1].Select(entry => (JsonNode)ToJson(entry, newItems))]) : [];
        if (Waiting.TryGetValue(place, out var waiting))
        {
            foreach (var one in JsonNode.Parse(waiting)!.AsArray())
            {
                things.Add(one!.DeepClone());
            }
        }
        return things.Count > 0 ? things : null;
    }

    /// <summary>The place's things have to be remembered.</summary>
    public static bool HasThings(Location place) => place.CacheHandle != -1 || Waiting.TryGetValue(place, out _);

    private static JsonObject ToJson(StoredItem entry, IReadOnlyList<SavedNewItem> newItems)
    {
        var item = newItems.FirstOrDefault(i => i.Code == (entry.Code & CodeBits));
        var one = new JsonObject
        {
            ["code"] = item is null ? entry.Code : entry.Code & ~CodeBits | item.StandIn, ["quality"] = entry.Quality, ["count"] = entry.Count,
        };
        // a played mod's item, or one whose mod is not played now
        if ((item?.Id ?? entry.Absent?.Id) is { } id)
        {
            one["item"] = id;
        }
        if (item is null && entry.Absent is { } absent && absent.Count < entry.Count)
        {
            one["items"] = absent.Count;
        }
        return one;
    }

    /// <summary>
    /// The things a companion file written before it listed them left in the .SAV's store <paramref name="handle"/>, as <c>store</c> lists
    /// them now, for a place whose mod is not played: null when that store is not there or is another place's.
    /// </summary>
    /// <param name="items">The file's own <c>items</c>, which says which things of the store are a mod's.</param>
    public static JsonArray? InOldFile(GameState state, int handle, JsonArray? items)
    {
        if (!IsFree(state, handle))
        {
            return null;
        }
        var things = new JsonArray();
        var store = state.ItemStores.All[handle - 1];
        for (var e = 0; e < store.Count; e++)
        {
            var one = ToJson(store[e], []);
            var modded = (items ?? []).OfType<JsonObject>().FirstOrDefault(i => i["in"] is JsonValue where && where.TryGetValue<string>(out var kind) && kind == NewItemSaves.Store
                && i["at"] is JsonArray { Count: 2 } at && Whole(at[0]) == handle && Whole(at[1]) == e);
            if (modded?["item"] is JsonValue id && id.TryGetValue<string>(out var name))
            {
                one["item"] = name;
                if (Whole(modded["count"]) is { } some && some > 0 && some < store[e].Count)
                {
                    one["items"] = some;
                }
            }
            things.Add(one);
        }
        return things.Count > 0 ? things : null;
    }

    // the store is in the file, and no place has it
    private static bool IsFree(GameState state, int handle) =>
        handle >= 1 && handle <= state.ItemStores.All.Count && state.Locations.All(l => l.CacheHandle != handle);

    /// <summary>
    /// Gives a place its things back as the game is loaded, when the .SAV's stores still hold them as they were saved: its store number.
    /// Otherwise the place has no store yet and what is returned puts the things there, to be done once the new items of all stores
    /// are back (<see cref="NewItemSaves.Restore"/>), as it lays the stores out again. A number that is not there, or another place's, is never used.
    /// </summary>
    /// <param name="handle">The store's number as saved.</param>
    /// <param name="saved">The things as saved; null in a file written before it listed them.</param>
    public static Action<IReadOnlyList<SavedNewItem>>? Restore(GameState state, Location place, int handle, JsonNode? saved, List<string> notes)
    {
        place.CacheHandle = -1;
        if (saved is null)
        {
            if (IsFree(state, handle))
            {
                place.CacheHandle = handle;
            }
            else if (handle != -1)
            {
                notes.Add($"the things left in {place.ModPlace!.Id} are no longer in the saved game: its store {handle} is not there, or another place's");
            }
            return null;
        }
        var things = Read(saved);
        if (IsFree(state, handle) && state.ItemStores.All[handle - 1].Select(e => (e.Code, e.Quality, e.Count)).SequenceEqual(things.Select(t => (t.Word, t.Quality, t.Count))))
        {
            place.CacheHandle = handle;
            return null;
        }
        return newItems => PutBack(state.ItemStores, state.Locations, place, place.ModPlace!.Id, saved, newItems, notes);
    }

    /// <summary>
    /// Puts the things a companion file lists for <paramref name="place"/> (called <paramref name="id"/> there) into a store of its own.
    /// When the stores have no room they wait, and every save lists them again.
    /// </summary>
    /// <param name="places">The places whose stores these are: none of theirs is lost.</param>
    public static void PutBack(ItemStores stores, IReadOnlyList<Location> places, Location place, string id, JsonNode saved, IReadOnlyList<SavedNewItem> newItems, List<string> notes)
    {
        var things = Read(saved);
        stores.Close(place, [.. things.SelectMany(t => Entries(t, newItems))], SafeStores, places);
        if (place.CacheHandle == -1 && things.Count > 0)
        {
            Waiting.AddOrUpdate(place, saved.ToJsonString());
            notes.Add($"there is no room in the saved game for the things left in {id}: they are kept, and come back once there is");
        }
    }

    // one thing of a saved store: its word in the .SAV, and the mod's item some or all of them are
    private sealed record Thing(int Word, int Quality, int Count, string? Item, int Items);

    // the store's entries for a saved thing: a played mod's item under its number now, one whose mod is away remembered on its stand-in
    private static IEnumerable<StoredItem> Entries(Thing thing, IReadOnlyList<SavedNewItem> newItems)
    {
        var plain = new StoredItem(thing.Word, thing.Quality, thing.Count);
        if (thing.Item is null)
        {
            return [plain];
        }
        if (newItems.FirstOrDefault(i => i.Id == thing.Item) is not { } item)
        {
            return [plain with { Absent = new AbsentItems(thing.Item, thing.Items) }];
        }
        var its = plain with { Code = thing.Word & ~CodeBits | item.Code, Count = thing.Items };
        return thing.Items == thing.Count ? [its] : [plain with { Count = thing.Count - thing.Items }, its];
    }

    // the things of a "store"; a list this program cannot have written throws, and the companion file is then not used at all
    private static List<Thing> Read(JsonNode saved)
    {
        if (saved is not JsonArray { Count: <= MostEntries } list)
        {
            throw new FormatException("a new place's \"store\" is not a list of things");
        }
        return [.. list.Select(node =>
        {
            if (node is JsonObject one && Whole(one["code"]) is { } word and >= 0 and <= 0xFFFF && (word & CodeBits) < Core.Characters.EquippedItem.FirstNewItem
                && Whole(one["quality"]) is { } quality and >= 0 and <= 255 && Whole(one["count"]) is { } count and >= 1 and <= MostOfOne
                && (one["item"] is null || one["item"]!.GetValueKind() == JsonValueKind.String)
                && (one["items"] is null || Whole(one["items"]) is { } some && some >= 1 && some <= count))
            {
                return new Thing(word, quality, count, (string?)one["item"], Whole(one["items"]) ?? count);
            }
            throw new FormatException("a thing of a new place's \"store\" cannot be read");
        })];
    }

    /// <summary>Whether a place's <c>store</c> is one this program can have written.</summary>
    public static bool CanRead(JsonNode? saved)
    {
        try
        {
            return saved is not null && Read(saved).Count > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static int? Whole(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;
}
