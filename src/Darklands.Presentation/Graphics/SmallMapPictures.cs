using Darklands.Platform;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Maps;
using Darklands.Core.World;

namespace Darklands.Presentation.Graphics;

/// <summary>
/// The authors' own pictures for the small map of their maps (<c>smallMap</c> in world.json), by the map's full name: made as small as the
/// screen needs them when first shown, and kept. One that cannot be read is told once, and the program draws the land itself.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public sealed class SmallMapPictures(IReadOnlyDictionary<string, string> files, Action<string>? log = null)
{
    private readonly Dictionary<string, IndexedImage?> _made = new(StringComparer.Ordinal);

    /// <summary>No pictures: every land is drawn by the program.</summary>
    public static SmallMapPictures None { get; } = new(new Dictionary<string, string>());

    /// <summary>
    /// The pictures as large as they were made, by the names their drawings have on the screen: what a host lays over the small ones.
    /// </summary>
    public IEnumerable<LayerPicture> Full => files.Select(f => new LayerPicture(AssetOf(f.Key), f.Value));

    private static string AssetOf(string map) => "smallmap:" + map;

    /// <summary>
    /// The picture of a map at the land's size on the screen, in the screen's colours; null when its author gives none or it cannot be read. What
    /// is see-through in it is clear (index 0).
    /// </summary>
    public IndexedImage? Find(string map, SmallMapArea area, uint[] palette, IReadOnlyList<byte> colours)
    {
        if (_made.TryGetValue(map, out var made) || !files.TryGetValue(map, out var path))
        {
            return made;
        }
        try
        {
            if (ModMapReader.SmallMapSize(path, out var problem) is null)
            {
                throw new InvalidDataException(problem);
            }
            var (width, height, argb) = ModPictures.ReadImage?.Invoke(path) ?? throw new InvalidDataException("this program has no PNG reader");
            var pixels = MapPicture.Reduce(width, height, argb, (area.Width, area.Height), palette, colours);
            made = new IndexedImage(area.Width, area.Height, pixels, AssetOf(map));
            // its pixels and colours for the window's layer of full pictures, which leaves the dots and the marker over it alone
            var owner = ScreenOwners.IdOf(made.AssetName, area.Width, area.Height);
            ScreenOwners.SetPixels(owner, area.Width, area.Height, pixels);
            ScreenOwners.SetOwnColors(owner, pixels, palette);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            log?.Invoke($"{map}: its picture for the small map cannot be shown: {e.Message}; the program draws the land itself");
        }
        _made[map] = made;
        return made;
    }
}
