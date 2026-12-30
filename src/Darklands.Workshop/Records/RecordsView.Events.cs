using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The mod's events on a date on the "On the road, at gates" page (docs/MODS.md "Events on a date"): each in words with its Try. The card
/// editor makes and changes them (Card settings › Where the player finds it › + On a date).
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>The words of an empty list of dates: how to make one, in the Workshop.</summary>
    internal const string NoEventsWords = "No card of the mod starts by itself. To make one come on a day of the year, around Easter, some days after a quest is started or when its deadline passes, "
        + "open the card (Story › Cards), then Card settings › Where the player finds it › + On a date.";

    // the events, one block each, or a line saying how to add one
    private Control EventsPanel(RecordsProject project)
    {
        const string Title = "On a date";
        var (events, notes) = project.Events();
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(events.Count == 0 && notes.Count == 0 ? Words(NoEventsWords, 12, WorkshopTheme.Muted)
            : Words("A card here starts by itself once its time has come: as the party comes to a place's menu, on the travel map, or during a stay at an inn, which ends that day.", 11.5, WorkshopTheme.Muted));
        // the names the sentences use are asked for only when there is an event to say
        var names = events.Count == 0 ? PhraseNames.None : project.PhraseNames();
        foreach (var entry in events)
        {
            var block = new StackPanel { Spacing = 3, Children = { Words(EventLine(project, entry, names), 12.5) } };
            var play = WorkshopTheme.Outline(new TextBlock { Text = entry.Trigger is EventTrigger.OnDay ? "Try it, on its day" : "Try it" });
            play.Click += (_, _) => TryEvent(entry);
            block.Children.Add(Row(play));
            if (entry.If is not null)
            {
                block.Children.Add(Words(ConditionTryNote, 11.5, WorkshopTheme.Helper));
            }
            body.Children.Add(block);
        }
        foreach (var note in notes)
        {
            body.Children.Add(Words(PlainNotes.Of(note), 11.5, WorkshopTheme.Bad));
        }
        body.Children.Add(AddWayButton("Start a card on a date…", "Makes one of the mod's cards start by itself on a day you choose."));
        return Panel(Title, body);
    }

    /// <summary>One event in words: <c>card 366: on 24 June, in a city, with an if</c>.</summary>
    internal static string EventLine(RecordsProject project, EventEntry entry, PhraseNames names)
    {
        var written = StoryWays.AllEvents(project.Story).Select(e => e.Event).FirstOrDefault(e => CardPhrases.Str(e["id"]) == entry.Id) ?? [];
        string? Name(IReadOnlyList<HelpOption> of, string id) => of.FirstOrDefault(o => o.Value == id)?.Words;
        var when = EventWords.When(written, id => names.Quests.FirstOrDefault(q => q.Id == id)?.Title, id => Name(names.Saints, id));
        return $"card {entry.Card}: {when}{EventWords.Where(written)}{(entry.If is null ? "" : ", with an if")}";
    }

    /// <summary>Saves the mod, checks it, and starts the game on the day of <paramref name="entry"/>, its card due (the tests and Try).</summary>
    internal string TryEvent(EventEntry entry) =>
        Project is not { } project ? "" : Try(() => RecordsTry.QuestOf(
            RecordsTry.EventIn(project, entry, project.StartForEvent(entry.Id, TryStart.AtHome(_exampleCity), _exampleCity)), entry));
}
