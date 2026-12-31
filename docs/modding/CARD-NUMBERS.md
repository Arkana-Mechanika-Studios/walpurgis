# The game's card numbers, for modders

<!-- Written by tests/Darklands.Workshop.Tests/ModdingTablesTests.cs from the code; do not edit by hand. To write it again:
     set DARKLANDS_WRITE_MODDING_TABLES=1 and run that test. -->

A card of a mod names the game's cards by number: where a page or an option leads (`next`, `otherwise`, `won` ...),
the card a saved game records in a new card's place (`savesAs`), and the game card an override replaces. The game's
cards are numbered 0 to 365; a mod's new cards take 366 and up ([MODS.md](../MODS.md#how-cards-are-found)). The names
below are our own: the card editor's words, or the name the program gives the card's script, in words. They are
not the game's text; the Workshop's *Story › Cards* page (and its *Copy from the game's cards…*) shows each card's
texts as your own game has them.

**savesAs.** Saved games keep the 1992 game's format, so a game saved on a card of a mod still loads in the 1992
game and without the mod: the save names one of the game's own cards in the new card's place. Pick the card the
party was at before: the travel map (12) for a card met on the road, the place's card for a card reached from a
line on its menu. The card editor offers the cards of the first table in its list, and any card marked *yes* by
number.

## The cards a mod names most

The card editor offers these in its lists (*Saved games record it as*, *Out of the card*) and as boxes above the
graph a way out is dropped on. The places are the ways in, where a mod's line may be added to the game's menu
(`"at"` of an attachment). *Lead to* says *from a place* where the card needs the party to be in a city, a village or
another place: in the open country the game goes back to the map instead ([MODS.md](../MODS.md#encounters)).

| Card | Our name | What it is | Lead to | savesAs |
|---|---|---|---|---|
| 12 | the travel map | not a card: the map the game goes back to between cards; the party goes on its way | yes | yes: a card met on the road; loaded without the mod, the party stands on the map where it was |
| 98 | the end of the game | not a card: the game ends | yes | no (the end of the game) |
| 2 | the city gate by day | the game's menu of the city gate by day; a way in (`"at": "cityGate"`) | from a place | yes: a card reached from its menu by day |
| 3 | the city gate by night | the game's menu of the city gate by night; a way in (`"at": "cityGate"`) | from a place | yes: a card reached from its menu by night |
| 18 | the city square by day | the game's menu of the city square by day; a way in (`"at": "citySquare"`) | from a place | yes: a card reached from its menu by day |
| 25 | the city square by night | the game's menu of the city square by night; a way in (`"at": "citySquare"`) | from a place | yes: a card reached from its menu by night |
| 6 | the main street by day | the game's menu of the main street by day; a way in (`"at": "mainStreet"`) | from a place | yes: a card reached from its menu by day |
| 8 | the main street by night | the game's menu of the main street by night; a way in (`"at": "mainStreet"`) | from a place | yes: a card reached from its menu by night |
| 29 | the inn by day | the game's menu of the inn by day; a way in (`"at": "inn"`) | from a place | yes: a card reached from its menu by day |
| 30 | the inn by night | the game's menu of the inn by night; a way in (`"at": "inn"`) | from a place | yes: a card reached from its menu by night |
| 52 | the church by day | the game's menu of the church by day; a way in (`"at": "church"`) | from a place | yes: a card reached from its menu by day |
| 53 | the church by night | the game's menu of the church by night; a way in (`"at": "church"`) | from a place | yes: a card reached from its menu by night |
| 133 | the village square | the game's menu of the village square, by day and by night; a way in (`"at": "villageSquare"`) | from a place | yes: a card reached from its menu |
| 21 | the market by day | the game's menu of the market by day; a way in (`"at": "marketplace"`) | from a place | yes: a card reached from its menu by day |
| 22 | the market by night | the game's menu of the market by night; a way in (`"at": "marketplace"`) | from a place | yes: a card reached from its menu by night |
| 9 | the side street by day | the game's menu of the side street by day; a way in (`"at": "sideStreet"`) | from a place | yes: a card reached from its menu by day |
| 10 | the side street by night | the game's menu of the side street by night; a way in (`"at": "sideStreet"`) | from a place | yes: a card reached from its menu by night |
| 19 | the church district | the game's menu of the church district, by day and by night; a way in (`"at": "churchDistrict"`) | from a place | yes: a card reached from its menu |
| 20 | the business district | the game's menu of the business district, by day and by night; a way in (`"at": "businessDistrict"`) | yes | yes: a card reached from its menu |
| 23 | the arms makers' quarter | the game's menu of the arms makers' quarter, by day and by night; a way in (`"at": "militaryQuarter"`) | from a place | yes: a card reached from its menu |
| 26 | the crafts quarter | the game's menu of the crafts quarter, by day and by night; a way in (`"at": "craftsQuarter"`) | from a place | yes: a card reached from its menu |
| 31 | the docks by day | the game's menu of the docks by day; a way in (`"at": "docks"`) | from a place | yes: a card reached from its menu by day |
| 32 | the docks by night | the game's menu of the docks by night; a way in (`"at": "docks"`) | yes | yes: a card reached from its menu by night |
| 35 | the slums | the game's menu of the slums, by day and by night; a way in (`"at": "slums"`) | yes | yes: a card reached from its menu |
| 33 | the city's grove by day | the game's menu of the city's grove by day; a way in (`"at": "grove"`) | yes | yes: a card reached from its menu by day |
| 34 | the city's grove by night | the game's menu of the city's grove by night; a way in (`"at": "grove"`) | yes | yes: a card reached from its menu by night |
| 27 | the city's fortress by day | the game's menu of the city's fortress by day; a way in (`"at": "fortress"`) | from a place | yes: a card reached from its menu by day |
| 28 | the city's fortress by night | the game's menu of the city's fortress by night; a way in (`"at": "fortress"`) | yes | yes: a card reached from its menu by night |
| 43 | the town hall by day | the game's menu of the town hall by day; a way in (`"at": "townHall"`) | from a place | yes: a card reached from its menu |
| 49 | the university | the game's menu of the university, by day and by night; a way in (`"at": "university"`) | yes | yes: a card reached from its menu |
| 54 | the city's monastery by day | the game's menu of the city's monastery by day; a way in (`"at": "cityMonastery"`) | from a place | yes: a card reached from its menu by day |
| 56 | the city's monastery by night | the game's menu of the city's monastery by night; a way in (`"at": "cityMonastery"`) | from a place | yes: a card reached from its menu by night |
| 242 | a castle's gate | the game's menu of a castle's gate, by day and by night; a way in (`"at": "castle"`) | yes | yes: a card reached from its menu |
| 245 | a country monastery's gate | the game's menu of a country monastery's gate, by day and by night; a way in (`"at": "countryMonastery"`) | from a place | yes: a card reached from its menu |

A page may also lead `"previous"` (back where the party came from) and, in an override, `"original"` (the game's own
card under it); a battle's results lead on by `won`, `fled`, `beaten` and `surrendered` ([MODS.md](../MODS.md#battles)).

## Every card number

*Lead to*: a page or an option may lead there (*from a place*: as above). *savesAs*: a new card may name it for saved games. *Override*: a mod
may replace it (`"overrides": true`). A number the game has no card for is refused for all three (the mod check
says so, and the mod is not played).

| Card | Hex | Our name | Lead to | savesAs | Override |
|---|---|---|---|---|---|
| 0 | 0x00 | Initial test card | from a place | yes | yes |
| 1 | 0x01 | Challenged by the watch | from a place | yes | yes |
| 2 | 0x02 | the city gate by day | from a place | yes | yes |
| 3 | 0x03 | the city gate by night | from a place | yes | yes |
| 4 | 0x04 | City outskirts | from a place | yes | yes |
| 5 | 0x05 | Battle stand in | from a place | yes | yes |
| 6 | 0x06 | the main street by day | from a place | yes | yes |
| 7 | 0x07 | Show the last card text | yes | yes | yes |
| 8 | 0x08 | the main street by night | from a place | yes | yes |
| 9 | 0x09 | the side street by day | from a place | yes | yes |
| 10 | 0x0A | the side street by night | from a place | yes | yes |
| 11 | 0x0B | Recovery camp | from a place | yes | yes |
| 12 | 0x0C | the travel map | yes | yes | no (not a card the game runs) |
| 13 | 0x0D | City dungeon | from a place | yes | yes |
| 14 | 0x0E | City walls by day | from a place | yes | yes |
| 15 | 0x0F | City walls by night | from a place | yes | yes |
| 16 | 0x10 | Revolution house by day | from a place | yes | yes |
| 17 | 0x11 | Revolution house at night | from a place | yes | yes |
| 18 | 0x12 | the city square by day | from a place | yes | yes |
| 19 | 0x13 | the church district | from a place | yes | yes |
| 20 | 0x14 | the business district | yes | yes | yes |
| 21 | 0x15 | the market by day | from a place | yes | yes |
| 22 | 0x16 | the market by night | from a place | yes | yes |
| 23 | 0x17 | the arms makers' quarter | from a place | yes | yes |
| 24 | 0x18 | Physicians house | from a place | yes | yes |
| 25 | 0x19 | the city square by night | from a place | yes | yes |
| 26 | 0x1A | the crafts quarter | from a place | yes | yes |
| 27 | 0x1B | the city's fortress by day | from a place | yes | yes |
| 28 | 0x1C | the city's fortress by night | yes | yes | yes |
| 29 | 0x1D | the inn by day | from a place | yes | yes |
| 30 | 0x1E | the inn by night | from a place | yes | yes |
| 31 | 0x1F | the docks by day | from a place | yes | yes |
| 32 | 0x20 | the docks by night | yes | yes | yes |
| 33 | 0x21 | the city's grove by day | yes | yes | yes |
| 34 | 0x22 | the city's grove by night | yes | yes | yes |
| 35 | 0x23 | the slums | yes | yes | yes |
| 36 | 0x24 | Footpads | yes | yes | yes |
| 37 | 0x25 | Clothmakers street | from a place | yes | yes |
| 38 | 0x26 | Clothmakers street at night | from a place | yes | yes |
| 39 | 0x27 | Merchants proposal | yes | yes | yes |
| 40 | 0x28 | Foreign merchant offer | yes | yes | yes |
| 41 | 0x29 | Party at the inn | yes | yes | yes |
| 42 | 0x2A | Village graveyard | yes | yes | yes |
| 43 | 0x2B | the town hall by day | from a place | yes | yes |
| 44 | 0x2C | Locked council hall | yes | yes | yes |
| 45 | 0x2D | Mine village | yes | yes | yes |
| 46 | 0x2E | Mine cleared | yes | yes | yes |
| 47 | 0x2F | City wall sally port | from a place | yes | yes |
| 48 | 0x30 | Mine pit trap | yes | yes | yes |
| 49 | 0x31 | the university | yes | yes | yes |
| 50 | 0x32 | Cathedral by day | from a place | yes | yes |
| 51 | 0x33 | Cathedral at night | from a place | yes | yes |
| 52 | 0x34 | the church by day | from a place | yes | yes |
| 53 | 0x35 | the church by night | from a place | yes | yes |
| 54 | 0x36 | the city's monastery by day | from a place | yes | yes |
| 55 | 0x37 | Handbill thugs | from a place | yes | yes |
| 56 | 0x38 | the city's monastery by night | from a place | yes | yes |
| 57 | 0x39 | Library of saints | yes | yes | yes |
| 58 | 0x3A | Leaving by the gate | from a place | yes | yes |
| 59 | 0x3B | Leaving by the wall | from a place | yes | yes |
| 60 | 0x3C | Night watch | from a place | yes | yes |
| 61 | 0x3D | Gargoyles attack | yes | yes | yes |
| 62 | 0x3E | Merchant placeholder | yes | yes | yes |
| 63 | 0x3F | Trading house placeholder | yes | yes | yes |
| 64 | 0x40 | Trading house placeholder | yes | yes | yes |
| 65 | 0x41 | Wild hunt | yes | yes | yes |
| 66 | 0x42 | Apothecary placeholder | yes | yes | yes |
| 67 | 0x43 | Fugger bank | from a place | yes | yes |
| 68 | 0x44 | Fugger house placeholder | yes | yes | yes |
| 69 | 0x45 | Medici bank | from a place | yes | yes |
| 70 | 0x46 | Medici house placeholder | yes | yes | yes |
| 71 | 0x47 | Hanseatic league | from a place | yes | yes |
| 72 | 0x48 | Hanse house placeholder | yes | yes | yes |
| 73 | 0x49 | Pawnshop placeholder | yes | yes | yes |
| 74 | 0x4A | Pawnshop placeholder | yes | yes | yes |
| 75 | 0x4B | Blacksmiths guild | from a place | yes | yes |
| 76 | 0x4C | Blacksmiths guild at night | from a place | yes | yes |
| 77 | 0x4D | Soldiers street | yes | yes | yes |
| 78 | 0x4E | Soldiers placeholder | yes | yes | yes |
| 79 | 0x4F | Swordsmiths guild | from a place | yes | yes |
| 80 | 0x50 | Swordsmiths guild at night | from a place | yes | yes |
| 81 | 0x51 | Armorers guild | from a place | yes | yes |
| 82 | 0x52 | Armorers guild at night | from a place | yes | yes |
| 83 | 0x53 | Alchemist formula seller | yes | yes | yes |
| 84 | 0x54 | Escorting the rebel leaders | from a place | yes | yes |
| 85 | 0x55 | Bowyers guild | from a place | yes | yes |
| 86 | 0x56 | Bowyers guild at night | from a place | yes | yes |
| 87 | 0x57 | Artificers guild | from a place | yes | yes |
| 88 | 0x58 | Artificers guild at night | from a place | yes | yes |
| 89 | 0x59 | Alchemists shop | from a place | yes | yes |
| 90 | 0x5A | Arrival by boat | from a place | yes | yes |
| 91 | 0x5B | Dwarfs pit traps | yes | yes | yes |
| 92 | 0x5C | Riddle door | yes | yes | yes |
| 93 | 0x5D | Jewelers guild | from a place | yes | yes |
| 94 | 0x5E | Jewelers guild at night | from a place | yes | yes |
| 95 | 0x5F | Sneaking through the hall | yes | yes | yes |
| 96 | 0x60 | Victory celebration | from a place | yes | yes |
| 97 | 0x61 | Choose where to sneak | yes | yes | yes |
| 98 | 0x62 | the end of the game | yes | no (the end of the game) | no (not a card the game runs) |
| 99 | 0x63 | Climbing the wall past the guards | yes | yes | yes |
| 100 | 0x64 | City wall in the day | yes | yes | yes |
| 101 | 0x65 | City roofs by moonlight | yes | yes | yes |
| 102 | 0x66 | City news | yes | yes | yes |
| 103 | 0x67 | Special job rumors | yes | yes | yes |
| 104 | 0x68 | Angry bailiff | yes | yes | yes |
| 105 | 0x69 | Assassins ambush | yes | yes | yes |
| 106 | 0x6A | Guild masters audience | from a place | yes | yes |
| 107 | 0x6B | Thugs at the guildhouse | from a place | yes | yes |
| 108 | 0x6C | Night in the guild leaders house | from a place | yes | yes |
| 109 | 0x6D | Official notices | from a place | yes | yes |
| 110 | 0x6E | Affairs elsewhere | yes | yes | yes |
| 111 | 0x6F | Convincing the cleric | from a place | yes | yes |
| 112 | 0x70 | Consider the rebel plan | yes | yes | yes |
| 113 | 0x71 | Riddle door | yes | yes | yes |
| 114 | 0x72 | Renewing acquaintances | yes | yes | yes |
| 115 | 0x73 | Before the city walls | from a place | yes | yes |
| 116 | 0x74 | Faction leaders recruitment | from a place | yes | yes |
| 117 | 0x75 | City barracks | yes | yes | yes |
| 118 | 0x76 | Soldiers closing in at the wall | from a place | yes | yes |
| 119 | 0x77 | Sally port in the city wall | from a place | yes | yes |
| 120 | 0x78 | City gate in wartime | from a place | yes | yes |
| 121 | 0x79 | Faction planning session | from a place | yes | yes |
| 122 | 0x7A | Chased by the city guard | from a place | yes | yes |
| 123 | 0x7B | Rebel mob in the streets | from a place | yes | yes |
| 124 | 0x7C | Faction leaders homes | yes | yes | yes |
| 125 | 0x7D | Cloaked kidnapper on the road | yes | yes | yes |
| 126 | 0x7E | Kidnappers camp at night | yes | yes | yes |
| 127 | 0x7F | Friar selling pardons | yes | yes | yes |
| 128 | 0x80 | Guards arrest the rebel leader | from a place | yes | yes |
| 129 | 0x81 | Church sanctuary | from a place | yes | yes |
| 130 | 0x82 | Panicked flight from the city | yes | yes | yes |
| 131 | 0x83 | Priest visits the cell | from a place | yes | yes |
| 132 | 0x84 | Prove your worth to the lord | from a place | yes | yes |
| 133 | 0x85 | the village square | from a place | yes | yes |
| 134 | 0x86 | Village schulz | from a place | yes | yes |
| 135 | 0x87 | Village smithy | yes | yes | yes |
| 136 | 0x88 | Abandoned hamlet | yes | yes | yes |
| 137 | 0x89 | Old womans lodging | from a place | yes | yes |
| 138 | 0x8A | Witch cult village | yes | yes | yes |
| 139 | 0x8B | Village chapel | yes | yes | yes |
| 140 | 0x8C | Before the magistrate | from a place | yes | yes |
| 141 | 0x8D | Public execution | from a place | yes | yes |
| 142 | 0x8E | Cult altar on the hill | yes | yes | yes |
| 143 | 0x8F | Cultist sacrifice | yes | yes | yes |
| 144 | 0x90 | Robber knight task offered | yes | yes | yes |
| 145 | 0x91 | Robber knight task rewarded | yes | yes | yes |
| 146 | 0x92 | Robber knights men | yes | yes | yes |
| 147 | 0x93 | Robber knights tower | from a place | yes | yes |
| 148 | 0x94 | Inside the robber knights tower | from a place | yes | yes |
| 149 | 0x95 | Robber knights audience | from a place | yes | yes |
| 150 | 0x96 | Dragon tidings | from a place | yes | yes |
| 151 | 0x97 | Dragon blighted land | yes | yes | yes |
| 152 | 0x98 | Blasted land | yes | yes | yes |
| 153 | 0x99 | Dragons lair | yes | yes | yes |
| 154 | 0x9A | Witches summoning the dragon | yes | yes | yes |
| 155 | 0x9B | Rival dragon slayer | yes | yes | yes |
| 156 | 0x9C | Witches of the blight | yes | yes | yes |
| 157 | 0x9D | Dragons maiden contest | yes | yes | yes |
| 158 | 0x9E | Thief of the dragons hoard | yes | yes | yes |
| 159 | 0x9F | Dwarf at the dragons door | yes | yes | yes |
| 160 | 0xA0 | Wolf pack on the trail | yes | yes | yes |
| 161 | 0xA1 | Peasants demand a maiden | yes | yes | yes |
| 162 | 0xA2 | Maiden at the stake | yes | yes | yes |
| 163 | 0xA3 | Mad priest of the hoard | yes | yes | yes |
| 164 | 0xA4 | Dragon on the cliff | yes | yes | yes |
| 165 | 0xA5 | Wild boars charge | yes | yes | yes |
| 166 | 0xA6 | Traveling alchemist trade | yes | yes | yes |
| 167 | 0xA7 | Alchemists robber pavilion | yes | yes | yes |
| 168 | 0xA8 | Wild hunt quarry | yes | yes | yes |
| 169 | 0xA9 | Holzfrau saint advice | yes | yes | yes |
| 170 | 0xAA | Inn retire or recruit | yes | yes | yes |
| 171 | 0xAB | City leaving direction | yes | yes | yes |
| 172 | 0xAC | Random monster from the slime | yes | yes | yes |
| 173 | 0xAD | Merchants special reward | yes | yes | yes |
| 174 | 0xAE | City news and gossip | from a place | yes | yes |
| 175 | 0xAF | Schrats magic fruit | yes | yes | yes |
| 176 | 0xB0 | Devils bridge village | yes | yes | yes |
| 177 | 0xB1 | Devils bridge crossing | from a place | yes | yes |
| 178 | 0xB2 | Shell game swindler | yes | yes | yes |
| 179 | 0xB3 | Imperial messenger on the road | yes | yes | yes |
| 180 | 0xB4 | Convent infirmary | yes | yes | yes |
| 181 | 0xB5 | Alchemy mishap | yes | yes | yes |
| 182 | 0xB6 | City lords reward | from a place | yes | yes |
| 183 | 0xB7 | Arresting the rebels | from a place | yes | yes |
| 184 | 0xB8 | Rebels rally the crowd | from a place | yes | yes |
| 185 | 0xB9 | Rebel march | from a place | yes | yes |
| 186 | 0xBA | Rebels before the fortress | from a place | yes | yes |
| 187 | 0xBB | Rebels before the council hall | from a place | yes | yes |
| 188 | 0xBC | Siege of the city lord | from a place | yes | yes |
| 189 | 0xBD | Rebel leaders arrested | yes | yes | yes |
| 190 | 0xBE | Revolution starts | yes | yes | yes |
| 191 | 0xBF | City politics gossip | from a place | yes | yes |
| 192 | 0xC0 | Swaying a merchant leader | yes | yes | yes |
| 193 | 0xC1 | Merchants of the city | from a place | yes | yes |
| 194 | 0xC2 | Foreign traders | from a place | yes | yes |
| 195 | 0xC3 | Knight on the road | yes | yes | yes |
| 196 | 0xC4 | Unfinished city gate | yes | yes | yes |
| 197 | 0xC5 | Riddle door | yes | yes | yes |
| 198 | 0xC6 | Dwarf door of three faces | yes | yes | yes |
| 199 | 0xC7 | Dwarf door of numerals | yes | yes | yes |
| 200 | 0xC8 | Riddle door | yes | yes | yes |
| 201 | 0xC9 | Riddle door | yes | yes | yes |
| 202 | 0xCA | Riddle door | yes | yes | yes |
| 203 | 0xCB | Riddle door | yes | yes | yes |
| 204 | 0xCC | Riddle door | yes | yes | yes |
| 205 | 0xCD | Riddle door | yes | yes | yes |
| 206 | 0xCE | Riddle door | yes | yes | yes |
| 207 | 0xCF | Riddle door | yes | yes | yes |
| 208 | 0xD0 | Riddle door | yes | yes | yes |
| 209 | 0xD1 | Riddle door | yes | yes | yes |
| 210 | 0xD2 | Riddle door | yes | yes | yes |
| 211 | 0xD3 | Riddle door | yes | yes | yes |
| 212 | 0xD4 | Riddle door | yes | yes | yes |
| 213 | 0xD5 | Riddle door | yes | yes | yes |
| 214 | 0xD6 | Riddle door | yes | yes | yes |
| 215 | 0xD7 | Riddle door | yes | yes | yes |
| 216 | 0xD8 | Riddle door | yes | yes | yes |
| 217 | 0xD9 | Riddle door | yes | yes | yes |
| 218 | 0xDA | Riddle door | yes | yes | yes |
| 219 | 0xDB | Riddle door | yes | yes | yes |
| 220 | 0xDC | Riddle door | yes | yes | yes |
| 221 | 0xDD | Riddle door | yes | yes | yes |
| 222 | 0xDE | Riddle door | yes | yes | yes |
| 223 | 0xDF | Riddle door | yes | yes | yes |
| 224 | 0xE0 | Riddle door | yes | yes | yes |
| 225 | 0xE1 | Riddle door | yes | yes | yes |
| 226 | 0xE2 | Riddle door | yes | yes | yes |
| 227 | 0xE3 | Dwarf wants potions | yes | yes | yes |
| 228 | 0xE4 | Dwarf stone box | yes | yes | yes |
| 229 | 0xE5 | Dwarf king | yes | yes | yes |
| 230 | 0xE6 | Dwarf kings red cap | yes | yes | yes |
| 231 | 0xE7 | Friendly dwarf | yes | yes | yes |
| 232 | 0xE8 | Stone crucifix | yes | yes | yes |
| 233 | 0xE9 | Source of the horrors | yes | yes | yes |
| 234 | 0xEA | Surly dwarf | yes | yes | yes |
| 235 | 0xEB | Kobold envoy | yes | yes | yes |
| 236 | 0xEC | Golden door | yes | yes | yes |
| 237 | 0xED | Rusty iron door | yes | yes | yes |
| 238 | 0xEE | Giant slavemaster | yes | yes | yes |
| 239 | 0xEF | Kobolds human leader | yes | yes | yes |
| 240 | 0xF0 | Bear cave | yes | yes | yes |
| 241 | 0xF1 | Member takes leave | yes | yes | yes |
| 242 | 0xF2 | a castle's gate | yes | yes | yes |
| 243 | 0xF3 | Guest of the castle lord | from a place | yes | yes |
| 244 | 0xF4 | Night assault on the keep | from a place | yes | yes |
| 245 | 0xF5 | a country monastery's gate | from a place | yes | yes |
| 246 | 0xF6 | Abbots clerk | yes | yes | yes |
| 247 | 0xF7 | Night visitor in the cell | yes | yes | yes |
| 248 | 0xF8 | Hermits glade | yes | yes | yes |
| 249 | 0xF9 | Lonely mountain lake | yes | yes | yes |
| 250 | 0xFA | Small cave under the ledge | yes | yes | yes |
| 251 | 0xFB | Wayside shrine of our lady | yes | yes | yes |
| 252 | 0xFC | Dwarf in the cliff | yes | yes | yes |
| 253 | 0xFD | Dwarfs poison mist | yes | yes | yes |
| 254 | 0xFE | Pagan altar on the hill | yes | yes | yes |
| 255 | 0xFF | Unfinished mc guffin site | yes | yes | yes |
| 256 | 0x100 | Crypt under the ruined church | yes | yes | yes |
| 257 | 0x101 | Merchant house offices | yes | yes | yes |
| 258 | 0x102 | Bandit ambush on the road | yes | yes | yes |
| 259 | 0x103 | Mercenary bandit ambush | yes | yes | yes |
| 260 | 0x104 | Merchant caravan on the road | yes | yes | yes |
| 261 | 0x105 | Caravan under attack | yes | yes | yes |
| 262 | 0x106 | Pilgrims on the road | yes | yes | yes |
| 263 | 0x107 | Refugees from the plague | yes | yes | yes |
| 264 | 0x108 | Bishops road tithe | yes | yes | yes |
| 265 | 0x109 | Unfinished bandit encounter | yes | yes | yes |
| 266 | 0x10A | Army on the march | yes | yes | yes |
| 267 | 0x10B | Unfinished army scouts | yes | yes | yes |
| 268 | 0x10C | North sea voyage | yes | yes | yes |
| 269 | 0x10D | Western baltic voyage | yes | yes | yes |
| 270 | 0x10E | Eastern baltic voyage | yes | yes | yes |
| 271 | 0x10F | Road out of the empire | yes | yes | yes |
| 272 | 0x110 | Riverboat landing | yes | yes | yes |
| 273 | 0x111 | Tatzelwurm pack | yes | yes | yes |
| 274 | 0x112 | Giant spider nest | yes | yes | yes |
| 275 | 0x113 | Schrats in the forest | yes | yes | yes |
| 276 | 0x114 | Storm at sea | yes | yes | yes |
| 277 | 0x115 | Walled city approach | yes | yes | yes |
| 278 | 0x116 | Peat bog | yes | yes | yes |
| 279 | 0x117 | Blizzard | yes | yes | yes |
| 280 | 0x118 | Hermit by the fire | yes | yes | yes |
| 281 | 0x119 | Hussite band | yes | yes | yes |
| 282 | 0x11A | River pirates at night | yes | yes | yes |
| 283 | 0x11B | Tidal flood in the marshes | yes | yes | yes |
| 284 | 0x11C | Flood saints second list | yes | yes | yes |
| 285 | 0x11D | Flood saints third list | yes | yes | yes |
| 286 | 0x11E | Prison cells rescue | from a place | yes | yes |
| 287 | 0x11F | Outside the prison | from a place | yes | yes |
| 288 | 0x120 | Companion released | yes | yes | yes |
| 289 | 0x121 | Rescue at the execution | yes | yes | yes |
| 290 | 0x122 | Hut of the blonde woman | yes | yes | yes |
| 291 | 0x123 | Witch at your mercy | yes | yes | yes |
| 292 | 0x124 | Astrologers manor | yes | yes | yes |
| 293 | 0x125 | Astrologers visions | yes | yes | yes |
| 294 | 0x126 | Called in a dream | yes | yes | yes |
| 295 | 0x127 | Templars burning a friar | yes | yes | yes |
| 296 | 0x128 | Bound at the stake | yes | yes | yes |
| 297 | 0x129 | Templar graveyard | yes | yes | yes |
| 298 | 0x12A | Templar fortress gate | yes | yes | yes |
| 299 | 0x12B | Templar writing desk | yes | yes | yes |
| 300 | 0x12C | Imprisoned monk | yes | yes | yes |
| 301 | 0x12D | Eerie fountain | yes | yes | yes |
| 302 | 0x12E | Fortress guardpost | yes | yes | yes |
| 303 | 0x12F | Captured after defeat | yes | yes | yes |
| 304 | 0x130 | Boneless skeleton | yes | yes | yes |
| 305 | 0x131 | Fortress dungeon cell | yes | yes | yes |
| 306 | 0x132 | Templar jailers | yes | yes | yes |
| 307 | 0x133 | Templar door guard | yes | yes | yes |
| 308 | 0x134 | Templar password | yes | yes | yes |
| 309 | 0x135 | Bloodstained chest | yes | yes | yes |
| 310 | 0x136 | Hall of horns | yes | yes | yes |
| 311 | 0x137 | Tilting floor trap | yes | yes | yes |
| 312 | 0x138 | Demon prince and the sealed book | yes | yes | yes |
| 313 | 0x139 | Witch priest ordination | yes | yes | yes |
| 314 | 0x13A | Pile of burned books | yes | yes | yes |
| 315 | 0x13B | Overheard preceptor | yes | yes | yes |
| 316 | 0x13C | Preceptor of the templars | yes | yes | yes |
| 317 | 0x13D | Blighted witch ritual site | yes | yes | yes |
| 318 | 0x13E | Sabbat fair from the hill | yes | yes | yes |
| 319 | 0x13F | Ambush on the pilgrim path | yes | yes | yes |
| 320 | 0x140 | Sentry wolf at the watchfire | yes | yes | yes |
| 321 | 0x141 | Wolves at the watchfire chain | yes | yes | yes |
| 322 | 0x142 | High sabbat field | yes | yes | yes |
| 323 | 0x143 | Sabbat feast kitchen | yes | yes | yes |
| 324 | 0x144 | Sabbat mock baptism | yes | yes | yes |
| 325 | 0x145 | Sabbat broomstick riders | yes | yes | yes |
| 326 | 0x146 | Sabbat altar preparation | yes | yes | yes |
| 327 | 0x147 | Sabbat night before the ceremony | yes | yes | yes |
| 328 | 0x148 | Sabbat field | yes | yes | yes |
| 329 | 0x149 | Sabbat finished altar | yes | yes | yes |
| 330 | 0x14A | Sabbat summoning | yes | yes | yes |
| 331 | 0x14B | Sabbat witch feast | yes | yes | yes |
| 332 | 0x14C | First seal broken | yes | yes | yes |
| 333 | 0x14D | Innocents at the witches feast | yes | yes | yes |
| 334 | 0x14E | Woken after the sabbat | yes | yes | yes |
| 335 | 0x14F | Suspicious stranger | yes | yes | yes |
| 336 | 0x150 | Stranger brings a mob | yes | yes | yes |
| 337 | 0x151 | Collectors commission | yes | yes | yes |
| 338 | 0x152 | Collector receives the item | yes | yes | yes |
| 339 | 0x153 | Dwarf and kobold statues | yes | yes | yes |
| 340 | 0x154 | Missing patriarch door | yes | yes | yes |
| 341 | 0x155 | Realm that belongs not door | yes | yes | yes |
| 342 | 0x156 | Hocus pocus door | yes | yes | yes |
| 343 | 0x157 | Burnt out keep | yes | yes | yes |
| 344 | 0x158 | Apocalypse castle gate | yes | yes | yes |
| 345 | 0x159 | Cavern of fire and hail | yes | yes | yes |
| 346 | 0x15A | Burnt ship of lydwina | yes | yes | yes |
| 347 | 0x15B | Gate of darkness | yes | yes | yes |
| 348 | 0x15C | Lake of fire | yes | yes | yes |
| 349 | 0x15D | Wormwood honey | yes | yes | yes |
| 350 | 0x15E | Gate of bitter gas | yes | yes | yes |
| 351 | 0x15F | Apocalypse dragon | yes | yes | yes |
| 352 | 0x160 | Lantern in the darkness | yes | yes | yes |
| 353 | 0x161 | Stump with the seed | yes | yes | yes |
| 354 | 0x162 | Gate of the locusts | yes | yes | yes |
| 355 | 0x163 | Noblemans road toll | yes | yes | yes |
| 356 | 0x164 | Famine horseman | yes | yes | yes |
| 357 | 0x165 | Lancers of war | yes | yes | yes |
| 358 | 0x166 | Gate of the six keys | yes | yes | yes |
| 359 | 0x167 | Baphomets plagues | yes | yes | yes |
| 360 | 0x168 | Spider warehouse poster | yes | yes | yes |
| 361 | 0x169 | Huntsman at the camp | yes | yes | yes |
| 362 | 0x16A | Bandits near the camp | yes | yes | yes |
| 363 | 0x16B | Empty prison cell | yes | yes | yes |
| 364 | 0x16C | Fortress guard desk | yes | yes | yes |
| 365 | 0x16D | Back to the apocalypse courtyard | yes | yes | yes |
