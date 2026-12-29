using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Presentation;

namespace Darklands.Battles.Tests;

/// <summary>
/// Load Saved Game in a battle, the load screen left with Esc (rule FixLoadScreenEscape), through the player's game loop. While a battle runs
/// the game's events (its quests, its brews, the doors closed to the party) wait outside the event table (<see cref="EventLog.Shutdown"/>), and
/// only the battle's end reads them back. With the rule the party goes back to its battle; the original goes on with an emptied game.
/// </summary>
public sealed class LoadInBattleTests
{
    /// <summary>Two cards that send the Quick Start party into a battle within a few keys, one by the card's result and one with a battle of its own.</summary>
    private const int BattleAsResult = 0x5B, BattleOfTheCard = 0x2F;

    /// <summary>A game with two events in it, played through a script; what a test wants to look at is read where the script says "x:".</summary>
    private sealed class Played
    {
        public required DarklandsGame Game { get; init; }

        public required RcPlayTests.RcHost Host { get; init; }

        public GameState State => Game.Playing!;

        public TacticalBattle Battle => Game.Battles!.Current!.Tactics!;

        public Dictionary<string, Action> At { get; } = [];
    }

    private static Played Game(GameFiles files, OriginalBehaviour rules, int card, params string[] script)
    {
        // the card's texts and its first choice until the battle is there, then the test's own script
        var host = new RcPlayTests.RcHost(["k:q", "w:10", "x:begin", .. Enumerable.Repeat(new[] { "x:until the battle", "k:space", "w:3", "x:until the battle", "k:1", "w:3" }, 20).SelectMany(s => s),
            "w:20", .. script]);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, SaveDirectory = TempCopies.Create("load-in-battle-"),
            QuickstartCard = card, Behaviour = rules,
        };
        game.Ui.KeyboardCardMenus = true;
        var played = new Played { Game = game, Host = host };
        host.Reached = at =>
        {
            if (at == "begin")
            {
                // a knight's task and a brew
                played.State.Events.Create(10, 2, 0x5F, EventKinds.Quest, 5, 1, 0, 9998, 0, 3);
                played.State.Events.Create(-2, 1, 0, EventKinds.Brew, 3, 1, 0, 500, 0, 0);
            }
            else if (at == "until the battle")
            {
                if (game.Fighting)
                {
                    host.SkipTo("w:20");
                }
            }
            else
            {
                played.At[at]();
            }
        };
        return played;
    }

    private static string EventsOf(IEnumerable<TimedEvent> events) =>
        string.Join("; ", events.Select(e => $"{e.Kind:X}/{e.Tag}@{e.Location} {e.Owner} {e.Value} to {ModStates.HourNumber(e.End)}"));

    private static string PartyOf(GameState state) =>
        string.Join("; ", state.Party.Slots.Select(m => $"{m.Name} {m.Status} {string.Join(",", m.Attributes)} {string.Join(",", m.Pack.Select(i => $"{i.Code}x{i.Count}"))}"));

    // the members who stand, in what PartyOf told
    private static int Able(string party) => party.Split("; ").Count(m => m.Contains(" Able ", StringComparison.Ordinal));

    public static TheoryData<RulePreset, int> WithTheRule => new()
    {
        { RulePreset.Fixed, BattleAsResult }, { RulePreset.Fixed, BattleOfTheCard }, { RulePreset.Restored, BattleAsResult },
    };

    /// <summary>
    /// With the rule Esc goes back to the battle, as it stood: its screen, its clock (however long the load screen was up) and its fighters.
    /// When the battle is over the game's events are back; 1.2.0 to 1.3.0-rc2 left the battle, and the events were gone for good.
    /// </summary>
    [Theory]
    [MemberData(nameof(WithTheRule))]
    public void EscGoesBackToTheBattleAndTheEventsComeBackAfterIt(RulePreset rules, int card)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var played = Game(files, OriginalBehaviour.Of(rules), card,
            ["x:before", "c:2600", "w:30", "k:y", "w:30", "x:load screen", "w:1200", "k:esc", "w:4", "x:after", "w:20",
            .. Enumerable.Repeat(new[] { "x:is it over", "k:esc", "w:4", "k:space", "w:4" }, 200).SelectMany(s => s)]);
        var (ui, over) = (played.Game.Ui, false);
        TacticalBattle? battle = null;
        (string Events, string Party, int Clock, byte[] Pixels, uint[] Palette) before = ("", "", 0, [], []);
        played.At["before"] = () =>
        {
            battle = played.Battle;
            // paused: nothing moves but the colours of the water and the fire
            if (!battle.Paused)
            {
                battle.TogglePause();
            }
            Assert.Empty(played.State.Events.All());
            Assert.Equal((played.State.BattleOrders.Flags & 1) != 0, card == BattleAsResult);
            before = (EventsOf(played.State.Events.OfTheGame), PartyOf(played.State), battle.Battle.Clock, [.. ui.Canvas.Screen.Pixels], [.. ui.Canvas.Screen.Palette]);
            Assert.True(ui.Cycles.Running && ui.Cycles.Turning(1) && ui.Cycles.Turning(2) && ui.Cycles.Turning(4));
        };
        played.At["load screen"] = () => Assert.NotEqual(before.Palette, ui.Canvas.Screen.Palette);
        played.At["after"] = () =>
        {
            Assert.True(played.Game.Fighting);
            Assert.Same(battle, played.Battle);
            Assert.Equal((before.Party, before.Clock), (PartyOf(played.State), battle!.Battle.Clock));
            Assert.Equal(before.Palette, ui.Canvas.Screen.Palette);
            Assert.InRange(before.Pixels.Zip(ui.Canvas.Screen.Pixels).Count(p => p.First != p.Second), 0, 400);
            Assert.True(ui.Cycles.Running && ui.Cycles.Turning(1) && ui.Cycles.Turning(2) && ui.Cycles.Turning(4));
        };
        played.At["is it over"] = () =>
        {
            // (the place of BattleAsResult sends a party that leaves it into its next battle at once)
            var next = played.Game.Fighting && played.Battle != battle;
            if (played.Game.Fighting && !next)
            {
                if (battle!.Paused)
                {
                    battle.TogglePause();
                }
                ModDungeonPlayTests.Strike(battle);
                if (card == BattleAsResult)
                {
                    ModDungeonPlayTests.WalkOut(battle, 0);
                }
            }
            else if (!over)
            {
                over = true;
                Assert.Equal(next, played.State.Events.InBattle);
                Assert.StartsWith(before.Events, EventsOf(played.State.Events.OfTheGame), StringComparison.Ordinal);
                Assert.Equal(Able(before.Party), Able(PartyOf(played.State)));
            }
        };
        played.Game.Run();
        Assert.True(over, "the battle did not end");
    }

    /// <summary>A battle that is not paused stands still while the load screen is up: nobody is struck behind it.</summary>
    [Fact]
    public void TheBattleStandsStillBehindTheLoadScreen()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // twenty seconds on the load screen: 1200 ticks of the battle's clock
        var played = Game(files, OriginalBehaviour.Of(RulePreset.Fixed), BattleOfTheCard,
            "x:run", "w:5", "x:running", "c:2600", "w:5", "k:y", "w:1250", "k:esc", "w:20", "x:after", "w:30", "x:later");
        var clocks = new List<int>();
        played.At["run"] = () =>
        {
            played.Battle.PendingOrderMember = -1;
            if (played.Battle.Paused)
            {
                played.Battle.TogglePause();
            }
        };
        played.At["running"] = played.At["after"] = played.At["later"] = () => clocks.Add(played.Battle.Battle.Clock);
        played.Game.Run();
        Assert.Equal(3, clocks.Count);
        Assert.InRange(clocks[1] - clocks[0], 1, 100);
        Assert.True(clocks[2] > clocks[1], "the battle does not go on");
    }

    /// <summary>A screen open over the battle (the character sheet) is what Esc goes back to when Alt-L was pressed there; then the battle goes on.</summary>
    [Fact]
    public void EscGoesBackToTheSheetOpenOverTheBattle()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var played = Game(files, OriginalBehaviour.Of(RulePreset.Fixed), BattleAsResult,
            "x:pause", "c:3B00", "w:30", "x:sheet", "c:2600", "w:30", "k:y", "w:30", "k:esc", "w:10", "x:sheet again", "k:esc", "w:20", "x:battle");
        byte[] sheet = [];
        var seen = 0;
        played.At["pause"] = () =>
        {
            if (!played.Battle.Paused)
            {
                played.Battle.TogglePause();
            }
        };
        played.At["sheet"] = () => (sheet, seen) = ([.. played.Game.Ui.Canvas.Screen.Pixels], 1);
        played.At["sheet again"] = () =>
        {
            Assert.Equal(sheet, played.Game.Ui.Canvas.Screen.Pixels);
            Assert.False(played.Game.Ui.Cycles.Running);
            seen = 2;
        };
        played.At["battle"] = () =>
        {
            Assert.True(played.Game.Fighting);
            Assert.NotEqual(sheet, played.Game.Ui.Canvas.Screen.Pixels);
            Assert.True(played.Game.Ui.Cycles.Running);
            seen = 3;
        };
        played.Game.Run();
        Assert.Equal(3, seen);
    }

    /// <summary>
    /// Without the rule the game goes on as in 1992: the battle is left for the card that led to it, the party's slots and the events are empty.
    /// The event table is the game's again, so whatever looks for its events (the quest journal, a save) finds what the game has: none.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutTheRuleTheGameGoesOnEmptied(bool preset)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var played = Game(files, preset ? OriginalBehaviour.Of(RulePreset.Original) : OriginalBehaviour.Faithful, BattleAsResult,
            "x:before", "c:2600", "w:30", "k:y", "w:30", "k:esc", "w:30", "x:after");
        var seen = false;
        played.At["before"] = () => Assert.Equal((true, 2), (played.State.Events.InBattle, played.State.Events.OfTheGame.Count));
        played.At["after"] = () =>
        {
            seen = true;
            Assert.False(played.Game.Fighting);
            Assert.All(played.State.Party.Slots, m => Assert.Equal(CharacterStatus.Empty, m.Status));
            Assert.False(played.State.Events.InBattle);
            Assert.Empty(played.State.Events.OfTheGame);
        };
        played.Game.Run();
        Assert.True(seen);
    }
}
