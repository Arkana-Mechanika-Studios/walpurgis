# The game's card pictures, for modders

<!-- Written by tests/Darklands.Workshop.Tests/ModdingTablesTests.cs from the code; do not edit by hand. To write it again:
     set DARKLANDS_WRITE_MODDING_TABLES=1 and run that test. -->

A card of a mod may show one of the game's card pictures: `"picture"` (or `"pictureFallback"`, under a picture of
the mod's own) gives its number or its file name ([MODS.md](../MODS.md#a-card)). The card editor's picture list takes
the number. Each picture is named here by the cards that show it (our names for them, as in
[CARD-NUMBERS.md](CARD-NUMBERS.md)): the first is the card that opens on it, or the first card that shows it. The
Workshop's *Story › Cards* page draws any of them from your own game folder.

Some file names appear twice: both numbers show the same picture. A picture no card shows is still there and may be
used.

| Picture | File | Shown by | Our name |
|---|---|---|---|
| 0 | `common` | 15, 16, 17, 38, 39, 40 and 68 more | City walls by night |
| 1 | `bksmith` | 75, 93 | Blacksmiths guild |
| 2 | `xhouse3` | 0 | Initial test card |
| 3 | `xnw3` | 60, 122, 146, 260 | Night watch |
| 4 | `aproch1` | 2, 3, 4, 115, 171, 277 | the city gate by day |
| 5 | `xaproch` | no card |  |
| 6 | `aproch2` | 115, 277 | Before the city walls |
| 7 | `castle1` | no card |  |
| 8 | `xnw77` | 60 | Night watch |
| 9 | `dockday` | 31 | the docks by day |
| 10 | `guard1` | 1, 67, 122 | Challenged by the watch |
| 11 | `house3` | no card |  |
| 12 | `knox` | no card |  |
| 13 | `stairs` | 122, 155, 163 | Chased by the city guard |
| 14 | `main-st` | 6 | the main street by day |
| 15 | `thinh1` | no card |  |
| 16 | `xnost` | 65, 79, 132, 133, 134, 142 and 15 more | Wild hunt |
| 17 | `xgarg2` | 51 | Cathedral at night |
| 18 | `garg1` | no card |  |
| 19 | `kaboom2` | 2, 75, 79, 81, 85, 87 and 3 more | the city gate by day |
| 20 | `boom` | 2, 79, 122, 142, 160, 162 and 1 more | the city gate by day |
| 21 | `xrc` | 147, 148, 157 | Robber knights tower |
| 22 | `post-up` | 102 | City news |
| 23 | `backing` | no card |  |
| 24 | `robber` | 131, 149 | Priest visits the cell |
| 25 | `robdead` | 149 | Robber knights audience |
| 26 | `robhead` | 149, 243 | Robber knights audience |
| 27 | `village` | 133, 137, 139, 65, 134 | the village square |
| 28 | `xchurch` | no card |  |
| 29 | `xcreep` | 148, 257, 149, 244 | Inside the robber knights tower |
| 30 | `xcreep2` | 148, 257 | Inside the robber knights tower |
| 31 | `xfire2` | 147, 148, 244 | Robber knights tower |
| 32 | `xtower` | 147, 244 | Robber knights tower |
| 33 | `robmen2` | 55, 258, 259, 282, 90, 146 and 3 more | Handbill thugs |
| 34 | `xside` | 26, 124, 257 | the crafts quarter |
| 35 | `xbowyer` | 85 | Bowyers guild |
| 36 | `xarmor` | 23, 81 | the arms makers' quarter |
| 37 | `xdamonk` | 54 | the city's monastery by day |
| 38 | `deadrob` | 147, 148 | Robber knights tower |
| 39 | `deadro2` | 149 | Robber knights audience |
| 40 | `medici` | 69, 71 | Medici bank |
| 41 | `xcell` | 13, 60 | City dungeon |
| 42 | `xsewer2` | no card |  |
| 43 | `xsewer3` | no card |  |
| 44 | `xnw` | 60 | Night watch |
| 45 | `xwatch2` | 60 | Night watch |
| 46 | `xchase` | 122, 60, 90, 141, 257 | Chased by the city guard |
| 47 | `xgrove1` | 33, 60, 122 | the city's grove by day |
| 48 | `xgrove27` | 34, 36 | the city's grove by night |
| 49 | `xnmain` | 8, 97 | the main street by night |
| 50 | `arive` | 67 | Fugger bank |
| 51 | `xlandho` | 90 | Arrival by boat |
| 52 | `atax11` | 147 | Robber knights tower |
| 53 | `virgin` | 157, 162 | Dragons maiden contest |
| 54 | `britter` | 147 | Robber knights tower |
| 55 | `xsid` | 9, 122, 257 | the side street by day |
| 56 | `din` | 149 | Robber knights audience |
| 57 | `xvc1` | 147, 148, 149 | Robber knights tower |
| 58 | `banker` | no card |  |
| 59 | `xelude` | 60, 244 | Night watch |
| 60 | `xnchrch` | 53 | the church by night |
| 61 | `xhunt` | 65, 254, 168, 249, 258, 259 and 2 more | Wild hunt |
| 62 | `gatex` | no card |  |
| 63 | `hi-noon` | 256 | Crypt under the ruined church |
| 64 | `xnmonk` | 56 | the city's monastery by night |
| 65 | `wall` | 99, 252 | Climbing the wall past the guards |
| 66 | `common` | 99, 244 | Climbing the wall past the guards |
| 67 | `xkeep` | 242, 244 | a castle's gate |
| 68 | `xdock` | 32, 90 | the docks by night |
| 69 | `cloth308` | 37 | Clothmakers street |
| 70 | `cloth307` | no card |  |
| 71 | `baddalc` | 167 | Alchemists robber pavilion |
| 72 | `baddalc2` | 167 | Alchemists robber pavilion |
| 73 | `baddalc3` | 167 | Alchemists robber pavilion |
| 74 | `alcem2` | 83, 89 | Alchemist formula seller |
| 75 | `alcem2` | 89 | Alchemists shop |
| 76 | `gravs2` | no card |  |
| 77 | `xfit11` | 149 | Robber knights audience |
| 78 | `xthanks` | 20, 21, 79, 71 | the business district |
| 79 | `xktempdk` | no card |  |
| 80 | `xkntevil` | no card |  |
| 81 | `xkntdemo` | 260 | Merchant caravan on the road |
| 82 | `xcastle2` | no card |  |
| 83 | `knghtbad` | no card |  |
| 84 | `knghtclo` | no card |  |
| 85 | `ktemplr` | no card |  |
| 86 | `ktemplr2` | no card |  |
| 87 | `melee` | 261 | Caravan under attack |
| 88 | `xmtrange` | 294, 305, 327 | Called in a dream |
| 89 | `xarch` | no card |  |
| 90 | `xbudlght` | 254, 294, 317, 318 | Pagan altar on the hill |
| 91 | `armr3` | no card |  |
| 92 | `xdchurch` | 19, 256 | the church district |
| 93 | `xdchrch2` | 256 | Crypt under the ruined church |
| 94 | `xghost` | 144, 145 | Robber knight task offered |
| 95 | `xpain` | 44, 196 | Locked council hall |
| 96 | `kngt` | 117, 132 | City barracks |
| 97 | `xkntbad` | no card |  |
| 98 | `xktwood` | no card |  |
| 99 | `xmtrange` | no card |  |
| 100 | `xtree` | 248, 243, 249, 254 | Hermits glade |
| 101 | `xwaterfa` | no card |  |
| 102 | `xjoustsk` | 195 | Knight on the road |
| 103 | `alccart9` | 167 | Alchemists robber pavilion |
| 104 | `badal34` | 167 | Alchemists robber pavilion |
| 105 | `goodal5` | 166 | Traveling alchemist trade |
| 106 | `xaltent` | 167 | Alchemists robber pavilion |
| 107 | `xtown` | 18, 25, 140 | the city square by day |
| 108 | `fit13` | 148 | Inside the robber knights tower |
| 109 | `xbigred` | 151 | Dragon blighted land |
| 110 | `xdrag` | 164, 153, 154, 163 | Dragon on the cliff |
| 111 | `xjbrown` | 176 | Devils bridge village |
| 112 | `xjbrown` | 177 | Devils bridge crossing |
| 113 | `dhead` | 134, 177 | Village schulz |
| 114 | `xbsmoke` | 177 | Devils bridge crossing |
| 115 | `xbridge` | 177 | Devils bridge crossing |
| 116 | `village3` | 152 | Blasted land |
| 117 | `xdragkn` | no card |  |
| 118 | `nonite` | 155 | Rival dragon slayer |
| 119 | `xdragkn` | 155 | Rival dragon slayer |
| 120 | `xdnite` | 289, 155 | Rescue at the execution |
| 121 | `xbaked3` | 157, 161, 162 | Dragons maiden contest |
| 122 | `village4` | 151 | Dragon blighted land |
| 123 | `x2pig` | 165, 254 | Wild boars charge |
| 124 | `x2pig` | 165 | Wild boars charge |
| 125 | `xshrat1` | 168, 175, 254, 275 | Wild hunt quarry |
| 126 | `xwolf` | 160, 254 | Wolf pack on the trail |
| 127 | `xvilla` | 133 | the village square |
| 128 | `xvilla3` | 136, 150, 158 | Abandoned hamlet |
| 129 | `xdeer` | 65, 249 | Wild hunt |
| 130 | `xwhunt` | 169, 65, 168, 254 | Holzfrau saint advice |
| 131 | `xhound` | 65, 168 | Wild hunt |
| 132 | `xmobglad` | 46, 129 | Mine cleared |
| 133 | `monkbell` | 330, 331 | Sabbat summoning |
| 134 | `xbook` | 312, 314 | Demon prince and the sealed book |
| 135 | `xbrnbook` | 314 | Pile of burned books |
| 136 | `xdedmonk` | no card |  |
| 137 | `xdmnprnc` | 312 | Demon prince and the sealed book |
| 138 | `xcook` | 323, 333, 320, 322, 328, 331 | Sabbat feast kitchen |
| 139 | `xdogwood` | 317, 160, 254, 290 | Blighted witch ritual site |
| 140 | `path` | 281, 355, 318 | Hussite band |
| 141 | `xbaptism` | 324 | Sabbat mock baptism |
| 142 | `xprestes` | 293 | Astrologers visions |
| 143 | `xnytmare` | 334, 330 | Woken after the sabbat |
| 144 | `xfire` | 318, 322, 327, 134, 138, 142 and 2 more | Sabbat fair from the hill |
| 145 | `xhidden` | 146, 319, 161, 168, 244, 260 and 4 more | Robber knights men |
| 146 | `xsumm` | 326, 328, 329 | Sabbat altar preparation |
| 147 | `xsumbook` | no card |  |
| 148 | `xsummalt` | 326, 328, 329, 330, 333 | Sabbat altar preparation |
| 149 | `xsummbrm` | 325, 321, 326, 330, 331 | Sabbat broomstick riders |
| 150 | `xsummnng` | 330 | Sabbat summoning |
| 151 | `xsumoned` | 332, 330 | First seal broken |
| 152 | `xsummon` | no card |  |
| 153 | `xwfsntry` | 320 | Sentry wolf at the watchfire |
| 154 | `xwolf3` | 321 | Wolves at the watchfire chain |
| 155 | `xoldman` | 127, 251, 262, 320, 245, 246 and 4 more | Friar selling pardons |
| 156 | `xuglyman` | 335, 336 | Suspicious stranger |
| 157 | `xprtyldy` | 323, 331, 333 | Sabbat feast kitchen |
| 158 | `xtipsey` | 322, 328 | High sabbat field |
| 159 | `xservgil` | 71, 322 | Hanseatic league |
| 160 | `xmob` | 138, 263, 129, 134, 242, 245 and 5 more | Witch cult village |
| 161 | `xtempstk` | no card |  |
| 162 | `xwitbrgn` | 291 | Witch at your mercy |
| 163 | `xmtlake` | 292, 249 | Astrologers manor |
| 164 | `xdungeon` | 305, 311 | Fortress dungeon cell |
| 165 | `xportcul` | no card |  |
| 166 | `xdesk` | 299, 302 | Templar writing desk |
| 167 | `xtempat1` | 306, 302, 307, 313 | Templar jailers |
| 168 | `xtempgrd` | 302, 307, 308, 306 | Fortress guardpost |
| 169 | `xchest` | 309 | Bloodstained chest |
| 170 | `xchestfl` | 327 | Sabbat night before the ceremony |
| 171 | `xtmplord` | 316 | Preceptor of the templars |
| 172 | `xprisnr` | 300 | Imprisoned monk |
| 173 | `fountain` | 301 | Eerie fountain |
| 174 | `xdedkght` | 304, 256 | Boneless skeleton |
| 175 | `xaltar` | 313 | Witch priest ordination |
| 176 | `xaltar2` | 142, 313 | Cult altar on the hill |
| 177 | `xbandits` | 303, 146, 147, 148, 151, 156 and 4 more | Captured after defeat |
| 178 | `xhall` | 311, 315 | Tilting floor trap |
| 179 | `xfortmon` | 245, 298, 246, 297 | a country monastery's gate |
| 180 | `xhallhrn` | 310 | Hall of horns |
| 181 | `xgrv1` | 297, 298 | Templar graveyard |
| 182 | `xgrv2` | 42, 297, 156, 298 | Village graveyard |
| 183 | `xgrv3` | 297 | Templar graveyard |
| 184 | `xgrv4` | no card |  |
| 185 | `xdoorway` | 302, 306, 308 | Fortress guardpost |
| 186 | `xdrway2` | 305, 306 | Fortress dungeon cell |
| 187 | `xdrway3` | 305 | Fortress dungeon cell |
| 188 | `xhalltrp` | 311 | Tilting floor trap |
| 189 | `explshn` | 181, 79, 122, 127, 142, 147 and 14 more | Alchemy mishap |
| 190 | `xinkwell` | 69, 257 | Medici bank |
| 191 | `parched` | no card |  |
| 192 | `parched2` | 109 | Official notices |
| 193 | `parched3` | 110, 241, 109, 170 | Affairs elsewhere |
| 194 | `xpurse` | 67, 69, 71, 145, 261 | Fugger bank |
| 195 | `xtrschst` | 67, 240, 257 | Fugger bank |
| 196 | `weapons` | 137, 261 | Old womans lodging |
| 197 | `bottles` | 142, 145, 246 | Cult altar on the hill |
| 198 | `bear` | 249 | Lonely mountain lake |
| 199 | `xbear` | 240, 249 | Bear cave |
| 200 | `xcave` | 227, 228, 229, 230, 234, 231 | Dwarf wants potions |
| 201 | `xcave2` | 235, 238, 227, 228, 230, 239 | Kobold envoy |
| 202 | `xcave3` | 239, 227, 228, 230, 235, 238 | Kobolds human leader |
| 203 | `xcave4` | 227, 228, 231, 239, 253 | Dwarf wants potions |
| 204 | `xtroll2` | 230 | Dwarf kings red cap |
| 205 | `xrun` | 91, 230 | Dwarfs pit traps |
| 206 | `xrun2` | 230 | Dwarf kings red cap |
| 207 | `xcave5` | 231, 230, 234 | Friendly dwarf |
| 208 | `xminer4` | no card |  |
| 209 | `xminer5` | 45 | Mine village |
| 210 | `xmqhole` | 91 | Dwarfs pit traps |
| 211 | `xmqhole2` | 48, 91 | Mine pit trap |
| 212 | `xkbold2` | 239 | Kobolds human leader |
| 213 | `xkbold2` | 238 | Giant slavemaster |
| 214 | `xcave6` | no card |  |
| 215 | `door21` | 92, 113, 197, 198, 199, 200 and 30 more | Riddle door |
| 216 | `door22` | 198, 199 | Dwarf door of three faces |
| 217 | `xdwarm` | 199 | Dwarf door of numerals |
| 218 | `xcoast` | 290, 328 | Hut of the blonde woman |
| 219 | `xcoast2` | 330 | Sabbat summoning |
| 220 | `xriver` | 90, 282 | Arrival by boat |
| 221 | `xstmtide` | no card |  |
| 222 | `xwitch` | no card |  |
| 223 | `xpriest` | no card |  |
| 224 | `xhidden2` | 157, 161 | Dragons maiden contest |
| 225 | `banker2` | no card |  |
| 226 | `xredrg` | 151 | Dragon blighted land |
| 227 | `xsid` | no card |  |
| 228 | `baked2` | 162 | Maiden at the stake |
| 229 | `xvilage4` | 162 | Maiden at the stake |
| 230 | `xbaked3` | no card |  |
| 231 | `xms001` | 347, 348, 350, 354 | Gate of darkness |
| 232 | `xms002` | 142, 156, 240, 249, 256 | Cult altar on the hill |
| 233 | `xms003` | 137 | Old womans lodging |
| 234 | `xms004` | 61, 142 | Gargoyles attack |
| 235 | `xms005` | 142 | Cult altar on the hill |
| 236 | `xms006` | 27, 32, 69, 132, 141, 244 and 1 more | the city's fortress by day |
| 237 | `xms007` | 157, 159, 161, 151, 154, 156 and 2 more | Dragons maiden contest |
| 238 | `ms008` | 178 | Shell game swindler |
| 239 | `xms009` | 61 | Gargoyles attack |
| 240 | `xms010` | 61 | Gargoyles attack |
| 241 | `xms011` | 61 | Gargoyles attack |
| 242 | `xms012` | 61 | Gargoyles attack |
| 243 | `xms013` | 131, 264 | Priest visits the cell |
| 244 | `xms014` | 131, 264 | Priest visits the cell |
| 245 | `ms015` | no card |  |
| 246 | `ms016` | 134, 140 | Village schulz |
| 247 | `ms017` | 134, 140 | Village schulz |
| 248 | `ms018` | 252 | Dwarf in the cliff |
| 249 | `ms019` | no card |  |
| 250 | `ms020` | 141 | Public execution |
| 251 | `xms021` | no card |  |
| 252 | `xms022` | no card |  |
| 253 | `xms023` | 284 | Flood saints second list |
| 254 | `xms024` | no card |  |
| 255 | `xms025` | no card |  |
| 256 | `xms026` | no card |  |
| 257 | `xms027` | no card |  |
| 258 | `xms028` | 344 | Apocalypse castle gate |
| 259 | `xms029` | no card |  |
| 260 | `xms030` | 243, 147, 148, 244, 287 | Guest of the castle lord |
| 261 | `xms031` | no card |  |
| 262 | `xms032` | 246 | Abbots clerk |
| 263 | `xms033` | 245 | a country monastery's gate |
| 264 | `ms034` | no card |  |
| 265 | `ms035` | 359 | Baphomets plagues |
| 266 | `xms036` | 58 | Leaving by the gate |
| 267 | `xms037` | 28 | the city's fortress by night |
| 268 | `ms038` | no card |  |
| 269 | `ms039` | 141 | Public execution |
| 270 | `ms040` | no card |  |
| 271 | `ms041` | 129 | Church sanctuary |
| 272 | `ms042` | no card |  |
| 273 | `xms043` | 10, 35, 76, 86 | the side street by night |
| 274 | `xms044` | no card |  |
| 275 | `xms045` | 244 | Night assault on the keep |
| 276 | `xms046` | no card |  |
| 277 | `xms047` | 43, 71 | the town hall by day |
| 278 | `xms048` | no card |  |
| 279 | `xms049` | 286, 131, 257 | Prison cells rescue |
| 280 | `xms050` | 14, 59, 99 | City walls by day |
| 281 | `xms051` | no card |  |
| 282 | `xms052` | no card |  |
| 283 | `xms053` | 346 | Burnt ship of lydwina |
| 284 | `xms054` | 344 | Apocalypse castle gate |
| 285 | `xms055` | 348 | Lake of fire |
| 286 | `xms056` | 156, 158, 160, 256, 265, 266 and 25 more | Witches of the blight |
| 287 | `xms057` | 290, 65, 146, 151, 155, 156 and 14 more | Hut of the blonde woman |
| 288 | `xms058` | 131, 141, 261, 286, 347 | Priest visits the cell |
| 289 | `xms059` | 132, 134, 165, 253, 258, 259 and 8 more | Prove your worth to the lord |
| 290 | `xms060` | 49, 180, 139, 243, 245, 246 | the university |
| 291 | `xms061` | no card |  |
| 292 | `xms062` | 245 | a country monastery's gate |
| 293 | `xms063` | 140, 147, 243 | Before the magistrate |
| 294 | `xms064` | 352 | Lantern in the darkness |
| 295 | `xms065` | 139, 180 | Village chapel |
| 296 | `xms066` | no card |  |
| 297 | `xms067` | 139 | Village chapel |
| 298 | `xms068` | 139 | Village chapel |
| 299 | `xms069` | 139, 180 | Village chapel |
| 300 | `xms070` | 356 | Famine horseman |
| 301 | `xms071` | no card |  |
| 302 | `xms072` | 245, 246 | a country monastery's gate |
| 303 | `xms073` | 346 | Burnt ship of lydwina |
| 304 | `xms074` | 346 | Burnt ship of lydwina |
| 305 | `xms075` | no card |  |
| 306 | `xms076` | 163, 153, 154, 345 | Mad priest of the hoard |
| 307 | `xms077` | 153, 154, 163, 345 | Dragons lair |
| 308 | `xms078` | 345 | Cavern of fire and hail |
| 309 | `xms079` | 353 | Stump with the seed |
| 310 | `xms080` | 57, 288 | Library of saints |
| 311 | `xms081` | 344 | Apocalypse castle gate |
| 312 | `xms082` | 349 | Wormwood honey |
| 313 | `xms083` | 245 | a country monastery's gate |
| 314 | `xms084` | 351 | Apocalypse dragon |
| 315 | `xms085` | 351 | Apocalypse dragon |
| 316 | `xms086` | no card |  |
| 317 | `xms087` | no card |  |
| 318 | `xms088` | 351 | Apocalypse dragon |
| 319 | `xms089` | 351 | Apocalypse dragon |
| 320 | `xms090` | 351 | Apocalypse dragon |
| 321 | `xms091` | no card |  |
| 322 | `xms092` | 346 | Burnt ship of lydwina |
| 323 | `xms093` | 154, 153, 164, 348 | Witches summoning the dragon |
| 324 | `xms094` | 348 | Lake of fire |
| 325 | `xms095` | 348 | Lake of fire |
| 326 | `xms096` | 348 | Lake of fire |
| 327 | `xms097` | 348 | Lake of fire |
| 328 | `xms098` | 348 | Lake of fire |
| 329 | `xms099` | 348 | Lake of fire |
| 330 | `xms100` | 348 | Lake of fire |
| 331 | `xms101` | 240, 250, 252, 278, 153, 163 and 5 more | Bear cave |
| 332 | `xms102` | 151, 153, 163, 165, 275, 345 | Dragon blighted land |
| 333 | `xms103` | 253, 350, 147, 244, 256, 257 | Dwarfs poison mist |
| 334 | `xms104` | no card |  |
| 335 | `xms105` | no card |  |
| 336 | `xms106` | 354 | Gate of the locusts |
| 337 | `xms107` | 29, 170, 41 | the inn by day |
| 338 | `xms108` | 41 | Party at the inn |
| 339 | `xms109` | 41 | Party at the inn |
| 340 | `xms110` | 30, 41 | the inn by night |
| 341 | `xms111` | 41 | Party at the inn |
| 342 | `xms112` | 41 | Party at the inn |
| 343 | `xms113` | 41 | Party at the inn |
| 344 | `xms114` | 344 | Apocalypse castle gate |
| 345 | `xms115` | 135, 145, 344 | Village smithy |
| 346 | `xms116` | 344 | Apocalypse castle gate |
| 347 | `xms117` | 82, 87, 88, 173, 71, 79 and 1 more | Armorers guild at night |
| 348 | `xms118` | no card |  |
| 349 | `xms119` | no card |  |
| 350 | `ms120` | 141 | Public execution |
| 351 | `ms121` | no card |  |
| 352 | `xms122` | no card |  |
| 353 | `xms123` | 67, 246, 257 | Fugger bank |
| 354 | `xms124` | 256 | Crypt under the ruined church |
| 355 | `xms125` | 141 | Public execution |
| 356 | `xms126` | 67, 69, 71, 106, 112, 132 and 7 more | Fugger bank |
| 357 | `xms127` | 260 | Merchant caravan on the road |
| 358 | `xms128` | 273, 264 | Tatzelwurm pack |
| 359 | `xms129` | 274 | Giant spider nest |
