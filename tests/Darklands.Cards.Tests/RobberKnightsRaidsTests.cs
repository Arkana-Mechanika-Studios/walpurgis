using Darklands.Cards.Scripts;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;

namespace Darklands.Cards.Tests;

/// <summary>
/// The robber knight's men (card 0x92) and the raids counted against their knight: greeting them divides by the raids plus 1, and battles
/// lost at his castle bring the raids to -1 (<see cref="OriginalBehaviour.FixRobberKnightsRaidsDivision"/>, B-3aed80). The testers' exact
/// mode ends there as the 1992 program does; in the three rule sets of a player the card goes on, with the draws of a party that has no
/// raids. Skipped without the game files.
/// </summary>
public sealed class RobberKnightsRaidsTests
{
    private const int Greet = 2;
    private const int Challenge = 3;

    /// <summary>The knight's last stand at his tower, the battle whose loss lowers the raids.</summary>
    private const int LastStand = 0x75;

    /// <summary>The battle result "the party is beaten".</summary>
    private const int Beaten = 3;

    public static TheoryData<RulePreset> PlayerPresets => [RulePreset.Original, RulePreset.Fixed, RulePreset.Restored];

    /// <summary>A new game at a robber knight's castle with no raids counted.</summary>
    private static GameState AtTheCastle(OriginalBehaviour rules, uint seed)
    {
        var state = CardHarness.NewGame(seed);
        state.Behaviour = rules;
        var castle = state.Locations.First(l => l.Icon == 2);
        state.CurrentLocation = castle.Index;
        state.MapPosition = castle.Position;
        return state;
    }

    /// <summary>
    /// What one meeting with the men came to: the texts and menus shown, the chance told for the line, and the dice after it.
    /// </summary>
    private sealed record Meeting(string Shown, int? Chance, uint Dice);

    /// <summary>The party greets the men with the given count of raids; every battle is won.</summary>
    private static Meeting GreetTheMen(OriginalBehaviour rules, int raids, uint seed)
    {
        var state = AtTheCastle(rules, seed);
        state.Events.Create(-2, state.CurrentLocation, 0, EventKinds.LocationFact, 2, 0, 0, 999, 0, 3);
        state.Events[state.Events.Last]!.Value = (short)raids;
        var screen = new ScriptedScreen(Greet);
        var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames, Battle = (_, _, _) => 0 };
        state.CurrentCard = RobberKnightsMen.CardNumber;
        new RobberKnightsMen().Run(context);
        return new Meeting(string.Join("; ", screen.Log), screen.LastHint?.Chance, ((MscRandom)state.Random).State);
    }

    [Fact]
    public void TheExactModeEndsAtMinusOneAsTheOriginalDoes()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        Assert.Throws<DivideByZeroException>(() => GreetTheMen(OriginalBehaviour.Faithful, -1, 1));
    }

    [Theory]
    [MemberData(nameof(PlayerPresets))]
    public void AtMinusOneAPlayersPartyIsRatedAsWithNoRaids(RulePreset preset)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        for (uint seed = 1; seed <= 40; seed++)
        {
            Assert.Equal(GreetTheMen(OriginalBehaviour.Of(preset), 0, seed), GreetTheMen(OriginalBehaviour.Of(preset), -1, seed));
        }
    }

    [Theory]
    [MemberData(nameof(PlayerPresets))]
    public void EveryOtherCountIsAsInTheOriginal(RulePreset preset)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var raids in new[] { -5, -3, -2, 0, 1, 2, 5 })
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                var exact = GreetTheMen(OriginalBehaviour.Faithful, raids, seed);
                Assert.Equal(exact, GreetTheMen(OriginalBehaviour.Of(preset), raids, seed));
                Assert.True(raids >= 0 || exact.Chance == 1, $"raids {raids}: the chance is {exact.Chance}");
            }
        }
    }

    /// <summary>
    /// How a player comes there: the first battle lost at the tower. With a task against the knight the count is there already, at 0, and the
    /// defeat leaves -1 in every rule set. Without one it leaves -2 in the original (a new event counts its first addition twice) and -1 in
    /// Fixed and Restored. Whichever it is, the men can be greeted afterwards.
    /// </summary>
    [Theory]
    [InlineData(RulePreset.Original, true, -1)]
    [InlineData(RulePreset.Fixed, true, -1)]
    [InlineData(RulePreset.Restored, true, -1)]
    [InlineData(RulePreset.Original, false, -2)]
    [InlineData(RulePreset.Fixed, false, -1)]
    [InlineData(RulePreset.Restored, false, -1)]
    public void ADefeatAtTheTowerBringsTheRaidsBelowZero(RulePreset preset, bool task, int expected)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = AfterADefeatAtTheTower(OriginalBehaviour.Of(preset), task);
        Assert.Equal(expected, state.Events.FactValue(3, 2, state.CurrentLocation));
        MeetAndGreet(state);
    }

    /// <summary>
    /// The same in the exact mode, as seen in the 1992 program: with a task one defeat is enough to end it, without one it is not.
    /// </summary>
    [Fact]
    public void InTheExactModeOneDefeatIsEnoughWithATask()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var withTask = AfterADefeatAtTheTower(OriginalBehaviour.Faithful, task: true);
        Assert.Equal(-1, withTask.Events.FactValue(3, 2, withTask.CurrentLocation));
        Assert.Throws<DivideByZeroException>(() => MeetAndGreet(withTask));

        var without = AfterADefeatAtTheTower(OriginalBehaviour.Faithful, task: false);
        Assert.Equal(-2, without.Events.FactValue(3, 2, without.CurrentLocation));
        MeetAndGreet(without);
    }

    /// <summary>
    /// A game whose party has just lost the knight's last stand, his challenge accepted, with or without a fortress's task against him.
    /// </summary>
    private static GameState AfterADefeatAtTheTower(OriginalBehaviour rules, bool task)
    {
        for (uint seed = 1; seed <= 200; seed++)
        {
            var state = AtTheCastle(rules, seed);
            if (task)
            {
                // as the fortress gives it (FortressByDay), the task's facts at the castle itself
                Quests.StartQuest3(state, 0x0A, state.CurrentLocation, 0x62, 0x0F, 2, 0, state.CurrentLocation);
            }
            var lost = false;
            var context = new CardContext(state, CardHarness.World!, new ScriptedScreen(Challenge))
            {
                PersonalNames = CardHarness.PersonalNames,
                Battle = (battlefield, _, _) =>
                {
                    lost |= battlefield == LastStand;
                    return Beaten;
                },
            };
            state.CurrentCard = RobberKnightsTower.CardNumber;
            new RobberKnightsTower().Run(context);
            if (lost)
            {
                return state;
            }
        }
        throw new InvalidOperationException("the knight never accepted the challenge");
    }

    /// <summary>The party meets the knight's men and greets them; a battle is won.</summary>
    private static void MeetAndGreet(GameState state)
    {
        state.CurrentCard = RobberKnightsMen.CardNumber;
        new RobberKnightsMen().Run(new CardContext(state, CardHarness.World!, new ScriptedScreen(Greet))
        {
            PersonalNames = CardHarness.PersonalNames,
            Battle = (_, _, _) => 0,
        });
    }
}
