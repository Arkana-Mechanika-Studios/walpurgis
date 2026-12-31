using Darklands.Cards.Scripts;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;

namespace Darklands.Cards.Tests;

/// <summary>
/// The witches of the dragon's blight (card 0x9C) take the party from the open country to the sacrifice, and from there it can come to the
/// cult's altar: in no village. Breaking the altar must then go as at a village, with the same texts and draws, and change no place. (The
/// original was run so in the DOS machine: see the note at <c>CultAltarOnTheHill.ThePlaceIsCleansed</c>.)
/// </summary>
public sealed class AltarInTheOpenCountryTests
{
    private const int Map = 0x0C, Hamlet = 0x88, Altar = 0x8E, Sacrifice = 0x8F, Witches = 0x9C;

    /// <summary>A village of the game's own lands.</summary>
    private const int AVillage = 200;

    /// <summary>The sacrifice's line that calls on a saint.</summary>
    private const int SacrificeSaints = 6;

    /// <summary>A relic to lay on the altar: the first item with the relic's flag.</summary>
    private const int RelicFlag = 0x1000;

    private static readonly RulePreset[] Presets = [RulePreset.Original, RulePreset.Fixed, RulePreset.Restored];

    /// <summary>What a run of a card gave: the next card, what it showed, the generator afterwards, and the places.</summary>
    private sealed record Outcome(int Next, string Shown, uint Drawn, string Places);

    private static string Places(GameState s) => string.Join(" ", s.Locations.Select(p => (p.ArrivalCard, p.EncounterCard, p.Icon, p.Flags)));

    // a famous enough party with what the altar's lines ask for, at the place or in the open country (-1)
    private static GameState Game(uint seed, int place, RulePreset preset)
    {
        var s = CardHarness.NewGame(seed, place);
        s.Behaviour = OriginalBehaviour.Of(preset);
        foreach (var saint in new[] { 0x0F, 0x50, 0x54, 0x6F })
        {
            s.Party.Slots[0].Saints.Add(saint);
        }
        s.Party.Slots[0].Attributes[6] = 90;
        var c = Context(s, new ScriptedScreen(0));
        foreach (var potion in new[] { 0x66, 0x67, 0x6E })
        {
            c.AddItems(0, potion, 1);
        }
        c.AddItems(0, Enumerable.Range(0, s.Data.ItemDefinitions.Count).First(i => (s.Data.ItemDefinitions[i].Flags & RelicFlag) != 0), 1);
        return s;
    }

    // every roll of a chance is a good one, every prayer is heard and every battle is won
    private static CardContext Context(GameState s, ICardScreen screen) => new(s, CardHarness.World!, screen)
    {
        PersonalNames = CardHarness.PersonalNames, Rolls = (below, drawn) => below == 100 ? 0 : drawn, SaintPrayer = (_, _) => 1, Battle = (_, _, _) => 0,
    };

    // slot: the entry the first member's box is clicked at, for a line with a box of potions or saints (-1: the line has none)
    private static Outcome Run(Card card, GameState s, int line, int slot = -1, bool saints = false)
    {
        var log = new ScriptedScreen(line);
        var c = Context(s, log);
        if (slot >= 0)
        {
            var clicked = new ClickedInTheBox(log, slot, saints);
            c = Context(s, clicked);
            clicked.Context = c;
        }
        s.CurrentCard = card.Number;
        var next = card.Run(c);
        return new Outcome(next, string.Join("; ", log.Log), ((MscRandom)s.Random).State, Places(s));
    }

    /// <summary>A screen whose choice is a click in the line's box, at one entry of the first member.</summary>
    private sealed class ClickedInTheBox(ScriptedScreen log, int slot, bool saints) : ICardScreen
    {
        public CardContext? Context { get; set; }

        public void Show(string cardName, string picture) => log.Show(cardName, picture);

        public void ShowPicture(string picture) => log.ShowPicture(picture);

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => log.Text(block, frame);

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            var c = Context!;
            c.MenuBox = saints ? PopupBox.Saints : PopupBox.Items;
            c.PopupStates(saints).CopyTo(c.MenuBoxStates, 0);
            c.MenuPopup = true;
            c.MenuMember = 0;
            c.MenuSlot = slot;
            return log.Choose(block, options, hint);
        }

        public void Tell(GameText message, int member = OptionHint.WholeParty) => log.Tell(message, member);

        public void Post(GameMessage message) => log.Post(message);

        public void PassTime(int hours) => log.PassTime(hours);
    }

    /// <summary>The way there: the party gives itself up to the witches, or loses against them, and wakes at the sacrifice with no place.</summary>
    [Fact]
    public void TheWitchesOfTheBlightTakeThePartyFromTheOpenCountry()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var taken = 0;
        for (var line = 2; line <= 4; line++)
        {
            for (var stage = 2; stage <= 3; stage++)
            {
                var s = Game(3, GameState.Wilderness, RulePreset.Original);
                Quests.StartDragon(s);
                s.Events.Update(-1, -1, EventKinds.LocationFact, 4, stage, Quests.Dragon, EventUpdate.Set);
                var c = Context(s, new ScriptedScreen(line));
                c.Battle = (_, _, _) => 3;
                s.CurrentCard = Witches;
                if (new WitchesOfTheBlight().Run(c) == Sacrifice)
                {
                    taken++;
                    Assert.Equal(GameState.Wilderness, s.CurrentLocation);
                }
            }
        }
        Assert.True(taken >= 2, $"{taken} times");
    }

    /// <summary>
    /// Each way of breaking the altar: deface it, alchemy, a saint, a relic, its demon beaten. The same in the open country as at a village, but
    /// that no place is changed; then the empty hamlet's card, which leads to the map by both its lines.
    /// </summary>
    [Theory]
    [InlineData(0, -1, "text 3", "text 4")] // struck: at once, or its demon comes and is beaten
    [InlineData(1, 0, "text 11")] // burnt with the first potion
    [InlineData(1, 1, "text 11")]
    [InlineData(1, 2, "text 12")] // changed with the third
    [InlineData(2, 0, "text 9")] // a saint
    [InlineData(2, 1, "text 9")]
    [InlineData(3, -1, "text 16")] // a relic
    [InlineData(4, -1, "text 5")] // its demon called and beaten
    public void TheAltarIsBrokenThereAsAtAVillage(int line, int slot, string success, string? another = null)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var preset in Presets)
        {
            for (var seed = 1u; seed <= 20; seed++)
            {
                var (village, open) = (Game(seed, AVillage, preset), Game(seed, GameState.Wilderness, preset));
                var before = Places(open);
                var (there, here) = (Run(new CultAltarOnTheHill(), village, line, slot, line == 2), Run(new CultAltarOnTheHill(), open, line, slot, line == 2));
                Assert.Contains(here.Shown.Split("; "), text => text == success || text == another);
                Assert.Equal((Hamlet, there.Shown, there.Drawn, before), (here.Next, here.Shown, here.Drawn, here.Places));
                Assert.Equal(Hamlet, there.Next);
                Assert.Equal(Hamlet, village.Locations[AVillage].ArrivalCard);

                foreach (var choice in new[] { 0, 1 })
                {
                    var (atVillage, inTheOpen) = (Run(new AbandonedHamlet(), village, choice), Run(new AbandonedHamlet(), open, choice));
                    Assert.Equal((Map, atVillage.Shown, atVillage.Drawn, before), (inTheOpen.Next, inTheOpen.Shown, inTheOpen.Drawn, inTheOpen.Places));
                    Assert.Contains("menu 0", inTheOpen.Shown);
                }
            }
        }
    }

    /// <summary>A saint's lightning at the sacrifice breaks the altar: the same text and draws as at a village, no place changed, and on to the map.</summary>
    [Theory]
    [InlineData(0)] // the lightning's saints are the first and the last of the four
    [InlineData(3)]
    public void TheLightningStrikesThereAsAtAVillage(int slot)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var preset in Presets)
        {
            for (var seed = 1u; seed <= 20; seed++)
            {
                var (village, open) = (Game(seed, AVillage, preset), Game(seed, GameState.Wilderness, preset));
                var before = Places(open);
                var there = Run(new CultistSacrifice(), village, SacrificeSaints, slot, true);
                var here = Run(new CultistSacrifice(), open, SacrificeSaints, slot, true);
                Assert.Contains("text 17", here.Shown);
                Assert.Equal((Map, there.Shown, there.Drawn, before), (here.Next, here.Shown, here.Drawn, here.Places));
                Assert.Equal((Hamlet, Icons.RuinedVillage), (village.Locations[AVillage].ArrivalCard, village.Locations[AVillage].Icon));
            }
        }
    }
}
