namespace Darklands.Simulation.Mods;

/// <summary>
/// The numbers the played mods' new cards run under (docs/MODS.md "How cards are found"). A new card's number in mod.json (366 and up) is
/// the mod's own: two mods made apart may both begin at 366. The game's table holds one card per number, so where two mods played together
/// use the same number, the first in the order keeps it and the other's card gets a number no played mod uses. A saved game, a text key
/// and a log line always name the mod and its own number, never the number of this run (<see cref="CardRegistry.IdOf"/>).
/// </summary>
// Not in the original: the 1.3 mods' new cards.
public sealed class ModCardNumbers
{
    private readonly Dictionary<(string Mod, int Card), int> _running = [];

    /// <summary>The number each card of the mods has in its own mod, by the mod's id and the card's name (docs/MODS.md "A card by its name").</summary>
    private readonly Dictionary<string, Dictionary<string, int>> _names = [];

    /// <summary>The ids of the mods, in the order they are played.</summary>
    private readonly List<string> _mods = [];

    private ModCardNumbers()
    {
    }

    /// <summary>Numbers the new cards of <paramref name="mods"/>, in their order. The same mods in the same order always get the same numbers.</summary>
    public static ModCardNumbers Of(IEnumerable<ModFolder> mods)
    {
        var numbers = new ModCardNumbers();
        var clashing = new List<(string Mod, int Card)>();
        var taken = new HashSet<int>();
        foreach (var mod in mods)
        {
            numbers._mods.Add(mod.Source.Id);
            numbers._names[mod.Source.Id] = mod.Cards.ToDictionary(c => c.Name, c => c.LocalNumber, StringComparer.OrdinalIgnoreCase);
            // (a number past the last a card may have stays as it is: the registry refuses it, and says so)
            foreach (var card in mod.Cards.Select(c => c.LocalNumber).Where(n => n > CardRegistry.LastOriginalCard))
            {
                if (taken.Add(card))
                {
                    numbers._running[(mod.Source.Id, card)] = card;
                }
                else
                {
                    clashing.Add((mod.Source.Id, card));
                }
            }
        }
        var free = CardRegistry.LastOriginalCard + 1;
        foreach (var card in clashing)
        {
            while (!taken.Add(free))
            {
                free++;
            }
            numbers._running[card] = free;
        }
        return numbers;
    }

    /// <summary>The number the mod's own new card runs under; a game card's number, or one the mod has no card of, is returned as it is.</summary>
    public int Of(string mod, int card) => _running.GetValueOrDefault((mod, card), card);

    /// <summary>
    /// The number of the card a mod's page names. A plain number above the game's is the mod's own card; when it has none of that number, it
    /// is another mod's (as before 1.3.0-rc2): one the mod names in its requires or loadAfter, else the only played mod with such a card.
    /// <c>"other-mod:366"</c> and <c>"other-mod:$Shrin00"</c> always say whose. Null when no card answers, or several do; <paramref name="why"/> then says it.
    /// </summary>
    public int? Resolve(ModFolder mod, CardTarget.Card target, out string? why)
    {
        why = null;
        var card = target.Number;
        if (target is { Mod: { } owner, Name: { } name })
        {
            if (_names.TryGetValue(owner, out var cards) && cards.TryGetValue(name, out var found))
            {
                return Of(owner, found);
            }
            why = $"leads to \"{owner}:{name}\", " + (_mods.Contains(owner) ? $"but {owner} has no card named {name}" : $"but no mod {owner} is played");
            return null;
        }
        if (target.Mod is { } named)
        {
            if (_running.TryGetValue((named, card), out var number))
            {
                return number;
            }
            why = $"leads to \"{named}:{card}\", " + (_mods.Contains(named) ? $"but {named} has no new card {card}" : $"but no mod {named} is played");
            return null;
        }
        if (card <= CardRegistry.LastOriginalCard)
        {
            return card;
        }
        if (_running.TryGetValue((mod.Source.Id, card), out var own))
        {
            return own;
        }
        var having = _mods.Where(id => _running.ContainsKey((id, card))).ToList();
        if (having.Where(mod.Info.Declares).ToList() is { Count: > 0 } declared)
        {
            having = declared;
        }
        if (having.Count == 1)
        {
            return _running[(having[0], card)];
        }
        why = having.Count == 0
            ? $"leads to card {card}, which no script of the game and no played mod defines"
            : $"leads to card {card}, which it does not have and {string.Join(" and ", having)} both have; write whose it is: \"{having[0]}:{card}\"";
        return null;
    }
}
