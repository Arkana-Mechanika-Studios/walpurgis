using Darklands.Content.Formats.Text.Strings;
using Darklands.Core.Characters;

namespace Darklands.Content;

/// <summary>
/// A party member's name as it is shown: the one rule every place that draws a member's name goes through (the screens through
/// <c>GameUi.MemberName</c>, the card texts through <c>CardContext.MemberNameShown</c>). The record's name is never changed: the rules
/// and the saved games keep the record's bytes, only what is drawn differs.
/// <list type="bullet">
/// <item>No translation pack: the record's name, as always.</item>
/// <item>A Quickstart member (Gretchen, Gunther, Hans, Ebhard) whose record still holds the English name the EXE gives it
/// (DS:0E50 .. DS:0EA2): the pack's words for that name's key (<c>exe:DS:0E50</c> ...), the full name and the short name each by its own
/// key. A name the player typed is never translated, even one equal to a Quickstart name, when the game knows it was typed
/// (<see cref="Character.TypedName"/>); a game that does not know (one saved without a pack, or by the 1992 game) shows such a name
/// translated.</item>
/// </list>
/// </summary>
// Not in the original: the 1.3 translations (GitHub issue 20: the Quickstart names the translator's template offers were never read).
public static class MemberNames
{
    /// <summary>
    /// The key of the Quickstart name <paramref name="stored"/> is (<c>exe:DS:0E50</c> ...; the short names' own keys with
    /// <paramref name="shortName"/>), or null when it is none of the four English names.
    /// </summary>
    public static string? QuickstartKey(string stored, bool shortName, WorldData world)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(world);
        var names = world.QuickstartNames;
        for (var m = 0; m < names.Count; m++)
        {
            if ((shortName ? names[m].ShortName : names[m].Name) == stored)
            {
                // the table holds each member's full name, then the short one (OriginalWords.QuickstartNames)
                return world.Words.Key(OriginalWords.QuickstartNames, 2 * m + (shortName ? 1 : 0));
            }
        }
        return null;
    }

    /// <summary>
    /// The name the player typed (<see cref="Character.TypedName"/>, <see cref="Character.TypedShortName"/>) while the record still
    /// holds it or its stand-in, else null: a name changed since (by a card, or by the 1992 game in the saved game) is the record's.
    /// </summary>
    public static string? Typed(Character member, bool shortName)
    {
        ArgumentNullException.ThrowIfNull(member);
        var typed = shortName ? member.TypedShortName : member.TypedName;
        var stored = shortName ? member.ShortName : member.Name;
        return typed is not null && TypedNames.StillTyped(typed, stored, shortName) ? typed : null;
    }

    /// <summary>
    /// The member's name (<paramref name="shortName"/>: the short one) as shown. <paramref name="translate"/> gives a pack's words for
    /// a key (null words: the pack has none, the record's name stays); a null <paramref name="translate"/> means no pack: the record's
    /// name, as always. A typed name is shown as typed when <paramref name="canDraw"/> says the fonts can draw it (null: they can),
    /// else as its stand-in, the record's name.
    /// </summary>
    public static string Shown(Character member, bool shortName, WorldData world, Func<string, string?>? translate, Func<string, bool>? canDraw = null)
    {
        ArgumentNullException.ThrowIfNull(member);
        var stored = shortName ? member.ShortName : member.Name;
        if (translate is null || stored.Length == 0)
        {
            return stored;
        }
        if (Typed(member, shortName) is { } typed)
        {
            // the player's own name: never translated, even one equal to a Quickstart name
            return canDraw is null || canDraw(typed) ? typed : stored;
        }
        return QuickstartKey(stored, shortName, world) is { } key && translate(key) is { } words ? words : stored;
    }
}
