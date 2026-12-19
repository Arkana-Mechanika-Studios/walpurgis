using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;

namespace Darklands.Cards.Tests.Oracle;

/// <summary>
/// The key test of decision SAINTS-1 on whole games (the card oracle's start states, from the player's own files): for every game saint,
/// its help written out in blocks (<see cref="GameSaintHelp"/>, compiled by <see cref="SaintBook.Compile"/>) leaves the saved game with
/// the same bytes, the random generator in the same state and the bankers' standings the same as the game saint's own row, for the leader,
/// a member and the whole party, at both oracle places, under every rules preset. The game's rows themselves are checked against the
/// original program by <see cref="SaintHelpOracleTests"/>.
/// </summary>
public sealed class SaintHelpBlocksSaveTests
{
    [Fact]
    public void EveryGameSaintWrittenInBlocksSavesAsTheGameSaint()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var differences = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(0, SaintTable.Count, saint =>
        {
            var help = SaintBook.Compile(GameSaintHelp.Of(saint), saint,
                id => int.Parse(id.AsSpan("saint:".Length), System.Globalization.CultureInfo.InvariantCulture));
            foreach (var preset in new[] { RulePreset.Faithful, RulePreset.Original, RulePreset.Fixed, RulePreset.Restored })
            {
                foreach (var location in CardOracleStates.Locations)
                {
                    foreach (var who in new[] { Who.Leader, 0, 2 })
                    {
                        var game = Start(location, preset);
                        var blocks = Start(location, preset);
                        SaintBook.Help(game, who, saint);
                        SaintBook.Help(blocks, who, help);
                        if (Persistence.OriginalSaves.Write(game).Sav.AsSpan().SequenceEqual(Persistence.OriginalSaves.Write(blocks).Sav) is false
                            || ((MscRandom)game.Random).State != ((MscRandom)blocks.Random).State
                            || (game.FuggerStanding, game.MediciStanding) != (blocks.FuggerStanding, blocks.MediciStanding))
                        {
                            differences.Add($"saint {saint}, {preset}, L{location}, who {who}");
                        }
                    }
                }
            }
        });
        Assert.True(differences.IsEmpty, $"{differences.Count} prayer(s) differ:\n" + string.Join("\n", differences.OrderBy(d => d, StringComparer.Ordinal).Take(30)));
    }

    private static GameState Start(int location, RulePreset preset)
    {
        var state = CardOracleStates.New(location, 0);
        state.Behaviour = OriginalBehaviour.Of(preset);
        return state;
    }
}
