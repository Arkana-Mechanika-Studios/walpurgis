using Darklands.Cards;
using Darklands.Core;

namespace Darklands.Simulation.Mods;

/// <summary>The kind of a value a mod declares in its <c>state</c> (docs/MODS.md "Mod state").</summary>
public enum StateKind
{
    /// <summary>Yes or no; no at first.</summary>
    Flag,

    /// <summary>A whole number from −999999 to 999999; 0 at first.</summary>
    Counter,

    /// <summary>A day of the game's calendar (<c>today</c>); 0, "never", at first.</summary>
    Date,
}

/// <summary>
/// One value a mod declared in its <c>state</c>: its name, kind, and whether it is one value for the whole game or one per place
/// (a city or another location). Cards set it (<see cref="CardAction.SetState"/>), clear it, and read it in expressions
/// (<c>state.name</c>). It is kept beside the game (<see cref="ModStates"/>), never in the .SAV or the game's event log.
/// </summary>
/// <param name="Mod">The mod's id: each mod's names are its own.</param>
/// <param name="PerPlace">One value per place (<c>"scope": "place"</c>), else one for the whole game.</param>
public sealed record StateValue(string Mod, string Name, StateKind Kind, bool PerPlace)
{
    /// <summary>For one of the mod's city states that lasts by the calendar: its days and places, which read as yes too.</summary>
    public CityStateDates? Dates { get; init; }

    /// <summary>The largest counter, either way.</summary>
    public const int MaxCounter = ModState.MaxCounter;

    /// <summary>The longest a value may be set for: one year of the game.</summary>
    public const int MaxForHours = 365 * 24;

    /// <summary>The longest name.</summary>
    public const int MaxNameLength = 32;

    /// <summary>Whether a name may be declared: a letter, then letters and digits, at most <see cref="MaxNameLength"/>.</summary>
    public static bool IsName(string name) =>
        name.Length is > 0 and <= MaxNameLength && char.IsAsciiLetter(name[0]) && name.All(char.IsAsciiLetterOrDigit);

    /// <summary>The kind as mod.json writes it.</summary>
    public string KindWord => Kind switch { StateKind.Flag => "flag", StateKind.Counter => "counter", _ => "date" };

    /// <summary>
    /// The value now, at <paramref name="at"/> for a value per place (here: where the party is; on the road the nearest city). A place of
    /// another land has the value its land was left with.
    /// </summary>
    public int Read(CardContext c, CardPlace? at)
    {
        if (PerPlace && at?.IsElsewhere(c) == true)
        {
            var there = at.InItsLand.Value(c.State, Mod, Name);
            return there == 0 && Dates?.AreOn(c.State, at) == true ? 1 : there;
        }
        int? place = PerPlace ? (at ?? CardPlace.Here).Location(c) : null;
        var value = ModStates.Of(c.State, Mod).Read(Name, place, ModStates.HourNumber(c.State.Date));
        return value == 0 && Dates is not null && Dates.AreOn(c.State, place!.Value) ? 1 : value;
    }

    /// <summary>
    /// Sets the value (kept within its kind: a flag 1 or 0, a counter within ±<see cref="MaxCounter"/>, a date 0 or more) for
    /// <paramref name="forHours"/> hours (null: until it is set again).
    /// </summary>
    public void Write(CardContext c, CardPlace? at, int value, int? forHours)
    {
        var kept = Kind switch
        {
            StateKind.Flag => value != 0 ? 1 : 0,
            StateKind.Counter => Math.Clamp(value, -MaxCounter, MaxCounter),
            _ => Math.Max(0, value),
        };
        var now = ModStates.HourNumber(c.State.Date);
        int? until = forHours is { } hours ? now + hours : null;
        if (PerPlace && at?.IsElsewhere(c) == true)
        {
            at.InItsLand.SetValue(c.State, Mod, Name, kept, until);
            return;
        }
        ModStates.Of(c.State, Mod).Write(Name, PerPlace ? (at ?? CardPlace.Here).Location(c) : null, kept, until);
    }

    /// <summary>How the Workshop's Check names it: <c>visits (a counter)</c>, <c>blessed (a flag per place)</c>.</summary>
    public override string ToString() => $"{Name} (a {KindWord}{(PerPlace ? " per place" : "")})";
}

public abstract partial record CardAction
{
    /// <summary>
    /// <c>set</c>: a declared value of the mod's state becomes <paramref name="To"/> (a number, yes/no, or an expression of the
    /// value's kind), at a place for a value per place, and for a time if <paramref name="ForHours"/> is given: after it, the value
    /// is back at its default (no, 0, never) without a card running.
    /// </summary>
    /// <param name="At">Where, for a value per place (null: here).</param>
    public sealed record SetState(StateValue Value, CardExpression To, CardPlace? At, int? ForHours) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            Value.Write(c, At, To.Number(c), ForHours);
            return true;
        }
    }

    /// <summary><c>clear</c>: a declared value of the mod's state goes back to its default now (no, 0, never).</summary>
    public sealed record ClearState(StateValue Value, CardPlace? At) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            Value.Write(c, At, 0, null);
            return true;
        }
    }
}
