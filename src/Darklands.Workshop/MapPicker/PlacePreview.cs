using Avalonia.Media.Imaging;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.MapPicker;

/// <summary>
/// A piece of the travel map round one square as the player will see it: drawn by the game's own map drawing (<see cref="OverlandPage"/>)
/// from the player's own files, with every place on it, the party standing beside and the name it then reads, in the colours of the season asked for. The form
/// of a new place shows it beside the choice of a picture, since the land in front of a place hides much of some pictures.
/// </summary>
// Not in the original: the Workshop's page of new places.
internal sealed class PlacePreview
{
    /// <summary>The piece's size in the game's pixels: seven squares across, the place in the middle.</summary>
    public const int Width = 112, Height = 72;

    private readonly OverlandTiles _tiles;
    private readonly Pic _colours;
    private readonly TextPainter _text;
    private IReadOnlyList<byte>? _steady;

    private PlacePreview(GameAssets assets)
    {
        _colours = assets.Picture("mapicons");
        _text = new TextPainter(assets.Font(1));
        _tiles = new OverlandTiles(_colours.Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image);
    }

    /// <summary>The preview from the player's files, or null when they cannot be read.</summary>
    public static PlacePreview? From(GameFiles files)
    {
        try
        {
            return new PlacePreview(new GameAssets(files));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>
    /// The map round (<paramref name="column"/>, <paramref name="row"/>) with <paramref name="places"/> on it, on the first day of
    /// <paramref name="month"/> (1 to 12), one game pixel to a pixel. <paramref name="fileOf"/> gives the file of a picture of the mod's own by its
    /// name (null: none; the game's icon is drawn, as the game does without the file), <paramref name="mark"/> an event's mark on the square: a
    /// picture's name, or "" for the pennant. On a map of the mod's (<paramref name="ofAMod"/>) the land goes on past its edge, as in the
    /// game, and is drawn with the map's own <paramref name="tiles"/> where it has some.
    /// </summary>
    public ArgbImage Draw(WorldMapData terrain, IEnumerable<Location> places, int column, int row, int month = 6, Func<string, string?>? fileOf = null, string? mark = null,
        bool ofAMod = false, MapTileFiles? tiles = null)
    {
        var all = places.ToList();
        var map = new WorldMap(terrain, all);
        // the palette of the map's pictures with the season's changes, as the map screen sets it (OverlandScreen.UseMapPalette)
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(_colours);
        var colours = (uint[])canvas.Screen.Palette.Clone();
        _tiles.UseMapTiles(tiles is null ? null : new MapTilesets(new Dictionary<string, MapTileFiles> { [""] = tiles }).Of(""), MapSeasons.StepOf(month - 1, 1), colours);
        var background = SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), month - 1, 1).Background;

        // the party two squares to the side, on land when there is some
        bool Land(int c) => map.Cell(c, row) is not 0 and var code && !Terrain.IsDeepWater(code);
        var beside = Land(column - 2) || !Land(column + 2) ? column - 2 : column + 2;
        var (x, y) = WorldMap.PixelOf(beside, row);
        var page = new OverlandPage { LandGoesOn = ofAMod };
        var marks = OverlandMarks.Of(map, all, null, Own);
        page.Mark(mark is null ? marks : [.. marks, new OverlandMark(column, row, mark.Length > 0 ? Own(mark) : null)]);
        page.DrawScaled(map, _tiles, x, y - 7, 0, 0, (byte)background);
        page.CopyTo(canvas);
        // the name the player reads there, as the game writes it under the icon
        if (ModNewPlaces.NamedAt(all, beside, row) is { } near)
        {
            OverlandPlaceName.Draw(canvas, _text, page, map, _tiles, near, near.Name);
        }

        // the piece of the map's area with the square's cell in the middle, inside the area at the map's borders
        var (left, top) = WorldMap.PixelOf(column - page.Camera.Column, row - page.Camera.Row);
        left += (row % 2 - (row - page.Camera.Row) % 2) * 8;
        left = Math.Clamp(left - page.Geometry.CropX + 8 - Width / 2, 0, TileGeometry.AreaWidth - Width);
        top = Math.Clamp(top - page.Geometry.CropY + 6 - Height / 2, 0, TileGeometry.AreaHeight - Height);
        var pixels = new uint[Width * Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var at = (TileGeometry.AreaY + top + i / Width) * Screen.Width + TileGeometry.AreaX + left + i % Width;
            pixels[i] = canvas.Screen.Palette[canvas.Screen.Pixels[at]] | 0xFF000000u;
        }
        return new ArgbImage(Width, Height, pixels);

        // a picture of the mod's own as the game makes it, read anew each time: the modder may be drawing it
        IndexedImage? Own(string name)
        {
            if (fileOf?.Invoke(name) is not { } file || MapPicture.Check(file, out _) is null)
            {
                return null;
            }
            try
            {
                var image = PngCodec.Read(file);
                var size = MapPicture.SizeOn(TileGeometry.Original, image.Width, image.Height);
                return new IndexedImage(size.Width, size.Height, MapPicture.Reduce(image.Width, image.Height, image.Argb, size, colours, _steady ??= MapPicture.SteadyColours(colours)));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>The same as a picture for a page.</summary>
    public Bitmap Picture(WorldMapData terrain, IEnumerable<Location> places, int column, int row, int month = 6, Func<string, string?>? fileOf = null, string? mark = null,
        bool ofAMod = false, MapTileFiles? tiles = null) => CardsUi.Bitmap(Draw(terrain, places, column, row, month, fileOf, mark, ofAMod, tiles));
}
