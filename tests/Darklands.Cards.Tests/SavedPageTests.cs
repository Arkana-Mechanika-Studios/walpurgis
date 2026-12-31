using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A game saved while a later page of a mod's card waits for the player opens at that page again (docs/MODS.md "Battles"): what the card has
/// done by then, a battle above all, is not done a second time. And a game the 1992 game has saved over says that its mods' story is lost.
/// </summary>
public sealed class SavedPageTests
{
    // a battle, then two pages: a fork, and the page that heals; "left" is counted each time the first page is left
    private const string Mod = """
        { "name": "Pages", "version": "1.0", "state": { "left": { "kind": "counter" } },
          "cards": [ { "number": 366, "savesAs": 12, "pages": [
            { "id": "start", "text": "Men bar the road.", "options": [ { "text": "...fight.", "do": { "set": "left", "to": "state.left + 1" }, "next": "fight" } ] },
            { "id": "fight", "battle": { "foes": [ { "enemy": "enemy:7", "count": 2 } ] }, "won": "after", "beaten": 12 },
            { "id": "after", "text": "The road is free. $ChosenOneName counts the dead.", "options": [ { "text": "...go on.", "next": "end" } ] },
            { "id": "end", "text": "You go on.", "next": 13 } ] } ] }
        """;

    private static ModSet Load()
    {
        var set = ModSet.Load([new ModManifest("x", "pages", Mod, null)]);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        return set;
    }

    // the screen says each time a menu waits, the first, the second...: the game can be saved there
    private sealed class SavingScreen(Action<int> atMenu) : QuietScreen
    {
        private int _menus;

        protected override int Choose(IReadOnlyList<OptionState> options)
        {
            atMenu(++_menus);
            return 0;
        }
    }

    private static (int Next, int Battles, SavingScreen Screen) Run(ModSet set, GameState state, Action<int>? atMenu = null)
    {
        var battles = 0;
        var screen = new SavingScreen(atMenu ?? (_ => { }));
        var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };
        context.Battle = (_, _, _) =>
        {
            battles++;
            // one of the party left the field through an exit; the card's end calls him back
            state.Party.Slots[2].Status = CharacterStatus.Away;
            return 0;
        };
        return (set.Cards.Find(366)!.Run(context), battles, screen);
    }

    private static SaveFolder Folder(ModSet set, string? at = null) => new(at ?? TempCopies.Create("rw-saved-page-"))
    {
        Mods = new SaveMods
        {
            Active = set.Marks,
            SavedCardOf = n => set.Cards.ModCards.TryGetValue(n, out var card) ? card.SavesAs : null,
            HasCard = set.Cards.Contains,
            CardId = set.Cards.IdOf,
            CardNumber = set.Cards.NumberOf,
            State = set.State,
        },
    };

    [Fact]
    public void AGameSavedAfterTheBattleGoesOnAfterIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load();
        var state = CardHarness.NewGame(location: 3);
        (state.Data, state.CurrentCard) = (CardHarness.World!, 366);
        var folder = Folder(set);
        var (next, battles, _) = Run(set, state, menu =>
        {
            // the first page needs no note: the card opens there by itself
            Assert.Equal(menu == 2, ModStates.PageShown(state) is not null);
            if (menu == 2)
            {
                folder.Save(state, "AFTER", true, true);
            }
        });
        Assert.Equal((13, 1), (next, battles));
        Assert.Null(ModStates.PageShown(state));

        var loaded = folder.Load("DKSAVE0.SAV", CardHarness.World!);
        Assert.Null(loaded.Mods.Problem);
        Assert.Equal(new CardPage("pages", 366, "after", true, 0, 0), ModStates.PageShown(loaded.State)! with { Chosen = 0, Item = 0 });
        Assert.Equal(CharacterStatus.Away, loaded.State.Party.Slots[2].Status);
        var again = Run(set, loaded.State);
        Assert.Equal((13, 0), (again.Next, again.Battles));
        // the fork's page and the last one, not the first; who had left the field is back; the first page's words were not run again
        Assert.Equal(2, again.Screen.Blocks.Count);
        Assert.NotEqual(CharacterStatus.Away, loaded.State.Party.Slots[2].Status);
        Assert.Equal(1, ModStates.Of(loaded.State, "pages").Read("left", null, 0));
        Assert.Null(ModStates.PageShown(loaded.State));
        // the card met another time begins at its beginning
        Assert.Equal(1, Run(set, loaded.State).Battles);
    }

    /// <summary>A page the mod has no more, in a newer version: the card begins at its first page.</summary>
    [Fact]
    public void APageThatIsGoneLeavesTheFirst()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load();
        var state = CardHarness.NewGame(location: 3);
        (state.Data, state.CurrentCard) = (CardHarness.World!, 366);
        foreach (var page in new[] { "nowhere", "fight" })
        {
            ModStates.SetPageShown(state, new CardPage("pages", 366, page, true, 0, 0));
            Assert.Equal(1, Run(set, state).Battles);
        }
    }

    // a card of the game two mods change: the upper one takes its toll and hands on, the lower one has two pages and hands on to the game's
    // own
    private static string Layer(string name, string pages) => $$"""
        { "spec": 1, "id": "{{name}}", "name": "{{name}}", "version": "1.0.0", "engine": "*", "kinds": ["cards"], "loadAfter": ["lower"],
          "state": { "{{name}}": { "kind": "counter" } },
          "cards": [ { "number": 40, "overrides": true, "pages": [ {{pages}} ] } ] }
        """;

    private static readonly string Lower = Layer("lower", """
        { "id": "first", "text": "The lower one.", "options": [ { "text": "...on.", "do": { "set": "lower", "to": "state.lower + 1" }, "next": "second" } ] },
        { "id": "second", "text": "Its second page.", "options": [ { "text": "...on.", "next": "original" } ] }
        """);

    private static readonly string Upper = Layer("upper", """
        { "id": "first", "text": "The upper one.", "options": [ { "text": "...on.", "do": { "set": "upper", "to": "state.upper + 1" }, "next": "original" } ] }
        """);

    private static ModSet Layers(params (string Id, string Json)[] mods)
    {
        var set = ModSet.Load([.. mods.Select(m => new ModManifest("x", m.Id, m.Json, null))]);
        Assert.True(set.Played.Count == mods.Length, string.Join("\n", set.Log));
        return set;
    }

    /// <summary>
    /// Two mods on one card of the game: wherever the game is saved in it, the card goes on where it was, and what the mods' cards had done
    /// by then is not done again. With a mod gone, the game opens at the first page of what is left.
    /// </summary>
    [Theory]
    // the upper card's page needs no word; the lower one's first and second page, and the game's own card, are found again
    [InlineData(1, null, null)]
    [InlineData(2, "lower", "first")]
    [InlineData(3, "lower", "second")]
    [InlineData(4, "", "")]
    public void AGameSavedInACardUnderAnotherGoesOnThere(int menu, string? mod, string? page)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Layers(("lower", Lower), ("upper", Upper));
        var state = CardHarness.NewGame(location: 3);
        (state.Data, state.CurrentCard) = (CardHarness.World!, 40);
        var folder = Folder(set);
        var all = Go(set, state, m =>
        {
            if (m == menu)
            {
                Assert.Equal((mod, page), (ModStates.PageShown(state)?.Mod, ModStates.PageShown(state)?.Page));
                folder.Save(state, "UNDER", true, true);
            }
        });
        Assert.True(all.Menus > 3);
        Assert.Null(ModStates.PageShown(state));

        var loaded = folder.Load("DKSAVE0.SAV", CardHarness.World!);
        Assert.Equal((mod, page), (ModStates.PageShown(loaded.State)?.Mod, ModStates.PageShown(loaded.State)?.Page));
        Assert.Equal(all.Menus - menu + 1, Go(set, loaded.State).Menus);
        Assert.Equal((1, 1), (Count(loaded.State, "upper"), Count(loaded.State, "lower")));

        // the lower mod gone: the upper card opens, and hands on to the game's own; its own words were kept when it had none waiting
        var upper = Layers(("upper", Upper));
        loaded = Folder(upper, folder.Path).Load("DKSAVE0.SAV", CardHarness.World!);
        Assert.Equal(menu == 4 ? "" : null, ModStates.PageShown(loaded.State)?.Mod);
        Go(upper, loaded.State);
        Assert.Equal(menu is 1 or 4 ? 1 : 2, Count(loaded.State, "upper"));
        Assert.Null(ModStates.PageShown(loaded.State));

        // the upper mod gone: the lower card goes on where it was; and a newer version of it that has no such card leaves the upper one
        var lower = Layers(("lower", Lower));
        loaded = Folder(lower, folder.Path).Load("DKSAVE0.SAV", CardHarness.World!);
        Go(lower, loaded.State);
        Assert.Equal(1, Count(loaded.State, "lower"));
        var other = Layers(("lower", Lower.Replace("\"number\": 40", "\"number\": 41", StringComparison.Ordinal)), ("upper", Upper));
        loaded = Folder(other, folder.Path).Load("DKSAVE0.SAV", CardHarness.World!);
        Assert.True(Go(other, loaded.State).Menus > 0);
        Assert.Null(ModStates.PageShown(loaded.State));

        static int Count(GameState state, string mod) => ModStates.Of(state, mod).Read(mod, null, 0);
        static (int Next, int Menus) Go(ModSet set, GameState state, Action<int>? at = null)
        {
            var menus = 0;
            var screen = new SavingScreen(m => { menus = m; at?.Invoke(m); });
            return (set.Cards.Find(40)!.Run(new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames }), menus);
        }
    }

    /// <summary>
    /// The 1992 game has loaded the game and saved it again under its name: the companion file is an older one's now. The party is kept, what
    /// the mods remembered is not used, and the load says of which mods.
    /// </summary>
    [Fact]
    public void AGameSavedOverByThe1992GameSaysWhatIsLost()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load();
        var state = CardHarness.NewGame(location: 3);
        state.Data = CardHarness.World!;
        ModStates.Of(state, "pages").Write("left", null, 3, null);
        var at = TempCopies.Create("rw-saved-page-");
        var folder = Folder(set, at);
        var file = folder.Save(state, "OVER", true, true);
        Assert.Empty(folder.Load(file, CardHarness.World!).Mods.SavedOver);
        state.Date = state.Date with { Day = (short)(state.Date.Day + 1) };
        var (sav, _) = OriginalSaves.Write(state, "OVER", true, true);
        File.WriteAllBytes(Path.Combine(at, file.ToUpperInvariant()), sav);
        var loaded = folder.Load(file, CardHarness.World!);
        Assert.Equal("pages", Assert.Single(loaded.Mods.SavedOver).Id);
        Assert.Equal(0, ModStates.Of(loaded.State, "pages").Read("left", null, 0));
        Assert.Equal(state.Date, loaded.State.Date);
    }
}
