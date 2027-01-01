using Darklands.Content.Maps;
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

    /// <summary>
    /// A town with its size, what it has that not all have, and what it lacks: "Hamburg: a large city, harbour; no bowyer".
    /// </summary>
    public static string Words(RecordsProject project, int city, string name)
    {
        if (CityFile.Read(project.Game.World, city, null) is not { } record)
        {
            return name;
        }
        var look = TownLook.Of(record);
        List<string> has = [MapWords.Size(look.Size)];
        has.AddRange(new[] { (CityContents.Docks, "harbour"), (CityContents.University, "university"), (CityContents.Cathedral, "cathedral"), (CityContents.Mint, "mint") }
            .Where(c => ((CityContents)record.Contents).HasFlag(c.Item1)).Select(c => c.Item2));
        var lacks = TownSet.ShopWords.Where(s => !look.Shops.ContainsKey(s.Shop)).Select(s => "no " + MapWords.Shop(s.Word)).ToList();
        return $"{name}: {string.Join(", ", has)}{(lacks.Count > 0 ? "; " + string.Join(", ", lacks) : "")}";
    }

    private static CityContents ContentsOf(RecordsProject project, int city) => (CityContents)(CityFile.Read(project.Game.World, city, null)?.Contents ?? 0);
}
