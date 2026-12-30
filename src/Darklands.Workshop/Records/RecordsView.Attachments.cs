using Avalonia.Controls;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's lines on the game's menus (release 1.3 V8, on "State and quests"): each of the mod's attachments with its way
/// in, the cards it is on, the card it leads to, its <c>if</c> and hint; the check's lines about them; and a Try that starts the
/// game on the way in's card in a city, where the line can be seen and chosen.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    // the attachments, one block each, or a line saying how to add one
    private Control AttachmentsPanel((IReadOnlyList<AttachmentEntry> Attachments, IReadOnlyList<string> Notes) read)
    {
        var body = new StackPanel { Spacing = 10 };
        if (read.Attachments.Count == 0 && read.Notes.Count == 0)
        {
            body.Children.Add(Words(NoLinesWords, 12, WorkshopTheme.Muted));
            body.Children.Add(AddWayButton("Add a line…", "Adds a line to one of the game's menus that leads to one of the mod's cards."));
            return Panel("Lines on the game's menus", body);
        }
        body.Children.Add(Words("Each line comes after the card's own lines, with every other mod's that holds; a long menu is shown in pages. Choosing it moves on to the mod's "
            + "card; \"previous\" leads back, and the game's card runs again from its start.", 11.5, WorkshopTheme.Muted));
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = CityChoice(cities);
        foreach (var entry in read.Attachments)
        {
            var block = new StackPanel { Spacing = 3 };
            block.Children.Add(Words(System.Text.Encoding.ASCII.GetString(entry.Text), 12.5));
            block.Children.Add(Words(AttachmentLine(entry), 11.5, WorkshopTheme.Faint));
            if (entry.If is not null)
            {
                // rough spot S1 of the 1.3 tutorial: the line's condition may ask for a value, a quest or an item this Try does not set
                block.Children.Add(Words(ConditionTryNote, 11.5, WorkshopTheme.Helper));
            }
            // tried in the city chosen below, or at the nearest place that has such a menu (the docks, a castle, a village …)
            if (MenuPlaces.Of(entry.At.Name) is { } place)
            {
                var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
                foreach (var card in entry.At.Cards(entry.When))
                {
                    var night = card == entry.At.NightCard || entry.When == AttachmentTime.Night;
                    var play = WorkshopTheme.Outline(new TextBlock { Text = night ? "Try it, by night" : "Try it, by day" });
                    play.Click += (_, _) => TryLine(entry, place, card, city.City, night);
                    row.Children.Add(play);
                }
                block.Children.Add(row);
            }
            body.Children.Add(block);
        }
        foreach (var note in read.Notes)
        {
            body.Children.Add(Words(PlainNotes.Of(note), 11.5, WorkshopTheme.Bad));
        }
        body.Children.Add(Row(Words("Try in", 12.5), city));
        body.Children.Add(AddWayButton("Add a line…", "Adds one more line to one of the game's menus that leads to one of the mod's cards."));
        return Panel("Lines on the game's menus", body);
    }

    /// <summary>
    /// Said under a line or an encounter with an <c>if</c>: the Try here sets none of the mod's state, so the condition may keep it
    /// hidden; the card editor's Try sets it.
    /// </summary>
    internal const string ConditionTryNote = "It shows only while its condition holds. Try here starts with none of the mod's values, quests or "
        + "items; to try it with them, open its card in Story › Cards: the ▶ of its line or encounter starts with what Try from this page… picks.";

    /// <summary>One attachment in words: <c>on the cityGate by day (card 2), to card 366, with an if, hint "No danger."</c>.</summary>
    internal static string AttachmentLine(AttachmentEntry entry)
    {
        var cards = entry.At.Cards(entry.When).ToList();
        var when = entry.When switch
        {
            AttachmentTime.Day => " by day",
            AttachmentTime.Night => " by night",
            _ => entry.At.Hours is WayHours.Always or WayHours.DayOnly ? "" : " by day and night",
        };
        var condition = entry.If is null ? "" : ", with an if";
        var hint = entry.Hint is { } words ? $", hint \"{words}\"" : "";
        return $"on the {entry.At.Name}{when} (card{(cards.Count > 1 ? "s" : "")} {string.Join(" and ", cards)}), to card {entry.Card}{condition}{hint}";
    }

    // tries a line where it counts: one that counts on a map of the mod only, on that map
    private void TryLine(AttachmentEntry entry, MenuPlace menu, int card, int city, bool night)
    {
        if (Project is { } project)
        {
            _ = Try(() =>
            {
                var there = project.StartFor(project.ConditionOfLine(entry), TryStart.AtHome(city), city, menu);
                return RecordsTry.On(there, project, RecordsTry.WayIn(card, there.Place, night, project.Id));
            });
        }
    }

    /// <summary>Saves the mod, checks it, and starts the game on way-in card <paramref name="card"/> in city <paramref name="city"/> (the tests and Try).</summary>
    internal string TryAttachment(int card, int city, bool night) =>
        Project is { } project ? Try(() => RecordsTry.WayIn(card, city, night, project.Id)) : "";
}
