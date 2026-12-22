using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles.Dungeons;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A data card's dungeon page (docs/MODS.md "Dungeons"): how it is written, what is refused and why, what the card orders of the main loop,
/// and where each way of coming out leads. The dungeons themselves are played in the battle tests (ModDungeonPlayTests).
/// </summary>
public sealed class ModDungeonPageTests
{
    private const string Results = """ "won": 10, "fled": 11, "beaten": 12, "surrendered": 13 """;

    private const string Bandits = """ "foes": [ { "enemy": "enemy:7", "count": 2 } ] """;

    /// <summary>The first page of a mod's card whose page is this dungeon, and the lines the loading said.</summary>
    private static (DataCard? Card, string Log) Load(string dungeon, string results = Results, int number = 366, string more = "")
    {
        var log = new List<string>();
        var place = number > CardRegistry.LastOriginalCard ? "\"savesAs\": 2," : "\"overrides\": true,";
        var set = ModSet.Load([new ModManifest("x", "test-mod", $$"""
            { "version": "1.0", "cards": [ { "number": {{number}}, {{place}} "name": "$Test00", "pages": [ { "id": "in", "dungeon": { {{dungeon}} }, {{results}} {{more}} } ] } ] }
            """, null)], log.Add);
        return (set.Cards.Find(number) as DataCard, string.Join("\n", log));
    }

    [Fact]
    public void ADungeonIsReadWithAllItsParts()
    {
        var (card, log) = Load($$"""
            "kind": "castle", "size": "large", "example": 41, "guard": "many", "usualLoot": false, "newEachTime": true,
            "foes": [ { "enemy": "enemy:7", "count": { "from": 2, "to": 5 }, "quality": "lore / 4 + 1" }, { "enemy": "enemy:12", "count": 1 } ],
            "leader": { "enemy": "enemy:9", "quality": 6 }, "loot": [ { "item": "item:58", "count": 3 } ], "object": { "item": "item:20", "in": "leader" }
            """);
        Assert.True(card is not null, log);
        var dungeon = card.Pages[0].Dungeon!;
        Assert.Equal((DungeonKind.Castle, DungeonSize.Large, 41, DungeonGuard.Many, false, true),
            (dungeon.Kind, dungeon.Size, dungeon.Example, dungeon.Guard, dungeon.UsualLoot, dungeon.NewEachTime));
        Assert.Equal((20, true), dungeon.Object);
        Assert.Equal([(58, 3)], dungeon.Loot);
        Assert.Equal((9, 6), (dungeon.Leader!.Value.Type, dungeon.Leader.Value.Quality.From));
        Assert.Equal(LeaderPlace.Deep, dungeon.LeaderWaits);
        // the plan: the quality worked out, the range kept for the posts to roll
        var plan = dungeon.Plan(41, 2, a => a.Expression is null ? a.From : 4);
        Assert.Equal([new DungeonFoe(7, 4, 2, 5), new DungeonFoe(12, 1, 1, 1)], plan.Foes);
    }

    [Fact]
    public void TheLeaderWaitsWhereTheAuthorSays()
    {
        var dungeon = Load($$""" "kind": "castle", {{Bandits}}, "leader": { "enemy": "enemy:9", "waits": "anywhere" } """).Card!.Pages[0].Dungeon!;
        Assert.Equal(LeaderPlace.Anywhere, dungeon.LeaderWaits);
        Assert.Equal(LeaderPlace.Anywhere, dungeon.Plan(1, 2, a => a.From).LeaderWaits);
    }

    [Fact]
    public void WhatIsLeftOutHasItsUsualValue()
    {
        var dungeon = Load($$""" "kind": "mine", {{Bandits}} """).Card!.Pages[0].Dungeon!;
        Assert.Equal((DungeonSize.Small, DungeonGuard.Some, true, false, null, null, null),
            (dungeon.Size, dungeon.Guard, dungeon.UsualLoot, dungeon.NewEachTime, dungeon.Example, dungeon.Leader, dungeon.Object));
    }

    [Theory]
    [InlineData(""" "kind": "drawn", "map": "cellar.json" """, "drawn by hand is for a later version")]
    [InlineData(""" "kind": "castle", "map": {}, "foes": [ { "enemy": "enemy:7", "count": 2 } ] """, "drawn by hand is for a later version")]
    [InlineData(""" "kind": "tomb", "foes": [ { "enemy": "enemy:7", "count": 2 } ] """, "\"kind\" must be \"castle\" or \"mine\"")]
    [InlineData(""" "foes": [ { "enemy": "enemy:7", "count": 2 } ] """, "\"kind\" must be")]
    [InlineData(""" "kind": "castle", "size": "huge", "foes": [ { "enemy": "enemy:7", "count": 2 } ] """, "\"size\" must be")]
    [InlineData(""" "kind": "castle" """, "\"foes\" must be a list")]
    [InlineData(""" "kind": "castle", "foes": [] """, "\"foes\" must be a list")]
    [InlineData(""" "kind": "castle", "foes": [ { "enemy": "enemy:7", "count": 9 } ] """, "count")]
    [InlineData(""" "kind": "castle", "floors": 3, "foes": [ { "enemy": "enemy:7", "count": 2 } ] """, "not \"floors\"")]
    [InlineData(""" "kind": "castle", "example": 10000, "foes": [ { "enemy": "enemy:7", "count": 2 } ] """, "example")]
    [InlineData(""" "kind": "castle", "newEachTime": "yes", "foes": [ { "enemy": "enemy:7", "count": 2 } ] """, "must be true or false")]
    [InlineData(""" "kind": "castle", "foes": [ { "enemy": "enemy:7", "count": 2 } ], "object": { "item": "item:58", "in": "leader" } """, "has no \"leader\"")]
    [InlineData(""" "kind": "castle", "foes": [ { "enemy": "enemy:7", "count": 2 } ], "object": { "item": "item:58", "in": "well" } """, "\"in\" must be")]
    [InlineData(""" "kind": "castle", "foes": [ { "enemy": "enemy:7", "count": 2 } ], "leader": { "enemy": "enemy:9", "waits": "outside" } """, "\"waits\" must be")]
    [InlineData(""" "kind": "mine", "foes": [ { "enemy": "enemy:7", "count": 2 } ], "object": { "item": "item:58" } """, "a small mine has no chests")]
    [InlineData(""" "kind": "mine", "foes": [ { "enemy": "enemy:7", "count": 2 } ], "loot": [ { "item": "item:58" } ] """, "a small mine has no chests")]
    public void WhatTheGameCannotPlayIsRefusedWithAReason(string dungeon, string why)
    {
        var (card, log) = Load(dungeon);
        Assert.Null(card);
        Assert.Contains(why, log, StringComparison.Ordinal);
    }

    [Fact]
    public void ADungeonPageNeedsItsResultsAndIsNothingElse()
    {
        var castle = $$""" "kind": "castle", {{Bandits}} """;
        Assert.Null(Load(castle, """ "won": 10 """).Card);
        Assert.Null(Load(castle, more: """, "battle": { "foes": [ { "enemy": "enemy:7", "count": 2 } ] } """).Card);
        Assert.Null(Load(castle, more: """, "text": "In you go." """).Card);
        Assert.NotNull(Load(castle, """ "won": 10, "beaten": 12 """).Card);
    }

    private static CardContext Context(GameState state)
    {
        state.Data = CardHarness.World!;
        return new CardContext(state, CardHarness.World!, new ScriptedScreen(0)) { PersonalNames = CardHarness.PersonalNames };
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(2, 11)]
    [InlineData(3, 12)]
    [InlineData(4, 13)]
    public void TheCardOrdersTheDungeonOfTheMainLoopAndGoesOnByItsResult(int result, int next)
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        var card = Load($$""" "kind": "castle", {{Bandits}} """).Card!;
        var state = CardHarness.NewGame(location: 3);
        (state.CurrentCard, state.PreviousCard) = (366, 44);
        var context = Context(state);
        Assert.Equal(-2, card.Run(context));
        var visit = ModStates.Dungeon(state)!;
        Assert.Equal(("test-mod", 366, "in", 44, 0x7D), (visit.Mod, visit.Card, visit.Page, visit.PreviousCard, context.BattlefieldType));
        // without the mod its saved game names the card of "savesAs"
        Assert.Equal(2, visit.Plan!.CardWithoutTheMod);
        // the loop fights it, names this card as the one before, and runs it again
        visit.Result = result;
        state.PreviousCard = 366;
        Assert.Equal(next, card.Run(context));
        Assert.Null(ModStates.Dungeon(state));
        Assert.Equal(44, state.PreviousCard);
    }

    [Fact]
    public void AnOverridingCardsDungeonLeadsBackToTheGamesCardWithoutTheMod()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        var (card, log) = Load($$""" "kind": "mine", {{Bandits}} """, number: 44);
        Assert.True(card is not null, log);
        var state = CardHarness.NewGame(location: 3);
        state.CurrentCard = 44;
        Assert.Equal(-2, card.Run(Context(state)));
        Assert.Equal(44, ModStates.Dungeon(state)!.Plan!.CardWithoutTheMod);
    }
}
