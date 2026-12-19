using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

// The shop Try's "Sold in" line (ROUGH-4): the cities whose shops stock the item in this Try's game, as chips that set the Try's city.
internal sealed partial class RecordsView
{
    /// <summary>
    /// The line under a shop Try: "Sold in:" and one chip per city whose shop stocks item <paramref name="code"/> (<see cref="RecordsTry.SoldIn"/>),
    /// then <paramref name="said"/> (why the Try starts where it does) in words. A chip calls <paramref name="choose"/> with the city and the shop
    /// (its number) that sells the item there. No city: the line says so and why, pointing to the field that changes it.
    /// </summary>
    internal static Control SoldInLine(GameData game, int code, bool isNew, IReadOnlyList<(int City, int Shop)> sold, string? said, Action<int, int> choose)
    {
        var line = new StackPanel { Spacing = 4 };
        if (sold.Count == 0)
        {
            line.Children.Add(Words(RecordsTry.NoCityWords(game, code, isNew), 12, WorkshopTheme.Bad));
            return line;
        }
        var chips = new WrapPanel { Orientation = Orientation.Horizontal };
        chips.Children.Add(new TextBlock { Text = "Sold in:", FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        foreach (var (city, at) in sold)
        {
            var name = RecordsTry.CityName(game, city);
            var chip = WorkshopTheme.Outline(new TextBlock { Text = name, FontSize = 12 });
            chip.Padding = new Thickness(9, 3);
            chip.Margin = new Thickness(0, 0, 6, 4);
            ToolTip.SetTip(chip, $"Start the Try in {name}: {RecordsTry.ShopName(at)} sells this item in this game.");
            chip.Click += (_, _) => choose(city, RecordsTry.Shops[at].Shop);
            chips.Children.Add(chip);
        }
        line.Children.Add(chips);
        if (said is not null)
        {
            line.Children.Add(Words(said, 12, WorkshopTheme.Muted));
        }
        return line;
    }
}
