# A saint's own help

A mod's new saint ([MODS.md](../MODS.md#new-saints)) may have help of its own: what it gives when a prayer to it is heard,
written in `records/saints.json` as a list of **blocks**. Each block is how one of the game's own saints helps, run by the
same code that does it for that saint, the code that is checked against the 1992 game. This page lists them all.
A card can give the same help without a prayer, with the effect `saintHelps` ([MODS.md](../MODS.md#a-saints-help)).

## Why blocks

What a game saint does is the program's code, not a record: 136 small pieces, each checked against the original. A new
saint's help is put together from those pieces, with its own numbers, so it can only do what a game saint can do, and does
it exactly as the game does: under each rules preset, with the game's random draws, leaving the game's own state behind.
Every one of the game's 136 saints written out in blocks gives the same game and the same draws as praying to that saint
(127 of them in blocks of their own; nine, whose Fixed rules change more than one block can say or which start an event
not yet understood, as `{ "helpOf": "saint:N" }`). The Workshop's *Start from St. X's help* (a new saint's
*Help* tab) writes any of them out, to change.

## How a help is granted

* **In the order written.** The blocks are granted one after the other, each to whom the prayer is for (one member, or
  the party for a saint prayed for the whole party), and each draws its random numbers from the game's generator as the
  saint it comes from does, after the prayer's own draws. Two saints with the same blocks in another order draw in another
  order.
* **Whom it is for.** A saint with a base is prayed for as its base is (the base's `use`); without a base, as St. Januarius
  (saint 74): the member chosen on the character sheet.
* **The rules presets.** Most blocks are the same under every preset. Those whose game saints differ between the Original
  rules and the Fixed and Restored ones (`healBy`, `protect`, `virtueForAll`) follow the preset as those saints do; the table
  says what each gives under both. Classic and Original play give exactly the 1992 game's effect.
* **The saved game.** The `.SAV` is the 1992 game's file: it holds the game's 136 saints only. Where the game keys
  something running by a saint's number (the Fixed rules' fire protection), a new saint uses its base's number, or 74
  without a base. Everything else a block does is the game's own state (a timed raise, a healed wound, a standing, an item,
  money), which a game saved after the prayer keeps, with or without the mod.

## Conditions

```json
{ "if": "open-country", "help": [ { "sparedFromAmbush": 168 } ], "else": [ { "travelBlessing": true } ] }
```

A condition wraps any part of the help; `else` may be left out, and a condition cannot stand inside another. The conditions
are the game's own tests:

| condition | holds when | the game's use |
|---|---|---|
| `woman` | the one prayed for is a woman; a prayer for the whole party takes the `else` | the saints whose help is for women only |
| `able-woman` | the party has a woman able to receive it | St. Agnes (saint 2) |
| `open-country` | the party is not in a town or another place | the test the saints that give standing make before they give it to the nearest town |

A saint with a base and its own help has none of the base's conditions: a saint on saint 2 needs an able woman only when its
help says `able-woman`.

## The blocks

Attributes and skills are named as the cards name them (`Endurance`, `Strength`, `Agility`, `Perception`,
`Intelligence`, `Charisma`; `EdgedWeapons` ... `Woodwise`). A range `[least, most]` gives least to most; most must be
above least (the game's draw counts a range of one as two). The game's own uses are in brackets.

| block | what it gives | limits |
|---|---|---|
| `{ "raise": "<attribute>", "by": [a, b] }` | the attribute raised by a to b for a day | 1 to 60 (game 1 to 59) |
| `{ "raise": "<skill>", "by": [a, b], "hours": h }` | the skill raised by a to b for `hours` (24 when left out) | 1 to 150, hours 1 to 168 (game up to 139; 5, 10, 24) |
| `{ "raise": "WeaponSkills", "by": [a, b] }` | the skills of the weapons the member holds, for a day; `"by": n` the same n each time | 1 to 60 (game 6 to 59; St. Michael 20). For a prayer for the whole party it reaches nobody, as in the game |
| `{ "raise": "AllWeaponSkills", "by": [a, b] }` | each of the seven weapon skills, for a day | 1 to 60 (game 6 to 49) |
| `{ "raiseByVirtue": "<skill>" }` | the skill raised by 1 to 4 and a fifth of Virtue, for a day | (St. John Climacus) |
| `{ "lower": "<attribute>" or "WeaponSkills", "by": [a, b] }` | lowered for a day | 1 to 60 (game 4 to 24) |
| `{ "halve": "<attribute>" }` | lowered by half its most, for a day | (St. Paul, St. Peter) |
| `{ "atLeast": "<attribute>", "value": n }` | raised to n if it is below | 1 to 30 (game 9) |
| `{ "heal": "Strength" or "Endurance", "percent": p }` | p % of what is lost healed | 1 to 100 |
| `{ "healBy": "Strength" or "Endurance", "by": [a, b] }` | Fixed and Restored rules: healed by a to b, never above the most; Original: raised for a day, as the 1992 game does | 1 to 30 (game 4 to 10) |
| `{ "standing": [a, b] }` | the standing here (in the open country: at the nearest town) may rise by a to b − 1; both below 0, fall by \|a\| to \|b\| − 1 | \|b\| at least \|a\| + 2, at most 99 (game 10 to 60; −1, −5) |
| ... with `"onlyAt": ["city:N", ...]` | only when that town is one of these | (St. Florian, St. Hedwig) |
| ... with `"onlyIn": "city:N"` | only while the party is in that town itself | (St. Stephen) |
| ... with `"ifCarrying": "<kind>"` | only when the member carries such an item; in the open country it goes nowhere in the Original rules, as for St. Cecilia | (an instrument) |
| ... with `"atLearning": true` | only where the town has a monastery or a university | |
| `{ "bankers": [a, b] }` | the standing with the Fugger and the Medici each raised by a to b | 1 to 50 (game 20 to 39) |
| `{ "travelBlessing": true }` | the party's travel blessing for a day | |
| `{ "sparedFromAmbush": hours }` | the party spared ambushes here | 24 to 168 (game 168) |
| `{ "protect": "fire", "prayedFor": p, "others": o }` | Fixed and Restored: fire protection for about a day, p for the one prayed for, o for the others; Original: the 1992 game's charm bits only | 1 to 99 (game 30 to 90) |
| `{ "protect": "firewall", "value": v }` | Fixed and Restored: fire protection v for the party for about a day; Original: the firewall charm, for good | 1 to 99 (game 90) |
| `{ "protect": "missiles", "value": v }` | Fixed and Restored: armour against missiles for the one prayed for, a day; Original: on the charm byte, for good | 1 to 3 (game 2) |
| `{ "protect": "metal-armour", "value": v }` | Fixed and Restored: the party's metal armour v better, a day; Original: one charm point, for good | 1 to 30 (game 20) |
| `{ "protect": "animals", "value": v }` | Fixed and Restored: armour against wolves, boars, bears and spiders for the party, a day; Original: nothing | 1 to 3 (game 1) |
| `{ "protect": "arms-quality", "value": v }` | Fixed and Restored: the party's weapons and armour v better in battle, a day; Original: nothing | 1 to 30 (game 20) |
| `{ "protect": "fast-travel" }`, `{ "protect": "woods-travel" }` | Fixed and Restored: a week of faster travel, overland or through woods; Original: nothing | |
| `{ "mendArmour": n }` | everyone's body and limb armour n better in quality, for good | 1 to 20 (game 10) |
| `{ "give": "item:N", "ifNoneOf": "<kind>" }` | the game item given (`ifNoneOf`: only to a member who carries no such item) | items 0 to 116: weapons, armour, things, mounts, ingredients, potions; not papers, quest items or relics, which drive the game's quests |
| `{ "alms": [a, b] }` | a party with no florins and no groschen gets a to b groschen | 1 to 20 (game 3 to 9) |
| `{ "virtueForAll": n }` | everyone's Virtue raised to n, for a quarter of the purse | 1 to 40 (game 20) |
| `{ "lose": "<attribute>" or "Virtue", "points": n }` | a cost: n points lost (an attribute's current value, Virtue for good) | 1 to 5 (game 1) |
| `{ "teach": "saint:N" or "<mod>:<name>" }` | the member learns that saint: a game saint, or a new saint of the same mod | |
| `{ "if": ..., "help": [...], "else": [...] }` | a condition (above) | |
| `{ "helpOf": "saint:N" }` | the whole help of game saint N | |

Kinds of item (`ifCarrying`, `ifNoneOf`): `edged-weapon`, `impact-weapon`, `polearm`, `flail`, `hand-weapon`,
`thrown-weapon`, `bow`, `crossbow`, `missile-weapon`, `metal-armour`, `armour`, `shield`, `light`, `tool`, `instrument`,
`mount`. A help holds 24 blocks at most, those inside conditions counted. The mod check refuses a block it does not know, a
name or number out of its limits, and a saint without a base that leaves out one of its five numbers, each with the reason;
it notes (without refusing) an empty help, a saint that teaches itself, and the protections the Original rules give
differently or not at all, so a mod knows what its players get under each preset.


## A worked example: St. Wayfarer

The example mod `docs/mods/wayside-shrine` adds St. Wayfarer, a pilgrim's saint of the roads, taught at the shrine's candle:

```json
"help": [
  { "raise": "Endurance", "by": [4, 8] },
  { "raise": "Woodwise", "by": [10, 20] },
  { "if": "open-country",
    "help": [ { "raise": "Endurance", "by": [2, 5] }, { "raise": "Woodwise", "by": [5, 10] }, { "sparedFromAmbush": 168 } ],
    "else": [ { "travelBlessing": true } ] }
]
```

A prayer heard raises Endurance by 4 to 8 and Woodwise by 10 to 20 for a day. On the road (in the open country) it adds 2 to
5 Endurance and 5 to 10 Woodwise more and spares the party an ambush for a week; in a town it gives the travel blessing for
the road ahead instead. It keeps saint 81 as its base, so the numbers it does not give (most Divine Favor, base chance) are
that saint's, and saint 81 is what a saved game records for it. Its description says the same in a player's words.
