using System.Text.Json;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Rules;

namespace Darklands.Simulation.Mods;

/// <summary>
/// Somebody a mod's cards let join the party for a time (docs/MODS.md "Companions").
/// </summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="Id">
/// What the cards call him or her: the id in the mod's <c>companions</c>, or the full name of one who is not declared there. A saved game remembers
/// the companion by it.
/// </param>
/// <param name="Who">The name, the figure and the abilities.</param>
public sealed record ModCompanion(string Mod, string Id, Companion Who);

/// <summary>Whom a mod's conditions may ask for with <c>companion</c>.</summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="Ids">The ids of its <c>companions</c>.</param>
public sealed record CompanionNames(string Mod, IReadOnlyList<string> Ids);

/// <summary>Whom the played mods' cards let join the party, and whether they are still there.</summary>
/// <remarks>
/// New code (no original). A companion is a hired member of the game (<see cref="Companions"/>): the .SAV holds the member and the end of the time. What
/// is kept beside it, in the companion file, is only who has which mark (<see cref="ModState.Companions"/>), so a game played on without the mod simply
/// has a hired member whose time runs out. Asking draws no random number and changes nothing.
/// </remarks>
public static class ModCompanions
{
    /// <summary>
    /// Whether a companion of the mod is alive and with the party: the one called <paramref name="id"/>, or, with null, anybody a card of the mod let
    /// join. Not one whose time is up, though he or she says goodbye only when the party next goes to the map.
    /// </summary>
    public static bool AreWithTheParty(GameState state, string mod, string? id) =>
        MarksOf(state, mod, id).Any(mark => Companions.IsWithTheParty(state, mark));

    /// <summary>The marks a mod remembers for one companion, or for all of them (null).</summary>
    internal static IReadOnlyList<int> MarksOf(GameState state, string mod, string? id) =>
        !ModStates.All(state).TryGetValue(mod, out var memory) ? []
        : id is null ? [.. memory.Companions.Values]
        : memory.Companions.TryGetValue(id, out var mark) ? [mark] : [];

    /// <summary>Forgets the companions of a mod who are gone: nobody in the party has their mark any more, nor waits to say goodbye with it.</summary>
    internal static void ForgetTheGone(GameState state, string mod)
    {
        var companions = ModStates.Of(state, mod).Companions;
        foreach (var id in companions.Where(c => Companions.SlotOf(state, c.Value) < 0 && !Companions.IsToSayGoodbye(state, c.Value)).Select(c => c.Key).ToList())
        {
            companions.Remove(id);
        }
    }

    /// <summary>A mark for a new companion that no other has, a companion of a mod that is not played now included.</summary>
    internal static int NewMark(GameState state) => Companions.NewMark(state,
        ModStates.All(state).Values.SelectMany(m => m.Companions.Values).Concat(ModStates.Dormant(state).Values.SelectMany(MarksIn)));

    // the marks in the state of a mod that is not played now, as the companion file has it
    private static IEnumerable<int> MarksIn(string json)
    {
        using var saved = JsonDocument.Parse(json);
        return saved.RootElement.ValueKind == JsonValueKind.Object && saved.RootElement.TryGetProperty("companions", out var companions)
            && companions.ValueKind == JsonValueKind.Object
            ? [.. companions.EnumerateObject().Where(c => c.Value.ValueKind == JsonValueKind.Number && c.Value.TryGetInt32(out _)).Select(c => c.Value.GetInt32())]
            : [];
    }
}

public abstract partial record CardAction
{
    /// <summary>
    /// <c>joinParty</c>: somebody joins the party for <paramref name="ForHours"/> hours (null: until a card sends him or her away). One who is in the
    /// party already stays, with the time set anew. False when the party has no room, as when an item finds none.
    /// </summary>
    public sealed record JoinParty(ModCompanion Companion, int? ForHours) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            var state = c.State;
            ModCompanions.ForgetTheGone(state, Companion.Mod);
            var companions = ModStates.Of(state, Companion.Mod).Companions;
            // (one who lies dead or was left behind does not stay: he or she joins anew, when a place is free)
            if (companions.TryGetValue(Companion.Id, out var known))
            {
                if (Companions.IsWithTheParty(state, known))
                {
                    Companions.Stay(state, known, ForHours);
                    return true;
                }
                if (Companions.StayAfterAll(state, Companion.Who, known, ForHours))
                {
                    return true;
                }
            }
            var mark = ModCompanions.NewMark(state);
            if (Companions.Join(state, Companion.Who, ForHours, mark) < 0)
            {
                return false;
            }
            companions[Companion.Id] = mark;
            return true;
        }
    }

    /// <summary>
    /// <c>leaveParty</c>: the companion <paramref name="Id"/> of the mod leaves, or everybody its cards let join (null). As when the time is up, he or she says
    /// goodbye on the game's own card as the party next goes to the map; <paramref name="Quietly"/>, he or she is gone at once and the mod's card tells of it.
    /// </summary>
    public sealed record LeaveParty(string Mod, string? Id, bool Quietly) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            var state = c.State;
            foreach (var mark in ModCompanions.MarksOf(state, Mod, Id))
            {
                // (one who is dead or was left behind is not with the party: the game tells of that)
                // (nor is anybody asked twice to say goodbye; but quietly, one whose time is up already is gone at once too)
                var leaving = Companions.SlotToSayGoodbye(state, mark);
                var slot = Companions.IsWithTheParty(state, mark) ? Companions.SlotOf(state, mark) : leaving;
                // the last able one of a party does not vanish from under the card: he or she says goodbye, and the game ends as it does with the game's own
                if (Quietly && slot >= 0 && state.Party.Slots.Where((m, i) => i != slot && m.Status == Core.Characters.CharacterStatus.Able).Any())
                {
                    c.DeleteMember(slot);
                    state.HirelingCount = state.Events.Count(Core.Events.EventKinds.MemberTerm);
                }
                else if (slot >= 0 && leaving < 0)
                {
                    PartyRules.EndTerms(state, mark);
                }
            }
            ModCompanions.ForgetTheGone(state, Mod);
            return true;
        }
    }
}
