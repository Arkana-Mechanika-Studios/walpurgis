using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Darklands.Content;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Workshop's one map picker: the whole travel map, moved with the mouse and with the keys, a click picks a square, a refused square
/// says why and is not picked. The clicks are the headless window's own, at the point the map draws the square.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class WorldMapPickerTests
{
    [Fact]
    public async Task TheWholeMapIsMovedZoomedAndPicked()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var shots = new GuideShots();
            var game = GameData.For(files);
            var squares = SpotWords.Squares(game);
            var picked = new List<(int, int)>();
            var picker = new WorldMapPicker(game, new MapPick { Check = (c, r) => squares.ForSpot(c, r), OnPicked = (c, r) => picked.Add((c, r)), Height = 560 });
            var window = new Window { Width = 760, Height = 760, Background = WorkshopTheme.Brush(WorkshopTheme.Surface), Content = new Border { Padding = new Thickness(16), Child = picker } };
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var view = picker.View;
            Point At(int column, int row) => view.TranslatePoint(view.PointOf(column, row), window)!.Value;
            void Click(int column, int row)
            {
                window.MouseMove(At(column, row));
                window.MouseDown(At(column, row), MouseButton.Left);
                window.MouseUp(At(column, row), MouseButton.Left);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            }

            // it opens on the whole map, with nothing picked
            Assert.Equal("No square is picked yet.", picker.Said);
            Assert.InRange(view.PointOf(0, 0).X, 0, view.Bounds.Width);
            Assert.InRange(view.PointOf(squares.Width - 1, squares.Height - 1).Y, 0, view.Bounds.Height);
            shots.Save(window, "map-picker-whole");

            // the wheel zooms about the pointer: the square under it stays there
            var ulm = game.World.CreateLocations()[64];
            window.MouseMove(At(ulm.X, ulm.Y));
            var before = view.PointOf(ulm.X, ulm.Y);
            for (var i = 0; i < 10; i++)
            {
                window.MouseWheel(At(ulm.X, ulm.Y), new Vector(0, 1));
            }
            Assert.True(view.Zoom > 0.8);
            Assert.True(Point.Distance(before, view.PointOf(ulm.X, ulm.Y)) < 20);

            // every square drawn is the square found under its middle, on even and odd rows
            for (var row = ulm.Y - 6; row <= ulm.Y + 6; row++)
            {
                Assert.Equal((ulm.X + 3, row), view.SquareAt(view.PointOf(ulm.X + 3, row)));
            }

            // a drag moves the map and picks nothing
            var grabbed = At(ulm.X, ulm.Y);
            window.MouseDown(grabbed, MouseButton.Left);
            window.MouseMove(grabbed + new Vector(-60, 40));
            window.MouseUp(grabbed + new Vector(-60, 40), MouseButton.Left);
            Assert.True(Point.Distance(before + new Vector(-60, 40), view.PointOf(ulm.X, ulm.Y)) < 20);
            Assert.Empty(picked);

            // a click on a refused square says why and picks nothing; on free land it picks, in words
            Click(ulm.X, ulm.Y);
            Assert.Empty(picked);
            Assert.Contains("Cannot be picked: a city's or a place's own ground.", picker.Said);
            Assert.StartsWith("No square is picked yet.\nYour click: ", picker.Said, StringComparison.Ordinal);
            var land = squares.FitSquares(squares.MainLand).First(s => MapSquares.Within(ulm.X, ulm.Y, s.Column, s.Row, 9) && !MapSquares.Within(ulm.X, ulm.Y, s.Column, s.Row, 7) && s.Column > ulm.X);
            Click(land.Column, land.Row);
            Assert.Equal([land], picked);
            Assert.Equal(land, view.Picked);
            Assert.StartsWith("Picked: ", picker.Said, StringComparison.Ordinal);
            Assert.Contains(" of ", picker.Said);
            // the picked square stays named, whatever the pointer passes and whatever click is refused after it
            var named = picker.Said;
            Assert.DoesNotContain("\n", named);
            window.MouseMove(At(land.Column + 2, land.Row));
            Assert.StartsWith(named + "\nUnder the pointer: ", picker.Said, StringComparison.Ordinal);
            Click(ulm.X, ulm.Y);
            Assert.StartsWith(named + "\nYour click: ", picker.Said, StringComparison.Ordinal);
            Assert.EndsWith("The place picked before stays.", picker.Said, StringComparison.Ordinal);
            Assert.Equal(land, view.Picked);
            Click(land.Column, land.Row);
            Assert.Equal(named, picker.Said);
            picked.RemoveAt(1);
            picker.SetWithin(2);
            shots.Save(window, "map-picker-near");

            // with the keys alone: a square east and a row south, Enter; the whole map; back to the spot
            view.Focus();
            window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
            window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
            Assert.Equal((land.Column + 1, land.Row + 1), view.Looked);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.Equal((land.Column + 1, land.Row + 1), picked[^1]);
            window.KeyPressQwerty(PhysicalKey.Digit0, RawInputModifiers.None);
            Assert.True(view.Zoom < 0.2);
            window.KeyPressQwerty(PhysicalKey.Home, RawInputModifiers.None);
            Assert.True(view.Zoom > 0.8);
            Assert.True(Point.Distance(view.PointOf(land.Column + 1, land.Row + 1), new Point(view.Bounds.Width / 2, view.Bounds.Height / 2)) < 5);

            // far steps with Shift bring the map along
            for (var i = 0; i < 6; i++)
            {
                window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.Shift);
            }
            Assert.InRange(view.PointOf(view.Looked!.Value.Column, view.Looked.Value.Row).X, 0, view.Bounds.Width);
            window.Close();
        }, CancellationToken.None);
    }

    /// <summary>The words of a square: its ground, how far and which way from the nearest city.</summary>
    [Fact]
    public void ASquareIsSaidInWords()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        var squares = SpotWords.Squares(game);
        var ulm = game.World.CreateLocations()[64];
        Assert.EndsWith($"east of {ulm.Name}", SpotWords.Of(squares, game, ulm.X + 6, ulm.Y), StringComparison.Ordinal);
        Assert.EndsWith($"north of {ulm.Name}", SpotWords.Of(squares, game, ulm.X, ulm.Y - 24), StringComparison.Ordinal);
        Assert.Same(squares, SpotWords.Squares(game));
    }
}
