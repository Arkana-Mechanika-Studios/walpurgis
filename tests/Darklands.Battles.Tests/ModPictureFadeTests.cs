using Darklands.Presentation;
using Darklands.Presentation.Graphics;

namespace Darklands.Battles.Tests;

/// <summary>
/// A card's fade with a mod's own picture: under white words it goes towards a dark colour (<see cref="ModPictures.DarkFade"/>), and only
/// then. Every other fade is the original's palette-ramp on the screen's own colours, to the last value.
/// </summary>
public sealed class ModPictureFadeTests
{
    // a palette of 6-bit colours widened, entry 0x1F white as in a mod's picture
    private static uint[] Colours() => [.. Enumerable.Range(0, 256).Select(i => i == 0x1F ? 0xFFFFFFFFu
        : 0xFF000000u | Wide(i * 37) << 16 | Wide((i * 11) + 5) << 8 | Wide((i * 53) + 9))];

    private static uint Wide(int v) => (uint)((v % 64) << 2 | (v % 64) >> 4);

    [Theory]
    [InlineData(false, false)]   // the game's own pictures: black words, white words
    [InlineData(true, false)]
    [InlineData(false, true)]    // a mod's picture with black words
    public void EveryOtherFadeIsTheOriginals(bool white, bool mod)
    {
        var palette = Colours();
        byte[] dac = [.. palette.SelectMany(c => new[] { (byte)((c >> 16 & 0xFF) >> 2), (byte)((c >> 8 & 0xFF) >> 2), (byte)((c & 0xFF) >> 2) })];
        var original = CardScreen.PaletteRamp(dac, 7, 100, white ? 0x1F : 0xFF, 70, 3, CardScreen.FadeMeasure);
        var made = CardScreen.FadeUploads(palette, white, mod);
        Assert.Equal(original.Count, made.Count);
        Assert.All(original.Zip(made), p => Assert.Equal(p.First, p.Second));
    }

    [Fact]
    public void UnderWhiteWordsAModsPictureGoesDarkAndNoOtherColourChanges()
    {
        var palette = Colours();
        var before = palette.ToArray();
        var uploads = CardScreen.FadeUploads(palette, whiteWords: true, modPicture: true);
        Assert.Equal(before, palette);
        for (var k = 0; k < uploads.Count; k++)
        {
            CardScreen.Upload(palette, uploads, k);
        }
        for (var i = 0; i < 256; i++)
        {
            if (i is >= 0xA0 || i is >= 0x20 and < 0x80)
            {
                continue;
            }
            // the text, the frame, the capitals, the panel: entry 0x1F stays white too
            Assert.Equal(before[i], palette[i]);
        }
        // 30% of the picture's own colour and 70% of the dark one, a step of the 6-bit colours more or less
        var dark = ModPictures.DarkFade;
        for (var i = 0xA0; i < 0x100; i++)
        {
            foreach (var (shift, to) in new[] { (16, dark.R), (8, dark.G), (0, dark.B) })
            {
                var expected = (0.3 * (before[i] >> shift & 0xFF)) + (0.7 * to);
                Assert.InRange((palette[i] >> shift & 0xFF) - expected, -6, 6);
            }
        }
    }
}
