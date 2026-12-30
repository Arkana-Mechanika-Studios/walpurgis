using Darklands.Cards;
using Darklands.Core.Rules;

namespace Darklands.Simulation.Mods;

public abstract partial record CardAction
{
    /// <summary>
    /// <c>saintHelps</c> with a saint: what an answered prayer to <paramref name="Saint"/> gives the member, by the same rule
    /// (<see cref="SaintBook"/>) and with the same draws. Nothing is prayed: no Divine Favor is spent, no chance is rolled, and nobody needs to know the saint.
    /// </summary>
    public sealed record SaintHelps(int Saint, CardWho To) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            foreach (var member in To.Members(c))
            {
                SaintBook.Help(c.State, member, Saint);
            }
            return true;
        }
    }

    /// <summary>
    /// <c>saintHelps</c> with a list of blocks, the ones the <c>help</c> of a mod's new saint is written in (docs/modding/SAINT-HELP.md): the member
    /// gets that help, in the order written.
    /// </summary>
    /// <param name="SaintNumber">The number of a saint a block teaches, by its id.</param>
    public sealed record HelpAsASaint(IReadOnlyList<SaintHelpBlock> Help, CardWho To, Func<string, int> SaintNumber) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            // (a fire protection is kept by the number of a saint: that of a new saint without a base)
            var boons = SaintBook.Compile(Help, Content.Records.NewSaints.NoBase, SaintNumber);
            foreach (var member in To.Members(c))
            {
                SaintBook.Help(c.State, member, boons);
            }
            return true;
        }
    }
}
