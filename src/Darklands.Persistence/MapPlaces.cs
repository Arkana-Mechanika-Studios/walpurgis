using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.World;

namespace Darklands.Persistence;

/// <summary>
/// The places of the mods' maps in a companion file: by the names their authors gave them, never by numbers, which the next version of the
/// mod may give to others. A place alone is <c>"harbour"</c>; where the map is not said beside it, <c>"my-mod:northland:harbour"</c>.
/// </summary>
/// <param name="find">A map by its full name, or null when it is not there now.</param>
/// <remarks>New code (no original): the 1.3 mods' second map.</remarks>
internal sealed class MapPlaces(Func<string, MapInfo?> find)
{
    /// <summary>A game without a map.</summary>
    public static readonly MapPlaces None = new(_ => null);

    // what a file said of places whose map or place is not there now, by the object that has a −1 in its stead: it is written again as it was
    private static readonly ConditionalWeakTable<object, string> Asleep = new();

    /// <summary>The maps of the game being played: the one the party is on and those it has been to.</summary>
    public static MapPlaces Of(GameState state)
    {
        var maps = state.Lands.All.Select(l => l.Data.Map).Append(state.Data.Map).OfType<MapInfo>().ToDictionary(m => m.FullName, StringComparer.Ordinal);
        return new(name => maps.GetValueOrDefault(name));
    }

    /// <summary>Whether the map is there, but has no place of that name (any more).</summary>
    public bool HasLost(string map, string id) => find(map) is { } known && known.NumberOf(id) is null;

    /// <summary>The name of a place of a map within that map, or null.</summary>
    public string? IdOf(string map, int place) => find(map)?.IdOf(place);

    /// <summary>The number the place of that name has now, or null: the map or the place is not there.</summary>
    public int? NumberOf(string map, string? id) => find(map)?.NumberOf(id);

    /// <summary>A place of a map with the map's name before it; a number below 0 (none) stays one.</summary>
    public JsonNode FullToJson(string map, int place) => IdOf(map, place) is { } id ? JsonValue.Create($"{map}:{id}") : JsonValue.Create(-1);

    /// <summary>The number of a place <see cref="FullToJson"/> wrote, or null.</summary>
    public int? FromFull(string map, JsonNode? saved) =>
        saved is JsonValue value && value.TryGetValue<string>(out var id) && id.StartsWith(map + ":", StringComparison.Ordinal) ? NumberOf(map, id[(map.Length + 1)..]) : null;

    /// <summary>Remembers what the file said of <paramref name="of"/>'s places, as one of them is not there now.</summary>
    public static void Keep(object of, JsonObject said) => Asleep.AddOrUpdate(of, said.ToJsonString());

    /// <summary>Writes again what <see cref="Keep"/> remembered over the parts of <paramref name="one"/> of the same names.</summary>
    public static void WriteKept(object of, JsonObject one)
    {
        if (Asleep.TryGetValue(of, out var said))
        {
            foreach (var (name, value) in JsonNode.Parse(said)!.AsObject())
            {
                one[name] = value?.DeepClone();
            }
        }
    }
}
