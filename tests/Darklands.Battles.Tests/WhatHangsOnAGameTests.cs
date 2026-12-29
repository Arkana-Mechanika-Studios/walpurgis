using System.Reflection;
using System.Runtime.CompilerServices;
using Darklands.Core;

namespace Darklands.Battles.Tests;

/// <summary>
/// What the program hangs on a game from outside, by tables of its own (ConditionalWeakTable), is no property of <see cref="GameState"/>, and
/// the tests of who owns the state's parts do not see it (StateOwnershipTests, which has Darklands.Core's own). A new table fails here until
/// someone has asked whether it holds something of one land: that would have to stay behind when the party sails.
/// </summary>
public sealed class WhatHangsOnAGameTests
{
    [Fact]
    public void EveryTableIsKnownAndHoldsNothingOfOneLand()
    {
        var tables = new[] { typeof(Cards.CardContext).Assembly, typeof(Persistence.SaveFolder).Assembly, typeof(Simulation.NewGame).Assembly, typeof(Presentation.DarklandsGame).Assembly }
            .SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(f => f.FieldType.IsGenericType && f.FieldType.GetGenericTypeDefinition() == typeof(ConditionalWeakTable<,>)
                && f.FieldType.GetGenericArguments()[0] is var key && (key == typeof(GameState) || key == typeof(Core.World.Location) || key == typeof(object)))
            .Select(f => $"{f.DeclaringType!.Name}.{f.Name}").Order(StringComparer.Ordinal);
        Assert.Equal([
            // the cards' own words between two visits: the best climber and the like, and the standing read on arrival, which a passage ends with
            "CardContext.DataWordsOf", "CardContext.ExtrasOf", "CardContext.MemoryOf",
            // the rules a game plays with
            "DarklandsGame._ownRules",
            // the parts of the maps' places no played map has, by map; a place's things of an item no played mod has, by the place itself
            "MapPlaces.Asleep", "MapSaves.Asleep",
            // the mods a game was played with, and what waits for a mod that is not: items, formulae, saints
            "ModdedSaves.Used", "NewFormulaSaves.HeldBy", "NewItemSaves.LootOf",
            // home's new places: only home has any
            "NewPlaceSaves.Kept", "NewPlaceStores.Waiting",
            "NewSaintSaves.HeldBy",
        ], tables);
    }
}
