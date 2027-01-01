using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// No words of the start page are drawn over other words, or past the page's edge, whatever the window's width: the language packs and
/// the samples stand in half the page (the door "Translate the game"), where a column too narrow for its words once let them run into
/// the next one (the language's name over the pack's). In a narrow window the doors stand one under the other, and nothing is cut off.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class StartPageOverlapTests
{
    private static readonly DateTime Day = new(2026, 11, 22);

    // the longest names of the languages offered, a pack's name of its own, an author, a folder far down
    private static readonly PackSummary[] Packs =
    [
        new(@"D:\Games\Walpurgis\packs\languages\ru", "ru", "Русский перевод (sample)", "Darklands Restoration", 274, Day),
        new(@"D:\Games\Walpurgis\packs\languages\pt-BR", "pt-BR", "Português do Brasil, a second try", "A translator with a long name", 8361, Day),
        new(@"D:\Games\Walpurgis\packs\languages\qps", "qps", "Pseudo", null, 4917, Day),
        new(@"D:\Games\Walpurgis\packs\languages\zh", "zh-Hant", "繁體中文", null, 0, Day),
    ];

    private static readonly PackSummary[] Samples =
    [
        new(@"C:\s\fr", "fr", "Français (sample)", null, 90, Day),
        new(@"C:\s\ja", "ja", "日本語 (sample)", null, 90, Day),
        new(@"C:\s\pt-BR", "pt-BR", "Português do Brasil (sample)", null, 90, Day),
        new(@"C:\s\el", "el", "Ελληνικά (sample)", null, 90, Day),
    ];

    [Theory]
    [InlineData(640)]
    [InlineData(820)]
    [InlineData(1219)]
    [InlineData(1220)]
    [InlineData(1100)]
    [InlineData(1280)]
    [InlineData(1500)]
    [InlineData(1920)]
    public async Task NoWordsAreDrawnOverOthersOrPastTheEdge(int width) =>
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var page = new StartPage(Packs, 8361, @"D:\Games\DARKLAND", Packs[0].Folder)
            {
                Open = _ => { },
                NewPack = () => { },
                OpenFolder = () => { },
                ChooseGame = () => { },
                Link = _ => { },
                Samples = Samples,
                PlaySample = _ => { },
                StartFromSample = _ => { },
                OpenCards = () => { },
                OpenRecords = () => { },
                Mods = [new(@"D:\Games\Walpurgis\mods\grey-keep", "The Grey Keep, and a much longer name than a mod needs to have", "1.0.0", Day)],
                Examples = [new(@"C:\e\shrine", "The wayside shrine", "story, quest, saint"), new(@"C:\e\keep", "The Grey Keep", "a storyline, place, siege")],
                NewMod = () => { },
                OpenModFolder = () => { },
                OpenMod = _ => { },
                OpenExample = _ => { },
            };
            var window = new Window
            {
                Width = width, Height = 1250, Content = page.Build(), FontFamily = WorkshopTheme.UiFont, FontSize = 13,
                Background = WorkshopTheme.Brush(WorkshopTheme.Bg), Foreground = WorkshopTheme.Brush(WorkshopTheme.Text),
            };
            window.Show();
            try
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (Environment.GetEnvironmentVariable("DARKLANDS_START_SHOTS") is { Length: > 0 } shots)
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, $"start-{width}.png"));
                }
                var words = window.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 })
                    .Select(t => (t.Text, Box: new Rect(t.TranslatePoint(default, window)!.Value, t.Bounds.Size)))
                    .ToList();
                Assert.Contains(words, w => w.Text!.StartsWith("Русский", StringComparison.Ordinal));
                var wrong = new List<string>();
                for (var a = 0; a < words.Count; a++)
                {
                    if (words[a].Box.Right > width - 40)
                    {
                        wrong.Add($"\"{words[a].Text}\" runs past the page's edge ({words[a].Box.Right:0} of {width - 40})");
                    }
                    for (var b = a + 1; b < words.Count; b++)
                    {
                        // one pixel of touching is only rounding
                        var both = words[a].Box.Intersect(words[b].Box);
                        if (both.Width > 1 && both.Height > 1 && !Named(words[a].Text) && !Named(words[b].Text))
                        {
                            wrong.Add($"\"{words[a].Text}\" over \"{words[b].Text}\" ({both.Width:0} pixels)");
                        }
                    }
                }
                // no words are cut off at their door's edge, or left without room; no button runs over it
                foreach (var part in window.GetVisualDescendants().OfType<Control>().Where(c => c is TextBlock { Text.Length: > 0 } or Button && c.IsEffectivelyVisible))
                {
                    if (part.GetVisualAncestors().OfType<Border>().FirstOrDefault(b => b.Padding.Left > 20) is { } door
                        && part.TranslatePoint(new Point(part.Bounds.Width, 0), door)!.Value.X is var end && end > door.Bounds.Width - 20)
                    {
                        wrong.Add($"\"{(part as TextBlock)?.Text ?? "a button"}\" ends at {end:0} in a door {door.Bounds.Width:0} wide");
                    }
                    if (part is TextBlock { TextTrimming: var trimming } text && (text.Bounds.Width < 30 && text.Text!.Length > 8
                        || trimming == Avalonia.Media.TextTrimming.None && text.TextLayout.Width > text.Bounds.Width + 2))
                    {
                        wrong.Add($"\"{text.Text}\" has {text.Bounds.Width:0} pixels");
                    }
                }
                // the filter ends where the list under it ends (the sample's last button, inside the list's margin of 16 and its line)
                double Right(Visual v) => v.TranslatePoint(new Point(v.Bounds.Width, 0), window)!.Value.X;
                var filter = window.GetVisualDescendants().OfType<TextBox>().Single();
                var start = window.GetVisualDescendants().OfType<Button>().Last(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Start from this sample"));
                Assert.InRange(Right(filter) - Right(start), 15, 19);
                Assert.True(wrong.Count == 0, string.Join("\n", wrong));
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

    // the banner's name and the line under it share the room the name keeps for its descenders, on purpose (StartPage.Banner)
    private static bool Named(string? text) => text == Darklands.Platform.ProgramNames.Tagline || text == Darklands.Platform.ProgramNames.Name;
}
