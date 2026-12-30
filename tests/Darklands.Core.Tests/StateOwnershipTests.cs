using System.Reflection;

namespace Darklands.Core.Tests;

/// <summary>
/// Whose each part of a game's state is, now that there may be two lands: the party's (it sails with it), a land's (it stays behind when the
/// party sails), or the program's (it is no part of the world). A part nobody thought of would leak from one land into the other, so a new
/// property of <see cref="GameState"/> fails here until it has been given its owner, and, when it is a land's, its place in
/// <see cref="Lands.LandChange"/>.
/// </summary>
public sealed class StateOwnershipTests
{
    private enum Owner
    {
        /// <summary>The party's, the game's clock and its rules: the same in every land.</summary>
        Party,

        /// <summary>A land's: put away with it (LandChangeTests looks at each of these after a voyage).</summary>
        Land,

        /// <summary>The program's: screens, options, random numbers, what a load leaves as it was.</summary>
        Program,
    }

    private static readonly Dictionary<string, Owner> Owners = new()
    {
        [nameof(GameState.Party)] = Owner.Party,
        // whom a land has left at an inn of its own is told by Character.RosterMap
        [nameof(GameState.Roster)] = Owner.Party,
        [nameof(GameState.Date)] = Owner.Party,
        [nameof(GameState.Difficulty)] = Owner.Party,
        [nameof(GameState.Behaviour)] = Owner.Party,
        [nameof(GameState.Parameters)] = Owner.Party,
        [nameof(GameState.MarchingOrder)] = Owner.Party,
        [nameof(GameState.HirelingCount)] = Owner.Party,
        [nameof(GameState.FuggerStanding)] = Owner.Party,
        [nameof(GameState.MediciStanding)] = Owner.Party,
        [nameof(GameState.HanseStanding)] = Owner.Party,
        [nameof(GameState.SavedStandings)] = Owner.Party,
        // the numbers of cards: the same cards in every land
        [nameof(GameState.CurrentCard)] = Owner.Party,
        [nameof(GameState.PreviousCard)] = Owner.Party,
        [nameof(GameState.SavedCard)] = Owner.Party,
        [nameof(GameState.SavedCard2)] = Owner.Party,
        // the lands put away
        [nameof(GameState.Lands)] = Owner.Party,

        [nameof(GameState.Data)] = Owner.Land,
        [nameof(GameState.Locations)] = Owner.Land,
        [nameof(GameState.GamePlaceCount)] = Owner.Land,
        [nameof(GameState.CurrentLocation)] = Owner.Land,
        [nameof(GameState.Here)] = Owner.Land,
        [nameof(GameState.InCity)] = Owner.Land,
        [nameof(GameState.MapPosition)] = Owner.Land,
        [nameof(GameState.City)] = Owner.Land,
        // the party's own events in it travel (Lands.TravellingEvents)
        [nameof(GameState.Events)] = Owner.Land,
        [nameof(GameState.ItemStores)] = Owner.Land,
        [nameof(GameState.LastCastleFlags)] = Owner.Land,
        [nameof(GameState.PartyTerrain)] = Owner.Land,
        [nameof(GameState.MapLeaveMode)] = Owner.Land,
        [nameof(GameState.Battlefield)] = Owner.Land,
        [nameof(GameState.BattleFile)] = Owner.Land,
        [nameof(GameState.ResumeBattle)] = Owner.Land,
        // what the mods declare for home's cities; set anew for the land the party is in (DarklandsGame.Play)
        [nameof(GameState.CityStates)] = Owner.Land,

        [nameof(GameState.Random)] = Owner.Program,
        [nameof(GameState.ClockSeed)] = Owner.Program,
        [nameof(GameState.BattleOrders)] = Owner.Program,
        [nameof(GameState.StoreTable)] = Owner.Program,
        [nameof(GameState.OptionFlags)] = Owner.Program,
        [nameof(GameState.Messages)] = Owner.Program,
        [nameof(GameState.ReportSkillChanges)] = Owner.Program,
        [nameof(GameState.ShowSaintlyChanges)] = Owner.Program,
        [nameof(GameState.OriginalSave)] = Owner.Program,
    };

    /// <summary>
    /// What names a place inside the parts that are not a land's as a whole, and how the lands are kept apart there; "" names no place.
    /// </summary>
    private static readonly Dictionary<Type, Dictionary<string, string>> Inside = new()
    {
        [typeof(Characters.Character)] = new()
        {
            ["RosterLocation"] = "a place of the land RosterMap names", ["RosterMap"] = "the land",
            ["Name"] = "", ["ShortName"] = "", ["TypedName"] = "", ["TypedShortName"] = "", ["Age"] = "", ["IsFemale"] = "", ["Status"] = "",
            ["ShieldLetter"] = "", ["Image"] = "", ["ImagePalette"] = "", ["Attributes"] = "", ["AttributeMaximums"] = "", ["Skills"] = "",
            ["VitalArmor"] = "", ["LimbArmor"] = "", ["Weapon"] = "", ["MissileWeapon"] = "", ["Shield"] = "", ["Encumbrance"] = "", ["WeaponPotions"] = "",
            ["Pack"] = "", ["_armourPotions"] = "", ["_firewallStrength"] = "", ["OriginalRecord"] = "", ["Saints"] = "", ["SetAsideSaintBits"] = "", ["Formulas"] = "", ["NewFormulas"] = "",
        },
        // a location is a land's as a whole: put away with it; those the land's catching-up may change are put back by LandAway.Remember
        [typeof(World.Location)] = new()
        {
            ["Index"] = "", ["Name"] = "", ["X"] = "", ["Y"] = "", ["Danger"] = "", ["Size"] = "", ["ModPlace"] = "", ["OriginalRecord"] = "",
            ["Icon"] = "put back", ["ArrivalCard"] = "put back", ["EncounterCard"] = "put back", ["NoticeRange"] = "put back", ["Reputation"] = "put back",
            ["Flags"] = "put back", ["LocalValues"] = "put back", ["CacheHandle"] = "put back", ["Mark"] = "put back", ["Recorded"] = "put back",
        },
        [typeof(ModState)] = new()
        {
            ["Places"] = "put away with the land (ModStates.PlaceValuesOf)", ["Until"] = "those of places, with them",
            ["Quests"] = "ModQuestDetails.Map",
            // an encounter, a map event and an event on a date are known by their mod's ids, whichever land each is for; a dungeon is known
            // by its card and page, wherever its door is
            ["EncountersMet"] = "", ["MapEvents"] = "", ["Events"] = "", ["Dungeons"] = "",
            ["Version"] = "", ["Game"] = "",
            // who joined goes with the party; an ended state and a value set ahead name their place with its land
            ["Companions"] = "", ["EndedStates"] = "", ["Ahead"] = "taken by its land on the first visit (ModStates.TakeAhead)",
        },
        // words for the next battle, written before each: kinds of battlefield and of enemies, no place
        [typeof(Battles.BattleOrders)] = new()
        {
            ["Mode"] = "", ["BattlefieldType"] = "", ["Seed"] = "", ["EnemyTypes"] = "", ["Flags"] = "", ["Result"] = "",
        },
    };

    /// <summary>A new part of a character, a place, a mod's state or a battle's orders fails here until someone has asked whether it names a place.</summary>
    [Fact]
    public void WhatTheStateHoldsKeepsTheLandsApart()
    {
        foreach (var (type, known) in Inside)
        {
            // (what is only worked out from the others holds nothing)
            var held = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Select(f => f.Name.StartsWith('<') ? f.Name[1..f.Name.IndexOf('>', StringComparison.Ordinal)] : f.Name).ToList();
            Assert.Equal([], held.Except(known.Keys).Select(n => $"{type.Name}.{n} is new"));
            Assert.Equal([], known.Keys.Except(held).Select(n => $"{type.Name}.{n} is gone"));
        }
    }

    [Fact]
    public void EveryPartOfTheStateHasItsOwner()
    {
        var all = typeof(GameState).GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Select(p => p.Name)
            .Where(n => n != "Item").ToHashSet();
        Assert.Equal([], all.Except(Owners.Keys));
        Assert.Equal([], Owners.Keys.Except(all));
        // a field that is no property's own would hold something the list above does not name
        var fields = typeof(GameState).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Select(f => f.Name).Where(n => !n.StartsWith('<')).Order().ToList();
        Assert.Equal(["_city", "_cityStates", "_data"], fields);
    }

    /// <summary>
    /// What hangs on a game from outside, by a table of its own (ConditionalWeakTable): the rules' own are the mods' values and the quest
    /// journal. Both keep the lands apart themselves.
    /// </summary>
    [Fact]
    public void WhatHangsOnAGameIsKnown()
    {
        var tables = typeof(GameState).Assembly.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            .Where(f => f.FieldType.IsGenericType && f.FieldType.GetGenericTypeDefinition() == typeof(System.Runtime.CompilerServices.ConditionalWeakTable<,>)
                && f.FieldType.GetGenericArguments()[0] == typeof(GameState))
            .Select(f => $"{f.DeclaringType!.Name}.{f.Name}").Order();
        Assert.Equal(["ModStates.Stores", "QuestJournals.Journals"], tables);
    }
}
