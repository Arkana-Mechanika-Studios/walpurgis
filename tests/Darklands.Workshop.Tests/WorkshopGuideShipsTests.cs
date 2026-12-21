using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Workshop guide for modders (docs/workshop) comes with the Workshop (DOCS-2: in the download and on the site): beside the
/// program as docs/workshop, file for file, each picture a chapter names there too, and kept out of the single-file program so
/// a reader can open it. The tests build and never publish, so the build's output stands for the download, and the project is
/// read for what only a publish does (the CheckGuideIsShipped target).
/// </summary>
public sealed partial class WorkshopGuideShipsTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return dir.FullName;
    }

    /// <summary>The guide's folder in the repository.</summary>
    private static string Source() => Path.Combine(Root(), "docs", "workshop");

    /// <summary>The guide's folder beside the built Workshop (in a release: Workshop/docs/workshop).</summary>
    private static string Shipped() => Path.Combine(AppContext.BaseDirectory, "docs", "workshop");

    /// <summary>A picture in a chapter's Markdown: ![words](images/name.png).</summary>
    [GeneratedRegex(@"!\[[^\]]*\]\((images/[^)\s]+)\)")]
    private static partial Regex PictureLink();

    [Fact]
    public void TheGuideIsBesideTheWorkshopFileForFile()
    {
        var expected = Directory.EnumerateFiles(Source(), "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Source(), f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToList();
        var shipped = Directory.EnumerateFiles(Shipped(), "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Shipped(), f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(expected, shipped);
        // the index, a chapter and a picture, by name, so an empty guide on both sides cannot pass
        Assert.Contains("README.md", shipped);
        Assert.Contains("03-first-mod.md", shipped);
        Assert.Contains(shipped, f => f.StartsWith("images/", StringComparison.Ordinal) && f.EndsWith(".png", StringComparison.Ordinal));
        foreach (var file in expected)
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(Source(), file)), File.ReadAllBytes(Path.Combine(Shipped(), file)));
        }
    }

    [Fact]
    public void EveryPictureTheShippedGuideNamesIsThere()
    {
        var chapters = Directory.EnumerateFiles(Shipped(), "*.md").ToList();
        Assert.NotEmpty(chapters);
        var missing = new List<string>();
        var named = 0;
        foreach (var chapter in chapters)
        {
            foreach (Match link in PictureLink().Matches(File.ReadAllText(chapter)))
            {
                named++;
                if (!File.Exists(Path.Combine(Shipped(), link.Groups[1].Value)))
                {
                    missing.Add($"{Path.GetFileName(chapter)}: {link.Groups[1].Value}");
                }
            }
        }
        Assert.True(named > 0, "the shipped guide names no picture");
        Assert.Empty(missing);
    }

    [Fact]
    public void TheGuideIsKeptOutOfTheSingleFileProgramAndThePublishChecksIt()
    {
        var project = XDocument.Load(Path.Combine(Root(), "src", "Darklands.Workshop", "Darklands.Workshop.csproj"));
        // the whole folder in one item (a new chapter or picture cannot be left out by a missing line), each file loose
        var guide = Assert.Single(project.Descendants("None"), n => (string?)n.Attribute("Include") == @"..\..\docs\workshop\**\*");
        Assert.Equal(@"docs\workshop\%(RecursiveDir)%(Filename)%(Extension)", (string?)guide.Attribute("Link"));
        Assert.Equal("true", (string?)guide.Attribute("ExcludeFromSingleFile"));
        Assert.Equal("PreserveNewest", (string?)guide.Attribute("CopyToPublishDirectory"));
        var check = Assert.Single(project.Descendants("Target"), t => (string?)t.Attribute("Name") == "CheckGuideIsShipped");
        Assert.Equal("Publish", (string?)check.Attribute("AfterTargets"));
        Assert.Single(check.Descendants("Error"));
    }
}
