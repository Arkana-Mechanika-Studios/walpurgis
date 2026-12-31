using Darklands.Content;
using Darklands.Core;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// What the game tells of a saved game it was started with (<see cref="DarklandsGame.StartWithSave"/>): over the load screen's picture and in its
/// colours, as when the game is chosen there. Before, nothing had been drawn yet and the notice stood in dark blue on black.
/// </summary>
public sealed class NoticeAtStartTests
{
    private const string Mod = """
        { "name": "The Mill", "version": "1.0", "state": { "seen": { "kind": "flag" } },
          "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A mill.", "next": 12 } ] } ] }
        """;

    /// <summary>A mod that is not switched on, and one whose story the 1992 game has saved over.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANoticeStandsOverTheLoadScreen(bool savedOver)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var set = ModSet.Load([new ModManifest("x", "mill", Mod, null)]);
        var saves = TempCopies.Create("notice-at-start-");
        var state = Darklands.Simulation.NewGame.Quickstart(GameData.For(files).World, 5);
        ModStates.Of(state, "mill").Write("seen", null, 1, null);
        var name = new SaveFolder(saves) { Mods = DarklandsGame.SaveModsOf(set, GameData.For(files)) }.Save(state, "MILL", true, true);
        if (savedOver)
        {
            state.Date = state.Date with { Hour = (short)((state.Date.Hour + 1) % 24) };
            File.WriteAllBytes(Path.Combine(saves, name.ToUpperInvariant()), OriginalSaves.Write(state, "MILL", true, true).Sav);
        }
        var host = new RcPlayTests.RcHost(["w:40", "x:notice", "k:space", "w:10"]);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, SaveDirectory = saves, StartWithSave = name, Mods = savedOver ? set : ModSet.None(),
        };
        List<string> told = [];
        game.Log = told.Add;
        var looked = false;
        host.Reached = _ =>
        {
            looked = true;
            CompanionPlayTests.Shot(host, savedOver ? "saved-over" : "not-switched-on");
            var (pixels, palette) = host.Shown!.Value;
            var picture = game.Ui.Assets.Picture("loadscrn");
            // the picture's upper edge, which no notice covers, in the picture's own colours
            var row = 2 * Screen.Width;
            Assert.Equal(picture.Image.Pixels.Slice(row, Screen.Width).ToArray(), pixels.AsSpan(row, Screen.Width).ToArray());
            Assert.Contains(picture.Image.Pixels.Slice(row, Screen.Width).ToArray(), p => (palette[p] & 0xFFFFFF) != 0);
        };
        game.Run();
        Assert.True(looked, string.Join("\n", told));
    }
}
