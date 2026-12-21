using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Characters;

namespace Darklands.Persistence;

/// <summary>
/// The names the player typed (<see cref="Character.TypedName"/>, <see cref="Character.TypedShortName"/>: kept only while the game's
/// typed names are on with a translation pack, GameUi.TypedNames) in the companion file beside a save (<c>DKSAVEn.MODS.JSON</c>), as its
/// <c>names</c> array (docs/SAVES.md):
/// <code>
/// "names": [ { "savedAs": "Ivan Petrov", "shortSavedAs": "Vanya", "name": "Иван Петров", "short": "Ваня" } ]
/// </code>
/// One entry for each character whose record holds a typed name (a party member or one of the roster's): <c>savedAs</c> and
/// <c>shortSavedAs</c> are the names its record in the .SAV holds (the stand-ins, TypedNames.StandIn), <c>name</c> and <c>short</c> the
/// names as typed (either left out when that name was not typed). The .SAV is not changed: it holds the stand-ins, so the 1992 game and an
/// older Walpurgis load it and show the Latin names.
/// <para>
/// On load each entry goes to the characters whose record still holds both its <c>savedAs</c> and <c>shortSavedAs</c>, and each typed
/// name only while the record still holds it or its stand-in: a character renamed since (the save written again by the 1992 game, which
/// also makes the companion file's SHA-256 another's, ModdedSaves) keeps the record's names. Two characters typed with different names of
/// the same stand-ins (rare: е and э are both "e") cannot be told apart: both get the first entry's.
/// </para>
/// </summary>
/// <remarks>New code (no original): the 1992 game holds only its own bytes. GitHub issue 20; design note DESIGN-unicode-names-2026-12-21.</remarks>
public static class TypedNameSaves
{
    /// <summary>The characters of a game that a save writes: the party's members, the roster's entries and the file's own copies of them.</summary>
    private static IEnumerable<Character> CharactersOf(GameState state)
    {
        var seen = new HashSet<Character>(ReferenceEqualityComparer.Instance);
        var all = state.Party.Slots.Concat(state.Roster.Characters)
            .Concat(Enumerable.Range(0, state.Roster.Characters.Count).Select(state.Roster.StoredRecord));
        foreach (var c in all)
        {
            if (seen.Add(c))
            {
                yield return c;
            }
        }
    }

    /// <summary>Whether a character of the game holds a typed name (the companion file then keeps it).</summary>
    public static bool Has(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CharactersOf(state).Any(c => TypedOf(c) is not (null, null));
    }

    // the typed names a character's record still holds (each null when not typed, or renamed since)
    private static (string? Name, string? Short) TypedOf(Character c) =>
        (c.TypedName is { } name && TypedNames.StillTyped(name, c.Name, shortName: false) ? name : null,
         c.TypedShortName is { } shortName && TypedNames.StillTyped(shortName, c.ShortName, shortName: true) ? shortName : null);

    /// <summary>The <c>names</c> array of a game (empty when no character holds a typed name).</summary>
    public static JsonArray ToJson(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var entries = new JsonArray();
        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in CharactersOf(state))
        {
            var (name, shortName) = TypedOf(c);
            if (name is null && shortName is null)
            {
                continue;
            }
            var entry = new JsonObject { ["savedAs"] = c.Name, ["shortSavedAs"] = c.ShortName };
            if (name is not null)
            {
                entry["name"] = name;
            }
            if (shortName is not null)
            {
                entry["short"] = shortName;
            }
            // a member and the file's copy of its record hold the same names: one entry
            if (written.Add(entry.ToJsonString()))
            {
                entries.Add(entry);
            }
        }
        return entries;
    }

    /// <summary>Gives the game's characters the typed names of a <c>names</c> array (see the class); an entry that cannot be read is left out.</summary>
    public static void Restore(JsonNode? names, GameState state, List<string>? notes = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (names is not JsonArray entries)
        {
            return;
        }
        var characters = CharactersOf(state).ToList();
        foreach (var node in entries)
        {
            if (node is not JsonObject entry || Text(entry, "savedAs") is not { } savedAs || Text(entry, "shortSavedAs") is not { } shortSavedAs)
            {
                notes?.Add("the companion file's typed names: an entry without its saved names is left out");
                continue;
            }
            var (name, shortName) = (Text(entry, "name"), Text(entry, "short"));
            foreach (var c in characters.Where(c => c.Name == savedAs && c.ShortName == shortSavedAs && c.TypedName is null && c.TypedShortName is null))
            {
                c.TypedName = name is not null && TypedNames.StillTyped(name, c.Name, shortName: false) ? name : null;
                c.TypedShortName = shortName is not null && TypedNames.StillTyped(shortName, c.ShortName, shortName: true) ? shortName : null;
            }
        }
    }

    private static string? Text(JsonObject entry, string key) =>
        entry[key] is JsonValue value && value.GetValueKind() == JsonValueKind.String ? (string?)value : null;
}
