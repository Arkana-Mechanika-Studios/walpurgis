using Darklands.Content.Maps;

namespace Darklands.Cards.Tests;

/// <summary>The names of a map's own tiles know no capitals (docs/MODS.md "Tiles of your own"), as a picture pack's do not.</summary>
public sealed class MapTileNamesTests
{
    /// <summary>On Linux a folder can hold two files whose names differ by capitals only: the first in order is used, the other is told.</summary>
    [Fact]
    public void OfTwoTheSameButForCapitalsTheFirstIsUsed()
    {
        var (files, twins) = MapTileReader.ByName(["PICS/MAPICONS.PIC#r14c5.png", "PICS/MAPICONS.PIC#r3c1.png", "pics/MAPICONS.pic#R14C5.PNG"]);
        Assert.Equal(["pics/MAPICONS.pic#R14C5.PNG"], twins);
        Assert.Equal(2, files.Count);
        Assert.Equal("PICS/MAPICONS.PIC#r14c5.png", files["PICS/MAPICONS.PIC#R14C5"]);
    }
}
