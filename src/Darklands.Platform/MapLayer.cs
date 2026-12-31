namespace Darklands.Platform;

/// <summary>
/// The travel map as the high-resolution layer draws it: the map's pictures in the order the map drawing drew them (row by row,
/// the party between the rows the original draws it between), so that a picture pack's tiles can each have their own outline and
/// still cover one another as in 1992. The 320x200 frame is drawn as ever; this is a record beside it, like <see cref="Screen.Owners"/>.
/// </summary>
/// <param name="Background">The palette index of the map's background colour (behind the tiles' transparent pixels).</param>
/// <param name="Items">The pictures in drawing order; a later one covers an earlier one.</param>
/// <param name="Season">
/// The season step the season files are chosen by (<see cref="MapSeasons.StepOf"/>); null: the base pictures (summer, or a pack
/// whose seasons follow the palette).
/// </param>
/// <param name="OwnPalette">
/// The map icons' own colours, before the season changed them (a pack with <c>"seasons": "palette"</c>: its pictures follow the
/// change by the colour fit); null: replacements keep their own colours.
/// </param>
// Not in the original: MAPTILES-Q2 (each pack picture its own outline, the original's draw order kept).
public sealed record MapLayer(byte Background, IReadOnlyList<MapLayerItem> Items, string? Season, uint[]? OwnPalette)
{
    /// <summary>
    /// The same as <paramref name="OwnPalette"/> for the tiles a mod's map brings (<see cref="MapIcons.OfMap"/>), which follow the seasons in
    /// their own way, whatever the player's pack does; null when they keep their own colours, and at home.
    /// </summary>
    // Not in the original: the 1.3 maps' own tiles.
    public uint[]? TilesPalette { get; init; }

    /// <summary>
    /// The map whose own tiles are drawn, and which of them are; null at home and for a map without any. It is the same object as long as
    /// nothing about it changes; with another, the pictures it does not name are no longer needed.
    /// </summary>
    // Not in the original: the 1.3 maps' own tiles.
    public MapTilesShown? Tiles { get; init; }

    /// <summary>The map's area on the frame: the layer draws inside it only.</summary>
    public static (int X, int Y, int Width, int Height) Area => (TileGeometry.AreaX, TileGeometry.AreaY, TileGeometry.AreaWidth, TileGeometry.AreaHeight);
}

/// <summary>A map's own tiles as they are drawn in one season (<see cref="MapLayer.Tiles"/>).</summary>
/// <param name="map">The map's full name.</param>
/// <param name="step">The step of the year they are drawn for; null: summer, or the map has no other files for this one.</param>
/// <param name="names">Finds the names of the drawings, when first asked: only a host with large pictures needs them.</param>
// Not in the original: the 1.3 maps' own tiles.
public sealed class MapTilesShown(string map, string? step, Func<IReadOnlySet<string>> names)
{
    private readonly Lazy<IReadOnlySet<string>> _names = new(names);

    /// <summary>The map's full name.</summary>
    public string Map => map;

    /// <summary>The step of the year they are drawn for, or null.</summary>
    public string? Step => step;

    /// <summary>The names of all drawings that may be on this map in this season (<see cref="MapIcons.OfMap"/>).</summary>
    public IReadOnlySet<string> Names => _names.Value;
}

/// <summary>
/// One picture of the <see cref="MapLayer"/>: the asset <paramref name="Owner"/> (a <see cref="ScreenOwners"/> id whose pixels are
/// recorded, <see cref="ScreenOwners.PixelsOf"/>) stretched over the frame rectangle (<paramref name="X"/>, <paramref name="Y"/>,
/// <paramref name="Width"/>, <paramref name="Height"/>), clipped to the map's area.
/// </summary>
public readonly record struct MapLayerItem(int Owner, int X, int Y, int Width, int Height);
