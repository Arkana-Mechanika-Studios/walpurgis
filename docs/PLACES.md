# Who reads the places

For programmers. The 1992 game has 414 places (`DARKLAND.LOC`: 92 cities, then villages, castles, caves and the rest), in memory and in
every `.SAV`. Since 1.3 a mod may add places ([MODS.md](MODS.md#new-places)). They stand **after** the game's own, from number 414 on, in
the same list (`GameState.Locations`). This page lists every piece of code that walks or indexes that list, and says whether it sees a
mod's place. `PlaceReadersTests` fails when a source file reads the list and is not named here: decide, then add it.

## The rules

1. **The game's own logic sees 414 places.** What the original *searches* (the nearest city, a village for a quest, a castle of a kind,
   the encounter near the party) stops at `GameState.GamePlaceCount`. So a mod's place changes no draw, no choice and no answer.
2. **What asks about one place by number works for any place.** A card that runs in a mod's place reads its reputation and marks as it
   would in a village.
3. **A number from 414 on lives for one run only.** It depends on the mods played and their order. Whatever is kept (the companion file,
   mod.json, a quest's destination) names the place by its id, `old-mill:mill`. No such number is ever written into a `.SAV`.
4. **A place that is not there now is closed**: its arrival card is 0x62, as the game closes a dragon's lair. It keeps its number and its
   values, is not drawn, not named and not entered.

`NewPlaceTests` and `NewPlaceSaveTests` prove rules 1 and 3 with fifty mod places on the map, a city state on in every one of them and an
event waiting for one: the searches, the quests drawn, fourteen
months, every card of the game, a long walk and the bytes of the `.SAV` are the same with and without them.

## On a map of a mod's own

A game may be on [a map of a mod's own](MODS.md#a-map-of-your-own) instead of the game's lands. Its places are then **the** game's places: the same list, the same
414 numbers, built from the mod's files (`GameData.MapWorld`) and put in the place of the old ones when the party comes there
([two lands](#two-lands)). Everything below reads them as it reads the game's own. Four things are different:

1. **A number without a place is closed for good** (`Core/World/MapInfo.cs`, `ClosedPlace`): a map has fewer than 92 cities and 322 places. Such a number has
   an icon no search asks for (99), stands 30000 columns to the east, farther than any search looks, and its arrival card is 0x62. So no
   search finds it, no step enters it and nothing draws it. The cities come first, so a random city is drawn from `MapInfo.CityCount`.
2. **A kind of place may be missing.** At home there is always a next mine. What the game *starts* by itself asks first (`Core/Rules/MapQuests.cs`):
   the dragon, the mine, the robber knights, the sabbat, the errands. The cards that look for a place do the same where they stand.
   At home the search for the nearest place of a kind (`LocationRules.NearestOfType`) gives the place the party is in when it finds none. On a map it gives that
   only when it is a place of the kind, else none (-1): a town is never taken for a lair. The question is the search itself, made from where the party is, so it
   also says no when the only place of the kind stands on the party's own square, which the search passes over.
3. **A number written into the game's code is a town of home.** Saints who help in certain cities (`Core/Rules/SaintBook.cs`), a shop's offer a mod limits to cities
   (`Core/Rules/ModStock.cs`): on a map none of them is met. A place a mod's card names carries its land (`Core/Lands/LandPlace.cs`): `city:12` is home's wherever the
   party is, `northland:isle` the map's.
4. **A mod's new places are never there.** Of its encounters, dated events and menu lines only those count whose `if` asks for the land (`CountsHere`); a map event stands
   on one land's map; a city state is where it was begun.
5. **The main story may be there** (`MapQuests`): its places are open when the map has all three kinds, else closed as rule 1 has it. What the cards move to "the next
   number" at home goes to a devil's stone (`NextStorySite`).

At home none of this is asked for more than `GameState.Data.Map` being null, and no random number is drawn for it. `ModMapGameTests` plays every card and fourteen months at
home with and without such a mod and compares the bytes of the `.SAV`; `ModMapQuestTests` takes each kind of place away in turn.

### Two lands

One land is in the game at a time. `Core/Lands/LandChange.cs` puts the one the party leaves away whole (`Core/Lands/LandAway.cs`: its data, places, events, stores,
the mods' values of its places, the last battle) and brings the other in; `GameState.Lands` holds those away. **A place's number means a place of the
land the party is in**, and nothing else: whatever is kept across a passage says its land too (a quest's telling, a character's town) or belongs to no
place.

* `StateOwnershipTests` lists every property of `GameState` as the party's, a land's or the program's. A new property fails it until it is listed.
* `Core/Events/TravellingEvents.cs` says of every kind of event whether it goes with the party; `Core/Events/EventPlaces.cs` says which of its words hold a place's
  number. `TravellingEventsTests` holds both against every event the source makes.
* `Core/Lands/CatchUp.cs` ends what ran out in a land while the party was away, by date, before the party steps ashore.
* `Core/Lands/LandNames.cs` names a place of the other land: "Harbour (Northland)".
* `Simulation/Maps/Crossings.cs` says which docks have a ship to the other land, and on which line of the card.

## Searches and walks over all places

| Code | What it does | Sees a mod's place |
|---|---|---|
| `Core/GameState.cs` | `GamePlaceCount`: the game's own places; `Here`: the place the party is in | `Here` yes |
| `Core/Rules/LocationRules.cs` | the nearest city (stops at 92); the nearest, a far and a random place of a kind | no: `GamePlaceCount` |
| `Core/Rules/Quests.cs` | villages round a lair, the start of a dragon, mines, sites and castles for errands | no: `GamePlaceCount` |
| `Core/Rules/MapQuests.cs` | whether a map has the kind of place a quest or errand needs, and the one to use | only on a mod's map, which has none |
| `Cards/CardContext.World.cs` | the nearest city that is not here, for the cards | no: 92 |
| `Core/Rules/PartyStanding.cs` | the standing words of the towns | no: stops at 414 |
| `Core/Rules/MonthlyUpdate.cs` | the month's change of the castles | no: found through `LocationRules` |
| `Cards/CardContext.Memory.cs` | the city on a square; the name of a place by number | the walk no (92), the name yes |
| `Cards/Scripts/S133/BaphometsPlagues.cs` | the cities' plagues | no: 92 |
| `Simulation/Overland/OverlandTravel.cs` | arrival, the encounter near a place, the music cue, the dangers' weights | arrival yes, **after** the game's places (`NewPlaceAt`); all the rest no |
| `Simulation/Overland/WorldMap.cs` | `LayIcons`: the map's pictures of places | yes: laid after the game's |
| `Simulation/Overland/MapSquares.cs` | which squares a mod may pick | yes: another place's ground |
| `Simulation/Overland/OnFoot.cs` | where the party can walk; a square in words | yes, for mods' quests and map events only |
| `Simulation/Mods/QuestDetails.cs` | a mod quest's random destination | the mod's own, when the quest lists `ownPlace` or its kind |
| `Core/Lands/LandPlace.cs` | a place with its land, as a mod's card names it: its number, standing and values there | home's by its number, a map's by its id |
| `Simulation/Maps/ModArrivals.cs` | the mods' cards on coming to a place of a map | no: a map has none |
| `Simulation/Mods/ModMapEvents.cs` | the squares of the mods' map events, at home and on the map | the place an event stands at |
| `Simulation/Mods/ModPlaceEntry.cs` | opens and closes the places by their conditions, and names the one the party is near | only those |
| `Presentation/SmallMapDots.cs` | the dots of the party information's map | the game's towns as they were; the mods' towns in a list of their own (`NewTowns`) |
| `Presentation/GameUi.cs` | the translated names of the game's places | no: `DARKLAND.LOC`'s own list; a mod's place has its key in the mod |
| `Presentation/OverlandScreen.cs` | draws the travel map and the name of a mod's place nearby | yes |
| `Presentation/OverlandMarks.cs` | the mods' own pictures on the travel map | only those with a picture; the cell keeps the game's icon of its kind, which the steps read |

## One place by its number

These read or change the place they are given: the one the party is in, or the one an event or a quest names. An event or errand of the
game never names a mod's place (it was chosen by a search above). The party can be in one, and then they work as in any village.

| Code | For |
|---|---|
| `Core/Rules/CityPolitics.cs`, `Core/Rules/Trading.cs`, `Core/Rules/Storing.cs`, `Simulation/StoreSession.cs` | an uprising, a market's prices, things left in a place |
| `Core/World/CityStates.cs` | a mod's city state: the arrival card, conditions, prices and shut shops of the place asked about. A mod's own place may have one too; only the game's own places can be held by the game's story (`GameHolds`) |
| `Cards/CardContext.Services.cs`, `Cards/TextVariables.cs` | the `$`-words of a card: names, directions, standing |
| `Presentation/PartyInfoScreen.cs`, `Presentation/DarklandsGame.Quests.cs`, `Presentation/Tellings/QuestRecovery.cs` | the party information, the quest screen, the telling of the game's own quests |
| `DevConsole/GameCommands.cs` | the developer console's list of events |
| `Simulation/Mods/ModEvents.cs` | an event on a date: whether the party is in a mod's own place, and what that place counts as (`where`) |
| `Simulation/GameScenario.cs` | a Try: the place it starts at, a quest's destination, a city state in a mod's place by its id |
| `Workshop/Records/QuestExample.cs` | the quest form's example |

The game's card scripts, each reading the place its card runs in or its errand leads to: `Marketplace.cs`, `FortressByDay.cs`,
`CouncilHall.cs`, `CityWallSallyPort.cs`, `MineCleared.cs`, `CathedralByDay.cs`, `BankingHouses.cs`, `HanseaticLeague.cs`,
`AffairsElsewhere.cs`, `HamletSquare.cs`, `ProveYourWorthToTheLord.cs`, `VillageSchulz.cs`, `OldWomansLodging.cs`,
`CultAltarOnTheHill.cs`, `CultistSacrifice.cs`, `PublicExecution.cs`, `RobberKnightTaskOffered.cs`, `RobberKnightsTower.cs`,
`InsideTheRobberKnightsTower.cs`, `RobberKnightsAudience.cs`, `DragonsLair.cs`, `RivalDragonSlayer.cs`, `MaidenAtTheStake.cs`,
`DevilsBridgeCrossing.cs`, `NightAssaultOnTheKeep.cs`, `HussiteBand.cs`, `DemonPrinceAndTheSealedBook.cs`, `CollectorsCommission.cs`.
A mod's place reaches one of them only when the mod's own card leads to that game card.

## Making, saving and loading the list

| Code | What it does | Sees a mod's place |
|---|---|---|
| `Content/WorldData.cs` | `CreateGameLocations`: the 414; `CreateLocations`: with the played mods' places after them | makes them |
| `Simulation/NewGame.cs`, `Presentation/CharacterCreationScreen.cs` | the list of a new game | yes |
| `Content/GameData.cs`, `Content/Maps/ModMapBuilder.cs` | the places of a mod's own map, in the form of `DARKLAND.LOC` | no |
| `Core/Lands/LandAway.cs`, `Core/Lands/LandChange.cs`, `Core/Lands/CatchUp.cs` | the places of the land the party leaves are put away, the other's brought in | with their land: home's list is put away and brought back whole |
| `Core/Lands/LandNames.cs`, `Simulation/Maps/Crossings.cs` | a place of another land by its number there, for its name | no |
| `Simulation/Maps/MapStart.cs` | puts a new game onto such a map | no |
| `Persistence/MapSaves.cs`, `Persistence/MapPlaces.cs`, `Core/Lands/AsAtHome.cs` | the companion file's `maps`: a map's places by their ids; the game as at home, for the `.SAV` | home's, as `NewPlaceSaves.cs` has them |
| `Core/World/NewPlace.cs` | `LayOn`: puts the played mods' places on a loaded game; `Find`: the number of an id | yes |
| `Persistence/OriginalSaves.cs`, `Persistence/SaveFile.cs` | the `.SAV` | no: the first 414, always |
| `Persistence/NewPlaceSaves.cs` | the companion file's `newPlaces`; where the party and a character stand in the `.SAV` | only those |
| `Persistence/NewPlaceStores.cs` | the companion file's `store` of a place: the things left at a mod's place; a store number is taken back only when no place has it | only those (the 414 are asked for their store numbers) |
| `Persistence/NewItemSaves.cs` | a mod's new items lying in a store: the place whose store it is, by its store number | yes: whichever place has the store |
| `Persistence/SaveFolder.cs` | lays the mods' places on a loaded game, then restores their values | yes |
| `Persistence/ModdedSaves.cs` | the mods' cards on the game's places, values per place | cards: no (a mod's place has its card from mod.json); values: yes, by id |
| `Presentation/DarklandsGame.cs` | the check of an impossible saved game (414), the travel map of a game | the map yes |
| `Content/Formats/World/DarklandLocations.cs`, `Content/Formats/Text/Strings/OriginalTextExtractor.cs` | `DARKLAND.LOC` as the player has it | no |
