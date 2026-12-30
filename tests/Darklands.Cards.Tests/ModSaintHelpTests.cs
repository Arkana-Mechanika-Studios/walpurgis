using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>The effect <c>saintHelps</c> (docs/MODS.md "A saint's help"): the help of an answered prayer without the prayer, of a saint or written in blocks.</summary>
public sealed class ModSaintHelpTests
{
    private static string Json(string effect) => $$"""
        { "cards": [ { "number": 366, "savesAs": 4, "pages": [ { "text": "a", "do": {{effect}}, "next": 2 } ] } ] }
        """;

    private static ModFolder Mod(string effect) => ModFolder.Parse("x", "m", Json(effect));

    private static void Run(string effect, GameState state)
    {
        Assert.Empty(Mod(effect).Problems);
        var set = ModSet.Load([new ModManifest("x", "m", Json(effect), null)]);
        Assert.Equal(2, set.Cards.Find(366)!.Run(new CardContext(state, CardHarness.World!, new ScriptedScreen(0)) { PersonalNames = CardHarness.PersonalNames }));
    }

    private static GameState Game(uint seed = 1)
    {
        var state = CardHarness.NewGame(seed, location: 3);
        state.Data = CardHarness.World!;
        // wounded, so that a saint who heals has something to do
        foreach (var member in state.Party.Slots)
        {
            member[Core.Characters.Attribute.Endurance] = 5;
            member[Core.Characters.Attribute.Strength] = 9;
        }
        return state;
    }

    /// <summary>Each of the game's 136 saints by a card, and by a prayer that is answered: the same game after it, byte for byte, but for the Divine Favor a prayer costs.</summary>
    [Fact]
    public void EverySaintHelpsAsWhenAPrayerIsAnswered()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        for (var saint = 0; saint < ModFolder.SaintCount; saint++)
        {
            // a game whose next prayer is answered: the prayer's own roll is the first draw
            var seed = 0u;
            GameState prayed;
            int favor;
            do
            {
                prayed = Game(++seed);
                favor = prayed.Party.Slots[1][Core.Characters.Attribute.DivineFavor];
            }
            while (!new SaintPrayer(prayed, 1, saint, PrayerMode.ForMember).Pray(1, SaintEffects.Instance));
            var given = Game(seed);
            _ = given.Random.Below(100);
            prayed.Party.Slots[1][Core.Characters.Attribute.DivineFavor] = favor;
            given.Party.Slots[1][Core.Characters.Attribute.DivineFavor] = favor;
            Run($$"""{ "saintHelps": "saint:{{saint}}", "to": 2 }""", given);
            Assert.True(OriginalSaves.Write(prayed).Sav.AsSpan().SequenceEqual(OriginalSaves.Write(given).Sav), $"saint:{saint} helps otherwise");
            Assert.Equal(prayed.Random.NextRaw(), given.Random.NextRaw());
        }
    }

    [Fact]
    public void AListOfBlocksHelpsAsANewSaintsWould()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var other = Game();
        Run("""{ "saintHelps": [ { "raise": "Charisma", "by": [4, 8] }, { "heal": "Endurance", "percent": 100 } ] }""", state);
        Run("""{ "saintHelps": [ { "raise": "Charisma", "by": [4, 8] }, { "heal": "Endurance", "percent": 100 } ], "to": 3 }""", other);
        Assert.InRange(state.Party.Leader[Core.Characters.Attribute.Charisma] - Game().Party.Leader[Core.Characters.Attribute.Charisma], 4, 8);
        Assert.Equal(state.Party.Leader.AttributeMaximums[0], state.Party.Leader[Core.Characters.Attribute.Endurance]);
        // the third member instead: the leader is as he was
        Assert.Equal(5, other.Party.Leader[Core.Characters.Attribute.Endurance]);
        Assert.Equal(other.Party.Slots[2].AttributeMaximums[0], other.Party.Slots[2][Core.Characters.Attribute.Endurance]);
    }

    [Theory]
    [InlineData("""{ "saintHelps": 41 }""", "\"saintHelps\"")]
    [InlineData("""{ "saintHelps": "saint:136" }""", "saint:")]
    [InlineData("""{ "saintHelps": "saint:41", "to": "party" }""", "\"to\"")]
    [InlineData("""{ "saintHelps": [] }""", "at least one block of help")]
    [InlineData("""{ "saintHelps": [ { "juggle": 3 } ] }""", "\"saintHelps\", ")]
    public void WhatCannotBeUsedIsSaid(string effect, string problem) => Assert.Contains(Mod(effect).Problems, p => p.Contains(problem, StringComparison.Ordinal));

    /// <summary>A new saint, of this mod or another, is named like the ones a card teaches: the loader asks whether a played mod adds it.</summary>
    [Fact]
    public void ANewSaintIsNamedToTheLoader() =>
        Assert.Contains(Mod("""{ "saintHelps": "other:st-wayfarer" }""").NewRecordsNamed, n => n is { Kind: "saint", Id: "other:st-wayfarer" });
}
