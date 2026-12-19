using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's layout, drawn without a screen, with a copy of the example mod open in a temporary folder: for every kind of
/// record, on every tab of its page, and for every list of the mod's new things with its add form, every panel shown fits the
/// page's width, so no paragraph or panel border runs past the right edge (the page was once measured wider than it is drawn: its
/// spacing was the scroll viewer's padding). With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a picture of the New saints and New enemy
/// types forms is saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class RecordsPageLayoutTests
{
    private static string SampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }

    [Fact]
    public async Task EveryPanelFitsThePagesWidth()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-records-layout").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        foreach (var file in Directory.EnumerateFiles(SampleMod(), "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(folder, Path.GetRelativePath(SampleMod(), file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsView(files.Root) { Width = 1500, Height = 1600 };
                window.Show();
                try
                {
                    window.OpenMod(folder);

                    // every panel drawn on the page ends inside the page's column
                    void Fits(string what)
                    {
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        var page = window.GetLogicalDescendants().OfType<ScrollViewer>().Single(s => s.Content is ContentControl);
                        var content = (ContentControl)page.Content!;
                        var column = content.Bounds.Width;
                        foreach (var panel in content.GetVisualDescendants().OfType<Border>().Where(b => b.CornerRadius.TopLeft >= 8 && b.IsEffectivelyVisible))
                        {
                            var right = Avalonia.VisualExtensions.TranslatePoint(panel, new Avalonia.Point(panel.Bounds.Width, 0), content)!.Value.X;
                            var title = panel.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => !string.IsNullOrEmpty(t.Text))?.Text;
                            Assert.True(right <= column + 0.5, $"{what}: the panel \"{title}\" ends at {right:0} in a page of {column:0}");
                        }
                    }

                    // a record of every kind, each tab of its page
                    foreach (var kind in RecordCatalogue.Kinds)
                    {
                        window.ShowKind(kind);
                        window.ShowRecord(kind.Word switch { "enemy" => 7, "saint" => 81, _ => 0 });
                        foreach (var tab in window.TabKeys.ToList())
                        {
                            window.ShowTab(tab);
                            Fits($"{kind.Word}, tab {tab}");
                        }
                        window.ShowTab(FieldLabels.MainTab);
                    }

                    // the mod's new things: the list's first, and the add form
                    foreach (var (thing, shot) in new[]
                    {
                        (NewThing.Items, (string?)null),
                        (NewThing.Saints, "records-19-layout-new-saints.png"),
                        (NewThing.EnemyTypes, "records-18-layout-new-enemies.png"),
                        (NewThing.Potions, null),
                    })
                    {
                        window.ShowNew(thing);
                        Fits($"new {thing}");
                        window.ShowAdder();
                        Fits($"new {thing}, the add form");
                        if (shots is { Length: > 0 } && shot is not null)
                        {
                            Directory.CreateDirectory(shots);
                            window.CaptureRenderedFrame()?.Save(Path.Combine(shots, shot));
                        }
                    }
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
