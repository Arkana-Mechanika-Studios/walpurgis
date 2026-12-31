using Avalonia.Media.Imaging;
using Darklands.Content;
using Darklands.Core.Characters.Creation;
using Darklands.Core.Rules;
using Darklands.Presentation;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The four figures a companion may have (a man, a woman, a scholar, a cleric), from the player's own files, as the game's own screen of the
/// party shows them, in the colours a companion wears. A mod writes only the figure's letters, never a picture.
/// </summary>
// Not in the original: the Workshop's form of a companion.
internal sealed class CompanionFigures
{
    /// <summary>The figures in the order offered, with what each is.</summary>
    public static readonly IReadOnlyList<(string Figure, string Words)> Offered =
        [(Companions.Man, "a man"), (Companions.Woman, "a woman"), (Companions.Scholar, "a scholar"), (Companions.Cleric, "a cleric")];

    // the first of the eight colours a member's own clothes are drawn in
    private const int FirstOwnColour = 235;

    private readonly Dictionary<string, Bitmap> _pictures = [];

    private CompanionFigures(GameAssets assets)
    {
        var palette = assets.Picture("cretscrn").Palette ?? throw new InvalidDataException("the picture has no colours");
        var own = PortraitColours.InnStartPalette;
        foreach (var (figure, _) in Offered)
        {
            var picture = assets.Picture(figure + "small").Image;
            var pixels = new uint[picture.Width * picture.Height];
            for (var i = 0; i < pixels.Length; i++)
            {
                var colour = picture.Pixels[i];
                pixels[i] = colour == 0 ? 0
                    : colour - FirstOwnColour is >= 0 and < 8 and var part ? Argb(Full(own[3 * part]), Full(own[3 * part + 1]), Full(own[3 * part + 2]))
                    : Argb(palette[colour].R, palette[colour].G, palette[colour].B);
            }
            _pictures[figure] = CardsUi.Bitmap(new ArgbImage(picture.Width, picture.Height, pixels));
        }
    }

    // a colour's part in the game's 64 steps as one of 256
    private static byte Full(byte step) => (byte)((step & 0x3F) << 2 | (step & 0x3F) >> 4);

    private static uint Argb(byte red, byte green, byte blue) => 0xFF000000 | (uint)red << 16 | (uint)green << 8 | blue;

    /// <summary>The pictures from the player's files, or null when they cannot be read (the form then shows the words alone).</summary>
    public static CompanionFigures? From(GameFiles files)
    {
        try
        {
            return new CompanionFigures(new GameAssets(files));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>The picture of a figure, or null for one the game does not know.</summary>
    public Bitmap? Of(string figure) => _pictures.GetValueOrDefault(figure);
}
