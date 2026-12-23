using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Overland;

namespace Darklands.Presentation;

/// <summary>
/// The name of a mod's new place on the travel map, for a mod that asks for it (docs/MODS.md "New places", <c>notice</c>): directly below the
/// place's icon and centred on it, white with a dark outline all round to stay readable over any land, snow too. It follows the icon as the map
/// scrolls, at the original's cells and at a picture pack's.
/// </summary>
// Not in the original: the mods' new places. The original names no place on the map; without a mod nothing here runs.
public static class OverlandPlaceName
{
    // the free pixels between the icon and the name
    private const int Gap = 1;

    // the dark outline: a pixel of black on every side of the letters
    private const int Edge = 1;

    /// <summary>
    /// Draws <paramref name="name"/> at the icon of <paramref name="place"/> as <paramref name="page"/> last drew the map. Drawn after the
    /// map and the party, so the party's marker never hides it. Nothing when the icon is outside the map's area.
    /// </summary>
    public static void Draw(Canvas canvas, TextPainter text, OverlandPage page, WorldMap map, OverlandTiles tiles, Location place, string name)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(place);
        if (page.IconAt(map, tiles, place.X, place.Y) is not { } icon || Corner(icon, text.Measure(name) + 2 * Edge, text.CodeFont.Height + 2 * Edge) is not var (x, y))
        {
            return;
        }
        // the name in black a pixel away in each of the eight directions, then the white one in the middle
        for (var down = 0; down <= 2 * Edge; down += Edge)
        {
            for (var across = 0; across <= 2 * Edge; across += Edge)
            {
                if ((across, down) != (Edge, Edge))
                {
                    text.Draw(canvas, x + across, y + down, name, 0);
                }
            }
        }
        text.Draw(canvas, x + Edge, y + Edge, name, Palette.White);
    }

    /// <summary>
    /// Where the corner of a name of <paramref name="width"/> by <paramref name="height"/> pixels (its dark outline with it) goes for an icon seen at
    /// <paramref name="icon"/>: below and centred; above when there is no room below; moved sideways to stay inside the map's area, so never
    /// over the header, the clock or the party's panel. Null when no pixel of the icon is inside the area.
    /// </summary>
    public static (int X, int Y)? Corner((int X, int Y, int Width, int Height) icon, int width, int height)
    {
        const int left = TileGeometry.AreaX, top = TileGeometry.AreaY, right = left + TileGeometry.AreaWidth, bottom = top + TileGeometry.AreaHeight;
        if (icon.X >= right || icon.X + icon.Width <= left || icon.Y >= bottom || icon.Y + icon.Height <= top)
        {
            return null;
        }
        var x = icon.X + (icon.Width - width) / 2;
        var y = icon.Y + icon.Height + Gap;
        if (y + height > bottom)
        {
            y = icon.Y - Gap - height;
        }
        // a name wider than the area (a language pack's) keeps its beginning
        return (Math.Max(left, Math.Min(x, right - width)), Math.Max(top, Math.Min(y, bottom - height)));
    }
}
