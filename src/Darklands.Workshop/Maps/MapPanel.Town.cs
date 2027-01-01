using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The part of the panel that says what a town has: its size, who rules it, its fair, and a tick for each building and each shop, with how
/// good the shop is. Each tells in its tip what the player gets from it. What every town of the game has is ticked and stays so.
/// </summary>
internal sealed partial class MapPanel
{
    // the width of the words before a building's name or a shop's goodness, so that these stand one under the other
    private const double TickWidth = 136;

    private TownLook LookOf(OwnSpot town) => TownLook.Of(town.Json, city => CityFile.Read(_project.Game.World, city, null));

    private StackPanel WhatItHas(OwnSpot town)
    {
        var look = LookOf(town);
        var part = new StackPanel { Spacing = 10 };
        var sizes = Enumerable.Range(ModMapReader.SmallestCity, ModMapReader.LargestSize - ModMapReader.SmallestCity + 1).ToList();
        part.Children.Add(Field("How large it is", Named("How large it is", Choice([.. sizes.Select(MapWords.Size)], sizes.IndexOf(look.Size),
            at => Set(town, "size", JsonValue.Create(sizes[at]), "Size"),
            "In a larger town tolls, lodging and prices are higher, work and errands pay better, the ways are longer, and the shops have more. In a small town the physician or the alchemist may be missing, in a town the alchemist."))));
        part.Children.Add(Ruler(town, look));
        part.Children.Add(Field("Its fair", Named("Its fair", Choice(["no fair", .. Enumerable.Range(1, 12).Select(EventWords.Month).Select(m => "in " + m)], look.Fair,
            month => Set(town, "fair", JsonValue.Create(month), "Fair"),
            "For that month of every year a fair fills the market, with more merchants and goods than on other days."))));
        part.Children.Add(Buildings(town, look));
        part.Children.Add(Shops(town, look));
        part.Children.Add(TakeOver(town));
        return part;
    }

    private static T Named<T>(string name, T control) where T : Control
    {
        AutomationProperties.SetName(control, name);
        return control;
    }

    // ---- who rules it ----

    private Control Ruler(OwnSpot town, TownLook look)
    {
        var hands = town.Json["changesHands"]?.ToString() == "true";
        var rules = TownSet.RuleWords.Select(r => r.Rule).ToList();
        var rows = new StackPanel { Spacing = 4 };
        var choice = Named("Who rules it", Choice([.. rules.Select(MapWords.Rule)], rules.IndexOf(look.Rule),
            at => Set(town, "rule", JsonValue.Create(TownSet.RuleWords[at].Word), "Who rules it:"),
            "How the game's texts speak of the town and its lord. For a council or a bailiff they have titles of their own."));
        // (a town that may change hands calls its lords by their names: the two below)
        choice.IsEnabled &= !hands;
        rows.Children.Add(choice);
        if (look.Rule == TownRule.Named)
        {
            rows.Children.Add(NameOf(town, "leader", "What the texts call its lord"));
        }
        if (hands)
        {
            rows.Children.Add(NameOf(town, "ruler", "And the other lord, once he has it"));
        }
        var tick = new CheckBox { Content = Words("Another lord may take it in a story", 13), IsChecked = hands, IsEnabled = CanChange };
        tick.IsCheckedChanged += (_, _) =>
        {
            var on = tick.IsChecked == true;
            var former = on ? null : page.RuleBefore(town);
            if (on)
            {
                page.KeepRule(town);
            }
            Edit(town, m => MapEdits.ChangesHands(m, town.Number, on, former));
        };
        AutomationProperties.SetName(tick, "Another lord may take it in a story");
        rows.Children.Add(Tips.Set(tick, "The cards of your stories may then give the town to another lord for a time. The texts call both by the names you give."));
        return Field("Who rules it", rows);
    }

    private StackPanel NameOf(OwnSpot town, string word, string label) => Field(label, NameBox(town, word));

    // the name the texts write for a building or a lord, empty for the game's plain word
    private TextBox NameBox(OwnSpot town, string word)
    {
        var plain = CityNames.All.First(n => n.Word == word).Plain;
        var what = MapWords.Building(word);
        var box = Box($"Name of the {what}", CardPhrases.Str((town.Json["names"] as JsonObject)?[word]) ?? "", plain,
            text => Edit(town, m => MapEdits.Building(m, town.Number, word, text)), $"A name of its own for the {what}. Empty: the texts say \"{plain}\".");
        box.MaxLength = ModMapBuilder.MostLongName;
        return box;
    }

    // ---- buildings ----

    private StackPanel Buildings(OwnSpot town, TownLook look)
    {
        var rows = new StackPanel { Spacing = 2, Children = { Title("Buildings"),
            Words("Every town has a marketplace, a main square, a church and an inn. Tick what else it has, and give any of them a name if you like.", 12.5, WorkshopTheme.Muted) } };
        foreach (var word in TownSet.Everywhere)
        {
            rows.Children.Add(Row(Tick(MapWords.Building(word), true, null, MapWords.WhatFor(word) + " Every town of the game has one."), NameBox(town, word)));
        }
        foreach (var (word, building) in TownSet.BuildingWords)
        {
            var has = look.Buildings.HasFlag(building);
            // what it cannot do without stays ticked, and says why
            var needed = has && TownSet.WhyNot(look.Buildings & ~building) is not null;
            rows.Children.Add(Row(Tick(MapWords.Building(word), has, needed ? null : on => Edit(town, m => MapEdits.Buildings(m, town.Number, look.Buildings, building, on)),
                MapWords.WhatFor(word) + (needed ? " " + MapWords.Needed(building) : "")), has ? NameBox(town, word) : null));
        }
        var ships = MapEdits.ShipsFrom(map, town) > 0;
        var harbour = Words(ships ? "by its ships, below" : "comes with ships, below", 12.5, WorkshopTheme.Muted);
        harbour.VerticalAlignment = VerticalAlignment.Center;
        rows.Children.Add(Row(Tick("harbour", ships, null, "The docks, where the party takes ship. A town has them while ships sail from it: choose them under Ships."), harbour));
        return rows;
    }

    // a tick with its words, and something beside it
    private static Grid Row(CheckBox tick, Control? beside)
    {
        var row = new Grid { ColumnDefinitions = [new(TickWidth, GridUnitType.Pixel), new(1, GridUnitType.Star)], MinHeight = 30 };
        row.Children.Add(tick);
        if (beside is not null)
        {
            Grid.SetColumn(beside, 1);
            row.Children.Add(beside);
        }
        return row;
    }

    // a tick; without anything to do it stays as it is
    private CheckBox Tick(string words, bool on, Action<bool>? set, string tip)
    {
        var tick = new CheckBox { Content = Words(words, 13), IsChecked = on, IsEnabled = CanChange && set is not null, MinHeight = 0, Padding = new Thickness(6, 2, 0, 2) };
        AutomationProperties.SetName(tick, words);
        if (set is not null)
        {
            tick.IsCheckedChanged += (_, _) => set(tick.IsChecked == true);
        }
        ToolTip.SetShowOnDisabled(tick, true);
        return Tips.Set(tick, tip);
    }

    // ---- shops ----

    private StackPanel Shops(OwnSpot town, TownLook look)
    {
        var rows = new StackPanel { Spacing = 2, Children = { Title("Shops"),
            Words("Tick those it has, and choose how good each is: a better shop has better goods, and asks more for them. The last three are in every town.", 12.5, WorkshopTheme.Muted) } };
        void Put(CityShop shop, int quality) => Edit(town, m => MapEdits.Shop(m, town.Number, look.Shops, shop, quality));
        foreach (var (word, shop, always) in TownSet.ShopWords)
        {
            var quality = look.Shops.GetValueOrDefault(shop);
            rows.Children.Add(Row(Tick(MapWords.Shop(word), quality > 0, always ? null : on => Put(shop, on ? TownSet.UsualQuality : 0),
                MapWords.WhatFor(word) + (always ? " Every town of the game has one: you choose how good it is." : "")), quality > 0 ? HowGood(word, quality, q => Put(shop, q)) : null));
        }
        rows.Children.Add(Words("The game leads the party to no gunsmith and no jeweller, so there is nothing to choose for them.", 12.5, WorkshopTheme.Helper));
        return rows;
    }

    // how good a shop is, in a word, and beside it the exact number for those who want it
    private DockPanel HowGood(string word, int quality, Action<int> put)
    {
        var name = $"How good the {MapWords.Shop(word)} is";
        var number = new TextBox { Text = N(quality), Width = 42, Padding = new Thickness(6, 3), FontSize = 13, IsEnabled = CanChange, MaxLength = 2, Margin = new Thickness(6, 0, 0, 0) };
        AutomationProperties.SetName(number, name + ", as a number");
        MapsPage.OnKept(number, () => N(quality), text =>
        {
            if (int.TryParse(text, out var q) && q is >= TownSet.WorstShop and <= TownSet.BestShop)
            {
                put(q);
            }
            else
            {
                number.Text = N(quality);
            }
        });
        Tips.Set(number, $"The exact number, from {TownSet.WorstShop} to {TownSet.BestShop}; the game's own shops are between 13 and 53. Press Enter to keep it.");
        var words = Named(name, Choice([.. MapWords.Qualities.Select(q => q.Words)], MapWords.QualityOf(quality), at => put(MapWords.Qualities[at].Quality),
            "Better goods, for more money, or worse ones for less."));
        (words.MinWidth, words.HorizontalAlignment) = (0, HorizontalAlignment.Stretch);
        DockPanel.SetDock(number, Dock.Right);
        return new DockPanel { Children = { number, words } };
    }

    // ---- as in a town of the game ----

    private Control TakeOver(OwnSpot town)
    {
        var like = CardPhrases.Int(town.Json["like"]);
        void Over(int home)
        {
            // (who ruled it before another lord could take it is what that town says now)
            page.ForgetRule(town);
            Edit(town, m => MapEdits.TakeOver(m, town.Number, home, page.HomeName(home)));
        }
        var pick = Named("Take over from a town of the game", new SearchPick([.. HomeTowns.Of(_project).Select(c => new HelpOption(N(c.Number), HomeTowns.Words(_project, c.Number, c.Name)))],
            "", "Take over from a town of the game…", value => Over(I(value)), optional: true) { IsEnabled = CanChange });
        Tips.Set(pick, "Sets all of the above as it is in a town of the game, without its names. You can change it afterwards. Type part of a name, or \"harbour\" or \"no bowyer\", to find one.");
        var part = new StackPanel { Spacing = 4, Children = { pick } };
        if (like is int city and >= 0 and < Location.CityCount)
        {
            part.Children.Add(Words($"Taken over from {page.HomeName(city)}"
                + (new[] { "size", "rule", "fair", "buildings", "shops" }.Any(town.Json.ContainsKey) ? ", and changed since." : "."), 12.5, WorkshopTheme.Muted));
        }
        return part;
    }
}
