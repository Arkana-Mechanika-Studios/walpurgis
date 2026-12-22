using Avalonia.Media.Imaging;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Core.World;
using Darklands.Presentation;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;

namespace Darklands.Workshop.MapPicker;

/// <summary>
/// The travel map's pictures of places, cut from the player's own files as the game cuts them, for the form to show: a mod writes only
/// the icon's number, never the picture.
/// </summary>
// Not in the original: the Workshop's page of new places.
internal sealed class PlaceIcons
{
    private readonly Dictionary<int, Bitmap> _pictures = [];

    /// <summary>What each picture shows, by the first icon number that has it, in the order offered. Icons that look the same are one entry.</summary>
    public static readonly IReadOnlyList<(int Icon, string Words)> Offered =
    [
        (8, "houses"), (1, "a castle"), (3, "a monastery"), (6, "a mine"), (9, "burnt houses"), (26, "a ruined castle"), (18, "a hermitage or shrine"),
        (5, "a cave"), (13, "a tomb"), (16, "a spring"), (17, "a lake"), (20, "a heathen altar"), (21, "a witches' meeting place"), (22, "a great castle"), (23, "a dark castle"),
    ];

    private PlaceIcons(GameAssets assets)
    {
        var tiles = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image);
        var palette = assets.Picture("mapicons").Palette;
        foreach (var (icon, _) in Offered)
        {
            var code = Terrain.PlaceIconCode(icon);
            var picture = code >= Terrain.FirstPlaceIcon ? tiles.Icon(code) : tiles.Tile(code, 0);
            var pixels = new uint[picture.Width * picture.Height];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = picture.Pixels[i] is var colour and not 0 && palette is not null ? Argb(palette[colour]) : Land;
            }
            _pictures[icon] = CardsUi.Bitmap(new ArgbImage(picture.Width, picture.Height, pixels));
        }
    }

    private static uint Argb(Rgb24 c) => 0xFF000000 | (uint)c.R << 16 | (uint)c.G << 8 | c.B;

    // the plains' green under a picture's clear pixels
    private const uint Land = 0xFF8FA860;

    /// <summary>The pictures from the player's files, or null when they cannot be read (the form then shows the words alone).</summary>
    public static PlaceIcons? From(GameFiles files)
    {
        try
        {
            return new PlaceIcons(new GameAssets(files));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>The offered icon that looks as <paramref name="icon"/> does on the map.</summary>
    public static int LooksLike(int icon) => Offered.Select(o => o.Icon).Append(icon).First(o => Terrain.PlaceIconCode(o) == Terrain.PlaceIconCode(icon));

    /// <summary>The picture of an offered icon.</summary>
    public Bitmap Of(int icon) => _pictures[LooksLike(icon)];
}
