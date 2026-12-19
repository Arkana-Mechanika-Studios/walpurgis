using Darklands.Content;
using Darklands.Core;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// <c>$ItemName</c> on a mod card's page names the item the page's own <c>do</c> gives or takes, though the action runs after the
/// text (rough spot S2 of the 1.3 modding tutorial: the text named an earlier item). The screen here notes the item named each time
/// a text or a menu is drawn, which is when the game fills in <c>$ItemName</c>.
/// </summary>
public sealed class ModItemNameTests
{
    private const int Candle = 58;
    private const int Rope = 59;

    /// <summary>A screen that notes, at each text and menu, the item <c>$ItemName</c> would name then.</summary>
    private sealed class NamingScreen : ICardScreen
    {
        public CardContext? Context { get; set; }

        public List<(int Block, int Item)> Named { get; } = [];

        public void Show(string cardName, string picture) { }

        public void ShowPicture(string picture) { }

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => Named.Add((block, Context!.Variables.Item));

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            Named.Add((block, Context!.Variables.Item));
            return 0;
        }

        public void Post(GameMessage message) => TestMessages.Post(this, message);

        public void Tell(GameText message, int member = OptionHint.WholeParty) { }

        public void PassTime(int hours) { }
    }

    private static DataCard Card(string pages)
    {
        var json = $$"""{ "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ {{pages}} ] } ] }""";
        var set = ModSet.Load([new ModManifest("x", "test-mod", json, null)]);
        Assert.True(set.Cards.HasModCards, string.Join("\n", set.Log));
        return (DataCard)set.Cards.Find(366)!;
    }

    private static (NamingScreen Screen, CardContext Context) Run(DataCard card)
    {
        var state = CardHarness.NewGame();
        state.Data = CardHarness.World!;
        var screen = new NamingScreen();
        var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };
        screen.Context = context;
        card.Run(context);
        return (screen, context);
    }

    [Fact]
    public void APagesTextNamesTheItemItsOwnDoGives()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // the first page gives a rope; the second's text says $ItemName and its own do gives a candle
        var (screen, context) = Run(Card("""
            { "id": "rope", "text": "A rope.", "do": { "giveItem": "item:59" }, "next": "gift" },
            { "id": "gift", "text": "Take this $ItemName.", "do": { "giveItem": "item:58" }, "next": 2 }
            """));
        Assert.Equal([(0, Rope), (1, Candle)], screen.Named);
        Assert.Equal(Candle, context.Variables.Item);
    }

    [Fact]
    public void APageWithOptionsNamesItsOwnItemAndAPageWithoutOneKeepsTheEarlierName()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // a page with options whose own do takes a candle names it at its menu; the page after, with no item of its own, keeps
        //   the name of the item last given or taken (the option's rope)
        var (screen, _) = Run(Card("""
            { "id": "ask", "text": "Your $ItemName?", "do": { "takeItem": "item:58" },
              "options": [ { "text": "Yes.", "do": { "giveItem": "item:59" }, "next": "after" } ] },
            { "id": "after", "text": "Now a $ItemName.", "next": 2 }
            """));
        Assert.Equal([(0, Candle), (1, Rope)], screen.Named);
    }
}
