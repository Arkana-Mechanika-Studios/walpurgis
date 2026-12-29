namespace Darklands.Core.Events;

/// <summary>A word of an event's record that can hold the number of a place.</summary>
public enum EventPlaceWord
{
    /// <summary><see cref="TimedEvent.Location"/>.</summary>
    Location,

    /// <summary><see cref="TimedEvent.Value"/>.</summary>
    Value,

    /// <summary><see cref="TimedEvent.Data1"/>.</summary>
    Data1,

    /// <summary><see cref="TimedEvent.Data2"/>.</summary>
    Data2,
}

/// <summary>
/// Where an event holds the numbers of places. A saved game on a mod's map names them by the author's words, as the next version of the mod
/// may have them under other numbers; a word missed here would open the wrong site then. A test holds the table against every place in the
/// code that makes an event.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class EventPlaces
{
    /// <summary>The tag of the errands of merchants, bankers and churchmen.</summary>
    private const int Errands = 10;

    /// <summary>The words of <paramref name="e"/> that name a place now. A −1 (nowhere, any place) names none.</summary>
    public static IEnumerable<EventPlaceWord> Of(TimedEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        // the sabbat's quest and its facts are made at place 0, which says nothing: their site is another word
        if (e.Location >= 0 && !(e.Location == 0 && e.Tag == Rules.Quests.Sabbat))
        {
            yield return EventPlaceWord.Location;
        }
        // who gave the task; the city nearest to the dragon; the city of the unrest
        if (e.Kind == EventKinds.Quest && e.Tag is Rules.Quests.Dragon or Rules.Quests.RobberKnights or Errands or Rules.Quests.Politics && e.Value >= 0)
        {
            yield return EventPlaceWord.Value;
        }
        // the sabbat planned (4) and the one under way (5)
        if (e is { Kind: EventKinds.LocationFact, Tag: Rules.Quests.Sabbat, Type: 4 or 5, Data1: >= 0 })
        {
            yield return EventPlaceWord.Data1;
        }
        // where the task led that is done; 0 for one that ran out
        if (e is { Kind: EventKinds.ResolvedQuest, Data2: > 0 })
        {
            yield return EventPlaceWord.Data2;
        }
    }

    /// <summary>The number in that word.</summary>
    public static int Read(TimedEvent e, EventPlaceWord word)
    {
        ArgumentNullException.ThrowIfNull(e);
        return word switch
        {
            EventPlaceWord.Location => e.Location,
            EventPlaceWord.Value => e.Value,
            EventPlaceWord.Data1 => e.Data1,
            _ => e.Data2,
        };
    }

    /// <summary>Puts another number there.</summary>
    public static void Write(TimedEvent e, EventPlaceWord word, int place)
    {
        ArgumentNullException.ThrowIfNull(e);
        switch (word)
        {
            case EventPlaceWord.Location:
                e.Location = place;
                break;
            case EventPlaceWord.Value:
                e.Value = place;
                break;
            case EventPlaceWord.Data1:
                e.Data1 = place;
                break;
            default:
                e.Data2 = place;
                break;
        }
    }
}
