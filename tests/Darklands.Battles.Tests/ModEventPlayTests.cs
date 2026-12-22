using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Core.Time;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The mods' events on a date in the game itself (docs/MODS.md "Events on a date"): a long stay at the inn ends on the day at the event's
/// hour and the inn's menu starts its card, which leads back to the inn; on the map it comes while the party rests; a stay without one is
/// the original's. With DARKLANDS_EVENT_SHOTS set to a folder the pictures are saved there.
/// </summary>
public sealed class ModEventPlayTests
{
    private const int Inn = 0x1D;

    private static ModSet Mod(string events) => ModSet.Load([new ModManifest("x", "fairs", $$"""
        { "name": "Fairs", "version": "1.0",
          "cards": [ { "number": 366, "savesAs": 29, "picture": "xms107", "pages": [ { "text": "A herald rides in.", "next": "previous" } ] } ],
          "events": [ {{events}} ] }
        """, null)]);

    // plays a scenario by a script; the cards the game came through, each with its date
    private static (List<(int Card, int Previous, GameDate Date)> Cards, GameState State, RcPlayTests.RcHost Host)? Play(GameScenario scenario, string? events, params string[] script)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var set = events is null ? ModSet.None() : Mod(events);
        Assert.True(set.Played.Count == (events is null ? 0 : 1), string.Join("\n", set.Log));
        var host = new RcPlayTests.RcHost(script);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, Behaviour = OriginalBehaviour.Faithful, Mods = set,
            SaveDirectory = TempCopies.Create("darklands-event-play-"), StartAt = StartAt.FromScenario(scenario),
        };
        game.Ui.KeyboardCardMenus = true;
        List<(int, int, GameDate)> cards = [];
        GameState? state = null;
        host.EveryFrame = _ =>
        {
            state = game.Playing ?? state;
            if (state is not null && (cards.Count == 0 || cards[^1].Item1 != state.CurrentCard))
            {
                cards.Add((state.CurrentCard, state.PreviousCard, state.Date));
            }
        };
        game.Run();
        return (cards, state!, host);
    }

    // the third line of the inn: a long stay; then a day spent, as often as given
    private static string[] Stay(int days) => ["w:20", "k:space", "w:40", "k:space", "w:20", "k:3", "w:40", .. Enumerable.Repeat(new[] { "k:s", "w:400" }, days).SelectMany(d => d)];

    private static GameScenario AtTheInn(int day) => new() { Title = "inn", Card = Inn, Place = 3, Hour = 20, DayOfYear = day };

    [Fact]
    public void ALongStayEndsOnTheDayAndTheCardStarts()
    {
        const string InThreeDays = """{ "id": "herald", "on": { "day": 13, "month": 4, "hour": 9 }, "card": 366, "where": "city" }""";
        if (Play(AtTheInn(100), InThreeDays, [.. Stay(5), "w:20"]) is not var (cards, state, host))
        {
            return;
        }
        Shot(host, "event-after-a-stay");
        // the inn, then the herald on 13 April at nine: the days before were spent whole, that day ended the stay
        Assert.Equal([Inn, 366], cards.Select(c => c.Card));
        Assert.Equal((Inn, new GameDate(9, 13, 3, state.Date.Year)), (cards[1].Previous, cards[1].Date));
        // the card's last text passed: back at the inn's menu, as it was
        var back = Play(AtTheInn(100), InThreeDays, [.. Stay(5), "k:space", "w:60"])!.Value;
        Assert.Equal([Inn, 366, Inn], back.Cards.Select(c => c.Card));
        Assert.Equal(back.Cards[0].Previous, back.Cards[2].Previous);
        Assert.Null(ModStates.Interrupted(back.State));
    }

    [Fact]
    public void AStayWithNothingDueIsTheOriginals()
    {
        // an event the next year, and one whose condition does not hold: the same days, money and draws as without a mod
        string[] script = [.. Stay(3), "k:l", "w:40"];
        if (Play(AtTheInn(100), null, script) is not var (plain, state, plainHost))
        {
            return;
        }
        var (cards, other, host) = Play(AtTheInn(100), """
            { "id": "past", "on": { "day": 1, "month": 1 }, "card": 366 },
            { "id": "poor", "on": { "day": 11, "month": 4 }, "card": 366, "if": "fame < 0" }
            """, script)!.Value;
        Assert.Equal(plain, cards);
        Assert.Equal((state.Date, state.Party.Purse), (other.Date, other.Party.Purse));
        Assert.Equal(state.Random.NextRaw(), other.Random.NextRaw());
        Assert.Equal(plainHost.Shown!.Value.Pixels, host.Shown!.Value.Pixels);
    }

    [Fact]
    public void ADueEventStartsBeforeTheMenuAndOnTheMapAtTheNextStep()
    {
        const string Asked = """{ "id": "word", "card": 366 }""";
        var due = new List<ScenarioModEvent> { new("fairs", "word") };
        if (Play(AtTheInn(100) with { ModEvents = due }, Asked, "w:20", "k:space", "w:60") is not var (cards, _, _))
        {
            return;
        }
        Assert.Contains(cards, c => c is { Card: 366, Previous: Inn });

        var map = Play(new GameScenario { Title = "map", Card = CardDispatcher.OverlandMap, Place = 3, Hour = 12, DayOfYear = 100, ModEvents = due }, Asked,
            "w:20", "k:space", "w:60", "k:a", "w:60", "k:space", "w:60")!.Value;
        var at = map.Cards.FindIndex(c => c.Card == 366);
        Assert.True(at > 0, string.Join(" ", map.Cards));
        Assert.Equal(CardDispatcher.OverlandMap, map.Cards[at].Previous);
        Assert.Equal(CardDispatcher.OverlandMap, map.Cards[at + 1].Card);
        Assert.False(ModStates.EncounterUnderWay(map.State));
    }

    private static void Shot(RcPlayTests.RcHost host, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_EVENT_SHOTS") is not { Length: > 0 } folder || host.Shown is not var (pixels, palette))
        {
            return;
        }
        const int Factor = 3;
        Directory.CreateDirectory(folder);
        var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
        for (var i = 0; i < argb.Length; i++)
        {
            argb[i] = palette[pixels[i / (Screen.Width * Factor) / Factor * Screen.Width + i % (Screen.Width * Factor) / Factor]] | 0xFF000000u;
        }
        Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(folder, name + ".png"));
    }
}
