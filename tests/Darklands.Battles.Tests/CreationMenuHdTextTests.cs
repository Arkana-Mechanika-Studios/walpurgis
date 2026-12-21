using Darklands.Content;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// GitHub issue 20, point 4: with a font pack's TrueType fonts (our "HD fonts" pack, or a translation's own), the party creation menu's
/// labels were blocky 1x pixels in the window. The menu draws its labels on its back window and copied the page to the screen as bare
/// pixels, so the glyph ids the high-resolution text layer draws from (TextGlyphs) never reached the screen. The page now comes with
/// its owners and texels (Canvas.CopyPage; the Comfort interface's greyed labels keep theirs too). Both interfaces; skipped without
/// the game's files. With DARKLANDS_HDCREATION_SHOTS=&lt;folder&gt; the menu is saved as a 1920x1080 window shows it.
/// </summary>
public sealed class CreationMenuHdTextTests
{
    /// <summary>A host that lets a few frames pass, then presses Esc; every frame shown kept as the host gets it.</summary>
    private sealed class FrameHost : IHost, IVideo, IInput, IClock
    {
        private int _frame;
        private long _now;

        public List<Screen> Frames { get; } = [];

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested { get; private set; }
        public MouseState Mouse { get; } = new(5, 5, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        public void Present(Screen screen)
        {
            var copy = new Screen();
            screen.Pixels.CopyTo(copy.Pixels, 0);
            screen.Palette.CopyTo(copy.Palette, 0);
            screen.CopyOwnershipTo(copy);
            Frames.Add(copy);
        }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key)
        {
            key = _frame == 8 ? Keys.Escape : 0;
            return key != 0;
        }

        public void Pump() => QuitRequested = ++_frame > 1000;
    }

    // the labels' column: the buttons' stripes run from x 0x43, 0x82 wide; the names' list begins at 0xC5
    private const int LabelsLeft = 0x43;
    private const int LabelsRight = 0x43 + 0x82;

    // the menu's eleven commands, in either interface's order
    private const int Commands = 11;

    /// <summary>The menu shown with the HD fonts pack, its last frame; null without the game's files.</summary>
    private static Screen? Menu(bool comfort, string pack)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var host = new FrameHost();
        var ui = new GameUi(host, new GameAssets(files)) { ComfortInterface = comfort };
        FontPack.LoadScalable = json => (TtfFont.Load(json, out var why), why);
        var reports = new List<string>();
        Assert.True(ui.UseFontPack(pack, reports.Add), string.Join(" / ", reports));
        CharacterCreationScreen.ProgramStart();
        Assert.Null(new CharacterCreationScreen(ui, WorldData.Load(files), () => 1).Run());
        Assert.False(host.QuitRequested);
        return host.Frames.Last();
    }

    // the glyphs of the text layer in the labels' column: each drawing once (its font, letter and 1x place)
    private static List<TextGlyphs.Glyph> LabelGlyphs(Screen screen) =>
        [.. Enumerable.Range(0, screen.Texels.Length)
            .Where(i => screen.Owners[i] == 0 && screen.Texels[i] <= -2 && i % Screen.Width is >= LabelsLeft and < LabelsRight)
            .Select(i => TextGlyphs.Of(screen.Texels[i]))
            .OfType<TextGlyphs.Glyph>()
            .Distinct()];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMenusLabelsAreDrawnByTheTextLayer(bool comfort)
    {
        var pack = HdTextPointerTests.HdFontsPack();
        try
        {
            if (Menu(comfort, pack) is not { } screen)
            {
                return;
            }
            Shot(screen, comfort ? "creation-comfort" : "creation-classic");
            // every command's label carries its glyphs (the Comfort interface's greyed ones too: Delete and Kill with nobody chosen)
            var glyphs = LabelGlyphs(screen);
            Assert.Equal(Commands, glyphs.Select(g => g.Y).Distinct().Count());
            Assert.True(glyphs.Count > 60, $"only {glyphs.Count} letters of the labels reach the text layer");
            // and the layer draws them: its picture is one of the frame's items
            var frame = new HdRenderer(HdPack.Empty).Render(screen, new DisplayRectangle(0, 0, 1280, 800));
            Assert.Equal(2, frame.Items.Count);
        }
        finally
        {
            Directory.Delete(pack, recursive: true);
        }
    }

    // with DARKLANDS_HDCREATION_SHOTS=<folder>: the frame as a 1920x1080 full screen shows it (the picture 1728x1080 in the middle)
    private static void Shot(Screen screen, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_HDCREATION_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        var frame = new HdRenderer(HdPack.Empty).Render(screen, new DisplayRectangle(96, 0, 1728, 1080));
        PngCodec.Write(FrameCompositor.Compose(frame, 1920, 1080), Path.Combine(folder, name + ".png"));
    }
}
