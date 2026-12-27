# Older lists of content

> Два старіші списки наповнення, обидва написано до перебудови правил 26 грудня 2026. Перший: заняття на день і ніч, сейф, знахідки, обладнання, місця. Другий: перші хвилини, малі місця, дрібні речі та як робити префаб малого місця.
>
> **Що досі є в грі:** одна радіоробота на день (платить деталями або каністрою), сейф, ящик збирача, рюкзак, капкани, бляшанки на дроті, місця зі своїми діями, 16 видів малих місць, усі дрібні речі, реліквії вночі, перша розмова.
>
> **Що прибрано:** нічні роботи, гроші за роботи, щит на дверях (`base/braces`), світло двору (`base/flood`), мапа речей (`base/atlas`), обмін у торговця, гриби на вогні як серце, випадкове засмічення генератора, три удари на верстаку. Причина одна: вони або робили ніч безпечною, або давали гроші без ризику.
>
> **Ціни, довжини днів і пальне тут старі.** Чинні в [CurrentState.md](../../Development/CurrentState.md).

## A. Work, finds, fittings and places (25 December)

Rule of the house: every place and every night offers something to do, something to risk and something to gain.
Everything a player reads or hears is English.

The rules (server code, numbers, saving, network) lie in
`CampaignState.Jobs.cs`, `.Stash.cs`, `.Finds.cs`, `.Fittings.cs`, `.Traps.cs`, `.Listen.cs`, and shown by `CampaignScenery.Things.cs`.
State lives in levels (`state.Level(id)`, `state.On(id)`, event `state.LevelChanged`), synced and saved by themselves.
A missing model or sound never breaks anything: `CampaignKit.Has(name)` is asked first, a plain stand-in is drawn otherwise.

### 1. Work (radio jobs)
Every dawn the radio offers one job for the day and, from day 2, one for the night. Nobody has to do them. Both end at the next dawn.
Day: sell N of one thing, sell 4 things off the cart at once, read the note at a quiet place, a relic for the trader, 4 mushrooms for the
Village stove, repair the mast. Night: light the Lookout lamp, light the Camp fire, run the sawmill, stay within 25 m of the wolf for 20 s,
sell the case that lies somewhere, listen at the mast, ring the Village bell; in the siege: keep the generator running all night.
API for HUD, journal and map:
`state.Work(bool night)` -> CampaignRules.Work {job, prefab, place, need, pay}; `job==None` means there is none.
`state.WorkText(bool night)` -> "Sell 3 old tools"; `state.WorkHave(night)` progress; `state.WorkDone(night)`; `state.WorkFailed(night)`;
`state.WorkPlace(night)` -> Vector3? (where to go). Levels: `work/day`, `work/night`, `work/day/done`, `work/night/done` (1 done, 2 failed).

### 2. Stepan's safe
A locked iron safe stands in the cabin from the first minute. Its four digits are pencilled on the notes of the four quiet places
(Lookout, Camp, Shelter, Woodshed). `state.SafeDigit(int k)` -> digit or -1 while unknown; `state.SafeOpen`. Level `base/safe`.
Inside: a gold bar, a shock spear, two flares, and note 13 ("Letter from the safe").

### 3. Finds
Lost crate: on some mornings something fell off the collector's truck beside a road, gone at dusk. Level `find/crate` 1 closed, 2 open.
Dead debtor: a backpack in the forest, ravens around it, cawing. Level `find/pack` 1 full, 2 empty.
Position in `find/crate/x|y|z|r`.
Generator: on some nights it chokes (`base/choke`), somebody has to clear it (E) and start it again.
Radio voice: once a night the receiver in the cabin crackles and says where the wolf is. It does not always tell the truth.

### 4. Fittings for the cabin (shop, bought once)
`CampaignRules.Fittings[i]` {id, name, note, price}; bought = `state.On(id)`; buying: `state.Buy(100+i, actor)`.
`base/braces` door holds twice as long; `base/tins` cans on a wire rattle when the wolf comes near the fence;
`base/flood` yard light, the wolf stays farther away, a quarter more fuel; `base/atlas` the map shows where things lie (`state.Word("stock")`
= "1:3;4:2", number of the place : how many things).

### 5. Bear traps
Item prefab `Trap` ("Bear trap"). Left button sets it on the ground. Holds the wolf for 4.5 s and opens him to blows. Holds a player for 3 s
and makes noise. Five rusty ones lie in the grass near the Den and the Village from the start: look out, or take them (E).
Levels `trap/i`: 0 nothing, 1 armed, 2 snapped; `trap/i/x|y|z|r`.

### 6. Places
Sawmill pays in three parts of $60 while the saw runs and jams once: somebody has to stay and free the log (E). `…/saw/jam`, `…/saw/paid`.
Radio mast after dark: listen for 20 s, then the wolf is marked for everybody. `…/mast/listen`.
Lookout: binoculars, look around: where things lie, where the wolf is. Village: a bell that calls the wolf from anywhere (90 s rest) `…/bell`.
Shelter: the trader swaps one thing a day. Camp: roast two mushrooms on the fire, one heart. Depot: one container scratches from inside.
Den: two relics left there by day feed the wolf, the next night he stays at home (`fed` = day).
Q: whistle, heard 70 m by friends and by the wolf.

### 7. The wolf
Stalks (state `Stalking`): keeps at the edge of the light, comes when you run, turn your back, or when his patience ends.

## B. First minutes and small places (26 December, morning)

Written after the first long play of 28 minutes. What it found: the map feels empty; stamina is gone in half a second; it is unclear what to do, whom one owes and why, how to earn and where the cabin is; the day is over before one has left the house; the fists look wrong while running; at night one only sits in the cabin, and nothing rewards being outside.

### 1. The beginning tells the story and the first steps
- The collector stands in the yard when the picture fades in and speaks four or five lines (subtitles, no voice). Then he drives away.
- After that there is ALWAYS exactly one goal on the screen, with a mark in the world: pick up the old tools on the porch -> sell them at
  the workbench -> search the nearest small place -> bring it home and sell -> "Put $X on the table by dawn of day 3 (55/X)" -> before
  dark: home, generator on, door shut -> at night: relics outside or work at the bench.
- The clock of day 1 stands still until the first sale (at most 4 minutes).

### 2. Where am I, what is that worth
- The cabin has a mark with its distance, always, when you are farther than 35 m away.
- Things on the ground show icon, name and price when you are near. Unsearched small places show a "?" from 70 m on.

### 3. Time and breath
- Days 420/390/360/330/300/270 s, nights 120/150/180/210/210/240 s. Fuel burns .2 per second (was .25).
- Stamina 100, drain 5.5 per second (18 s of running, was 4.5 s), back at 20 per second after .5 s.

### 4. The map is full: small places ("spots")
- 60 to 70 of them, from the seed, along the roads and in the forest, each with something to do by hand (hold E: search, dig, wind up,
  pry open) and 1 to 3 finds that fall out. Levels: `spot/<i>` 0 fresh, 1 searched. Trees are left out where they stand.
- Thirteen new finds, so that it is not always scrap (see the table).

### 5. The night has a reason
- Outside: at dusk three and more relics (Loot_SwampArtifact, $220) lie in the forest, 90 to 320 m from the cabin. They glow, are seen
  from 60 to 80 m, and turn to dust at dawn. The wolf hunts whoever carries one.
- Inside: things can be fixed up at the workbench (key R): a needle runs round a ring, three blows; every good blow adds a fifth
  of the price, a miss is a loud clang that the wolf hears.

### New finds (all: Loot_<Name>, like Loot_OldTools)
| prefab | name | price | model |
|---|---|---|---|
| Loot_Boots | Army boots | 30 | exists: DH_BOOT_PAIR_V02 |
| Loot_Kettle | Copper kettle | 40 | exists: DH_KETTLE_V01 |
| Loot_Brandy | Bottle of brandy | 45 | new |
| Loot_Lamp | Storm lamp | 60 | exists: DH_STORM_LAMP_V01 |
| Loot_Antlers | Antlers | 70 | new |
| Loot_Radio | Transistor radio | 75 | new |
| Loot_Coins | Jar of coins | 90 | new |
| Loot_Glasses | Binoculars | 95 | exists: DH_BINOCULARS_V01 |
| Loot_Watch | Pocket watch | 110 | new |
| Loot_Camera | Old camera | 130 | new |
| Loot_Candlestick | Silver candlestick | 140 | new |
| Loot_Samovar | Samovar | 160 | new |
| Loot_Violin | Violin | 190 | new |
Already there: scrap 50, old tools 85, copper coil 120, relic 220, military case 300, gold bar 420.
Real size, but nothing longer than 60 cm (it is carried in one hand); recognisable at 8 m on the forest floor.

### Small places (prefab names `Spot_<Kind>`)
| kind | what stands there | by hand | seconds |
|---|---|---|---|
| Tent | tarp tent, cold fire ring, log to sit on, boots before the entrance | search the tent | 2.5 |
| Well | well with a bucket on a winch | wind up the bucket | 4 |
| Grave | mound of earth, cross of two split logs, an old cap or lamp on it | dig | 5 |
| Trailer | broken trailer on one wheel, load under a tarp | look under the tarp | 2.5 |
| Freight | pallets and wooden crates that fell from a truck, one shut | pry the crate open | 3 |
| Hollow | mossy fallen trunk or windthrow with a hollow | reach in | 2 |
| Hide | hunter's hide: split fence, tarp, stump to sit on | search the hide | 2.5 |
| Table | trestle table, two chairs, dishes, a dead lamp: somebody left in the middle of a meal | search the table | 2 |
| Woodpile | stacked split logs under a small roof, stump with chips | look behind the logs | 2.5 |
| Pole | fallen power pole, cable, reel | cut the cable loose | 4 |
| Shrine | waypost with a small roof, candles, offerings | take the offering | 1.5 |
| Fuel | compressor, barrels, jerry cans | shake the cans | 2.5 |
| Cart | handcart on its side, its load around it | search the load | 2 |
| Rock | sleeping place under a tarp beside an outcrop, blanket, bunk frame | search the bedding | 2.5 |
| Cabinet | wooden cabinet, washstand and chair dumped in the forest | open the cabinet | 2 |
| Pack | a backpack against a tree stump, a glove, nobody there | search the backpack | 2 |

#### How a spot prefab is built
- Origin on the ground in the middle. The player comes from +Z. Everything stands within a circle of 3.2 m (Trailer, Pole: 4.5 m).
- It is set on ground that is nearly level (up to 7 degrees) and turned with the slope: let posts and logs reach 30 cm into the ground.
- Children with these names: `Use` (empty: where the hands go, .3 to 1.2 m high, +Z towards the player), `Loot_0` .. `Loot_3` (empty: where
  finds come to lie, on the ground or on a table top, at least .5 m apart, free of colliders, easy to reach),
  `Before` and `After` (parts that change when it has been searched: lid shut / lid beside the crate, mound / hole with earth beside it,
  tarp over / tarp thrown back, bucket down / bucket on the rim, cabinet doors shut / open). After is inactive in the prefab.
- Each has ONE thing that is seen from 50 to 60 m between trees and is neither green nor brown: faded orange tarp, white cloth,
  red can, pale fresh wood, reflective strip.
- Solid parts have simple colliders (boxes, capsules); you can walk round it; the wolf's paths are made from these colliders.
- Budget: LOD0 up to 25k triangles, LOD1 about a third, LOD2 up to 2k, gone at 150 m (Trailer, Tent, Pole 220 m). Materials: only those
  the project has. At most 6 draw calls beyond 40 m. No lights, no scripts.
