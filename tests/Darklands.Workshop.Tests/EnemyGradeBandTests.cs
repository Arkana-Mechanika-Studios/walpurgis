using Avalonia.Controls;
using Avalonia.Headless;
using Darklands.Content;
using Darklands.Content.Formats.Exe;
using Darklands.Content.Records;
using Darklands.Core.Battles;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The word the battle's E screen shows after a weapon (ROUGH-3): it grades the enemy's edged skill, or its bows skill after a missile
/// weapon, one step for every 20 points. The Workshop keeps the game's word and explains it: the bands, at their edges, and the
/// words the explanation gives (read from the player's own game).
/// </summary>
public sealed class EnemyGradeBandTests
{
    [Theory]
    [InlineData(-5, 0, 0, 19)]
    [InlineData(0, 0, 0, 19)]
    [InlineData(19, 0, 0, 19)]
    [InlineData(20, 1, 20, 39)]
    [InlineData(39, 1, 20, 39)]
    [InlineData(40, 2, 40, 59)]
    [InlineData(79, 3, 60, 79)]
    [InlineData(80, 4, 80, 99)]
    [InlineData(99, 4, 80, 99)]
    [InlineData(100, 5, 100, 100)]
    [InlineData(127, 5, 100, 100)]
    public void ASkillFallsInABandOfTwentyAndAHundredIsAloneOnTop(int skill, int step, int from, int to)
    {
        Assert.Equal(step, EnemyInfoLines.Step(skill));
        Assert.Equal((from, to), EnemyInfoLines.Band(skill));
    }

    [Fact]
    public void TheEdgedAndBowsSkillsSayWhatTheEScreenDoesWithThem()
    {
        var enemy = RecordCatalogue.Kind("enemy")!;
        foreach (var name in new[] { "skillEdgedWeapons", "skillBows" })
        {
            Assert.Contains("E screen grades it, one step for every 20 points", Darklands.Workshop.Shell.FieldLabels.Help(enemy, enemy.Field(name)!).Help, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("E screen", Darklands.Workshop.Shell.FieldLabels.Help(enemy, enemy.Field("skillPolearms")!).Help, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWordMovesAtTheBandEdgesAndAMissileWeaponIsGradedByTheBowsSkill()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var exe = DarklandsExecutable.Load(files);
        // one step up at 20, 40 and 100; none inside a band; the same word above 100
        Assert.NotEqual(EnemyInfoLines.Grade(exe, 19), EnemyInfoLines.Grade(exe, 20));
        Assert.NotEqual(EnemyInfoLines.Grade(exe, 39), EnemyInfoLines.Grade(exe, 40));
        Assert.NotEqual(EnemyInfoLines.Grade(exe, 99), EnemyInfoLines.Grade(exe, 100));
        Assert.Equal(EnemyInfoLines.Grade(exe, 20), EnemyInfoLines.Grade(exe, 39));
        Assert.Equal(EnemyInfoLines.Grade(exe, 100), EnemyInfoLines.Grade(exe, 150));

        // a fighter with a hand weapon and a missile weapon: the first line's word is its edged skill's, the missile's its bows skill's
        var game = GameData.For(files).Original;
        var types = game.Enemies.Types;
        // (a sheet of our own: a sword in hand, a bow, an edged skill of 10 and a bows skill of 90)
        var skills = new sbyte[19];
        (skills[0], skills[5]) = (10, 90);
        var sheet = new EnemyTemplate { Image = "E", Skills = skills, WeaponTypes = [3, -1, -1, -1, -1, -1], MissileType = 1 };
        var found = (Sheet: sheet, Type: types.First(t => t.UsesMissiles && (t.Flags & 1) != 0));
        var lines = EnemyInfoLines.Of(exe, found.Type, found.Sheet);
        Assert.EndsWith(" - " + EnemyInfoLines.Grade(exe, found.Sheet.Skills[5]), lines.Single(l => l.Label == "Missile weapon").Words, StringComparison.Ordinal);
        Assert.NotEqual(EnemyInfoLines.Grade(exe, 10), EnemyInfoLines.Grade(exe, 90));
        Assert.Contains(lines, l => l.Label.StartsWith("Hand weapon", StringComparison.Ordinal));
        Assert.All(lines.Where(l => l.Label.StartsWith("Hand weapon", StringComparison.Ordinal)),
            l => Assert.EndsWith(" - " + EnemyInfoLines.Grade(exe, found.Sheet.Skills[0]), l.Words, StringComparison.Ordinal));
        // the explanation lists the bands with the game's own words, from the player's game
        var said = RecordsView.EScreenWords(exe);
        foreach (var k in new[] { 0, 20, 40, 60, 80, 100 })
        {
            Assert.Contains(EnemyInfoLines.Grade(exe, k), said, StringComparison.Ordinal);
        }
        Assert.Contains("0-19 " + EnemyInfoLines.Grade(exe, 0) + ", 20-39 " + EnemyInfoLines.Grade(exe, 20), said, StringComparison.Ordinal);
        Assert.Contains("100 " + EnemyInfoLines.Grade(exe, 100), said, StringComparison.Ordinal);
    }

    /// <summary>With DARKLANDS_WORKSHOP_GRADE_SHOTS set, the enemy page and the Try panel are saved there as pictures (07-*.png).</summary>
    [Fact]
    public async Task TheEnemyPageAndItsTryPanelExplainTheWord()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-grade-band").FullName;
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsView(files.Root) { Width = 1500, Height = 1500 };
                window.Show();
                try
                {
                    window.NewMod(Path.Combine(root, "grade"));
                    window.ShowKind(RecordCatalogue.Kind("enemy")!);
                    window.ShowRecord(7);
                    var exe = DarklandsExecutable.Load(files);
                    var all = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
                    Assert.Contains(all, t => t.Contains(RecordsView.EScreenWords(exe), StringComparison.Ordinal));
                    Assert.Contains(all, t => t.StartsWith("The words grade: edged skill", StringComparison.Ordinal));
                    var panel = window.TryContent()!;
                    Assert.Contains(Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panel).OfType<TextBlock>(),
                        t => (t.Text ?? "").Contains(RecordsView.EScreenWords(exe), StringComparison.Ordinal));
                    if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_GRADE_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        window.ShowTab("sheet");
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "07-enemy-page.png"));
                        var host = new Window { Width = 1180, Height = 260, Content = new Border { Padding = new Avalonia.Thickness(12), Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#14161a")), Child = panel } };
                        host.Show();
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        host.CaptureRenderedFrame()?.Save(Path.Combine(shots, "07-enemy-try-panel.png"));
                        host.Close();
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
