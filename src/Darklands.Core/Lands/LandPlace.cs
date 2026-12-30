using Darklands.Core.World;

namespace Darklands.Core.Lands;

/// <summary>
/// A place with the land it is in, as a mod's cards name one: <c>city:12</c> of the game's own lands wherever the party is, <c>northland:isle</c>
/// of a mod's map. The party may be in that land, have left it, or never have been there.
/// </summary>
/// <param name="Map">The map's name for good ("my-mod:northland"), or null: the game's own lands.</param>
/// <param name="Id">What the map's author calls the place; empty at home.</param>
/// <param name="Number">The place's number at home; not asked for a map's place, whose number is its map's affair.</param>
// Not in the original: the 1.3 mods' second map.
public readonly record struct LandPlace(string? Map, string Id, int Number)
{
    /// <summary>Whether the place is in the land the party is in.</summary>
    public bool IsHere(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return Map == s.Data?.Map?.FullName;
    }

    /// <summary>Its number in its land, whose data these are; null when the map has no such place (any more).</summary>
    public int? NumberIn(IGameData? land) => Map is null ? Number : land?.Map?.NumberOf(Id);

    /// <summary>The party's standing there: now, as the party left it, or, in a land it has never been to, none yet (0).</summary>
    public int Reputation(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var (data, places) = IsHere(s) ? (s.Data, s.Locations) : s.Lands.Of(Map) is { } away ? (away.Data, away.Places) : (null, null);
        return places is not null && NumberIn(data) is { } number && number >= 0 && number < places.Count ? places[number].Reputation : 0;
    }

    /// <summary>
    /// The value <paramref name="name"/> the mod holds for the place (<see cref="ModState.Read"/>), wherever the party is; 0: none.
    /// </summary>
    public int Value(GameState s, string mod, string name)
    {
        ArgumentNullException.ThrowIfNull(s);
        var hour = ModStates.HourNumber(s.Date);
        if (IsHere(s))
        {
            return NumberIn(s.Data) is { } here ? ModStates.Of(s, mod).Read(name, here, hour) : 0;
        }
        if (s.Lands.Of(Map) is { } away)
        {
            return NumberIn(away.Data) is { } there && away.ModValues.TryGetValue(mod, out var values) ? values.Read(name, there, hour) : 0;
        }
        return ModStates.Of(s, mod).Ahead.TryGetValue(new(Map!, Id, name), out var ahead) && !(hour >= ahead.Until) ? ahead.Value : 0;
    }

    /// <summary>
    /// Sets the value <paramref name="name"/> of the mod there, until the hour <paramref name="until"/> if one is given; 0 clears it. For a
    /// map the party has never been to the mod keeps it by the place's name, and it is there when the party first comes ashore
    /// (<see cref="ModStates.TakeAhead"/>).
    /// </summary>
    public void SetValue(GameState s, string mod, string name, int value, int? until)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (IsHere(s))
        {
            if (NumberIn(s.Data) is { } here)
            {
                ModStates.Of(s, mod).Write(name, here, value, until);
            }
        }
        else if (s.Lands.Of(Map) is { } away)
        {
            if (NumberIn(away.Data) is { } there)
            {
                if (!away.ModValues.TryGetValue(mod, out var values))
                {
                    away.ModValues[mod] = values = new([], new(StringComparer.Ordinal));
                }
                values.Write(name, there, value, until);
            }
        }
        else if (value == 0)
        {
            ModStates.Of(s, mod).Ahead.Remove(new(Map!, Id, name));
        }
        else
        {
            ModStates.Of(s, mod).Ahead[new(Map!, Id, name)] = (value, until);
        }
    }
}
