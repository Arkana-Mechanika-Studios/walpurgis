using Darklands.Cards;
using Darklands.Core;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' lines on the game's menus (release 1.3 V8, docs/MODS.md "Attachments"): read from mod.json with their problems and
/// warnings, as many per menu as hold, and on each of the ways in: with no line applying the card runs as without a mod (the same
/// texts, menus, ways on and random draws); a line that applies is offered to the screen and leaves the rest as it was; choosing it
/// moves on to the mod's card and draws nothing.
/// </summary>
public sealed class ModAttachmentTests
{
    /// <summary>A card screen that answers texts, takes the card's lines in turn (as ScriptedScreen with no preference), and records the mods' lines it was given.</summary>
    private sealed class AttachScreen(bool chooseTheModsLine) : ICardScreen
    {
        private int _menus;

        public CardContext? Context { get; set; }

        public List<string> Log { get; } = [];

        /// <summary>How many mods' lines each menu was given.</summary>
        public List<int> Offered { get; } = [];

        public void Show(string cardName, string picture) => Log.Add($"show {cardName} {picture}");

        public void ShowPicture(string picture) => Log.Add($"picture {picture}");

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => Log.Add($"text {block}");

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            if (++_menus > 50)
            {
                throw new InvalidOperationException("The card keeps asking: it never moves on.");
            }
            Log.Add($"menu {block} {string.Concat(options.Select(o => (int)o))}");
            var added = Context!.AttachedLines;
            Offered.Add(added?.Count ?? 0);
            if (chooseTheModsLine && added is { Count: > 0 })
            {
                // as the card screen does: the mods' lines numbered after the card's own (here past every line of the card)
                Context.AttachedFrom = CardMenu.MaxLines - added.Count;
                Assert.Equal(OptionHint.Say(CardTexts.SuccessAssured), hint!(Context.AttachedFrom));
                return Context.AttachedFrom;
            }
            var enabled = Enumerable.Range(0, options.Count).Where(i => options[i] == OptionState.Enabled).ToList();
            return enabled[(_menus - 1) % enabled.Count];
        }

        public void Post(GameMessage message) => TestMessages.Post(this, message);

        public void Tell(GameText message, int member = OptionHint.WholeParty) => Log.Add($"tell {TestMessages.Words(message)}");

        public void PassTime(int hours) => Log.Add($"time {hours}");
    }

    // a mod with a card 366 and one line on the way in, shown while "if" holds
    private static IReadOnlyList<AttachmentEntry> Lines(string at, string condition, string when = "any") =>
        ModFolder.Parse("x", "m", $$"""
            { "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": "previous" } ] } ],
              "attachments": [ { "at": "{{at}}", "when": "{{when}}", "card": 366, "text": "...visit the shrine.", "if": "{{condition}}" } ] }
            """).Attachments;

    // whether a card is a way in's night card (a place with one card is played by day unless the hour is given)
    private static bool IsNightCard(int card) => WayIn.All.Any(w => w.NightCard == card);

    // runs one way in's card on a seeded game, in Thorn or at the first place in the country with that card; the lines given (none: no
    //   mod). The card's log, where it went and the next draw.
    private static (List<string> Log, int Next, int NextDraw, List<int> Offered) Run(int card, IReadOnlyList<AttachmentEntry>? lines, bool chooseTheModsLine = false,
        int? hour = null, uint seed = 7)
    {
        var country = CardHarness.World!.CreateLocations().FirstOrDefault(l => l.Index >= Darklands.Core.World.Location.CityCount && l.ArrivalCard == card);
        var state = CardHarness.NewGame(seed, location: country?.Index ?? 3);
        var d = state.Date;
        state.Date = new Darklands.Core.Time.GameDate((short)(hour ?? (IsNightCard(card) ? 23 : 12)), d.Day, d.Month, d.Year);
        if (card == 0x38)
        {
            // the monastery turns a famous and virtuous party away at night, before its menu
            state.Party.Slots.ForEach(m => m[Darklands.Core.Characters.Skill.Virtue] = 0);
        }
        var screen = new AttachScreen(chooseTheModsLine);
        var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };
        screen.Context = context;
        if (lines is not null)
        {
            context.Attachments = new ModAttachments(lines, context).At;
        }
        state.CurrentCard = card;
        var next = new CardRegistry().Find(card)!.Run(context);
        // in the side street at night thieves may come first: the card chosen then follows them
        next = chooseTheModsLine && next == Thieves && state.SavedCard > CardRegistry.LastOriginalCard ? state.SavedCard : next;
        return (screen.Log, next, state.Random.Below(1000), screen.Offered);
    }

    private const int Thieves = 0x24;

    public static TheoryData<string, int> WaysIn()
    {
        var data = new TheoryData<string, int>();
        foreach (var way in WayIn.All)
        {
            foreach (var card in way.Cards(AttachmentTime.Any))
            {
                data.Add(way.Name, card);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(WaysIn))]
    public void EachWayInRunsAsWithoutAModUnlessItsLineIsChosen(string at, int card)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var plain = Run(card, null);
        Assert.All(plain.Offered, n => Assert.Equal(0, n));

        // a mod's line whose "if" does not hold: nothing offered, the card as without a mod
        var notShown = Run(card, Lines(at, "fame < 0"));
        Assert.Equal(plain.Log, notShown.Log);
        Assert.Equal((plain.Next, plain.NextDraw), (notShown.Next, notShown.NextDraw));
        Assert.All(notShown.Offered, n => Assert.Equal(0, n));

        // the line shown but the card's own lines taken: offered at each menu, and nothing else changes
        var shown = Run(card, Lines(at, "fame >= 0"));
        Assert.Equal(plain.Log, shown.Log);
        Assert.Equal((plain.Next, plain.NextDraw), (shown.Next, shown.NextDraw));
        Assert.All(shown.Offered, n => Assert.Equal(1, n));

        // the line chosen at the first menu: on to the mod's card, nothing drawn after the menu (no hint rated, no time passed)
        var chosen = Run(card, Lines(at, "fame >= 0"), chooseTheModsLine: true);
        Assert.Equal(366, chosen.Next);
        Assert.StartsWith("menu ", chosen.Log[^1], StringComparison.Ordinal);
        Assert.Equal(plain.Log[..chosen.Log.Count], chosen.Log);
    }

    [Fact]
    public void TheModsAttachmentsAreReadWithTheirProblemsAndWarnings()
    {
        var mod = ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": "previous" } ] },
                         { "number": 367, "savesAs": 12, "pages": [ { "text": "b", "next": "previous" } ] } ],
              "attachments": [
                { "at": "cityGate", "when": "day", "card": 366, "text": "...visit the shrine.", "if": "fame >= 0", "hint": "No danger." },
                { "at": "inn", "card": 367, "text": "...ask about the shrine." },
                { "at": "cityGate", "card": 366, "text": "...go to the old pilgrim." } ] }
            """);
        Assert.Empty(mod.Problems);
        Assert.Equal(3, mod.Attachments.Count);
        var gate = mod.Attachments[0];
        Assert.Equal(("cityGate", AttachmentTime.Day, 366, "...visit the shrine.", "No danger."),
            (gate.At.Name, gate.When, gate.Card, System.Text.Encoding.ASCII.GetString(gate.Text), gate.Hint));
        Assert.NotNull(gate.If);
        Assert.Equal("mod:m/attach-cityGate-366", gate.Key);
        Assert.Equal("mod:m/attach-cityGate-366-2", mod.Attachments[2].Key);
        Assert.Equal([0x02], gate.At.Cards(gate.When));
        Assert.Equal([0x1D, 0x1E], mod.Attachments[1].At.Cards(mod.Attachments[1].When));
        // the hint is the mod's own words, by its key
        Assert.Equal(OptionHint.Say(GameText.Of("mod:m/attach-cityGate-366-hint", ("text", "No danger."))), gate.Line().Hint);
        // card 367 saves as the map: loaded without the mod, a game saved there wakes away from the inn
        Assert.Contains(mod.Warnings, w => w.Contains("attachment #2: card 367 saves as card 12", StringComparison.Ordinal)
            && w.Contains("\"savesAs\": 29", StringComparison.Ordinal));
        Assert.DoesNotContain(mod.Warnings, w => w.Contains("attachment #1", StringComparison.Ordinal));
        // a card that names no savesAs wakes on the map by the author's choice: nothing to say
        Assert.DoesNotContain(ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "pages": [ { "text": "a", "next": "previous" } ] } ],
              "attachments": [ { "at": "inn", "card": 366, "text": "...ask about the shrine." } ],
              "encounters": [ { "card": 366, "terrain": ["road"] } ] }
            """).Warnings, w => w.Contains("savesAs", StringComparison.Ordinal));

        foreach (var (entry, problem) in new[]
        {
            ("""{ "at": "harbour", "card": 366, "text": "a" }""", "needs an \"at\": one of cityGate, citySquare, mainStreet, inn, church, villageSquare, marketplace, sideStreet, "),
            ("""{ "at": "villageSquare", "when": "night", "card": 366, "text": "a" }""", "the villageSquare has one card, by day and night; leave \"when\" out"),
            ("""{ "at": "townHall", "when": "night", "card": 366, "text": "a" }""", "the townHall is shut at night; leave \"when\" out"),
            ("""{ "at": "inn", "when": "dusk", "card": 366, "text": "a" }""", "\"when\" is \"day\" (card 29), \"night\" (card 30) or \"any\""),
            ("""{ "at": "inn", "card": 2, "text": "a" }""", "needs a \"card\": the number or the name of one of the mod's own new cards"),
            ("""{ "at": "inn", "card": 366 }""", "needs a \"text\""),
            ("""{ "at": "inn", "card": 366, "text": "zwölf" }""", "\"text\" is one line of printable ASCII"),
            ("""{ "at": "inn", "card": 366, "text": "two\nlines" }""", "\"text\" is one line of printable ASCII"),
            ("""{ "at": "inn", "card": 366, "text": "a", "hint": "" }""", "\"hint\" is one line of printable ASCII"),
            ("""{ "at": "inn", "card": 366, "text": "a", "chance": 5 }""", "not \"chance\""),
        })
        {
            var bad = ModFolder.Parse("x", "m", $$"""{ "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": 2 } ] } ], "attachments": [ {{entry}} ] }""");
            Assert.Contains(bad.Problems, p => p.Contains(problem, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void AMenuShowsEveryLineThatHoldsInLoadOrder()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // thirty lines on the main street, each third one never holding: twenty shown, by day and by night, and none reported
        var mod = ModFolder.Parse("x", "m", $$"""
            { "cards": [ { "number": 366, "savesAs": 6, "pages": [ { "text": "a", "next": "previous" } ] } ],
              "attachments": [ {{string.Join(",", Enumerable.Range(0, 30).Select(k =>
                  $$"""{ "at": "mainStreet", "card": 366, "text": "line {{k}}", "if": "{{(k % 3 == 2 ? "fame < 0" : "fame >= 0")}}" }"""))}} ] }
            """);
        Assert.Empty(mod.Problems);
        Assert.DoesNotContain(mod.Warnings, w => w.Contains("line", StringComparison.Ordinal));
        foreach (var card in new[] { 0x06, 0x08 })
        {
            Assert.All(Run(card, mod.Attachments).Offered, n => Assert.Equal(20, n));
        }
        var context = new CardContext(CardHarness.NewGame(7, location: 3), CardHarness.World!, new AttachScreen(false));
        Assert.Equal(Enumerable.Range(0, 30).Where(k => k % 3 != 2).Select(k => $"line {k}"),
            new ModAttachments(mod.Attachments, context).At(0x06)!.Select(l => System.Text.Encoding.ASCII.GetString(mod.Attachments.First(e => e.Key == l.Key).Text)));
    }

    /// <summary>The places the game shows with one card: "when" asks the hour there; the village square, as in 1.3's first mods, shows the line always.</summary>
    [Fact]
    public void APlaceWithOneCardTellsTheDayFromTheNightByTheHour()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        bool Shown(string at, string when, int hour) => Run(WayIn.Named(at)!.DayCard, Lines(at, "fame >= 0", when), hour: hour).Offered[0] > 0;
        var oneCard = WayIn.All.Where(w => w.Hours == WayHours.OneCard).Select(w => w.Name).ToList();
        Assert.Equal(["churchDistrict", "businessDistrict", "militaryQuarter", "craftsQuarter", "slums", "university", "castle", "countryMonastery"], oneCard);
        foreach (var at in oneCard)
        {
            Assert.Equal((true, true), (Shown(at, "any", 12), Shown(at, "any", 23)));
            Assert.Equal((true, false), (Shown(at, "day", 12), Shown(at, "day", 23)));
            Assert.Equal((false, true), (Shown(at, "night", 12), Shown(at, "night", 23)));
        }
        Assert.Equal((true, true), (Shown("villageSquare", "day", 12), Shown("villageSquare", "day", 23)));
    }

    [Fact]
    public void InTheSideStreetAtNightThievesMayComeFirstAndTheModsCardFollows()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // over a few games: the way to the mod's card is sometimes waylaid and sometimes free, and leads there each time
        var lines = Lines("sideStreet", "fame >= 0", "night");
        var logs = Enumerable.Range(1, 40).Select(seed =>
        {
            var state = CardHarness.NewGame((uint)seed, location: 3);
            state.Date = state.Date with { Hour = 23 };
            var screen = new AttachScreen(true);
            var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };
            (screen.Context, context.Attachments, state.CurrentCard) = (context, new ModAttachments(lines, context).At, 0x0A);
            var next = new CardRegistry().Find(0x0A)!.Run(context);
            Assert.True(next == 366 || (next == Thieves && state.SavedCard == 366), $"seed {seed}: on to card {next}");
            return next;
        }).ToList();
        Assert.Contains(366, logs);
        Assert.Contains(Thieves, logs);
    }
}
