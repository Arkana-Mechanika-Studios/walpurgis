using System.Text.RegularExpressions;

namespace Darklands.Core.Tests;

/// <summary>
/// docs/PLACES.md names every source file that reads the list of places (<see cref="GameState.Locations"/>): a new reader must decide whether
/// it sees the mods' new places, and say so there.
/// </summary>
public sealed partial class PlaceReadersTests
{
    // files whose "Locations" is something else: the folders of the logs and reports
    private static readonly HashSet<string> OtherLists = new(StringComparer.Ordinal) { "CrashHandler.cs", "Program.cs", "ReportService.cs" };

    [Fact]
    public void EveryReaderOfThePlacesIsInTheDevelopersList()
    {
        var root = Root();
        var said = File.ReadAllText(Path.Combine(root, "docs", "PLACES.md"));
        var missing = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj") && !OtherLists.Contains(Path.GetFileName(f)))
            .Where(f => File.ReadLines(f).Any(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && Reads().IsMatch(line)))
            .Select(f => Path.GetFileName(f)).Where(name => !said.Contains(name, StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, "read the places and are not in docs/PLACES.md: " + string.Join(", ", missing));
    }

    [GeneratedRegex(@"\bLocations\b")]
    private static partial Regex Reads();

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent!;
        }
        return folder.FullName;
    }
}
