using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Cards;
using Darklands.Content.Records;
using Darklands.Core.Rules;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Story part's "City states" (docs/MODS.md "City states"): the states a city or village may be in while the mod's story runs, as a
/// siege or a fair. Each has a form: what the game's own cards show of it, the card on arriving, the prices, the closed shops, and
/// the menus, each drawn as the game draws it: a click on a line leaves it out, a picture dropped on it goes behind it
/// (RecordsView.CityMenus.cs). The card editor's effects begin and end a state.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    // the state whose form is open (null: the first; "": none)
    private string? _openCityState;

    /// <summary>The states offered ready-made: the name and what the game's own cards show of each.</summary>
    private static readonly IReadOnlyList<(string Title, string Condition)> ReadyStates =
        [("Under siege", "siege"), ("Preparing for war", "precautions"), ("A fair", "fair"), ("Guards on the alert", "alert")];

    /// <summary>What each condition does, in the words of its tick's tip.</summary>
    private static readonly IReadOnlyDictionary<string, string> ConditionTips = new Dictionary<string, string>
    {
        ["precautions"] = "The city's own cards see a city that prepares for war, as they do when the game brings one about.",
        ["siege"] = "The city's own cards see a besieged city, as they do when the game brings one about.",
        ["alert"] = "The guards and the watch behave as after trouble in the city.",
        ["ban"] = "The guards behave as if the party were wanted here.",
        ["otherLord"] = "The game's own cards name the city's other lord, as after a rising. A name of his own goes into mod.json (\"lord\").",
        ["fair"] = "The city square and the marketplace show their fair by day. A village shows none.",
    };

    /// <summary>Shows the mod's city states in place of a record (the sidebar's City states, and the tests).</summary>
    internal void ShowCityStates()
    {
        if (Project is not { } project)
        {
            return;
        }
        OpenBoxes.HandIn(this);
        StateShown = true;
        _redraw = ShowCityStates;
        _listColumn.IsVisible = false;
        var why = new TextBlock { FontSize = 12.5, Foreground = B(WorkshopTheme.Bad), TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var page = new StackPanel { Spacing = 4 };
        page.Children.Add(new TextBlock { Text = ShellPart.CitiesTitle, FontSize = 24, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        page.Children.Add(ShellUi.Explained("What is different in a city or village for a time: a siege, a fair, a plague of your own.",
            "Describe the state here. Then let a card begin it: in the card editor, “Add an effect” › “A state begins”, where you choose the places and for how many days. "
            + "A new place of your mod can have a state too: its card on arriving and its prices then count there, and the menus where your own cards lead to one of the game's. "
            + "When it ends, or when the mod is taken out, the city is as it was."));
        page.Children.Add(FormLine(Words("The format, in the reference:", 12, WorkshopTheme.Muted), ReferenceLink("City states", WorkshopLinks.CityStatesReference)));
        page.Children.Add(NewCityStateLine(project, why));
        page.Children.Add(why);
        var states = StoryWays.CityStates(project.Story);
        if (states.Count == 0)
        {
            page.Children.Add(None("The mod has no city state yet. Choose one of the ready ones above, or type a name of your own."));
        }
        var open = _openCityState ?? states.FirstOrDefault()?.Id;
        foreach (var state in states)
        {
            page.Children.Add(Rule());
            page.Children.Add(CityStateForm(project, state, state.Id == open, why));
        }
        Detail = page;
    }

    /// <summary>Opens the form of city state <paramref name="id"/>, the others folded (a click on its heading, and the tests).</summary>
    internal void OpenCityState(string id)
    {
        _openCityState = id;
        ShowCityStates();
    }

    // "Make a state: [Under siege] [A fair] … or [name] [Make it]"
    private WrapPanel NewCityStateLine(RecordsProject project, TextBlock why)
    {
        void Make(string title, string? condition)
        {
            var id = StoryWays.CityStateId(project.Story, title, project.UsedBefore(UsedIds.CityStates));
            var refused = project.EditStory(s =>
            {
                var made = StoryWays.NewCityState(s, title, project.UsedBefore(UsedIds.CityStates));
                return made.Story is { } story && condition is not null
                    ? StoryWays.SetCityStateWord(story, id, "conditions", condition, true) with { Label = made.Label } : made;
            });
            if (refused is null)
            {
                _openCityState = id;
            }
            Change(refused, why);
        }
        var parts = new List<Control> { FormWords("Make a state:") };
        foreach (var (title, condition) in ReadyStates)
        {
            var ready = WorkshopTheme.Outline(new TextBlock { Text = title, FontSize = 13 });
            ready.Click += (_, _) => Make(title, condition);
            parts.Add(Tips.Set(ready, $"Makes the state “{title}”. {ConditionTips[condition]} You can change it all afterwards."));
        }
        parts.Add(FormWords("or your own:"));
        var name = new TextBox { Width = 110, Watermark = "Plague", Padding = new Thickness(6, 3) };
        ToolTip.SetTip(name, "The state's name, for you: the player never sees it.");
        var make = WorkshopTheme.Outline(new TextBlock { Text = "Make it", FontSize = 13 });
        make.Click += (_, _) => Make(name.Text ?? "", null);
        parts.Add(name);
        parts.Add(Tips.Set(make, "Makes a state of that name, which changes nothing yet."));
        return FormLine([.. parts]);
    }

    /// <summary>The state's heading (a click opens or folds it) and, when it is open, its form.</summary>
    private StackPanel CityStateForm(RecordsProject project, CityStateName state, bool open, TextBlock why)
    {
        var json = StoryWays.CityState(project.Story, state.Id) ?? [];
        var form = new StackPanel { Spacing = 4 };
        var heading = WorkshopTheme.Ghost(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                WorkshopIcons.Make(open ? "chevron-down" : "chevron-right", 13),
                new TextBlock { Text = state.Title, FontSize = 16, FontWeight = FontWeight.SemiBold },
                Code(state.Id),
            },
        });
        Tips.Set(heading, open ? "Folds this state's form." : "Opens this state's form.");
        heading.Click += (_, _) => OpenCityState(open ? "" : state.Id);
        form.Children.Add(heading);
        if (!open)
        {
            return form;
        }
        void Edit(Func<JsonObject, StoryEdit> edit) => Change(project.EditStory(edit), why);

        var title = new TextBox { Text = state.Title, Width = 260, Padding = new Thickness(6, 3), HorizontalAlignment = HorizontalAlignment.Left };
        ToolTip.SetTip(title, "The state's name, for you: the player never sees it. Press Enter to keep it.");
        OnKept(title, () => state.Title, text => Edit(s => StoryWays.SetCityState(s, state.Id, "title", text.Length == 0 ? null : text)));
        form.Children.Add(FormRow("Name", title));

        // what the game's own cards show of it
        var conditions = StoryWays.WordsOf(json, "conditions");
        form.Children.Add(FormRow("The city is",
            TickLine([.. CityStateEntry.ConditionWords.Select(c => Tick(c.Words, conditions.Contains(c.Word),
                on => Edit(s => StoryWays.SetCityStateWord(s, state.Id, "conditions", c.Word, on)), ConditionTips[c.Word]))]),
            Words("The game's own cards then show what they know of it. Tick none for a state of your own.", 12.5, WorkshopTheme.Helper)));

        // the card's saved games follow it before the city, in the same step
        form.Children.Add(ArrivalRow(project, json, card => Change(project.EditStory(s => StoryWays.SetCityState(s, state.Id, "arrival", card), card), why)));
        form.Children.Add(PricesRow(state.Id, json, Edit));

        var closed = StoryWays.WordsOf(json, "closedShops");
        form.Children.Add(FormRow("Closed shops",
            TickLine([.. ShopKinds.Closable.Select(shop => Tick(shop.Replace('-', ' '), closed.Contains(shop),
                on => Edit(s => StoryWays.SetCityStateWord(s, state.Id, "closedShops", shop, on)),
                $"The {shop.Replace('-', ' ')} is closed while the state lasts: its line on a menu is grey."))])));
        form.Children.Add(Rule());
        form.Children.Add(CityMenusRow(project, state.Id, json, Edit, why));
        form.Children.Add(Rule());
        form.Children.Add(CalendarRow(project, state, json, Edit, why));
        form.Children.Add(StateUsesRow(project, state, Edit, why));
        return form;
    }

    // boxes to tick on a line, far enough apart that each box plainly goes with the words after it
    private static WrapPanel TickLine(params Control[] ticks)
    {
        var line = FormLine(ticks);
        foreach (var tick in ticks)
        {
            tick.Margin = new Thickness(0, 0, 22, 2);
        }
        return line;
    }

    // "On arriving: [the city's own card ▾]"
    private static Grid ArrivalRow(RecordsProject project, JsonObject json, Action<int?> choose)
    {
        var cards = project.ModCardList.Where(c => c.Number >= CardWords.FirstNewCard).ToList();
        List<(string Key, string Words)> choices = [("", "what the game shows"), .. cards.Select(c => (Num(c.Number), $"{c.Display(40)} (card {Num(c.Number)})"))];
        return FormRow("On arriving",
            FormChoice(choices, CardPhrases.Int(json["arrival"]) is { } card ? Num(card) : "",
                key => choose(key.Length == 0 ? null : int.Parse(key, System.Globalization.CultureInfo.InvariantCulture)),
                "The card the party sees when it comes to the place from the travel map."),
            Words(cards.Count == 0 ? "A card of the mod can be shown here instead: make one under Story › Cards first."
                : "A card of yours needs a way on into the city: give it a choice that goes to the city gate (card 2 by day, card 3 at night).", 12.5, WorkshopTheme.Helper));
    }

    // "The party pays [150] % and is paid [100] % of the game's prices"
    private static Grid PricesRow(string id, JsonObject json, Action<Func<JsonObject, StoryEdit>> edit)
    {
        var prices = json["prices"] as JsonObject;
        TextBox Percent(string key, int least, int most) =>
            FormNumber(CardPhrases.Int(prices?[key]) ?? 100, (least, most), n => edit(s => StoryWays.SetCityStatePrice(s, id, key, n)));
        return FormRow("Prices",
            FormLine(FormWords("The party pays"), Percent("buy", CityStateEntry.LeastBuy, CityStateEntry.MostBuy), FormWords("% and is paid"),
                Percent("sell", CityStateEntry.LeastSell, CityStateEntry.MostSell), FormWords("% of the game's prices")),
            Words("100 is the game's own price. The shops never pay more than they ask for the same thing.", 12.5, WorkshopTheme.Helper));
    }

    // which cards begin the state, or how to; and the button that takes it out
    private static Grid StateUsesRow(RecordsProject project, CityStateName state, Action<Func<JsonObject, StoryEdit>> edit, TextBlock why)
    {
        var (begin, _) = StoryWays.CityStateUses(project.Story, project.ModCardList, state.Id);
        var byTheCalendar = StoryWays.CityState(project.Story, state.Id)?.ContainsKey("dates") == true;
        string Cards(IReadOnlyList<int> cards) => (cards.Count == 1 ? "card " : "cards ") + string.Join(", ", cards.Select(Num));
        var remove = WorkshopTheme.Outline(new TextBlock { Text = "Take this state out", FontSize = 13 });
        Tips.Set(remove, "Takes the state out of the mod. Refused while something in the mod names it, and it says where. Ctrl+Z brings it back.");
        remove.Click += (_, _) =>
        {
            edit(s => StoryWays.RemoveCityState(s, project.ModCardList, state.Id));
            if (why.IsVisible)
            {
                // refused: the reason is at the top of the page
                why.BringIntoView();
            }
        };
        return FormRow("Begins",
            begin.Count > 0 ? Words($"Begun by {Cards(begin)}{(byTheCalendar ? ", and by the calendar" : "")}.", 12.5)
                : byTheCalendar ? Words("It begins and ends by the calendar. A card can begin it on other days too: “Add an effect” › “A state begins”.", 12.5)
                : Words("No card begins this state yet. Open a card (Story › Cards), then “Add an effect” › “A state begins”, or let it come by the calendar.", 12.5, WorkshopTheme.Warn),
            FormLine(remove));
    }
}
