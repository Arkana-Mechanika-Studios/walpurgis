using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The words of docs/MODS.md "Companions", "A saint's help" and "City states" (<c>dates</c>, <c>otherLord</c>) in the Workshop: each shown as a sentence and changed by it,
/// and kept as written when a card, or a city state, is changed elsewhere and the mod is saved.
/// </summary>
public sealed class CompanionWordsTests
{
    private const string Mod = """
        {
          // a mod written by hand
          "name": "Guests", "version": "1.0",
          "companions": {
            "anna": { "name": "Anna of the Mill", "shortName": "Anna", "woman": true, "skills": { "Healing": 40 } }  // the miller's daughter
          },
          "cityStates": {
            "risen": {
              "title": "After the rising", "conditions": ["otherLord"], "lord": "Duke Otto",
              "dates": [ { "from": { "day": 1, "month": 5 }, "until": { "day": 24, "month": 9 } } ], "in": ["city:12"]
            }
          },
          "cards": [
            { "number": 366, "savesAs": 4, "pages": [
              { "id": "meet", "text": "A traveller greets you.",
                "options": [
                  { "text": "\"Come with us.\"", "do": { "joinParty": "anna", "for": { "days": 20 } }, "ifNoRoom": "full", "next": 2 },
                  { "text": "\"And you?\"", "if": "not companion", "do": { "joinParty": "Dietmar of Ulm", "shortName": "Dietmar" }, "ifNoRoom": "full", "next": 2 },
                  { "text": "\"Farewell.\"", "if": "companion(anna)", "do": [ { "leaveParty": true, "quietly": true }, { "saintHelps": "saint:41", "to": "best:Religion" } ], "next": 2 },
                  { "text": "Pray.", "do": { "saintHelps": [ { "raise": "Charisma", "by": [4, 8] } ] }, "next": 2 } ] },
              { "id": "full", "text": "Your party is full.", "next": 2 } ] }
          ]
        }
        """;

    /// <summary>A mod may have as many values as the game reads, not the 64 of before.</summary>
    [Fact]
    public void AModMayHaveAsManyValuesAsTheGameReads()
    {
        var story = (JsonObject)KeptJson.Parse(Mod)!;
        for (var i = 0; i < ModFolder.MaxStateValues; i++)
        {
            var edit = StoryWays.NewStateValue(story, $"v{i}", "flag", perPlace: false);
            Assert.True(edit.Refused is null, $"{i}: {edit.Refused}");
            story = edit.Story!;
        }
        Assert.Contains("at most 256 values", StoryWays.NewStateValue(story, "more", "flag", perPlace: false).Refused, StringComparison.Ordinal);
    }

    private static JsonObject Card => (JsonObject)((JsonObject)KeptJson.Parse(Mod)!)["cards"]![0]!;

    /// <summary>One text of the card changed and the mod saved: every other line of the file is as it was, and the game reads it.</summary>
    [Fact]
    public void SavingACardKeepsTheNewWordsAsWritten()
    {
        Assert.Empty(ModFolder.Parse("x", "guests", Mod).Problems);
        var folder = Directory.CreateTempSubdirectory("workshop-guests-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "mod.json"), Mod);
            var edit = CardEdits.SetPart(ModCards.Read(folder)[0], 1, null, "text", "There is no place left.", "test");
            Assert.False(edit.IsRefused, edit.Refused);
            // as the Workshop saves: the card and the story parts around it, the companions among them
            ModCards.Write(folder, [edit.Card!], StoryWays.Of((JsonObject)KeptJson.Parse(Mod)!));
            var saved = File.ReadAllText(Path.Combine(folder, "mod.json"));
            Assert.Equal(Mod.Replace("Your party is full.", "There is no place left.", StringComparison.Ordinal), saved);
            Assert.Empty(ModFolder.Parse("x", "guests", saved).Problems);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Another effect put beside a joinParty keeps the way for a full party; the way goes when nobody joins any more.</summary>
    [Fact]
    public void TheWayForAFullPartyStaysWhileSomebodyJoins()
    {
        var card = Card;
        var effects = ModCard.Of(card).Page("meet")!.Options[0].Json["do"];
        var more = CardPhrases.AddEffect(effects, "hours", PhraseNames.None).Value;
        var kept = CardEdits.SetEffects(card, 0, 0, more, [], "test").Card!;
        Assert.Equal("full", (string?)ModCard.Of(kept).Page("meet")!.Options[0].Json["ifNoRoom"]);
        var none = CardEdits.SetEffects(card, 0, 0, JsonNode.Parse("""{ "hours": 1 }"""), [], "test").Card!;
        Assert.Null(ModCard.Of(none).Page("meet")!.Options[0].Json["ifNoRoom"]);
    }

    private static readonly PhraseNames Names = PhraseNames.None with
    {
        Saints = [new("saint:41", "a test saint"), new("saint:3", "another")], Companions = [new("anna", "Anna of the Mill"), new("otto", "Otto")],
    };

    private static string Change(string effect, string field, JsonNode? value) =>
        CardPhrases.ChangeEffect(JsonNode.Parse(effect), Assert.Single(CardPhrases.Rows(JsonNode.Parse(effect))), field, value, Names).Value!.ToJsonString();

    [Fact]
    public void TheEffectsAreSentencesAndEachWordOfThemChanges()
    {
        // every effect of the card has its sentence, and choosing what is chosen already changes nothing
        var card = ModCard.Of(Card);
        foreach (var effects in card.Page("meet")!.Options.Select(o => o.Json["do"]))
        {
            foreach (var row in CardPhrases.Rows(effects))
            {
                var pieces = CardPhrases.EffectPieces(effects, row, Names);
                Assert.True(pieces.Count > 1, row.Key);
                foreach (var choice in pieces.OfType<HelpChoice>().Where(c => !c.Field.StartsWith("~whoSkill", StringComparison.Ordinal)))
                {
                    var again = choice.Selected is "best:" ? "best:Religion" : choice.Selected;
                    Assert.True(JsonNode.DeepEquals(effects, CardPhrases.ChangeEffect(effects, row, choice.Field, again, Names).Value), $"{row.Key}, {choice.Field}");
                }
            }
        }
        Assert.Equal("""{"joinParty":"otto","for":{"days":20}}""", Change("""{"joinParty":"anna","for":{"days":20}}""", "joinParty", "otto"));
        Assert.Equal("""{"joinParty":"anna","for":{"days":9}}""", Change("""{"joinParty":"anna","for":{"days":20}}""", "~for", 9));
        Assert.Equal("""{"joinParty":"anna"}""", Change("""{"joinParty":"anna","for":{"days":20}}""", "~forUnit", ""));
        Assert.Equal("""{"joinParty":"Dora of Ulm","shortName":"Dietmar"}""", Change("""{"joinParty":"Dietmar of Ulm","shortName":"Dietmar"}""", "joinParty", "Dora of Ulm"));
        Assert.Equal("""{"joinParty":"Dietmar of Ulm"}""", Change("""{"joinParty":"Dietmar of Ulm","shortName":"Dietmar"}""", "shortName", ""));
        Assert.Equal("""{"leaveParty":true}""", Change("""{"leaveParty":"anna"}""", "leaveParty", "true"));
        Assert.Equal("""{"leaveParty":"anna"}""", Change("""{"leaveParty":true}""", "leaveParty", "anna"));
        Assert.Equal("""{"leaveParty":true,"quietly":true}""", Change("""{"leaveParty":true}""", "quietly", "true"));
        Assert.Equal("""{"leaveParty":true}""", Change("""{"leaveParty":true,"quietly":true}""", "quietly", "false"));
        Assert.Equal("""{"saintHelps":"saint:3"}""", Change("""{"saintHelps":"saint:41"}""", "saintHelps", "saint:3"));
        Assert.Equal("""{"saintHelps":"saint:41","to":"chosen"}""", Change("""{"saintHelps":"saint:41"}""", "to", "chosen"));

        Assert.Equal(["anna joins the party, for 20 days", "everybody the mod let join leaves the party", "the help of saint:41 comes"],
            CardWords.Effects(JsonNode.Parse("""[ { "joinParty": "anna", "for": { "days": 20 } }, { "leaveParty": true, "quietly": true }, { "saintHelps": "saint:41" } ]""")));
    }

    [Fact]
    public void AddingOneGivesWhatTheGameReads()
    {
        Assert.Equal("""{"joinParty":"anna","for":{"days":30}}""", CardPhrases.AddEffect(null, "joinParty", Names).Value!.ToJsonString());
        Assert.Equal("""{"joinParty":"Dietmar of Ulm","shortName":"Dietmar","for":{"days":30}}""", CardPhrases.AddEffect(null, "joinParty", PhraseNames.None).Value!.ToJsonString());
        foreach (var condition in new[] { "\"companion\"", "\"not companion\"", "\"companion(anna)\"", "\"companion and night\"" })
        {
            var read = JsonNode.Parse(condition);
            Assert.True(JsonNode.DeepEquals(read, CardPhrases.WriteCondition(CardPhrases.Clauses(read)).Value), condition);
        }
        var clause = Assert.Single(CardPhrases.Clauses(JsonValue.Create("not companion")));
        Assert.Equal("companion", (string?)clause["kind"]);
        // the phrase says who and whether, and a click on another name asks for that one
        var who = CardPhrases.ClausePieces(clause, true, Names).OfType<HelpChoice>().First(c => c.Field == "who");
        Assert.Contains(who.Options, o => o.Value == "anna");
        Assert.Equal("not companion(anna)", (string?)CardPhrases.WriteCondition(CardPhrases.ChangeClause([clause], 0, "who", JsonValue.Create("anna"))).Value);
        // the menu "Add a condition" offers it, by its name
        Assert.Contains(CardPhrases.ClauseKinds, k => k.Kind == "companion" && k.Words.StartsWith("A companion is with the party", StringComparison.Ordinal));
        var added = CardPhrases.NewClause("companion", Names, out _)!;
        Assert.Equal("companion", (string?)CardPhrases.WriteCondition([added]).Value);
    }

    /// <summary>
    /// The form's edits: each is one word of the companion, judged as the game judges it; what is the game's own is not written, and the
    /// author's comments and the other companions stay.
    /// </summary>
    [Fact]
    public void TheFormWritesWhatTheGameReadsAndRefusesWhatItWouldRefuse()
    {
        var story = (JsonObject)KeptJson.Parse(Mod)!;
        JsonObject Of(string id) => (JsonObject)story[CompanionEdits.Key]![id]!;
        void Do(StoryEdit edit)
        {
            Assert.True(edit.Refused is null, edit.Refused);
            story = edit.Story!;
            Assert.Empty(ModFolder.Parse("x", "guests", KeptJson.Write(Mod, story)).Problems);
        }
        Do(CompanionEdits.Add(story, " Dora the Smith ", null, out var id));
        Assert.Equal(("dora", """{"name":"Dora the Smith"}"""), (id, Of("dora").ToJsonString()));
        Do(CompanionEdits.Add(story, "Anna Weaver", "Weaver", out var second));
        Assert.Equal(("anna2", """{"name":"Anna Weaver","shortName":"Weaver"}"""), (second, Of("anna2").ToJsonString()));
        Do(CompanionEdits.SetAbility(story, "dora", "skills", "Healing", 40));
        Do(CompanionEdits.Set(story, "dora", "age", 31));
        Do(CompanionEdits.Set(story, "dora", "woman", true));
        Do(CompanionEdits.SetAbility(story, "dora", "attributes", "Strength", 43));
        Assert.Equal("""{"name":"Dora the Smith","woman":true,"age":31,"attributes":{"Strength":43},"skills":{"Healing":40}}""", Of("dora").ToJsonString());
        Assert.Equal(("F60", "Dora the S"), (CompanionEdits.FigureOf(Of("dora")), CompanionEdits.ShortNameOf("dora", Of("dora"))));
        Do(CompanionEdits.SetAbility(story, "dora", "skills", "Healing", null));
        Assert.False(Of("dora").ContainsKey("skills"));

        foreach (var refused in new[]
        {
            CompanionEdits.Add(story, " ", null, out _), CompanionEdits.Add(story, "Somebody with far too long a name", null, out _),
            CompanionEdits.Set(story, "dora", "age", 91), CompanionEdits.Set(story, "dora", "figure", "X01"), CompanionEdits.Set(story, "dora", "name", null),
            CompanionEdits.SetAbility(story, "dora", "attributes", "Strength", 44), CompanionEdits.SetAbility(story, "dora", "skills", "Healing", 100),
            CompanionEdits.Set(story, "nobody", "age", 30),
        })
        {
            Assert.Null(refused.Story);
            Assert.False(string.IsNullOrEmpty(refused.Refused));
        }
        // one a card names stays; one nobody names goes
        var cards = ((JsonArray)story["cards"]!).OfType<JsonObject>().ToList();
        Assert.Equal(["card 366"], CompanionEdits.NamedIn(story, cards, "anna"));
        var refusal = CompanionEdits.Remove(story, "anna", CompanionEdits.NamedIn(story, cards, "anna")).Refused;
        Assert.Contains("still names Anna of the Mill, in card 366", refusal, StringComparison.Ordinal);
        Assert.Empty(CompanionEdits.NamedIn(story, cards, "dora"));
        Do(CompanionEdits.Remove(story, "dora", []));
        Do(CompanionEdits.Remove(story, "anna2", []));
        Assert.Equal(["anna"], CompanionEdits.All(story).Select(c => c.Id));
        // known by a name alone until now: the cards go by the companion
        var card = CompanionEdits.NamedById(cards[0], "Dietmar of Ulm", "dietmar");
        Assert.Equal("""{"joinParty":"dietmar"}""", card["pages"]![0]!["options"]![1]!["do"]!.ToJsonString());
        Assert.Equal("Dietmar of Ulm", (string?)cards[0]["pages"]![0]!["options"]![1]!["do"]!["joinParty"]);
    }

    /// <summary>
    /// A companion written by hand with several things wrong is put right one by one, and nothing new can go wrong meanwhile.
    /// </summary>
    [Fact]
    public void ACompanionWithTwoWrongValuesCanBeRepaired()
    {
        var story = (JsonObject)JsonNode.Parse("""
            { "companions": { "anna": { "name": "Somebody with far too long a name", "shortName": "Annabella of Ulm", "age": 200, "figure": "X01",
              "attributes": { "Strength": 90, "Charisma": 0 } } } }
            """)!;
        JsonObject Anna() => (JsonObject)story["companions"]!["anna"]!;
        void No(StoryEdit edit) => Assert.False(string.IsNullOrEmpty(edit.Refused));
        void Do(StoryEdit edit)
        {
            Assert.Null(edit.Refused);
            story = edit.Story!;
        }
        Assert.NotNull(CompanionEdits.Wrong("anna", Anna()));
        No(CompanionEdits.Set(story, "anna", "age", 300));
        Do(CompanionEdits.Set(story, "anna", "age", 30));
        No(CompanionEdits.Set(story, "anna", "age", 300));
        No(CompanionEdits.Set(story, "anna", "name", null));
        Do(CompanionEdits.SetAbility(story, "anna", "attributes", "Charisma", 20));
        No(CompanionEdits.SetAbility(story, "anna", "attributes", "Strength", 91));
        Do(CompanionEdits.SetAbility(story, "anna", "attributes", "Strength", null));
        Do(CompanionEdits.Set(story, "anna", "shortName", null));
        Do(CompanionEdits.Set(story, "anna", "name", "Anna of Ulm"));
        Assert.Contains("figure", CompanionEdits.Wrong("anna", Anna()), StringComparison.Ordinal);
        Do(CompanionEdits.Set(story, "anna", "figure", null));
        Assert.Null(CompanionEdits.Wrong("anna", Anna()));
        Assert.Equal("""{"name":"Anna of Ulm","age":30,"attributes":{"Charisma":20}}""", Anna().ToJsonString());
        // now nothing was wrong before: refused as ever
        No(CompanionEdits.SetAbility(story, "anna", "attributes", "Strength", 91));
    }

    /// <summary>
    /// Wherever the game would miss a companion that is taken out, the Workshop says that he is named there, and keeps him: in the cards and
    /// in each other part of the story that can ask for one.
    /// </summary>
    [Theory]
    [InlineData("cards", """[{ "number": 366, "savesAs": 2, "pages": [{ "id": "a", "if": "companion(anna)", "next": 2, "otherwise": 2 }] }]""", "card 366")]
    [InlineData("attachments", """[{ "at": "inn", "text": "...ask.", "card": 367, "if": "companion(anna)" }]""", "a line on a menu (card 367)")]
    [InlineData("encounters", """[{ "card": 367, "terrain": ["road"], "weight": 10, "if": "not companion( anna )" }]""", "a meeting on the road (card 367)")]
    [InlineData("mapEvents", """[{ "id": "e", "card": 367, "at": [152, 410], "if": "companion(anna)" }]""", "a spot on the map (card 367)")]
    [InlineData("events", """[{ "id": "e", "card": 367, "on": { "day": 24, "month": 6 }, "if": "companion(anna)" }]""", "a card that comes on a date (card 367)")]
    [InlineData("places", """{ "mill": { "name": "Old Mill", "kind": "ruins", "at": [152, 410], "if": "companion(anna)" } }""", "a new place (Old Mill)")]
    [InlineData("arrivals", """[{ "at": "other:land:isle", "card": 367, "if": "companion(anna)" }]""", "a card on coming to a place (card 367)")]
    [InlineData("passages", """[{ "to": "other:land", "if": "companion(anna)" }]""", "a passage of the ships")]
    public void ACompanionStaysWhileAnythingAsksForHim(string part, string json, string where)
    {
        var root = (JsonObject)JsonNode.Parse("""
            { "version": "1.0", "companions": { "anna": { "name": "Anna" }, "bert": { "name": "Bert" } },
              "cards": [{ "number": 367, "savesAs": 2, "pages": [{ "id": "a", "text": "A.", "next": 2 }] }] }
            """)!;
        root[part] = JsonNode.Parse(json);
        // the game's own reader: silent about him while he is there, not when he is gone
        static IReadOnlyList<string> Problems(JsonObject mod) => Darklands.Simulation.Mods.ModFolder.Parse("", "mod", mod.ToJsonString()).Problems;
        const string Missed = "one of the mod's \"companions\" is needed";
        Assert.DoesNotContain(Problems(root), p => p.Contains(Missed, StringComparison.Ordinal));
        var without = (JsonObject)root.DeepClone();
        ((JsonObject)without["companions"]!).Remove("anna");
        Assert.Contains(Problems(without), p => p.Contains(Missed, StringComparison.Ordinal));

        var (story, cards) = (StoryWays.Of(root), ((JsonArray)root["cards"]!).OfType<JsonObject>().ToList());
        Assert.Equal([where], CompanionEdits.NamedIn(story, cards, "anna"));
        Assert.Contains($"still names Anna, in {where}.", CompanionEdits.Remove(story, "anna", CompanionEdits.NamedIn(story, cards, "anna")).Refused, StringComparison.Ordinal);
        Assert.Empty(CompanionEdits.NamedIn(story, cards, "bert"));
        // every part of the story is looked in (a map's own entry has no condition)
        Assert.Empty(StoryWays.Keys.Except(StoryNames.Parts.Keys).Except(["maps"]));
    }

    /// <summary>A city state's form changes one word of it; its days, places and lord stay.</summary>
    [Fact]
    public void ChangingACityStateKeepsItsDaysAndItsLord()
    {
        var story = (JsonObject)KeptJson.Parse(Mod)!;
        var edit = StoryWays.SetCityStatePrice(story, "risen", "buy", 150);
        Assert.Null(edit.Refused);
        var saved = KeptJson.Write(Mod, edit.Story);
        Assert.Contains("\"lord\": \"Duke Otto\"", saved, StringComparison.Ordinal);
        Assert.Contains("\"dates\": [ { \"from\": { \"day\": 1, \"month\": 5 }, \"until\": { \"day\": 24, \"month\": 9 } } ], \"in\": [\"city:12\"]", saved, StringComparison.Ordinal);
        Assert.Contains("// the miller's daughter", saved, StringComparison.Ordinal);
        Assert.Empty(ModFolder.Parse("x", "guests", saved).Problems);
        Assert.All(CityStateEntry.ConditionWords, c => Assert.False(string.IsNullOrEmpty(c.Words)));
    }
}
