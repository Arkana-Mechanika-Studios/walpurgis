using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Persistence.Tests;

/// <summary>
/// The names the player typed with a translation pack on (GitHub issue 20) in the companion file's <c>names</c>: the .SAV holds the
/// stand-ins and is the same as without them; the companion file keeps the names as typed and gives them back on load while the
/// records still hold their stand-ins; a record renamed since (the 1992 game saving over the file) keeps its own; no typed name, no file.
/// The names are made up (no game text in the tests' sources).
/// </summary>
public sealed class TypedNameSaveTests
{
    private const string Typed = "Иван Петров";
    private const string TypedShort = "Ваня";

    private static GameState Game()
    {
        var state = new GameState(new MscRandom(99)) { Party = DefaultParty.Create(5, QuickstartTestNames.All), Date = new GameDate(9, 3, 4, 1401) };
        state.Roster.Reset(state.Party);
        for (var i = 0; i < 4; i++)
        {
            state.Locations.Add(new Location { Index = i, Name = "Place" + i, X = 10 * i, Y = 20 });
        }
        state.CurrentLocation = 0;
        return state;
    }

    // the first member renamed as the generator names a character typed with a pack: the stand-ins in the record, the typed names beside
    private static void Rename(Character member, bool typed)
    {
        member.Name = TypedNames.StandIn(Typed, shortName: false);
        member.ShortName = TypedNames.StandIn(TypedShort, shortName: true);
        if (typed)
        {
            member.TypedName = Typed;
            member.TypedShortName = TypedShort;
        }
    }

    [Fact]
    public void TheStandInsAreReadableLatinNamesThatFitTheRecord()
    {
        Assert.Equal("Ivan Petrov", TypedNames.StandIn(Typed, shortName: false));
        Assert.Equal("Vanya", TypedNames.StandIn(TypedShort, shortName: true));
        Assert.Equal("Zhenya Shchukina", TypedNames.StandIn("Женя Щукина", shortName: false));
        // cut to the original name box's lengths: 23 letters, 9 for the short name
        Assert.Equal(23, TypedNames.StandIn("Александра Владимировна Щербакова", shortName: false).Length);
        Assert.Equal("Aleksandr", TypedNames.StandIn("Александра", shortName: true));
        // the game's own letters stay, an accent it lacks goes, anything else is the game's '?'
        Assert.Equal("Jürgen Dvorak", TypedNames.StandIn("Jürgen Dvořák", shortName: false));
        Assert.Equal("Lukasz ?", TypedNames.StandIn("Łukasz 李", shortName: false));
        Assert.True(TypedNames.StillTyped(Typed, "Ivan Petrov", shortName: false));
        Assert.False(TypedNames.StillTyped(Typed, "Ivan", shortName: false));
    }

    [Fact]
    public void TypedNamesGoToTheCompanionFileAndTheSaveIsTheSameAsWithout()
    {
        var path = TempCopies.Create("typed-names");
        var folder = new SaveFolder(path);
        var without = Game();
        Rename(without.Party.Slots[0], typed: false);
        var plain = folder.Save(without, "plain", true, true);
        // the stand-ins alone: no companion file, as before
        Assert.False(File.Exists(Path.Combine(path, ModdedSaves.CompanionOf(plain))));
        var plainBytes = File.ReadAllBytes(Path.Combine(path, plain.ToUpperInvariant()));

        var with = Game();
        Rename(with.Party.Slots[0], typed: true);
        File.Delete(Path.Combine(path, plain.ToUpperInvariant()));
        var name = folder.Save(with, "plain", true, true);
        Assert.Equal(plain, name);
        // the .SAV byte for byte the one without typed names: the 1992 game and an older Walpurgis read the stand-ins
        Assert.Equal(plainBytes, File.ReadAllBytes(Path.Combine(path, name.ToUpperInvariant())));
        var companion = Path.Combine(path, ModdedSaves.CompanionOf(name));
        Assert.True(File.Exists(companion));
        var file = (JsonObject)JsonNode.Parse(File.ReadAllText(companion))!;
        Assert.False((bool)file["modded"]!);
        Assert.False(folder.IsModded(name));
        var entry = (JsonObject)((JsonArray)file["names"]!).Single()!;
        Assert.Equal(("Ivan Petrov", "Vanya", Typed, TypedShort),
            ((string)entry["savedAs"]!, (string)entry["shortSavedAs"]!, (string)entry["name"]!, (string)entry["short"]!));

        // it loads back onto the member whose record holds the stand-ins; the others have none
        var loaded = folder.Load(name, NoGameData.Instance);
        Assert.Null(loaded.Mods.Problem);
        var member = loaded.State.Party.Slots[0];
        Assert.Equal(("Ivan Petrov", "Vanya"), (member.Name, member.ShortName));
        Assert.Equal((Typed, TypedShort), (member.TypedName, member.TypedShortName));
        Assert.All(loaded.State.Party.Slots.Skip(1), m => Assert.Null(m.TypedName));
    }

    [Fact]
    public void ARecordRenamedSinceKeepsItsOwnName()
    {
        var state = Game();
        Rename(state.Party.Slots[0], typed: true);
        var names = TypedNameSaves.ToJson(state);
        // the save written again elsewhere with another name in that record (the full name; the short one still the stand-in)
        var other = Game();
        other.Party.Slots[0].Name = "Ivan Other";
        other.Party.Slots[0].ShortName = "Vanya";
        TypedNameSaves.Restore(JsonNode.Parse(names.ToJsonString()), other);
        Assert.Null(other.Party.Slots[0].TypedName);
        Assert.Null(other.Party.Slots[0].TypedShortName);
        // a card's renaming in play: the typed name is no longer shown nor written
        state.Party.Slots[0].Name = "Somebody";
        var after = TypedNameSaves.ToJson(state);
        var entry = (JsonObject)after.Single()!;
        Assert.Null(entry["name"]);
        Assert.Equal(TypedShort, (string)entry["short"]!);
    }

    [Fact]
    public void AnEntryWithoutItsSavedNamesIsLeftOutWithANote()
    {
        var state = Game();
        var notes = new List<string>();
        TypedNameSaves.Restore(JsonNode.Parse("""[ { "name": "Иван" }, 3 ]"""), state, notes);
        Assert.Equal(2, notes.Count);
        Assert.All(state.Party.Slots, m => Assert.Null(m.TypedName));
    }
}
