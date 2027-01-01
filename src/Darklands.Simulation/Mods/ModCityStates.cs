using System.Globalization;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <summary>
/// One state of a mod's <c>cityStates</c> (docs/MODS.md "City states"): the mod's own name for it, what it does while it lasts
/// (<see cref="Look"/>), and the pictures of the mod it shows.
/// </summary>
/// <param name="Look">What is different in a city or village while the state lasts there.</param>
/// <param name="Title">Its name for people: the Workshop and the check show it, the game never does.</param>
/// <param name="Pictures">The mod's own pictures its menus show.</param>
public sealed record CityStateEntry(CityState Look, string Title, IReadOnlyList<ModPicture> Pictures)
{
    /// <summary>The mod's id.</summary>
    public string Mod => Look.Owner;

    /// <summary>The days it lasts by the calendar, and where; null for a state only cards begin.</summary>
    public CityStateDates? Dates { get; init; }

    /// <summary>The most letters of the name of a city's other lord: a name in the game's own city records has as many.</summary>
    public const int LongestLord = 31;

    /// <summary>The state's own name, which cards start and end it by and conditions read (<c>state.besieged</c>).</summary>
    public string Id => Look.Id;

    /// <summary>What the shops may ask, in % of the game's prices (decision CITY-4).</summary>
    public const int LeastBuy = 50, MostBuy = 300;

    /// <summary>What the shops may pay, in %; never more than they ask for the same goods (<see cref="Core.Rules.Trading"/>).</summary>
    public const int LeastSell = 50, MostSell = 150;

    /// <summary>The words <c>"conditions"</c> takes, with the condition each puts on and what it is in plain words.</summary>
    public static readonly IReadOnlyList<(string Word, CityConditions Condition, string Words)> ConditionWords =
    [
        ("precautions", CityConditions.Precautions, "preparing for war"),
        ("siege", CityConditions.Siege, "besieged"),
        ("alert", CityConditions.Alert, "on its guard"),
        ("ban", CityConditions.Ban, "looking for the party"),
        ("fair", CityConditions.Fair, "holding a fair"),
        ("otherLord", CityConditions.OtherLord, "held by its other lord"),
    ];
}

/// <summary>Builds the game's layer of city states (<see cref="CityStates"/>) from the played mods' declarations.</summary>
/// <remarks>
/// Not in the original: the 1.3 mods' city states. A state a card began is remembered as a yes or no of its mod per place, with an end
/// (<see cref="ModState"/>): it is saved in the companion file with the rest of the mod's state, never in the .SAV, waits there while
/// the mod is not loaded, and ends by itself. A state that lasts by the calendar (<see cref="CityStateDates"/>) is not remembered at all.
/// </remarks>
public static class ModCityStates
{
    /// <summary>
    /// The layer for <paramref name="game"/>, or null when no played mod declares a state: nothing asks then, and every rule is the
    /// original's.
    /// </summary>
    /// <param name="world">The places as a game begins with them, to see which the game's own story has changed since.</param>
    /// <param name="original">The same without mods: a game begun without a places mod keeps those.</param>
    public static CityStates? Of(GameState game, IReadOnlyList<CityStateEntry> entries, IReadOnlyList<Location> world, IReadOnlyList<Location> original)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
        {
            return null;
        }
        bool Began(Location place, IReadOnlyList<Location> places) =>
            place.Index < places.Count && places[place.Index].ArrivalCard == place.ArrivalCard;
        var dated = entries.Where(e => e.Dates is not null).ToList();
        return new CityStates(game, [.. entries.Select(e => e.Look)],
            (state, place) => IsOn(game, state, place) || dated.Any(e => ReferenceEquals(e.Look, state) && e.Dates!.AreOn(game, place)),
            place => Began(place, world) || Began(place, original));
    }

    /// <summary>Whether a card of the mod started the state at a place and it has not ended (not whether it lasts there by the calendar).</summary>
    public static bool IsOn(GameState game, CityState state, int place) =>
        ModStates.All(game).TryGetValue(state.Owner, out var mod) && mod.Read(state.Id, place, ModStates.HourNumber(game.Date)) != 0;

    /// <summary>
    /// What to say of the mod's states that have a city held by its other lord (<c>otherLord</c>), by the game's own city records: refused is one with no
    /// <c>lord</c> in a city whose record has no title for a second lord; and the author should know of a city whose lord has the same title before and
    /// after, so that only the gossip and the news of the city tell of the change.
    /// </summary>
    /// <param name="cities">The game's 92 cities.</param>
    /// <param name="maps">The mod's own maps, finished; null: none.</param>
    public static (IReadOnlyList<string> Refused, IReadOnlyList<string> Known) CheckLords(ModFolder mod, IReadOnlyList<Content.Formats.World.DarklandCity> cities,
        IReadOnlyList<Content.WorldData>? maps = null)
    {
        ArgumentNullException.ThrowIfNull(mod);
        ArgumentNullException.ThrowIfNull(cities);
        // the city's record: one of the game's, or one of a map of the mod's
        Content.Formats.World.DarklandCity? CityOf(CardPlace place)
        {
            var of = place.Map is null ? cities : maps?.FirstOrDefault(m => m.Map!.FullName == place.Map)?.Cities.Cities;
            var number = place.Map is null ? place.Index : place.InItsLand.NumberIn(maps?.FirstOrDefault(m => m.Map!.FullName == place.Map)) ?? -1;
            return of is not null && number >= 0 && number < of.Count ? of[number] : null;
        }
        var (refused, known) = (new List<string>(), new List<string>());
        var begun = mod.Cards.SelectMany(c => c.Pages).SelectMany(p => p.Options.Select(o => o.Effects).Prepend(p.Effects)).SelectMany(e => e.Actions)
            .OfType<CardAction.StartCityState>().ToList();
        foreach (var state in mod.CityStates.Where(s => s.Look.Conditions.HasFlag(CityConditions.OtherLord) && s.Look.Lord is null))
        {
            var where = $"{mod.Source.Id}: city state \"{state.Id}\"";
            var places = begun.Where(b => b.State == state.Id).SelectMany(b => b.At).Concat(state.Dates?.Places ?? []).Distinct().ToList();
            var named = places.Select(p => (Place: p, City: CityOf(p)!)).Where(p => p.City is not null).Select(p => (p.Place, p.City, Change: LordChange(p.City))).ToList();
            if (named.Where(n => n.Change == LordShown.Nothing).ToList() is { Count: > 0 } untitled)
            {
                refused.Add($"{where}: the game has no title for another lord of {string.Join(", ", untitled.Select(n => $"{n.Place} ({n.City.ShortName})"))}: "
                    + "name him, e.g. \"lord\": \"Duke of Brabant\"");
            }
            if (named.Where(n => n.Change == LordShown.TheSame).ToList() is { Count: > 0 } same)
            {
                known.Add($"{where}: the lord of {string.Join(", ", same.Select(n => $"{n.Place} ({n.City.ShortName})"))} has the same title before and after, "
                    + "so only the gossip and the news of the city tell of the change; a \"lord\" gives the new one a name"
                    + (same.Any(n => n.Place.Map is not null) ? ", and in a city of your map so does a \"rule\" of \"council\" or \"bailiff\", "
                        + "or \"changesHands\" with a \"leader\" and a \"ruler\" in its \"names\"" : ""));
            }
            if (places.Contains(CardPlace.Here))
            {
                known.Add($"{where} begins where the party is, which may be a city with no title for another lord (the texts then keep the first one's); a \"lord\" gives him a name");
            }
        }
        return (refused, known);
    }

    /// <summary>What the texts show of a city's lord once the other one has it.</summary>
    internal enum LordShown
    {
        /// <summary>Another title, or the other of the city's two names.</summary>
        Another,

        /// <summary>The same title as before.</summary>
        TheSame,

        /// <summary>The city's record has no title for him.</summary>
        Nothing,
    }

    // orig: $CityLordTitle (TextVariables.LordTitle): the city's type word, 0 a name of its own and 1 or 2 a title by the city's number, at +0x58 for the
    //   lord it begins with and at +0x5A for the other
    internal static LordShown LordChange(Content.Formats.World.DarklandCity city)
    {
        var (first, other) = (city.ReadUInt16(0x58), city.ReadUInt16(0x5A));
        return other > 2 ? LordShown.Nothing
            : first != other ? LordShown.Another
            : first == 0 && city.LeaderName != city.RulerName ? LordShown.Another : LordShown.TheSame;
    }

    /// <summary>The way in's cards a menu entry changes, with the hours: both cards of a place that has one for the night, its one card at the hours asked for.</summary>
    internal static IEnumerable<(int Card, bool? ByDay)> Cards(WayIn way, AttachmentTime when) =>
        way.Hours == WayHours.TwoCards || when == AttachmentTime.Any
            ? way.Cards(when).Select(card => (card, (bool?)null))
            : [(way.DayCard, when == AttachmentTime.Day)];
}

public abstract partial record CardAction
{
    /// <summary>
    /// <c>cityState</c>: a state of the mod begins at one place or several, for <paramref name="ForHours"/> hours (null: until a card ends
    /// it). Started where it is already on, it has the new end.
    /// </summary>
    /// <param name="At">Where: here, or the places of a list.</param>
    public sealed record StartCityState(string Mod, string State, IReadOnlyList<CardPlace> At, int? ForHours) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            var now = ModStates.HourNumber(c.State.Date);
            int? until = ForHours is { } hours ? now + hours : null;
            foreach (var place in At)
            {
                if (place.IsElsewhere(c))
                {
                    place.InItsLand.SetValue(c.State, Mod, State, 1, until);
                }
                else
                {
                    ModStates.Of(c.State, Mod).Write(State, place.Location(c), 1, until);
                }
            }
            return true;
        }
    }

    /// <summary>
    /// <c>endCityState</c>: a state of the mod ends now, at the places named or everywhere (null). Where it is on by the calendar it stays ended until
    /// that span of days is over.
    /// </summary>
    public sealed record EndCityState(string Mod, string State, IReadOnlyList<CardPlace>? At) : CardAction
    {
        /// <summary>The days the state lasts by the calendar, if it has any.</summary>
        public CityStateDates? Dates { get; init; }

        public override bool Apply(CardContext c)
        {
            if (Dates is { } dates)
            {
                foreach (var place in At ?? dates.Places)
                {
                    if ((place != CardPlace.Here ? place : dates.At(c.State, place.Location(c))) is { } named)
                    {
                        dates.End(c.State, named);
                    }
                }
            }
            if (At is null)
            {
                Everywhere(c.State);
                return true;
            }
            foreach (var place in At)
            {
                if (place.IsElsewhere(c))
                {
                    place.InItsLand.SetValue(c.State, Mod, State, 0, null);
                }
                else
                {
                    ModStates.Of(c.State, Mod).Write(State, place.Location(c), 0, null);
                }
            }
            return true;
        }

        // in every land: the one the party is in, those it has been to, and those it has not
        private void Everywhere(GameState s)
        {
            var mod = ModStates.Of(s, Mod);
            foreach (var place in mod.Places.Keys.ToList())
            {
                mod.Write(State, place, 0, null);
            }
            foreach (var land in s.Lands.All)
            {
                if (land.ModValues.TryGetValue(Mod, out var values))
                {
                    foreach (var place in values.Places.Keys.ToList())
                    {
                        values.Write(State, place, 0, null);
                    }
                }
            }
            foreach (var ahead in mod.Ahead.Keys.Where(a => a.Name == State).ToList())
            {
                mod.Ahead.Remove(ahead);
            }
        }
    }
}
