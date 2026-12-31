using Avalonia.Controls;

namespace Darklands.Workshop.Maps;

/// <content>The tiles of the map shown (<see cref="TilesPanel"/>), which stand in the map's place while they are open.</content>
// Not in the original: the Workshop's page of a map's tiles.
internal sealed partial class MapsPage
{
    // the page with the map, which goes on behind the tiles: a change shows on it too
    private Control? _mapPage;

    /// <summary>The map's tiles, while they are open.</summary>
    public TilesPanel? Tiles { get; private set; }

    /// <summary>Opens the tiles of the map shown in its place.</summary>
    public void OpenTiles()
    {
        if (_drawn is not { } map || BringingIn is not null)
        {
            return;
        }
        Tiles = new TilesPanel(_project, map, _findings, close: () =>
        {
            CloseTiles();
            View?.Focus();
        }, changed: () =>
        {
            Refresh();
            Changed?.Invoke();
        }, _say);
        Content = Tiles;
    }

    /// <summary>Back to the map.</summary>
    public void CloseTiles()
    {
        if (Tiles is not null && _mapPage is not null)
        {
            Tiles = null;
            Content = _mapPage;
        }
    }

    // the page of the map is made anew: the tiles stay open over it, unless it is another map or asks something first
    private void ShowPage(Control page, OwnMap map, bool asks)
    {
        _mapPage = page;
        if (Tiles is { } tiles && tiles.Map == map.Id && !asks)
        {
            tiles.Show(map, _findings);
            return;
        }
        Tiles = null;
        Content = page;
    }
}
