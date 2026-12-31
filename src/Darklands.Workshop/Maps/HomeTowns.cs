using Darklands.Core.World;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Maps;

/// <summary>The game's own towns for the choices of the page of maps: which one a town is like, and from which harbour ships sail.</summary>
// Not in the original: the Workshop's page of maps.
internal static class HomeTowns
{
    /// <summary>All of them by name.</summary>
    public static IEnumerable<(string Name, int Number)> Of(RecordsProject project) => Enumerable.Range(0, Location.CityCount)
        .Select(c => (Name: RecordsTry.CityName(project.Game, c), Number: c)).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase);

    /// <summary>The ones with docks, from which ships can sail.</summary>
    public static IEnumerable<(string Name, int Number)> Harbours(RecordsProject project) => Of(project).Where(c => IsHarbour(project, c.Number));

    /// <summary>Whether a town has docks.</summary>
    public static bool IsHarbour(RecordsProject project, int city) => ContentsOf(project, city).HasFlag(CityContents.Docks);

    /// <summary>A town with what it has that not all have, for the choice of one: "Hamburg: harbour, cathedral".</summary>
    public static string Words(RecordsProject project, int city, string name)
    {
        var contents = ContentsOf(project, city);
        var has = string.Join(", ", new[] { (CityContents.Docks, "harbour"), (CityContents.University, "university"), (CityContents.Cathedral, "cathedral"),
            (CityContents.Mint, "mint") }
            .Where(c => contents.HasFlag(c.Item1)).Select(c => c.Item2));
        return has.Length > 0 ? $"{name}: {has}" : name;
    }

    private static CityContents ContentsOf(RecordsProject project, int city) => (CityContents)(CityFile.Read(project.Game.World, city, null)?.Contents ?? 0);
}
