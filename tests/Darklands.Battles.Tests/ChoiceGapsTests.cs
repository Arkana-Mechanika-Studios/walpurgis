using Darklands.Cards;
using Darklands.Presentation.Graphics;

namespace Darklands.Battles.Tests;

/// <summary>The room between a mod card's text and its choices (<see cref="ChoiceGaps"/>): the marks, and the lines as the card screen draws them.</summary>
public sealed class ChoiceGapsTests
{
    private const byte Gap = CardTextLayout.Paragraph;
    private const byte Choice = CardTextLayout.PlainOption;

    [Fact]
    public void TwoMarksStandBeforeTheFirstChoiceThatShowsAndOneBeforeEachOther()
    {
        byte[] text = [(byte)'a', 10, Choice, (byte)'b', 10, Choice, (byte)'c', 10, Choice, (byte)'d'];
        Assert.Equal([(byte)'a', 10, Gap, Gap, Choice, (byte)'b', 10, Gap, Choice, (byte)'c', 10, Gap, Choice, (byte)'d'], ChoiceGaps.Of(text, []));
        // a hidden choice takes no room, first or later
        Assert.Equal([(byte)'a', 10, Choice, (byte)'b', 10, Gap, Gap, Choice, (byte)'c', 10, Choice, (byte)'d'],
            ChoiceGaps.Of(text, [OptionState.Hidden, OptionState.Enabled, OptionState.Hidden]));
        Assert.Equal([(byte)'a'], ChoiceGaps.Of(new byte[] { (byte)'a' }, []));
    }

    [Fact]
    public void AModsLineStandsApartOnlyOnAMenuWhoseOwnChoicesDo()
    {
        byte[] apart = [(byte)'a', 10, Gap, Gap, Choice, (byte)'b', 10, Gap, Choice, (byte)'c', 10, Choice, (byte)'m', 10, Choice, (byte)'n'];
        Assert.Equal([.. apart[..11], Gap, Choice, (byte)'m', 10, Gap, Choice, (byte)'n'], ChoiceGaps.Between(apart, 2)!);
        Assert.Null(ChoiceGaps.Between(new byte[] { (byte)'a', 10, Choice, (byte)'b', 10, Choice, (byte)'m' }, 1));
        Assert.Null(ChoiceGaps.Between(new byte[] { (byte)'a', 10, Choice, (byte)'m' }, 1));
    }
}
