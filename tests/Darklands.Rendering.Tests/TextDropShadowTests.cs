using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Rendering.Tests;

/// <summary>
/// The text layer's drop shadow (GitHub issue 20, point 5): a soft dark copy of a font pack's letters a little down and to the right,
/// for text over a varied picture. Off by default (text.shadow unset and no slot asking: the picture is exactly the one without it);
/// the player's setting turns it on or off for every scalable font, a slot's <c>"shadow": true</c> asks for it; a text the frame
/// already shadows (a line drawn twice a pixel apart) gets none.
/// </summary>
public sealed class TextDropShadowTests
{
    private static readonly string Font = Path.Combine(RepoRoot(), "src", "Darklands.Host.Sdl", "Resources", "DejaVuSansMono.ttf");

    private static readonly DisplayRectangle Output = new(0, 0, 4 * Screen.Width, 4 * Screen.Height);

    private const uint Background = 0xFF6080A0u;

    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Darklands.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return dir ?? ".";
    }

    // the slot's font, with "shadow": true when asked
    private static TtfFont Load(string folder, bool slotShadow = false)
    {
        File.Copy(Font, Path.Combine(folder, "mono.ttf"), overwrite: true);
        var json = Path.Combine(folder, slotShadow ? "slot2.json" : "slot1.json");
        File.WriteAllText(json, $$"""{ "ttf": "mono.ttf", "size": 8, "spacing": 0{{(slotShadow ? ", \"shadow\": true" : "")}} }""");
        var font = TtfFont.Load(json, out var problem);
        Assert.True(font is not null, problem);
        return font!;
    }

    private static void InTemp(Action<string> run)
    {
        var folder = Path.Combine(Path.GetTempPath(), "dl-shadow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            run(folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // "Hello" in white over a plain background (and, with embossed, first a pixel down and right in red, as the saved-games list draws)
    private static Screen Text(IScalableFont font, bool embossed = false)
    {
        var screen = new Screen();
        screen.Palette[5] = Background;
        screen.Palette[10] = 0xFFFF0000u;
        screen.Palette[15] = 0xFFFFFFFFu;
        var canvas = new Canvas(screen);
        canvas.Fill(0, 0, Screen.Width, Screen.Height, 5);
        var painter = new TextPainter(null!) { PackFont = font };
        if (embossed)
        {
            painter.DrawCodes(canvas, 41, 31, [.. "Hello".Select(c => (int)c)], 10);
        }
        painter.DrawCodes(canvas, 40, 30, [.. "Hello".Select(c => (int)c)], 15);
        return screen;
    }

    private static uint[] Picture(Screen screen, bool? shadow)
    {
        var renderer = new HdRenderer(HdPack.Empty) { TextShadow = shadow };
        return FrameCompositor.Compose(renderer.Render(screen, Output), Output.Width, Output.Height).Argb;
    }

    // the pixels darker than the background (a shadow's), and how many of them lie below the text's lowest white pixel
    private static (int Dark, int BelowText) Shade(uint[] picture)
    {
        var (dark, lastWhite) = (new List<int>(), -1);
        for (var i = 0; i < picture.Length; i++)
        {
            var p = picture[i];
            if ((p & 0xFF) < (Background & 0xFF) - 0x20 && (p >> 8 & 0xFF) < (Background >> 8 & 0xFF) - 0x20)
            {
                dark.Add(i);
            }
            if ((p & 0xFFFFFF) == 0xFFFFFF)
            {
                lastWhite = Math.Max(lastWhite, i / Output.Width);
            }
        }
        return (dark.Count, dark.Count(i => i / Output.Width > lastWhite));
    }

    [Fact]
    public void OffByDefaultThePictureIsTheOneWithoutAShadow()
    {
        InTemp(folder =>
        {
            var screen = Text(Load(folder));
            var unset = Picture(screen, null);
            Assert.Equal(0, Shade(unset).Dark);
            Assert.Equal(unset, Picture(screen, false));
        });
    }

    [Fact]
    public void OnTheLettersGetASoftShadowDownAndToTheRight()
    {
        InTemp(folder =>
        {
            var screen = Text(Load(folder));
            var shadowed = Picture(screen, true);
            var (dark, below) = Shade(shadowed);
            Assert.True(dark > 50, $"{dark} shaded pixels");
            Assert.True(below > 0, "no shadow under the letters' last row");
            // soft: never black, the background shows through
            Assert.DoesNotContain(shadowed, p => (p & 0xFFFFFF) == 0);
            // the letters themselves stay white; above the text and far from it the picture is the one without a shadow (it falls one way)
            Assert.Contains(shadowed, p => (p & 0xFFFFFF) == 0xFFFFFF);
            var plain = Picture(screen, null);
            var top = Array.FindIndex(shadowed, p => (p & 0xFFFFFF) == 0xFFFFFF) / Output.Width;
            Assert.True(top > 0);
            Assert.Equal(plain[..(top * Output.Width)], shadowed[..(top * Output.Width)]);
            Assert.Equal(plain[^Output.Width..], shadowed[^Output.Width..]);
        });
    }

    [Fact]
    public void ASlotAsksForItAndThePlayersSettingWins()
    {
        InTemp(folder =>
        {
            var asking = Text(Load(folder, slotShadow: true));
            Assert.True(Load(folder, slotShadow: true).DropShadow);
            Assert.True(Shade(Picture(asking, null)).Dark > 50);
            Assert.Equal(0, Shade(Picture(asking, false)).Dark);
            Assert.Equal(Picture(Text(Load(folder)), null), Picture(asking, false));
        });
    }

    [Fact]
    public void ATextTheFrameAlreadyShadowsGetsNoSecondShadow()
    {
        InTemp(folder =>
        {
            var screen = Text(Load(folder), embossed: true);
            Assert.Equal(Picture(screen, null), Picture(screen, true));
        });
    }

    [Fact]
    public void TurningItOffAgainDrawsThePictureWithoutIt()
    {
        InTemp(folder =>
        {
            var screen = Text(Load(folder));
            var renderer = new HdRenderer(HdPack.Empty);
            var before = FrameCompositor.Compose(renderer.Render(screen, Output), Output.Width, Output.Height).Argb.ToArray();
            renderer.TextShadow = true;
            var on = FrameCompositor.Compose(renderer.Render(screen, Output), Output.Width, Output.Height).Argb.ToArray();
            Assert.NotEqual(before, on);
            renderer.TextShadow = null;
            Assert.Equal(before, FrameCompositor.Compose(renderer.Render(screen, Output), Output.Width, Output.Height).Argb);
        });
    }

    /// <summary>
    /// A card's option line before the picture fades (GitHub issue 20, Luger-git's report on 1.3.0-rc2): xor-ed over the picture, in
    /// colours nearly the picture's. Its shadow showed its letters as dark ghosts; it has none until the fade gives the line its colour.
    /// </summary>
    [Fact]
    public void AnOptionLineHasNoShadowBeforeTheFadeColoursIt()
    {
        InTemp(folder =>
        {
            const byte picture = 0xA5, ink = 15;
            var screen = new Screen();
            screen.Palette[picture] = Background;
            // the picture's colour in the other half of the palette: nearly the same, as some pictures have it
            screen.Palette[picture ^ 0x80] = Background + 0x040404u;
            screen.Palette[ink] = 0xFFFFFFFFu;
            var canvas = new Canvas(screen);
            canvas.Fill(0, 0, Screen.Width, Screen.Height, picture);
            var painter = new TextPainter(null!) { PackFont = Load(folder) };
            painter.DrawCodes(canvas, 40, 30, [.. "Hello".Select(c => (int)c)], 0x80, mode: TextMode.Xor);
            Assert.Equal(0, Shade(Picture(screen, true)).Dark);
            // nor are its letters drawn again: the picture is the frame's own pixels, made larger
            var before = Picture(screen, false);
            for (var i = 0; i < before.Length; i++)
            {
                var cell = i / Output.Width / 4 * Screen.Width + i % Output.Width / 4;
                Assert.Equal(screen.Palette[screen.Pixels[cell]] | 0xFF000000u, before[i] | 0xFF000000u);
            }

            // the fade: the line's pixels take the text's colour
            for (var i = 0; i < screen.Pixels.Length; i++)
            {
                if (screen.Pixels[i] == (picture ^ 0x80))
                {
                    screen.Pixels[i] = ink;
                }
            }
            Assert.True(Shade(Picture(screen, true)).Dark > 50, "no shadow after the fade");
        });
    }

    /// <summary>
    /// A letter whose 1x pixels are all under the pointer (GitHub issue 20, the same report): what the pointer does not hide of the
    /// sharp letter is drawn as it is without the pointer, in the letter's own colour; the whole letter vanished before.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALetterWhoseSmallPixelsAreAllUnderThePointerStillShowsAroundIt(bool shadow)
    {
        InTemp(folder =>
        {
            var screen = Text(Load(folder));
            var whole = Picture(screen, shadow);
            var canvas = new Canvas(screen);
            screen.Palette[12] = 0xFFFF0000u;
            var letters = Enumerable.Range(0, screen.Texels.Length).Where(i => screen.Texels[i] <= -2).ToHashSet();
            foreach (var at in letters)
            {
                canvas.PlotOnTop(at % Screen.Width, at / Screen.Width, 12, 1, 0);
            }
            var pointed = Picture(screen, shadow);
            var white = 0;
            for (var i = 0; i < pointed.Length; i++)
            {
                var cell = i / Output.Width / 4 * Screen.Width + i % Output.Width / 4;
                if (letters.Contains(cell))
                {
                    Assert.Equal(0xFF0000u, pointed[i] & 0xFFFFFF);
                }
                else if ((whole[i] & 0xFF) > 0xD0)
                {
                    white++;
                    Assert.Equal(whole[i], pointed[i]);
                }
            }
            Assert.True(white > 0, "nothing of the letters sticks out from under the pointer");
        });
    }
}
