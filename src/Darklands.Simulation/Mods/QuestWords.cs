using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Economy;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The names a quest's words are made of, in the language played. A running card gives them (<see cref="Of"/>); the quest screen, which
/// runs without a card, gives its own.
/// </summary>
public sealed class QuestSpeech
{
    /// <summary>One of the program's own texts (<see cref="QuestWordTexts"/>).</summary>
    public required Func<GameText, string> Words { get; init; }

    /// <summary>A place's name.</summary>
    public required Func<int, string> Place { get; init; }

    /// <summary>A place's name in another land than the party is in, with that land's name (<see cref="Core.Lands.LandNames"/>); null: as <see cref="Place"/>.</summary>
    // Not in the original: the 1.3 mods' second map.
    public Func<string?, int, string>? PlaceElsewhere { get; init; }

    /// <summary>The land the party is in: a mod's map by its full name, or null, the game's own.</summary>
    public string? Land { get; init; }

    /// <summary>
    /// The name of a place as a mod's cards write it (<see cref="Core.Lands.LandNames.PlaceNamed"/>), null: there is none; without this
    /// function no place of a map has a name.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public Func<Core.Lands.LandPlace, string?>? Named { get; init; }

    /// <summary>The name of a land, a map by its full name or null for home; null: not known.</summary>
    // Not in the original: the 1.3 mods' second map.
    public Func<string?, string?>? LandNamed { get; init; }

    /// <summary>The name of a place of the land the quest was given in.</summary>
    internal string PlaceOf(ModQuestDetails details, int place) =>
        PlaceOf(details.Map, place);

    /// <summary>The name of a place of that land.</summary>
    internal string PlaceOf(string? land, int place) => land != Land && PlaceElsewhere is { } elsewhere ? elsewhere(land, place) : Place(place);

    /// <summary>Where a square of the travel map is (<see cref="OnFoot.LookAt"/>), or null: not known.</summary>
    public required Func<int, int, SpotLook?> Spot { get; init; }

    /// <summary>An item's name.</summary>
    public required Func<int, string> Item { get; init; }

    /// <summary>Whether an item is a component or a potion, which are measured and not counted (<see cref="QuestWords.IsSubstance"/>).</summary>
    public Func<int, bool> Substance { get; init; } = _ => false;

    /// <summary>An entry of the game's name lists ("" without them).</summary>
    public required Func<NameTable, int, string> Name { get; init; }

    /// <summary>An amount of money.</summary>
    public required Func<Money, string> Money { get; init; }

    /// <summary>A mod's own text in its translation, by its key, or null.</summary>
    public required Func<string, string?> ModText { get; init; }

    /// <summary>As the texts of the card running in <paramref name="c"/> name them.</summary>
    public static QuestSpeech Of(CardContext c)
    {
        ArgumentNullException.ThrowIfNull(c);
        return new QuestSpeech
        {
            Words = text => c.OwnWords?.Invoke(text) ?? text.Id,
            Place = c.PlaceNameShown,
            PlaceElsewhere = c.PlaceNameElsewhere,
            Land = c.State.Data?.Map?.FullName,
            Named = c.PlaceNamed,
            LandNamed = c.LandNamed,
            Spot = (column, row) => OnFoot.LookAt(c.State, column, row),
            // a mod's new item has a mod key: its name in the mod's own translation
            Item = code => c.ModText?.Invoke(c.World.Names.Item(code)) ?? c.ItemNameShown(code),
            Substance = code => QuestWords.IsSubstance(c.State.Item(code).Type),
            Name = (table, k) => c.TableName(table, k, ""),
            Money = money => c.PackMoney?.Invoke(money) ?? money.ToString(),
            ModText = key => c.ModText?.Invoke(key),
        };
    }
}

/// <summary>The keys of the program's own texts the quests' $-words are made of (translatable by a language pack).</summary>
public static class QuestWordTexts
{
    public const string Someone = "id:rw.quests.word.someone";
    public const string APlace = "id:rw.quests.word.a-place";
    public const string AReward = "id:rw.quests.word.a-reward";
    public const string SomeDays = "id:rw.quests.word.some-days";
    public const string RoadNear = "id:rw.quests.word.road-near";
    public const string Item = "id:rw.quests.word.item";
    public const string Items = "id:rw.quests.word.items";
    public const string Measure = "id:rw.quests.word.measure";
    public const string Measures = "id:rw.quests.word.measures";
    public const string Fame = "id:rw.quests.word.fame";
    public const string Standing = "id:rw.quests.word.standing";
    public const string List = "id:rw.quests.word.list";
    public const string And = "id:rw.quests.word.and";

    // a spot on the map: "a spot in the forest, two days north of Ulm" is Spot of a ground ("in the forest") and a walk ("two days north
    //   of Ulm"), the walk of a way ("north") and a city
    public const string Spot = "id:rw.quests.word.spot";
    public const string SpotElsewhere = "id:rw.quests.word.spot-elsewhere";
    public const string SpotShort = "id:rw.quests.word.spot-short";
    public const string SpotHalfDay = "id:rw.quests.word.spot-half-day";
    public const string SpotDay = "id:rw.quests.word.spot-day";
    public const string SpotDays = "id:rw.quests.word.spot-days";

    /// <summary>The ground of a spot, as the words after "a spot".</summary>
    public static string Ground(SpotGround ground) => ground switch
    {
        SpotGround.Woods => "id:rw.quests.word.spot-woods",
        SpotGround.Marsh => "id:rw.quests.word.spot-marsh",
        SpotGround.Heath => "id:rw.quests.word.spot-heath",
        SpotGround.Hills => "id:rw.quests.word.spot-hills",
        SpotGround.Mountains => "id:rw.quests.word.spot-mountains",
        SpotGround.Road => "id:rw.quests.word.spot-road",
        _ => "id:rw.quests.word.spot-open",
    };

    /// <summary>One of the eight ways of the compass.</summary>
    public static string Way(SpotWay way) => way switch
    {
        SpotWay.East => "id:rw.quests.word.way-east",
        SpotWay.SouthEast => "id:rw.quests.word.way-south-east",
        SpotWay.South => "id:rw.quests.word.way-south",
        SpotWay.SouthWest => "id:rw.quests.word.way-south-west",
        SpotWay.West => "id:rw.quests.word.way-west",
        SpotWay.NorthWest => "id:rw.quests.word.way-north-west",
        SpotWay.North => "id:rw.quests.word.way-north",
        _ => "id:rw.quests.word.way-north-east",
    };
}

/// <summary>
/// The $-words of a mod's quests (docs/MODS.md "Quest details"): for a quest <c>delivery</c>, <c>$deliveryGiver</c>,
/// <c>$deliveryFrom</c>, <c>$deliveryDestination</c>, <c>$deliveryReward</c> and <c>$deliveryDays</c>. A quest has the words of the
/// details it declares, and always the days; any other $-name is not a quest's word and stays as it is written.
/// </summary>
/// <remarks>
/// New code (no original). Reading a word changes nothing and draws nothing. Until the quest has started, and in a game where it
/// started before its mod had details, a word is a neutral phrase ("someone", "a place").
/// </remarks>
public static class QuestWords
{
    public const string Giver = "Giver";
    public const string From = "From";
    public const string Destination = "Destination";
    public const string Reward = "Reward";
    public const string Days = "Days";

    /// <summary>The five endings of the words, as the Workshop lists them.</summary>
    public static IReadOnlyList<string> Endings { get; } = [Giver, From, Destination, Reward, Days];

    /// <summary>Whether <paramref name="quest"/> has the word that ends so (it declares that detail).</summary>
    public static bool Has(QuestDeclaration quest, string ending)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return ending switch
        {
            Giver => quest.Giver is not null,
            From => quest.HasDetails,
            Destination => quest.Destination is not null,
            Reward => quest.Reward is not null,
            Days => true,
            _ => false,
        };
    }

    /// <summary>The quest and the ending of a $-word (<paramref name="name"/> without its $), or null when it is no word of these quests.</summary>
    public static (QuestDeclaration Quest, string Ending)? Find(IReadOnlyList<QuestDeclaration> quests, string name)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(name);
        foreach (var ending in Endings.Where(e => name.EndsWith(e, StringComparison.Ordinal)))
        {
            if (quests.FirstOrDefault(q => q.Id.Length == name.Length - ending.Length && name.StartsWith(q.Id, StringComparison.Ordinal)) is { } quest
                && Has(quest, ending))
            {
                return (quest, ending);
            }
        }
        return null;
    }

    /// <summary>The words of a running card's own mod (<see cref="CardContext.ModWord"/>), or null for a mod without quests.</summary>
    public static Func<string, string?>? For(IReadOnlyList<QuestDeclaration> quests, CardContext c) =>
        quests.Count == 0 ? null
        : name => Find(quests, name) is var (quest, ending) ? Value(quest, ending, quest.Progress(c), QuestDeclaration.Now(c), QuestSpeech.Of(c)) : null;

    /// <summary>
    /// A title or a journal entry with the quest words filled in, and nothing else: every other $ stays as written, as these texts
    /// always were.
    /// </summary>
    /// <param name="value">What a $-word is (its name without the $), or null: leave it as it is.</param>
    public static string Fill(string text, Func<string, string?> value)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(value);
        var result = new System.Text.StringBuilder(text.Length);
        for (var i = 0; i < text.Length;)
        {
            var end = i + 1;
            while (text[i] == '$' && end < text.Length && char.IsAsciiLetterOrDigit(text[end]))
            {
                end++;
            }
            result.Append(end > i + 1 && value(text[(i + 1)..end]) is { } words ? words : text[i..end]);
            i = end;
        }
        return result.ToString();
    }

    /// <summary>The words now for one of a quest's $-words.</summary>
    /// <param name="progress">The quest in this game, or null: not started.</param>
    /// <param name="hour">The game's hour (<see cref="ModStates.HourNumber"/>).</param>
    public static string Value(QuestDeclaration quest, string ending, ModQuest? progress, int hour, QuestSpeech speech)
    {
        ArgumentNullException.ThrowIfNull(speech);
        var details = progress?.Details;
        return ending switch
        {
            Giver => GiverName(quest, details, speech) ?? speech.Words(GameText.Of(QuestWordTexts.Someone)),
            From => FromName(details, speech) ?? speech.Words(GameText.Of(QuestWordTexts.APlace)),
            Destination => DestinationName(details, speech) ?? speech.Words(GameText.Of(QuestWordTexts.APlace)),
            Reward => RewardList(quest, details, speech) ?? speech.Words(GameText.Of(QuestWordTexts.AReward)),
            _ => DaysWords(quest, progress, hour, speech),
        };
    }

    /// <summary>The giver's name: the mod's own (in its translation when it has one), or the one drawn; null when not known.</summary>
    public static string? GiverName(QuestDeclaration quest, ModQuestDetails? details, QuestSpeech speech)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(speech);
        if (details is null || quest.Giver is not { } giver)
        {
            return null;
        }
        if (giver.Name is { } own)
        {
            return speech.ModText(ModTextKeys.QuestGiver(quest.Mod, quest.Id)) is { } words ? TextCodes.FromTags(words) : own;
        }
        if (details.Giver is not { } drawn || !QuestGiver.Lists.TryGetValue(drawn.List, out var lists))
        {
            return null;
        }
        var names = lists.Zip(drawn.Names, speech.Name).Where(n => n.Length > 0).ToList();
        return names.Count == lists.Length ? string.Join(' ', names) : null;
    }

    /// <summary>Where the quest was given: a place's name, or the road near it; null when not known.</summary>
    public static string? FromName(ModQuestDetails? details, QuestSpeech speech)
    {
        ArgumentNullException.ThrowIfNull(speech);
        return details is not { From: >= 0 } ? null
            : details.OnRoad ? speech.Words(GameText.Of(QuestWordTexts.RoadNear, ("place", speech.PlaceOf(details, details.From))))
            : speech.PlaceOf(details, details.From);
    }

    /// <summary>
    /// The destination's name, or null for none: a place's, or where a spot on the map is. While the party is in another land only that land
    /// is told of a spot: the ways to it are told from the map the party is on.
    /// </summary>
    public static string? DestinationName(ModQuestDetails? details, QuestSpeech speech)
    {
        ArgumentNullException.ThrowIfNull(speech);
        return details?.Destination switch
        {
            ModQuestTarget.Place place => speech.PlaceOf((string?)null, place.Index),
            ModQuestTarget.OnAMap place => speech.Named?.Invoke(place.At),
            ModQuestTarget.Square square when square.Map != speech.Land =>
                speech.LandNamed?.Invoke(square.Map) is { } land ? speech.Words(GameText.Of(QuestWordTexts.SpotElsewhere, ("land", land))) : null,
            ModQuestTarget.Square square => speech.Spot(square.Column, square.Row) is { City: >= 0 } look ? SpotName(look, speech) : null,
            _ => null,
        };
    }

    /// <summary>A spot in words: "a spot in the forest, two days north of Ulm".</summary>
    private static string SpotName(SpotLook look, QuestSpeech speech)
    {
        var (way, place) = (("way", speech.Words(GameText.Of(QuestWordTexts.Way(look.Way)))), ("place", speech.Place(look.City)));
        var walk = speech.Words(look.Walk switch
        {
            SpotWalk.Short => GameText.Of(QuestWordTexts.SpotShort, way, place),
            SpotWalk.HalfDay => GameText.Of(QuestWordTexts.SpotHalfDay, way, place),
            SpotWalk.Day => GameText.Of(QuestWordTexts.SpotDay, way, place),
            _ => GameText.Of(QuestWordTexts.SpotDays, ("count", look.Days), way, place),
        });
        return speech.Words(GameText.Of(QuestWordTexts.Spot, ("ground", speech.Words(GameText.Of(QuestWordTexts.Ground(look.Ground)))), ("walk", walk)));
    }

    /// <summary>Whether an item of this type is an alchemist's component or a potion (the game's items 72 to 116 and the mods' new potions).</summary>
    public static bool IsSubstance(int type) => type is >= 109 and <= 153;

    /// <summary>What is promised, as a sentence names it: "7 florins, a lantern and a better name in Ulm"; null when nothing is known.</summary>
    public static string? RewardList(QuestDeclaration quest, ModQuestDetails? details, QuestSpeech speech)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(speech);
        if (quest.Reward is not { } reward || details?.Reward is not { } amounts)
        {
            return null;
        }
        var parts = new List<string>();
        if (amounts.Florins > 0)
        {
            parts.Add(speech.Money(Core.Economy.Money.From(amounts.Florins, 0, 0)));
        }
        if (reward.Item is { } item)
        {
            parts.Add(ItemWords(speech.Item(item), reward.ItemCount, speech.Substance(item), speech.Words));
        }
        if (reward.Fame > 0)
        {
            parts.Add(speech.Words(GameText.Of(QuestWordTexts.Fame)));
        }
        if (amounts.Reputation > 0 && details.From >= 0)
        {
            parts.Add(speech.Words(GameText.Of(QuestWordTexts.Standing, ("place", speech.PlaceOf(details, details.From)))));
        }
        return Joined(parts, speech.Words);
    }

    /// <summary>An item as a sentence names it, by its name: "a lantern", "two lanterns", "a measure of brimstone".</summary>
    public static string ItemWords(string name, int count, bool substance, Func<GameText, string> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return count == 1 ? words(GameText.Of(substance ? QuestWordTexts.Measure : QuestWordTexts.Item, ("item", name)))
            : words(GameText.Of(substance ? QuestWordTexts.Measures : QuestWordTexts.Items, ("item", name), ("count", count)));
    }

    /// <summary>The parts of a reward as one list, the last joined by "and"; null for none.</summary>
    public static string? Joined(IReadOnlyList<string> parts, Func<GameText, string> words)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(words);
        var list = parts.Count == 0 ? null : parts[0];
        for (var k = 1; k < parts.Count; k++)
        {
            list = words(GameText.Of(k < parts.Count - 1 ? QuestWordTexts.List : QuestWordTexts.And, ("a", list!), ("b", parts[k])));
        }
        return list;
    }

    // the days left; before the start the quest's own deadline; "some" when there is no deadline to count to
    private static string DaysWords(QuestDeclaration quest, ModQuest? progress, int hour, QuestSpeech speech)
    {
        var hours = progress is null ? quest.DeadlineHours : progress.DeadlineHour - hour;
        return progress is not null && progress.StatusAt(hour) != QuestStatus.Active ? "0"
            : hours is { } left ? ((left + Core.Time.GameDate.HoursPerDay - 1) / Core.Time.GameDate.HoursPerDay).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : speech.Words(GameText.Of(QuestWordTexts.SomeDays));
    }
}
