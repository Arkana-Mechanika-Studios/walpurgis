using System.Text.RegularExpressions;
using Darklands.Content;
using Darklands.Core;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// Mods made apart that all begin at card 366 (docs/MODS.md "How cards are found"): a new card's number is its mod's own, everything in a
/// mod that names one means its own, and a saved game finds each card again whatever the order of the mods.
/// </summary>
public class ModCardNumbersTests
{
    /// <summary>
    /// A mod with two cards, 366 and 367, both named as the Workshop names them, and every way a mod can name a card. Its place stands at
    /// <paramref name="column"/>, so several can be played together.
    /// </summary>
    private static ModManifest Mod(string id, int column = 107, string more = "", string next = "367") => new("", id, $$"""
        {
          "spec": 1, "id": "{{id}}", "name": "{{id}}", "version": "1.0.0", "engine": ">=1.3.0", "kinds": ["cards", "world"], {{more}}
          "cards": [
            { "number": 366, "savesAs": 4, "name": "$Mod366", "pages": [
              { "id": "start", "ifPreviousCard": [2, 367], "next": "said", "otherwise": "said" },
              { "id": "said", "text": "{{id}} speaks.", "options": [ { "text": "...go on.", "next": {{next}} }, { "text": "...leave.", "next": 12 } ] } ] },
            { "number": 367, "savesAs": 12, "name": "$Mod367", "pages": [ { "id": "end", "text": "{{id}} ends.", "next": 366 } ] }
          ],
          "encounters": [ { "card": 367, "terrain": ["road"], "weight": 1, "notAgainDays": 3 } ],
          "attachments": [ { "at": "mainStreet", "card": 366, "text": "...listen to {{id}}." } ],
          "mapEvents": [ { "id": "spot", "at": [152, 410], "card": 367 } ],
          "events": [ { "id": "fair", "on": { "day": 24, "month": 6 }, "card": 367 } ],
          "cityStates": { "fair": { "title": "A fair", "arrival": 366 } },
          "places": { "mill": { "name": "Mill", "kind": "village", "at": [{{column}}, 787], "card": 366 } }
        }
        """, null);

    private static ModSet Load(params ModManifest[] mods) => ModSet.Load(mods);

    private static DataCard Card(ModSet set, string mod, int card) => Assert.IsType<DataCard>(set.Cards.Find(set.Cards.NumberOf(mod, card)!.Value));

    private static string Words(DataCard card) => string.Join("|", card.Texts.Blocks.Select(b => System.Text.Encoding.ASCII.GetString(b.Text)));

    /// <summary>Two and three mods with the same numbers and the same card names, in every order: all played, and each card leads into its own mod.</summary>
    [Fact]
    public void ModsMadeApartPlayTogetherWithTheSameNumbers()
    {
        var (a, b, c) = (Mod("mod-a", 107), Mod("mod-b", 127), Mod("mod-c", 147));
        foreach (var mods in new[] { [a], [a, b], new[] { b, a }, [a, b, c], [c, a, b], [b, c, a] })
        {
            var set = Load(mods);
            Assert.True(set.Played.Count == mods.Length, string.Join("\n", set.Log));
            Assert.Equal(2 * mods.Length, set.Cards.ModCards.Count);
            Assert.Equal(set.Texts.Count, set.Texts.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            // the first keeps its numbers: a mod alone runs as it always did
            Assert.Equal((366, 367), (set.Cards.NumberOf(mods[0].Id, 366), set.Cards.NumberOf(mods[0].Id, 367)));
            foreach (var id in mods.Select(m => m.Id))
            {
                var (first, second) = (Card(set, id, 366), Card(set, id, 367));
                Assert.Equal((id, 366), set.Cards.IdOf(first.Number));
                Assert.StartsWith(id + " speaks.", Words(first), StringComparison.Ordinal);
                Assert.Equal(new CardTarget.Card(second.Number), first.Pages[1].Options[0].Next);
                Assert.Equal(new CardTarget.Card(12), first.Pages[1].Options[1].Next);
                Assert.Equal([2, second.Number], first.Pages[0].PreviousCards!.Select(p => p.Number));
                Assert.Equal(new CardTarget.Card(first.Number), second.Pages[0].Next);
                // the ways in, and the keys a translation is written with
                Assert.Equal((second.Number, 367), set.Encounters.Where(e => e.Mod == id).Select(e => (e.Card, e.LocalCard)).Single());
                Assert.Equal((first.Number, $"mod:{id}/attach-mainStreet-366"), set.Attachments.Where(e => e.Mod == id).Select(e => (e.Card, e.Key)).Single());
                Assert.Equal(second.Number, set.MapEvents.Single(e => e.Mod == id).Card);
                Assert.Equal(second.Number, set.Events.Single(e => e.Mod == id).Card);
                Assert.Equal(first.Number, set.CityStates.Single(e => e.Mod == id).Look.ArrivalCard);
                Assert.Equal(first.Number, set.NewPlaces.Single(p => p.Id == id + ":mill").ArrivalCard);
                Assert.Contains($"mod:{id}/card-366-said", first.Texts.TextKeys!.SelectMany(k => k));
                // the Workshop's Try names the card by its mod
                Assert.Equal(first.Number, new GameScenario { Title = "try", Card = 366, CardMod = id }.WithCards(set.Cards).Card);
            }
        }
    }

    /// <summary>A mod leads to another's card: by its number alone while only one has it (as before), else by the mod's name.</summary>
    [Fact]
    public void AModSaysWhoseCardItLeadsTo()
    {
        var (a, b) = (Mod("mod-a", 107), Mod("mod-b", 127));
        CardTarget Leads(ModSet set, string id) => Card(set, id, 366).Pages[1].Options[0].Next;
        static ModManifest Other(string id, string next, string more = "") => new("", id, $$"""
            { "spec": 1, "id": "{{id}}", "name": "x", "version": "1.0.0", "engine": ">=1.3.0", "kinds": ["cards"], {{more}}
              "cards": [ { "number": 400, "savesAs": 2, "name": "$Mod400", "pages": [ { "id": "p", "text": "x", "next": {{next}} } ] } ] }
            """, null);

        // its own number is its own; the other's is named
        var set = Load(a, Mod("mod-b", 127, next: "\"mod-a:367\""));
        Assert.Equal(new CardTarget.Card(set.Cards.NumberOf("mod-a", 367)!.Value), Leads(set, "mod-b"));

        // a number it does not have: the only other mod's that does, in either order
        foreach (var mods in new[] { [a, Other("mod-x", "367")], new[] { Other("mod-x", "367"), a } })
        {
            set = Load(mods);
            Assert.Equal(2, set.Played.Count);
            Assert.Equal(new CardTarget.Card(set.Cards.NumberOf("mod-a", 367)!.Value), Card(set, "mod-x", 400).Pages[0].Next);
        }
        // of several, the one it names in its loadAfter
        set = Load(a, b, Other("mod-x", "367", "\"loadAfter\": [\"mod-b\"],"));
        Assert.Equal(new CardTarget.Card(set.Cards.NumberOf("mod-b", 367)!.Value), Card(set, "mod-x", 400).Pages[0].Next);
        // several and no word of whose: not guessed
        set = Load(a, b, Other("mod-x", "367"));
        Assert.Equal(["mod-a", "mod-b"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l.Contains("write whose it is: \"mod-a:367\"", StringComparison.Ordinal));
        // a card or a mod that is not there
        Assert.Contains(Load(a, Other("mod-x", "\"mod-a:399\"")).Log, l => l.Contains("leads to \"mod-a:399\", but mod-a has no new card 399", StringComparison.Ordinal));
        Assert.Contains(Load(Other("mod-x", "\"mod-a:366\"")).Log, l => l.Contains("leads to \"mod-a:366\", but no mod mod-a is played", StringComparison.Ordinal));
        Assert.Contains(Load(Other("mod-x", "399")).Log, l => l.Contains("leads to card 399, which no script of the game and no played mod defines", StringComparison.Ordinal));
    }

    /// <summary>
    /// The mod of <see cref="Mod"/> with every card named by its name instead of its number (docs/MODS.md "A card by its name"), some of them
    /// in other capitals, plays the same as with the numbers, alone and beside a mod with the same names and numbers.
    /// </summary>
    [Fact]
    public void ACardIsNamedByItsNameWhereverItsNumberMayStand()
    {
        var numbers = Mod("mod-a", 107);
        // every "card": 366, "arrival": 366, "next": 366 and the list [2, 367], but not the cards' own "number"
        var json = Regex.Replace(numbers.Json!, "(\"(?:card|arrival|next)\": )36([67])", "$1\"$$mod36$2\"").Replace("[2, 367]", "[2, \"$MOD367\"]", StringComparison.Ordinal);
        Assert.Equal(9, Regex.Count(json, "\"\\$(mod|MOD)36"));
        var names = numbers with { Json = json };
        foreach (var others in new ModManifest[][] { [], [Mod("mod-b", 127)] })
        {
            // (after the other mod, so that its cards run under other numbers than their own)
            var (byNumber, byName) = (Load([.. others, numbers]), Load([.. others, names]));
            Assert.True(byName.Played.Count == others.Length + 1, string.Join("\n", byName.Log));
            foreach (var local in new[] { 366, 367 })
            {
                var (one, other) = (Card(byNumber, "mod-a", local), Card(byName, "mod-a", local));
                Assert.Equal(one.Number, other.Number);
                Assert.Equal(one.Pages.SelectMany(ModSet.Targets), other.Pages.SelectMany(ModSet.Targets));
                Assert.Equal(one.Pages[0].PreviousCards, other.Pages[0].PreviousCards);
            }
            Assert.Equal(byNumber.Encounters.Select(e => e.Card), byName.Encounters.Select(e => e.Card));
            Assert.Equal(byNumber.Attachments.Select(e => e.Card), byName.Attachments.Select(e => e.Card));
            Assert.Equal(byNumber.MapEvents.Select(e => e.Card), byName.MapEvents.Select(e => e.Card));
            Assert.Equal(byNumber.Events.Select(e => e.Card), byName.Events.Select(e => e.Card));
            Assert.Equal(byNumber.CityStates.Select(e => e.Look.ArrivalCard), byName.CityStates.Select(e => e.Look.ArrivalCard));
            Assert.Equal(byNumber.NewPlaces.Select(p => p.ArrivalCard), byName.NewPlaces.Select(p => p.ArrivalCard));
        }
    }

    /// <summary>Another mod's card by its name; a name nobody has, or of a mod not played, is told; a page of that id is meant first.</summary>
    [Fact]
    public void AnotherModsCardIsNamedByItsModAndItsName()
    {
        static ModManifest Other(string next, string page = "p") => new("", "mod-x", $$"""
            { "spec": 1, "id": "mod-x", "name": "x", "version": "1.0.0", "engine": ">=1.3.0", "kinds": ["cards"],
              "cards": [ { "number": 366, "name": "$Mine", "pages": [ { "id": "first", "text": "x", "next": "{{next}}" }, { "id": "{{page}}", "text": "y", "next": 12 } ] } ] }
            """, null);
        var a = Mod("mod-a", 107);
        foreach (var mods in new[] { [a, Other("mod-a:$Mod367")], new[] { Other("mod-a:$mod367"), a } })
        {
            var set = Load(mods);
            Assert.True(set.Played.Count == 2, string.Join("\n", set.Log));
            Assert.Equal(new CardTarget.Card(set.Cards.NumberOf("mod-a", 367)!.Value), Card(set, "mod-x", 366).Pages[0].Next);
        }
        Assert.Equal(new CardTarget.Page("mod-a:$Mod367"), Card(Load(a, Other("mod-a:$Mod367", page: "mod-a:$Mod367")), "mod-x", 366).Pages[0].Next);
        Assert.Equal(new CardTarget.Page("$Mine"), Card(Load(Other("$Mine", page: "$Mine")), "mod-x", 366).Pages[0].Next);
        Assert.Equal(new CardTarget.Card(366), Card(Load(Other("$Mine")), "mod-x", 366).Pages[0].Next);

        Assert.Contains(Load(a, Other("mod-a:$Lost")).Log, l => l.Contains("leads to \"mod-a:$Lost\", but mod-a has no card named $Lost", StringComparison.Ordinal));
        Assert.Contains(Load(Other("mod-a:$Mod367")).Log, l => l.Contains("leads to \"mod-a:$Mod367\", but no mod mod-a is played", StringComparison.Ordinal));
        // digits in quotes are no card's name: a number was meant
        Assert.All(new[] { "$Lost", "366" }, word => Assert.Contains(Load(Other(word)).Log, l => l.Contains($"leads to \"{word}\"", StringComparison.Ordinal)
            && l.Contains("nor the name of a card of the mod", StringComparison.Ordinal)));
    }

    /// <summary>
    /// A game saved on a card of the second mod, coming from a card of the first: found again when the order changed, when a mod was added
    /// before them, and when one is gone; and a file written before 1.3.0-rc2, with plain numbers, is read as it was.
    /// </summary>
    [Fact]
    public void ASavedGameFindsItsCardsInAnyOrder()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var (a, b, c) = (Mod("mod-a", 107), Mod("mod-b", 127), Mod("mod-c", 147));
        var folder = TempCopies.Create("darklands-mod-card-numbers-");
        File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
        (ModSet Set, SaveFolder Saves) With(params ModManifest[] mods)
        {
            var set = ModSet.Load(mods, game: game);
            Assert.True(set.Played.Count == mods.Length, string.Join("\n", set.Log));
            return (set, new SaveFolder(folder) { Mods = DarklandsGame.SaveModsOf(set, GameData.With(game.Files, set.Records)) });
        }

        var (both, saves) = With(a, b);
        var state = saves.Load("DKSAVE1.SAV", game.World).State;
        var place = state.Locations[7];
        (state.CurrentCard, state.PreviousCard, place.ArrivalCard) = (both.Cards.NumberOf("mod-b", 366)!.Value, both.Cards.NumberOf("mod-a", 367)!.Value, both.Cards.NumberOf("mod-b", 367)!.Value);
        Assert.NotEqual(366, state.CurrentCard);
        ModStates.Of(state, "mod-b").EncountersMet[367] = 123456;
        ModStates.SetInterrupted(state, new InterruptedMenu(both.Cards.NumberOf("mod-a", 366)!.Value, 6));
        var name = saves.Save(state, "two mods", true, true);
        var companion = File.ReadAllText(Path.Combine(folder, ModdedSaves.CompanionOf(name)));
        Assert.Contains("\"current\": \"mod-b:366\"", companion, StringComparison.Ordinal);

        foreach (var mods in new[] { [a, b], new[] { b, a }, [c, a, b], [c, b, a], [b], [c, b] })
        {
            var (set, folderNow) = With(mods);
            var back = folderNow.Load(name, game.World).State;
            var withA = mods.Contains(a);
            Assert.Equal(set.Cards.NumberOf("mod-b", 366), back.CurrentCard);
            Assert.Equal(set.Cards.NumberOf("mod-b", 367), back.Locations[7].ArrivalCard);
            // the first mod's card as the game card it saves as, without the mod
            Assert.Equal(withA ? set.Cards.NumberOf("mod-a", 367) : 12, back.PreviousCard);
            Assert.Equal(withA ? set.Cards.NumberOf("mod-a", 366) : 12, ModStates.Interrupted(back)?.Card);
            Assert.Equal(123456, ModStates.Of(back, "mod-b").EncountersMet[367]);
        }
        // the card's own mod gone: the game card it saves as, never the other mod's 366
        Assert.Equal(4, With(a).Saves.Load(name, game.World).State.CurrentCard);

        // an older file: one mod, plain numbers; loaded with another mod before it
        var (alone, saving) = With(b);
        state.CurrentCard = alone.Cards.NumberOf("mod-b", 366)!.Value;
        (state.PreviousCard, place.ArrivalCard) = (367, 367);
        ModStates.SetInterrupted(state, null);
        var old = saving.Save(state, "one mod", true, true);
        var file = Path.Combine(folder, ModdedSaves.CompanionOf(old));
        File.WriteAllText(file, Regex.Replace(File.ReadAllText(file), "\"mod-b:(\\d+)\"", "$1"));
        Assert.Contains("\"current\": 366", File.ReadAllText(file), StringComparison.Ordinal);
        var (later, laterSaves) = With(a, b);
        var read = laterSaves.Load(old, game.World).State;
        Assert.Equal((later.Cards.NumberOf("mod-b", 366), later.Cards.NumberOf("mod-b", 367)), (read.CurrentCard, read.PreviousCard));
        Assert.Equal(later.Cards.NumberOf("mod-b", 367), read.Locations[7].ArrivalCard);
    }
}
