using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The mods' companions in the game itself (docs/MODS.md "Companions"): the card on which one joins, the party's list, the character sheet and a battle, for each
/// figure the game has for a member; and the game at home, which is the same with a mod of the new words resting. With DARKLANDS_COMPANION_SHOTS set to a
/// folder the pictures are saved there.
/// </summary>
public sealed class CompanionPlayTests
{
    // a word before the gate: Anna joins, then the bandits come
    private const string Joins = """
        { "name": "Companions", "version": "1.0",
          "companions": { "guest": { "name": "NAME", "shortName": "SHORT", "woman": WOMAN, "figure": "FIGURE", "attributes": { "Strength": 35 } } },
          "cards": [ { "number": 366, "savesAs": 12, "picture": "xms107", "pages": [
            { "id": "meet", "text": "NAME steps out of the crowd.",
              "options": [ { "text": "\"Come with us.\"", "do": { "joinParty": "guest", "for": { "days": 30 } }, "ifNoRoom": 12, "next": "joined" } ] },
            { "id": "joined", "text": "SHORT walks beside you. Then men with clubs bar the road.", "next": "fight" },
            { "id": "fight", "battle": { "foes": [ { "enemy": "enemy:7", "count": 2 } ] }, "won": 12, "beaten": 12 } ] } ],
          "cityStates": { "risen": { "conditions": ["otherLord"], "lord": "Duke Otto", "dates": [ { "from": { "day": 1, "month": 1, "year": 1599 }, "days": 3 } ], "in": ["city:3"] } } }
        """;

    private static ModSet Mod(string name, bool woman, string figure)
    {
        var json = Joins.Replace("NAME", name, StringComparison.Ordinal).Replace("SHORT", name.Split(' ')[0], StringComparison.Ordinal)
            .Replace("WOMAN", woman ? "true" : "false", StringComparison.Ordinal).Replace("FIGURE", figure, StringComparison.Ordinal);
        var set = ModSet.Load([new ModManifest("x", "guests", json, null)]);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        return set;
    }

    private static (RcPlayTests.RcHost Host, GameState State)? Play(int card, ModSet? mods, Action<RcPlayTests.RcHost, string, GameState>? reached, params string[] script)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var host = new RcPlayTests.RcHost(script);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, Behaviour = OriginalBehaviour.Faithful, Mods = mods ?? ModSet.None(),
            SaveDirectory = TempCopies.Create("darklands-companion-play-"),
            StartAt = StartAt.FromScenario(new GameScenario { Title = "companion", Card = card, Place = 3, Hour = 12, DayOfYear = 100 }),
        };
        game.Ui.KeyboardCardMenus = true;
        GameState? state = null;
        host.EveryFrame = _ => state = game.Playing ?? state;
        host.Reached = what => reached?.Invoke(host, what, state!);
        game.Run();
        return (host, state!);
    }

    [Theory]
    [InlineData("Anna of the Mill", true, "F60")]
    [InlineData("Dietmar of Ulm", false, "F01")]
    [InlineData("Brother Konrad", false, "C00")]
    [InlineData("Magister Veit", false, "A00")]
    public void ACompanionIsSeenInThePartyOnHisSheetAndInABattle(string name, bool woman, string figure)
    {
        var mods = Mod(name, woman, figure);
        List<string> seen = [];
        const int F5 = 0x3F00, F6 = 0x4000;
        // the card, his words, the party's list, his sheet, then the fight
        string[] script = ["w:20", "k:space", "w:60", "x:card", "k:space", "w:60", "k:1", "w:80", "x:joined", $"c:{F6:X4}", "w:40", "x:party", "k:esc", "w:20", $"c:{F5:X4}", "w:40", "x:sheet", "k:esc",
            "w:20", "k:space", "w:80", "k:space", "w:200", "x:battle", "w:400", "x:later"];
        if (Play(366, mods, (host, what, state) =>
            {
                seen.Add($"{what}: {state.Party.Occupied.Count()} in the party");
                Shot(host, $"companion-{figure}-{what}");
            }, script) is null)
        {
            return;
        }
        Assert.Contains("card: 4 in the party", seen);
        Assert.Contains("joined: 5 in the party", seen);
        Assert.Equal("later", seen[^1].Split(':')[0]);
    }

    /// <summary>
    /// The game at home with a mod whose companion never joins and whose days are not come: the same pictures, the same saved bytes, no draw more.
    /// </summary>
    [Fact]
    public void AGameWithoutACompanionIsAsItWasByteForByte()
    {
        string[] script = ["w:20", "k:space", "w:60", "k:1", "w:60", "k:space", "w:60"];
        foreach (var card in new[] { 0x12, 0x21 })
        {
            if (Play(card, null, null, script) is not var (plain, before))
            {
                return;
            }
            var (rested, after) = Play(card, Mod("Anna of the Mill", true, "F60"), null, script)!.Value;
            Assert.Equal(plain.Shown!.Value.Pixels, rested.Shown!.Value.Pixels);
            Assert.Equal(OriginalSaves.Write(before).Sav, OriginalSaves.Write(after).Sav);
            Assert.Equal(before.Random.NextRaw(), after.Random.NextRaw());
        }
    }

    internal static void Shot(RcPlayTests.RcHost host, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_COMPANION_SHOTS") is not { Length: > 0 } folder || host.Shown is not var (pixels, palette))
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
