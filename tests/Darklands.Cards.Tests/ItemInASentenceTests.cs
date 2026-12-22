using Darklands.Content.Formats.Text.Strings;

namespace Darklands.Cards.Tests;

/// <summary>An item's name in a sentence: a promised reward's words (docs/MODS.md "Quest details").</summary>
public class ItemInASentenceTests
{
    [Theory]
    [InlineData("Lantern", "a lantern", "lanterns")]
    [InlineData("Hand Axe", "a hand axe", "hand axes")]
    [InlineData("Iron Spike", "an iron spike", "iron spikes")]
    [InlineData("Throwing Knife", "a throwing knife", "throwing knives")]
    [InlineData("Torch", "a torch", "torches")]
    [InlineData("Love Letters", "love letters", "love letters")]
    [InlineData("Letter of Credit", "a letter of credit", "letters of credit")]
    [InlineData("Sword of Ulm", "a sword of Ulm", "swords of Ulm")]
    [InlineData("Town seal", "a town seal", "town seals")]
    [InlineData("S.Ita's Needle", "S.Ita's Needle", "S.Ita's Needle")]
    [InlineData("V:Scale", "V:Scale", "V:Scale")]
    [InlineData("{ $item }", "{ $item }", "{ $item }")]
    [InlineData("", "", "")]
    public void AnItemIsNamedAsASentenceNamesIt(string name, string one, string many)
    {
        Assert.Equal(one, ItemInASentence.One(name));
        Assert.Equal(many, ItemInASentence.Many(name));
    }
}
