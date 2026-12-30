# Debt Hunt, version 0.4.1

See the [six-day campaign roadmap](CampaignRoadmap.md) for pass status, planned mechanics and acceptance criteria.

State of 30 December 2026. New here? Read [HANDOVER.md](../HANDOVER.md) first (Ukrainian). A prototype: A co-op horror game for one to four players, Unity 6000.0.85f2, URP, Mirror 83 over KCP. The texts are English in the code and shown in English or Ukrainian. The scene is `Assets/Scenes/DebtHuntWorld.unity`.

The rules were rebuilt on 26 December. Descriptions of earlier passes are gone from this file; they remain in the history of Git. Every number below was read from the code. When a number here and one in the code differ, the code is right: correct this file.

## Repairs by hand

- The tension ring is gone. `E` at the bench opens the piece and the player leans over it: the mouse moves his hand, the left button works, the wheel (or `R`) turns, the right button lifts his head. `E`, walking, a wound or a dead generator end it; finished steps stay, a step half done begins again with another layout.
- Every piece has a recipe of one to five steps. All of them, their seconds, tolerances, texts and the grades are in `CampaignRules.Mend.cs`.

| Piece | Steps (what its spare saves in brackets) |
| --- | --- |
| Small generator | gasket, bolts crosswise with one rusty nut, pull the cord |
| Tool chest | weld the tear, sew the handle |
| Pump, rattles | gravel, (straighten the blades), impeller, cover |
| Pump, seized | (rust), oil and rock the shaft |
| Television, dead | old module out, (wire it anew), (solder), module in, stop the rolling |
| Television, no picture | broken glass, (solder the neck), tube, two knobs |
| Stove | burnt wire and wiring by the card, burners in order |
| Projector | lens, then picture on the cabin wall: position and focus |
| Cash register | springs to their levers, ring up the sum |
| Clock | wheels that mesh, even beat |
| Bust | fragments of a face, wipe the glue |
| Strongbox | drill without heat, three wheels of the lock. Always loud |
| Radio | needs its wire; lies on the bench now: solder, find a station |
| Machines | three bolts |

- Mistakes cost quality, never the piece: Rough 80 %, Fair 90 %, Clean 100 %, Fine 110 %, Flawless 125 % of the price. The strongbox brings 100 % at most. A slip is heard 45 m away and stirs the wolf at night like 0.7 seconds of hot work. Cracks still come from ruts and wolves. Polishing is gone.
- Parts, spares, machines, base prices, van and fuel are as before. The parts are spent with the first grip.
- `CampaignMend.cs` is the base (`MendJob`, `MendStage`), `.Parts`, `.Tools` and `.Works` hold the jobs, `.Forge` makes their meshes. A new repair is a line in the recipes, a new kind of work a class with `Build`, `Work`, `Show` and `Pilot` (the hands of the self-test).
- The host draws the seed (`challenge`), checks who works, the order of steps and the least time, and writes the grade. The numbers of a job go to the others ten times a second, so everybody sees the same work. How many mistakes were made is told by the machine of the one who works. A friend who presses `E` holds the piece: 45 % more tolerance.
- The six bits of the old polish hold the quality: 0 to 25 percent above the price, from 32 on percent below it, and faults while the work goes on. Bit 20 says that a spare was fitted. Save edition stays 3, protocol is 14.
- 82 clips of 38 cues, `mend_*`, made by `ArtProduction/Sounds/bench.py`.
- The balance model before and after: strong 100 and 100 % wins, average 89 and 91, careless 4 and 3. Its grades and speeds of players are guesses.
- Tests: `bench` (all of it), `bench` with `-dhwho every` (every repair; with `--window` a picture of each step, `-dhpiece Clock` only one), `net` with `-dhonly salvage,bench,anvil,bye`.
- Not known: how long people need. Sure test hands need 2 to 11 seconds; the nominal 10 to 24 seconds are an estimate. Nobody has judged the sounds by ear yet.

## Repair sandbox

- A button on the front page, lower right. The cabin of the forest that is already there, alone, with all 12 broken heavy pieces (both faults of pump and television), a broken radio, a coil, three machines, spares, parts and power. The day stands still, nothing runs out.
- `F2` puts the next broken piece on the bench, `F3` lays everything out again, `F4` takes the machines off for bolting them on anew. `X` fits a spare as usual.
- It neither reads nor writes a saved game, and earns no perk and no win. Code: `CampaignState.Sandbox.cs`. Test: `sandbox`.

## Hiking backpack

- The radio sells it for $350 out of the shared cash box. Every player buys his own, once. It opens slots 5 to 8 (keys 5 to 8 or the wheel) and takes no slot itself. It cannot be dropped, sold or stolen. Death takes what lies in it and leaves the backpack. It lasts for the campaign and is not offered under the clause Fuel only.
- `PlayerInventory.HasBackpack` is synced, `Room` says how many slots a player can use: 4 or 8. `SlotCount` is now the most there can be (8), `BaseSlots` is 4. Saved as `Survivor.backpack`. Protocol 13, save edition stays 3, older saves load without a backpack.
- Passed: `backpack` 29 checks, localhost `net` with `-dhonly backpack,bye,packed` 38 host and 43 guest (each buys his own, kept after a reload and coming back), `goods` 168, `smoke` 299, rules and campaign. `work` failed the same 4 checks as before. The slots and the radio page were looked at in a window at 1280 x 720. Same test player as in Pass 3, no new EXE.
- Not measured: what eight slots do to the balance. The backpack is not seen on the body of a player.

## Pass 3 — Cart & Cooperative Transport

- **Strap.** One for the cart, it holds one thing. Look at a thing on the cart and press X to strap it, X again to take it off. Moving it frees the thing it held before. Whoever pulls has to let go first, a friend can do it on the move. The host compares the load and the strap that the player saw, so of two presses at once only the first counts. All ways off the cart go through `Unstow`, which keeps the strap on its own thing.
- **Ruts.** One stretch of 14 m, on a road to rank 2 to 4 where possible, with boards before it, a mark and a warning. Each drive through cracks every loose television, projector, clock and bust once (30 % of the price). The road never adds a second crack. The drive is a saved level, so loading in the middle of it does not hit twice. The way around is slower and safe.
- **Tree.** Comes down from day 3 on, when nobody is within 60 m. Clearing takes two halves of 6 seconds with E, heard 35 m away; two players share them. Half the work and the clear road are saved. Both places come from the world code (`Domain.Hazards`) and are taken only where the ground beside the road was checked for the cart. If a forest has no such place, it has no hazard.
- **Radio.** Cargo strap $50, Quiet axle $60 (cart heard 12 m away, not 20), Strong wheels $90 (2.6 m/s beside the road, not 2). The radio's job of day 2 also pays a strap. A strapped bell is heard 20 m away, not 60.
- The card, the prompt of the cart and the goals name what is fragile, what is loose and what is heard. Goals: strap, detour, clear, and scout for the friend. A meeting place is shown with the middle mouse button, as before.
- Numbers: `CampaignRules.Transport.cs`. State: `CampaignState.Transport.cs`. Look: `CampaignScenery.Transport.cs`. Protocol 12, save edition stays 3. Saves from before get the hazards when they are loaded.
- **Tests.** Rules, campaign and online console checks passed. `transport` passed 169 checks in 8651, 777, 24489 and 103: strapped and loose television, the way around, tree, saves, an old save, roads not cut off. Localhost `net` with `-dhonly transport,bye,hauled` passed 42 host and 50 guest checks in 8651, with both pressing X at once, the tree cleared by two and the guest coming back. `goods` 168, `store` 577, `road` 42, `smoke` 299 and `first` 126 passed; after them only the look of the ruts and the strap, the layout of the radio page and tests changed.
- `places` (1), `saves` (8), `orders` (6) and `work` (4) failed. The code before this pass, run in the same player, failed 1, 7, 6 and 4. The kinds are the same: clock and timers after loading, the bunk, the cabin doorway, the promise of the bell. The extra one in `saves` is an act of the wolf that moved on while the game was loading. `orders` changes from run to run on both.
- **Not reached:** the goal of 45 seconds without anything to do. By road length and pace, two players with six pieces have 43 to 63 seconds without a hazard on the way from rank 2, 56 to 127 from rank 3 and 122 to 194 from rank 4. Events on the roads are not counted. One stretch of ruts and one tree are too few for the far places.
- **Not tested:** `newcomer`, `resume`, `campaign` and `balance` with the new goals and prices, remote computers, performance, sounds by ear, people. Ruts, tree, radio page and journal were looked at in a window; the last colour of the strap was not.
- Tested as in Pass 2: the Windows Mono 0.4.0 player with the current C# and Mirror Weaver, compiled with 6000.0.34f1. 6000.0.85f2 is not installed. No new EXE.

## Pass 2 — Repair & Salvage

- Hold RMB to inspect a find. The card shows the symptom, current and repaired prices, equipment and possible donors. At the bench, hold a donor and press Shift + X to destroy it for one specific spare. The crew shares the spares. R still turns pocket goods into general parts or sells the piece on the bench.
- Lay a TV or pump down with E. With empty hands, X fits one matching spare on an untouched piece and saves its longest steps. E does the rest by hand. Starting with E instead spends one general part and takes all steps. Both routes need the right machine and power. For a broken radio, hold it and press X at the powered soldering set. Its base price rises from $25 to $55.

| Symptom | Spare | Donor | Machine |
| --- | --- | --- | --- |
| TV power light dead | Power module | Radio or TV with sound | Soldering set |
| TV glass shattered | Screen | TV with dead power | Soldering set |
| Pump rattles | Impeller | Pump with seized shaft | Drill press |
| Pump shaft seized | Oil | Small generator or rattling pump | Drill press |
| Radio antenna snapped | Antenna wire | Copper coil | Soldering set |

- CampaignRules.Salvage.cs defines the faults, donors and tuning. Initial placement uses WorldRecipe.Domain.Faults and the stable item ID. Low 16 bits of LootItem.mended keep work, polish and cracks. The upper bits carry the fault until the repair resolves it. Existing untagged goods keep their old repair path. Save edition stays 3.
- CampaignState.Salvage.cs checks the actor, reach, selected item, bench contents, machine, power and stock on the host. Shared spare/* levels persist with the campaign. Protocol 11 adds CmdService. Both players need the same build. Condition changes update tint and smoothness on the item, bench and cart without editing prefabs.
- Run bench with -dhwho salvage for diagnosis, consumption, wrong components, power, reloads, fitting and sale. Run net with -dhonly salvage,bench,bye for a guest fitting the host's part and assisting at the bench. Include bye so the host saves before the harness reopens the game.
- Rules, campaign and online simulations passed. Headless smoke passed 299 checks on 8651 and 103. Salvage passed 65 on 8651 including the sale after reload. First passed 126 with four warnings. Goods passed 168 on 8651, 777 and 24489. Localhost host and join passed 43 and 47 on 8651. The guest used the host's component once and the crew retained its ordinary parts.
- Bench testing exposed two issues in the audio test. It now asserts the exact warning for its deliberate missing cue once and restores all gates before testing for silence, since the wolf can tear another gate. Bench passed 158 checks with three warnings. The seven warnings across First and Bench recorded wolf activity or a stationary bot.
- Tested with the Windows Mono 0.4.0 player (6000.0.85f2), current C# and Mirror Weaver. Only the 6000.0.34f1 editor was installed. Standalone Roslyn reported 135 warnings outside the changed files. No new EXE, rendered Play Mode check, remote hardware or full co-op campaign run.

## Pass 1 — First Hour & Inspection

- On a new player's first morning the collector points out a storm lamp just inside the main gate. E sells it for the current pocket price (normally $25). Shift + E keeps it if a pocket is free. R at the bench yields one part. Taking the cart skips the goal. The offer expires at dusk.
- CampaignState.First.cs builds the stand from the campaign kit. The host checks distance and awards the first successful claim through the existing use command. Shared marks first/lamp (1 sold, 2 kept) and first/departed survive reloads. Pass 1 used protocol 10. Save edition stays 3.
- Hold RMB over repairable goods, workshop equipment or salvageable pocket loot. With no interaction target, RMB inspects the selected item. The prompt uses the current condition, prices, parts, cart space and installed equipment. Repair rules are unchanged.
- The introductory raid targets old tools inside the fence. The loose tools and first/raid mark persist in saves. Taking them away leaves the teaching raid without a prize. The wolf can carry the tools to its den. It leaves other goods alone. The player and fence remain vulnerable. Later nights and experienced crews use ordinary raids.
- Rules, campaign and online checks passed. Headless smoke passed 299 checks across 8651 and 103. First passed 126 on 8651 including double input, reload, RMB and the first-night tools. Four warnings logged wolf behaviour and a stationary bot waiting through the generator goal.
- First without simulated keys passed 124 checks on 111 with four warnings. On both seeds the wolf got away with the old tools. Localhost net with -dhonly meet,lamp on 8651 passed 43 host and 56 guest checks. The guest kept one lamp, the offer closed on both screens and no money changed hands. No remote hardware or full co-op campaign test.
- Tests used the 0.4.0 Windows Mono player (6000.0.85f2) as a test shell with current Assembly-CSharp and Mirror weaving. Only the 6000.0.34f1 editor was installed. Standalone Roslyn without Unity warning filters reported 135 warnings outside the changed files. No fresh EXE or visual Play Mode check.

## How a campaign runs

A world code makes the forest: 1000 x 1000 m, the same for the same code. The players owe one shared debt and have six days and six nights. The seventh morning is the last visit of the collector.

### Day and night

| | 1 | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- | --- |
| Day, seconds | 480 | 480 | 480 | 480 | 450 | 420 |
| Night, seconds | 150 | 210 | 210 | 240 | 240 | 300 |
| Fuel the fence burns in the night | 52 | 89 | 95 | 101 | 101 | 102 |
| Acts of the wolf | 1 | 2 | 2 | 2 | 2 | 3 |
| Pieces the buyer's van takes, alone | 2 | 2 | 3 | 3 | 3 | 3 |

- On day 1 the clock stands while everybody is inside the fence, for 240 seconds at most.
- A full run lasts 18 seconds (100 stamina, 5.5 a second) and comes back in 5 (20 a second, after a pause of 0.5).

### The debt

| Players | First campaign | After the first win |
| --- | --- | --- |
| 1 | $2,400 | $3,200 |
| 2 | $3,840 | $5,120 |
| 3 | $4,800 | $6,400 |
| 4 | $5,280 | $7,040 |

- The collector comes on the mornings of days 3, 5 and 7 and wants 15 %, 50 % and all of the debt. From the visit on day 5 on, the whole debt may be paid.
- He waits 75 seconds, 120 on the last morning, and leaves 10 seconds after nothing is missing any more.
- The first missed payment costs the generator for one night: no fence and no bench. The second one, or the last visit, loses the campaign.
- When cash is short he takes mended pieces from the yard at 80 % of the price of the day: the cheapest set that covers the sum, the strongbox only when it does not go without. What is over counts for the next payment, it is not paid out.
- Somebody who joins later adds only the share of the days that are left.
- After the last payment the host decides: go home, or stay. Who stays keeps what is earned from then on, and is asked again on day 7: home, or the last hunt.

### Where the money is

Four big sites are ranked by the length of the road from the cabin, 1 is the nearest. The heavy pieces are dealt once. Nothing comes back.

| Rank | Heavy pieces | Also there |
| --- | --- | --- |
| 1 | 4 metal | drill press, fuel can |
| 2 | 4 electric, 2 metal | soldering set, fuel can |
| 3 | 3 fine, 4 electric | jeweler's case, fuel can |
| 4 | 6 fine, 2 electric | medkit |
| Den | strongbox | the bed of the wolf, unless it sleeps elsewhere |
| Road to rank 1 | 1 metal, 90 to 160 m from the cabin | |

| Class | Pieces | Raw | Mended | Parts | Bench, seconds | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| Metal | generator, tool chest, pump | $20 | $130 | 1 | 20 | drill press |
| Electric | television, stove, projector | $25 | $180 | 1 | 30 | soldering set |
| Fine | register, clock, bust | $30 | $240 | 2 | 40 | jeweler's case |
| Strongbox | 1 in the forest | $60 | $600 | 1 | 40 | drill press |

- Good work brings up to 125 % of the price, bad work 80 %, see Repairs by hand. One crack leaves 70 % of it, a second one destroys the piece.
- The buyer pays more after payments made in time: x1 at the start, x1.15 after the visit on day 3, x1.3 when the visit on day 5 was paid in time as well. A missed payment raises nothing.
- The van takes 2, 3, 4 or 5 heavy pieces a day (1 to 4 players), from day 3 on 3, 4, 6 or 7, none at night. A broken piece sold from the bench needs a place like a mended one, the strongbox needs three.
- With friends every heavy piece exists more often: x1, 1.5, 2, 2.4.
- The bench warns when a sale would shut an opened strongbox out of today's van.
- Until the first win a new campaign grows one of 200 measured forests, where rank 2 is at most 450 m and rank 3 at most 600 m away by road. A code that somebody types is always taken as it is. The list is `FirstWoods`, made with the scenario `forests`. Another landscape needs another list.

Small things lie in small places of 16 kinds. Within 180 m of the cabin these hold scrap for the most part. 30 % hold two things.

| Thing | Price | Parts | Thing | Price | Parts |
| --- | --- | --- | --- | --- | --- |
| Scrap metal | $10 | 2 | Binoculars | $45 | 1 |
| Boots | $10 | 1 | Candlestick | $50 | 1 |
| Old tools, kettle, brandy | $15 | 2, 1, 1 | Watch, samovar | $60 | 1 |
| Copper coil | $20 | 2 | Camera | $70 | 1 |
| Antlers | $20 | 1 | Violin | $80 | 1 |
| Lamp, radio as found | $25 | 1 | Military case, closed | $90 | 0 |
| Coins | $40 | 1 | Gold bar | $300 | 0 |

### Cart and arms

- The cart holds 6, 8, 10 or 12 boards. A heavy piece takes one, the strongbox three, saw blade and iron stove three, the bell four, a drill press two. The soldering set and the jeweler's case go into a pocket.
- On a road it rolls at 5 m/s and loses 0.25 for every board, so 3.5 with six. In the forest it makes 2 m/s. A friend who pushes at the tailboard adds 0.8.
- One heavy piece can be carried in the arms at 2 m/s, with no hand free.
- Pieces at home get set places along the walls of the cabin and on the porch: 13 places. What stands on the porch or outside the fence within 80 m can be taken by the wolf.

### The bench

- The campaign starts with 7 parts. Small things are taken apart at the bench. A heavy piece gives 2.
- Repairs are done by hand, see the chapter above.
- The work can be heard 12 m away when calm, 45 when loud (welding, drilling, hasty turns, every slip).
- Without its machine a piece cannot be mended. A machine is found at the site in the table or ordered for $350. It is bolted on with 2 parts and a wrench and stays. The strongbox is drilled open, and that is always loud.
- At night the bench runs on the generator and drinks 0.2 fuel a second.

### Radio and shop

| Thing | Price | |
| --- | --- | --- |
| Fuel can | $70 | holds 75; one a day, two for 3 or 4 players |
| Medkit | $100 | gives a heart back |
| Flare | $70 | blinds the wolf |
| Shock spear | $150 | |
| Defibrillator | $200 | with friends only |
| Bear trap | $60 | holds the wolf 4.5 s, a player 3 s |
| Cans on a wire | $50 | rattle when the wolf comes near the fence |
| Any of the three machines | $350 | comes next dawn, not from day 6 on |
| Cargo strap, Quiet axle, Strong wheels | $50, $60, $90 | for the cart, at once |
| Hiking backpack | $350 | four more slots, each player buys his own |

The trader in the forest pays half the price and sells one fuel can for $60. Every day the radio offers one small job; it pays with parts or a can, never with money.

### The night in acts

The fence runs on the generator: tank 100, 50 at the start, 0.2 a second. An empty tank opens the fence.

1. A sign: crows over one of the gates. The first one of the night comes 40, 25, 20, 20, 20 and 15 seconds after dusk. The other acts are spread over the night.
2. Three touches of the wire, at 15, 28 and 41 seconds. Each one costs 4 fuel. A lamp held on its eyes for 1.5 seconds from less than 20 m sends it to another gate. The third time ends the act. Holding `E` at the generator for 3 seconds gives a surge for 10 fuel, once a night.
3. At 52 seconds the gate tears.
4. It goes for the door: 20 seconds, 32 when somebody leans on it.
5. Inside it takes the best mended piece. If there is none, a fuel can; if there is none, it wrecks the bench. The thief carries the piece to its bed, where it lies in the morning.

- Less than $250 of goods at home at dusk means one act less, but at least one. More than $1,200 means one more.
- An act nobody answers brings an extra visit 12 seconds later, at most three a night when alone. Not in night 1 of a first campaign.
- With friends an unanswered act costs one more stolen piece and one more crack for each friend.
- After the last act the wolves go more than 60 m away and the screen says that it is gone for tonight. Only something loud calls them back for one visit: hot work, a shot, an engine, the bell, the saw, a flare, breaking wood, or somebody who leaves the fence (not in the first night of a first campaign). Less than 45 seconds before dawn nothing does. Not on the nights of Hunger and Voices.
- In a first campaign the cabin costs a player one bite a night. The next blow takes the piece out of his arms and no heart.
- Outside the fence nobody is safe by waiting: after 45 seconds in one place it comes to look, first 20 to 40 m wrong, each time half as far.
- Repairs in the morning: gate 6 seconds and 1 part, fuel line 6 and 1, door 8 and 1, bench 20 and 3.

**Two wolves** come in night 3 and night 6 of a first campaign. The loud one does all of the above. The quiet one gives a single call of a crow, touches the wire once at 30 seconds and goes for the goods. It bites only who stands in its way. Before a bite in the yard the loud one stands in the gap and growls for 2.5 seconds.

| Card of the night | What it changes |
| --- | --- |
| Introductions | one act at the fence |
| Light | sees a flashlight from twice as far |
| Two of them | two wolves, the second one quiet |
| Hearing | blind to light, hears twice as far; generator off and nobody moving, and it leaves |
| On your heels | follows whoever is farthest from the cabin; dealt only with friends |
| Siege | sees and hears 1.2 times as far, three acts |
| Silence | no sound at all, lamps stutter within 27 m |
| Hunger | twice the relics, their scent carries 1.5 times as far |
| Dead wire | every repair of the line needs one part more |
| Voices | two or three knocks at the door, not all of them are friends |

First campaign: Introductions, Light, Two of them, Hearing, On your heels, Siege. From the second campaign on the nights are dealt from the world code. Two wolves never come in night 2, and night 6 is always the Siege. The radio names two cards for tonight, the mast tells which one it is.

### Wounds, death, rescues

- A player has two hearts. The first hit also bites. Whoever is bitten growls once a minute, later more often. The wolf hears it, and he feels where the wolf is. A brew of three mushrooms cures it.
- Bleeding leaves a trail of 60 m, a drop every 5 seconds.
- Who dies leaves a backpack and becomes a raven until he is brought home. Every return puts $150 on the next payment.
- The team has as many rescues as players plus one, and one more in the first campaign. Rangers bring the dead home at dawn and at dusk, with one heart. Who plays alone and dies wakes at noon of the next day, and what the wolf did meanwhile has happened. With no rescue left death is final.
- When everybody is dead and no rescue is left, the campaign is lost.

### Relics and other work in the forest

- Relics glow at night, $70 each, one in nights 1 and 2, two from night 3 on, one more for each friend. They turn to dust at dawn and the wolf follows whoever carries one.
- The sawmill pays $180 in three parts for 60 seconds, only after dark, for one fuel can. The saw jams once and is heard at 420 m.
- The mast needs a copper coil, or a mended electric piece for good. Radios then work everywhere, and 20 seconds of listening mark the wolf for 90.
- The camp fire keeps the wolf away for 100 seconds, the lamp of the tower burns 90. The bell of the village calls the wolf, once in 240 seconds.
- The safe in the cabin holds a gold bar, a shock spear and two flares. Its four digits are on four of the notes.
- The truck needs something electric and heavy, old tools and a fuel can. From the night of day 5 on it can leave after 60 seconds of engine noise. Everybody must stand within 13 m.
- The bunk makes the hours run nine times as fast when everybody lies down: by day, and for the rest of a night in which it is gone for tonight. Not in the last 20 seconds of a night or the first 20 of a day, not in the last night. Whatever happens at the cabin gets everybody up.

### Slips: what he would rather have

He leaves two slips on the table at each visit. One may be promised. It takes a part off the whole debt; a broken promise adds 5 %.

| By the visit on day | Slip and share of the debt |
| --- | --- |
| 3 | television 11 %, register 14 %, saw blade 13 %, iron stove 11 % |
| 5 | bell 15 %, strongbox unopened 20 %, bust 14 %, a photograph of the wolf 13 % |
| 7 | what the wolf sleeps on 17 %, gold bar 15 %, the generator for the last night 18 % |

### Clauses, perks, trust

After the first win clauses may be signed in the lobby before a new campaign. They make it harder and give points of trust.

| Clause | Points | What it does |
| --- | --- | --- |
| The pack | 2 | two wolves every night |
| Short fuel | 1 | empty tank at the start, a can costs $90 |
| Greedy | 1 | 20 % and 60 % at the first two visits |
| Fuel only | 1 | the shop sells nothing but fuel |
| No forecast | 1 | nobody names the night |
| Long nights | 2 | 60 seconds more |
| No second chance | 2 | the first missed payment loses |
| No rangers | 3 | nobody is brought back |

Trust opens: 3 points, a second site out of order; 8, a second card on night 6; 15, the collector knows your name.

Perks: Quiet boots (pay and go home), Red filter (read six notes), Spare can (leave by truck), Herbalist (cure a bite with a brew, then two mushrooms are enough), Own medkit (lose to the collector), Wolf fur (kill the wolf).

Each forest has a condition: ordinary, full moon, fog or downpour. Four endings: paid, paid and the wolf killed, escaped by truck, taken by the collector. From the second campaign on the backpack in the forest is your own from the last one, and the doorpost carries a line for every earlier run.

### On the roads

By day something small happens on the way: a hare, ravens, a branch that snaps, prints, a gift, a killed hare, a motor far away, a gust. One comes after 22 to 30 seconds of walking with nothing, at least 40 seconds apart, at most eight a day. At night only the branch. None of them costs anything.

### Friends

- One player hosts and has the save. A guest asks the host for every action, and the host checks it.
- Joining: list of games in the same network, address, or a code over the internet. The code needs a router that allows UPnP. Game 7777 UDP, search 47771 UDP.
- Network protocol 14. Another protocol or other content is refused with a sentence that says why.
- Voice is heard nearby, and by the wolf. The mast switches the radios on.
- Campaigns saved by older versions are shown, but cannot go on (edition 3).

## Where it is in the code

Without another folder a file lies in `Assets/Scripts/World`. `CampaignRules*.cs` need no engine; a console test checks them.

| What | File | Its numbers |
| --- | --- | --- |
| Length of days, debt, visits, shop, small things, relics, perks | `CampaignState.Debt.cs`, `.Van.cs`, `.Fittings.cs`, `.Jobs.cs`, `.Relics.cs` | `CampaignRules.cs` |
| Heavy pieces, classes, sites, boards, pace | `CampaignState.Heavy.cs`, `.Stock.cs`, `.Store.cs`, `CampaignLabor.cs` | `CampaignRules.Goods.cs` |
| Strap, ruts, tree, axle and wheels | `CampaignState.Transport.cs`, `CampaignScenery.Transport.cs` | `CampaignRules.Transport.cs` |
| Bench: repairs, machines, parts | `CampaignState.Bench.cs`, `CampaignMend*.cs`, `CampaignToil.cs`, `CampaignHud.Mend.cs` | `CampaignRules.Mend.cs`, `CampaignRules.Bench.cs` |
| Acts of the night, repairs | `CampaignState.Siege.cs`, `.Hold.cs`, `.Base.cs` | `CampaignRules.Siege.cs` |
| Which forests a first campaign gets | `CampaignLobby*.cs` | `CampaignRules.Woods.cs` |
| Gone for tonight, the bunk | `CampaignState.Gone.cs`, `CampaignState.Bunk.cs` | there |
| Cards of the nights, beds, site out of order | `CampaignState.Deck.cs`, `.Night.cs` | `CampaignRules.Nights.cs` |
| Rescues, wounds, noon | `CampaignState.Life.cs` | `CampaignRules.Life.cs` |
| Slips | `CampaignState.Orders.cs`, `CampaignScenery.Orders.cs` | `CampaignRules.Orders.cs` |
| Clauses, trust, earlier runs | `CampaignState.Clauses.cs`, `CampaignProfile.Past.cs`, `CampaignMenu.Doorpost.cs` | `CampaignRules.Clauses.cs` |
| Log of the campaign, end card | `CampaignState.Deeds.cs` | `CampaignRules.Tales.cs` |
| The next goal on the screen | `CampaignState.Goals*.cs` | there |
| Events on the roads | `CampaignState.Road.cs`, `CampaignScenery.Wayside.cs` | there |
| Mast, bell, tower, truck, sawmill, cart | `CampaignState.Places.cs`, `.Listen.cs` | there |
| Wolf: senses, ways, bite, thief | `Assets/Scripts/AI/WerewolfAI.cs`, `WerewolfAI.Raid.cs`, `CampaignHunt.cs`, `HuntRoutes.cs` | `CampaignRules.cs`, `WerewolfAI.cs` |
| Movement of the wolf | `Assets/Scripts/AI/WolfMotion.cs` | there |
| Movement of people, hands, sleeves | `CampaignBodies.cs`, `CampaignSteps.cs`, `CampaignArms.cs`, `Assets/Art/VisualPrototype/PrototypeHands.cs` | there |
| Screen, menus, journal | `CampaignHud*.cs`, `CampaignMenu*.cs`, `CampaignLobby*.cs` | there |
| Languages: English and Ukrainian, each player his own | `CampaignWords.cs`; self-test `words`, any scenario with `-dhlang uk` lists what has no translation in `missing.txt` | `CampaignUkrainian*.cs` |
| Sound and voice | `CampaignSound*.cs`, `CampaignMusic.cs`, `CampaignVoice*.cs` | cues in the kit asset |
| World code, places, forest | `WorldRecipe.cs`, `WorldGrid.cs`, `WorldSpots.cs`, `WorldStreamingController.cs` | there |
| Network admission, internet code | `WorldNetworkManager.cs`, `CampaignOnline.cs` | protocol in the first one |
| Look of the picture | `Assets/Campaign/Look` | there |

How the state works:

- `CampaignState` is one networked object in many files. It keeps **levels** (a number under a name), **words** (a text under a name) and **timers**. All three go to every player and into the save by themselves. A new thing in the world is usually a name and a level, and needs no message of its own.
- A new action is a `WorldDevice` with a kind and an id. The host decides, everybody shows the result.
- What a mended piece is worth is one number (work done, quality, cracks), see `CampaignRules.Pack` and `Unpack`.
- Raise `CampaignRules.Edition` (now 3) when old saves can no longer go on and `WorldNetworkManager.Protocol` (now 14) when two versions can no longer play together. When the landscape or the small places move, raise `WorldRecipe.Version` and measure `FirstWoods` again.
- Everything that swings or steps is worked out on each machine and is not sent. It must stand a frame that takes no time, because the pause of a solo game stops the clock.

## How to test

In Unity: **Debt Hunt > Campaign > Check the project**. The game tests itself without a window and without sound:

```
DebtHunt.exe -batchmode -nographics -dhtest smoke -dhout C:\out
```

`-dhout` gets `log.txt`, `summary.txt`, `result.json` and `player.log`. Exit code 0: passed, 1: something failed, 3: the game never began.

| Option | Meaning |
| --- | --- |
| `-dhseed n` | world code, 8651 is the standard one |
| `-dhlimit s` | stop after so many seconds |
| `-dhonly names` | only these steps |
| `-dhwho strong,careful` | the characters that play `campaign` |
| `-dhport n`, `-dhshared folder` | for two and more games on one computer |
| `-dhsaves name`, `-dhprofile name` | saves and profile of its own |

How to build and run everything together: [Tools/Campaign/README.md](../../Tools/Campaign/README.md).

| Scenario | What it goes through |
| --- | --- |
| `smoke`, `first` | start, one short day, memory |
| `debt`, `income`, `riches` | visits, prices, what lies in the forest |
| `backpack` | four and eight slots; needs the keys |
| `transport` | strap, ruts, tree; needs the keys. `-dhwho shots` with `--window` takes pictures |
| `goods`, `store`, `bench` | arms, cart, places in the cabin, repairs, machines |
| `acts`, `hands`, `guard`, `sitting`, `rest` | the night and the bunk: acts, lamp and door, nobody's bite without a sound, waiting outside |
| `nights`, `deck`, `raid`, `hunted`, `chase`, `stalk`, `brawl` | cards, the wolf |
| `orders`, `legacy`, `finds`, `relics`, `safe` | slips, clauses and earlier runs, finds |
| `places`, `spots`, `tower`, `work`, `things`, `road` | sites, small places, events on the roads |
| `walk`, `walkdays`, `onward`, `forests`, `slices`, `move`, `edge`, `woods`, `world`, `chart`, `retrace` | ways, movement, border, map |
| `saves`, `resume`, `life`, `week`, `random`, `cheat` | saves, wounds, a week in fast time, nonsense, tricks |
| `newcomer`, `campaign`, `balance` | plays by the goals, plays whole campaigns, counts them |
| `host` with `join`, `party`, `duo` | two to four games |
| `perf`, `look`, `shots`, `still`, `learn` | need a graphics card or serve the others |

Scenarios that press keys need a build of the scripts with `#define DHTEST` (`CampaignAutotest.Keys.cs`). A build for players must not have it.

## Known limits

What people found:

- One person has played, for about two hours, version 0.4.0, a first campaign. The verdict: a raw concept that holds for about half an hour. The bench is still "press E", there is little reason to go out at night, nothing grows, there are too few activities. Version 0.4.1 cures none of that. What may come next: [Ideas](../Ideas/README.md).
- Nobody has played a second campaign to its end, and no two people have played together.

What bots found:

- 24 campaigns in eight near forests, on a version shortly before 0.4.0: the strong player won 8 of 8, the attentive one 6 of 8, the average one 6 of 8. Nobody had the whole debt before dawn 5. A newcomer who only follows the goals won 3 of 10. These rules have changed a little since, and the debt of the second campaign ($3,200) was not measured.

Open faults:

- `resume`: 5 of 180 checks fail. After loading, the goal sometimes names another step than before.
- `chase` in forest 777: 1 of 101, `places` 2 of 1771, `spots` 1 of 390, `chart` 1 of 328. `work`, `woods`, `nights`, `hunted` and `balance` last ended with failures too; part of their checks describe older rules. One long `campaign` run had 2 failures of 245, a player stuck on his way.
- Goals change too fast in places (sleep, wait, sleep), and an order can be too far for the light that is left.
- Names of real makers can be read on the generator and the tool chest ("EN2500", "TITCH BANKS").
- The smoke of a flare hides the wolf in the last hunt. Hares, prints and ravens on the road are hard to see at dawn. The slips on the table are hard to tell from the letter.
- The planks of the porch have no collider, so feet stand 0.1 m too low. The third place at the left wall stands in the kindling basket.
- The front paws of the wolf go through the floor of the cart. The hands of a friend stop short of a generator on the cart. Forearms look too long when one looks steeply down.
- A guest never sees the clock as paused: his menu shows a running time while the clock of the host stands.
- The far trips with the cart are dull: 96 to 186 seconds, and the second player walks about 230 seconds alone with a piece.
- The very first start loads the world in 6.7 seconds. While loading, the picture can stand still for 0.2 to 0.8 seconds.
- `smoke` twice saw memory grow from 192 to 300 MB. The cause is not known. Later runs passed.
- `BerryBush` and `ResourceSpawner` are used by no scene.
- The vegetation pack in `Assets/ZNS3D` must not be given away as files, see [AssetSources.md](AssetSources.md).

Never tried: two real computers over the internet, a real router, an RTX 2060. Three and four players were bots on one computer. The 57 new sounds were not judged by ear.

Next: [ReleaseChecklist.md](ReleaseChecklist.md).
