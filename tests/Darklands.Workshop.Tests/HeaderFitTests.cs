using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The mod window's header in every width the window can have: nothing in it lies over anything else, and the path is the first to go.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class HeaderFitTests
{
    [Fact]
    public async Task NothingInTheHeaderOverlapsAtAnyWidth()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await GuideShots.InTemp("dl-guide-header", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500);
                try
                {
                    shell.NewMod(Path.Combine(root, "mods", "my-mod"), "A mod with quite a long name");
                    shell.Show(ShellPart.MapsKey);
                    foreach (var unsaved in new[] { false, true })
                    {
                        if (unsaved)
                        {
                            shell.Records.AddNewPlace("Old Mill", "village");
                            shell.Check();
                            shell.Records.AddNewPlace("New Mill", "village");
                            Assert.NotEqual("", shell.UnsavedWords);
                        }
                        var before = 0;
                        for (var width = 1500; width >= 640; width -= 20)
                        {
                            window.Width = width;
                            GuideShots.Settle();
                            NoOverlap(shell, width);
                            // narrower, never more words
                            Assert.True(shell.HeaderFit!.Dropped >= before, $"at {width}: {shell.HeaderFit.Dropped}, before {before}");
                            before = shell.HeaderFit.Dropped;
                        }
                        Assert.True(before > 1);
                        new GuideShots().Save(window, $"4b-header-{(unsaved ? "unsaved-" : "")}640");
                        window.Width = 900;
                        GuideShots.Settle();
                        new GuideShots().Save(window, $"4b-header-{(unsaved ? "unsaved-" : "")}900");
                        window.Width = 1500;
                        GuideShots.Settle();
                        Assert.Equal(0, shell.HeaderFit!.Dropped);
                    }
                }
                finally
                {
                    window.Close();
                }
                return true;
            }, CancellationToken.None);
        });
    }

    // the words and pictures of the header's line, each clear of the others and inside the window
    private static void NoOverlap(ModShell shell, int width)
    {
        foreach (var (top, bottom, least) in new[] { (0.0, 52.0, 9), (Seen(shell.ProblemsPanel, shell).Top, Seen(shell.ProblemsPanel, shell).Top + 35, 2) })
        {
            NoOverlap(shell, width, top, bottom, least);
        }
    }

    private static void NoOverlap(ModShell shell, int width, double top, double bottom, int least)
    {
        var shown = shell.GetVisualDescendants().OfType<Control>().Where(c => c is TextBlock or Avalonia.Controls.Shapes.Path && c.IsEffectivelyVisible && c.Bounds.Width > 0)
            .Select(c => (Control: c, Where: Seen(c, shell))).Where(c => c.Where is { Width: > 0 } && c.Where.Top >= top && c.Where.Bottom <= bottom).ToList();
        Assert.True(shown.Count >= least, $"at {width}: {shown.Count} words and pictures between {top} and {bottom}");
        foreach (var (control, where) in shown)
        {
            Assert.True(where.Right <= width + 0.5, $"at {width}: {(control as TextBlock)?.Text} ends at {where.Right}");
            foreach (var (other, there) in shown.Where(o => o.Control != control && !o.Control.IsVisualAncestorOf(control) && !control.IsVisualAncestorOf(o.Control)))
            {
                Assert.False(where.Deflate(0.5).Intersects(there.Deflate(0.5)), $"at {width}: \"{(control as TextBlock)?.Text}\" {where} lies over \"{(other as TextBlock)?.Text}\" {there}");
            }
        }
    }

    // where a control is seen in the shell: what a cut path hides is not
    private static Rect Seen(Control control, Visual shell)
    {
        var where = new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(shell)!.Value);
        foreach (var around in control.GetVisualAncestors().OfType<Control>().Where(a => a.ClipToBounds && shell.IsVisualAncestorOf(a)))
        {
            where = where.Intersect(new Rect(around.Bounds.Size).TransformToAABB(around.TransformToVisual(shell)!.Value));
        }
        return where;
    }
}
