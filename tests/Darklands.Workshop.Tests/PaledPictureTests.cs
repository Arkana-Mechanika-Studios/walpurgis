using Darklands.Cards;
using Darklands.Content;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Cards;
using Darklands.Workshop.MediaPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The picture behind a menu's lines and a page's choices, paled or darkened in the Workshop's drawings as the game does it (spots cut4-A and
/// cut4-B of the 1.3 video): the drawing is compared with the game's own card screen, and white words can be read on a mod's dark picture.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class PaledPictureTests
{
    private const string OwnName = "mod:paled/pictures/dusk.png";

    [Theory]
    [InlineData("aproch1", false)]
    [InlineData("xcave", false)]
    [InlineData(OwnName, false)]
    [InlineData(OwnName, true)]
    public void AMenuIsDrawnPixelByPixelAsTheGamesCardScreenLeavesIt(string picture, bool white)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-paled").FullName;
        try
        {
            var own = new ModPicture(OwnName, Dusk(root), null, "", white);
            ModPictures.ReadImage ??= path => { var image = PngCodec.Read(path); return (image.Width, image.Height, image.Argb); };
            var assets = new GameAssets(files);
            var pictures = new ModPictures(new Dictionary<string, ModPicture> { [OwnName] = own }, null, () => assets.Picture(ModPictures.SharedColorsPicture).Palette);
            var messages = assets.Messages(Menu);
            var game = OnTheGamesScreen(files, pictures, picture);

            var renderer = new CardRenderer(files);
            var drawn = picture == OwnName ? renderer.ModCard(pictures.Picture(OwnName)!, messages, 0, white) : renderer.Card(picture, Menu, 0);
            Assert.Equal(game.Length, drawn.Pixels.Length);
            var differ = Enumerable.Range(0, game.Length).Where(i => (game[i] | 0xFF000000u) != (drawn.Pixels[i] | 0xFF000000u)).ToList();
            Assert.True(differ.Count == 0, $"{differ.Count} pixels differ, the first at {differ.FirstOrDefault() % drawn.Width}, {differ.FirstOrDefault() / drawn.Width}");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A page without choices is not paled, as in the game.</summary>
    [Fact]
    public void APageWithoutChoicesKeepsItsPicture()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var renderer = new CardRenderer(files);
        var bare = renderer.Card("aproch1", "", null);
        var menu = renderer.Card("aproch1", Menu, 0);
        // the foot of the window, below the words
        var at = (150 * bare.Width) + 200;
        Assert.NotEqual(bare.Pixels[at], menu.Pixels[at]);
        var text = new MessageFile("t", [new GameAssets(files).Messages(Menu).Blocks[0] with { Text = [.. "Words."u8] }]);
        Assert.Equal(bare.Pixels[at], renderer.GameCard("aproch1", text, 0).Pixels[at]);
    }

    /// <summary>Behind choices, white words stand on a dark picture, whatever the mod's picture was.</summary>
    [Fact]
    public void WhiteWordsStandOnADarkenedPicture()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var assets = new GameAssets(files);
        var renderer = new CardRenderer(files);
        var shared = assets.Picture(ModPictures.SharedColorsPicture).Palette;
        foreach (var argb in new[] { 0xFF000000u, 0xFF806040u, 0xFFFFFFFFu })
        {
            var picture = ModPictures.ToPic(OwnName, PictureReducer.Reduce(320, 200, [.. Enumerable.Repeat(argb, 320 * 200)]), shared);
            var foot = renderer.ModCard(picture, assets.Messages(Menu), 0, lightText: true).Pixels[(190 * CardRenderer.Width) + 200];
            Assert.InRange(foot >> 8 & 0xFF, 0u, 100u);
        }
    }

    /// <summary>The check names white words on a light picture and black ones on a dark one, and nothing the other way about.</summary>
    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    public void TheCheckNamesWordsThatAreHardToRead(bool light, bool white, bool named)
    {
        var root = Directory.CreateTempSubdirectory("dl-white").FullName;
        try
        {
            var folder = WhiteMod(root, white);
            if (light)
            {
                PngCodec.Write(new RgbaImage(320, 200, [.. Enumerable.Repeat(0xFFE8E0D0u, 320 * 200)]), Path.Combine(folder, "pictures", "dusk.png"));
            }
            var media = ModMedia.Read(folder);
            Assert.Empty(media.Mod.Problems);
            var notes = media.Check().Notes.Where(n => n.Message.Contains("lightText", StringComparison.Ordinal)).ToList();
            Assert.Equal(named ? ["card 366, city state \"Quiet\""] : [], notes.Select(n => n.Where));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // a game menu whose text holds no $-word, so both draw the same words
    private const string Menu = "$Addch00";

    // a dark picture of the test's own making: a slow run of dim colours
    private static string Dusk(string folder)
    {
        var path = Path.Combine(folder, "dusk.png");
        var argb = new uint[640 * 400];
        for (var i = 0; i < argb.Length; i++)
        {
            var (x, y) = ((uint)(i % 640), (uint)(i / 640));
            argb[i] = 0xFF000000u | (x / 8) << 16 | (y / 8) << 8 | (x + y) / 12;
        }
        PngCodec.Write(new RgbaImage(640, 400, argb), path);
        return path;
    }

    // a mod with white words, or black ones, on a card and on the market's menu
    private static string WhiteMod(string root, bool white)
    {
        var folder = Path.Combine(root, "paled");
        Directory.CreateDirectory(Path.Combine(folder, "pictures"));
        Dusk(Path.Combine(folder, "pictures"));
        var mod = $$"""
            { "spec": 1, "id": "paled", "name": "Paled", "version": "1.0.0", "engine": "*", "kinds": ["cards", "pictures"],
              "cityStates": { "quiet": { "title": "Quiet", "menus": [ { "at": "marketplace", "when": "day", "picture": "{{OwnName}}", "lightText": {{(white ? "true" : "false")}} } ] } },
              "cards": [ { "number": 366, "savesAs": 2, "picture": "{{OwnName}}", "lightText": {{(white ? "true" : "false")}}, "pages": [
                    { "id": "ask", "text": "Well?", "options": [ { "text": "...go on.", "next": "told" } ] }, { "id": "told", "text": "On.", "next": 2 } ] } ] }
            """;
        File.WriteAllText(Path.Combine(folder, "mod.json"), mod);
        return folder;
    }

    // the card window as the game's card screen leaves it when it waits for the choice
    private static uint[] OnTheGamesScreen(GameFiles files, ModPictures pictures, string picture)
    {
        var world = WorldData.Load(files);
        var host = new WaitingHost();
        var ui = new GameUi(host, new GameAssets(files)) { ModPictures = pictures };
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        CardContext? context = null;
        var screen = new CardScreen(ui, () => context!, new PartyPanel(ui.Assets));
        context = new CardContext(state, world, screen);
        screen.Show(Menu, picture);
        // the player closes the game at the lines, never choosing
        Assert.Throws<QuitGameException>(() => { screen.Choose(0, Enumerable.Repeat(OptionState.Enabled, 20).ToList()); });
        var shown = host.Shown;
        return [.. Enumerable.Range(0, CardRenderer.Width * CardRenderer.Height)
            .Select(i => shown.Palette[shown.Pixels[(i / CardRenderer.Width * Screen.Width) + CardScreen.WindowX + (i % CardRenderer.Width)]])];
    }

    /// <summary>A player who passes the text with Enter, then waits before the lines until the game is closed; keeps the last screen shown.</summary>
    private sealed class WaitingHost : IHost, IVideo, IInput, IClock
    {
        private int _passes;
        private bool _key;

        public (byte[] Pixels, uint[] Palette)? Last { get; private set; }

        public (byte[] Pixels, uint[] Palette) Shown => Last!.Value;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested => _passes > 400;
        public MouseState Mouse { get; private set; } = new(5, 5, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds { get; private set; }

        public void Present(Screen screen) => Last = ([.. screen.Pixels], [.. screen.Palette]);

        public void Sleep(int milliseconds) => Milliseconds += Math.Max(1, milliseconds);

        public void MovePointer(int x, int y) => Mouse = new MouseState(x, y, MouseButtons.None);

        public bool TryReadKey(out int key)
        {
            key = _key ? Keys.Enter : 0;
            var had = _key;
            _key = false;
            return had;
        }

        public void Pump() => _key = ++_passes == 20;
    }
}
