# REDESIGN B: Every dollar has weight

> Робочий папір від 26 грудня 2026: другий варіант економіки, де кожен долар важить. Посилань на джерела немає, числа порахував автор, гру не запускав. Позначка [C] у тексті це код до перебудови, чинні числа в [CurrentState.md](../../Development/CurrentState.md). Критика цього варіанта в [Break.md](Break.md).
>
> **Збудовано** головний ланцюг: далеке й важке, візок, верстак, шум, вовк, пальне; ніщо не повертається; менше порятунків.
>
> **Не збудовано:** очки й напруга речі з прихованою межею та 125 % ціни на останньому щаблі, напарник, що тримає річ (розділ 4; зараз друг лише сповільнює натяг); лещата, паяльник і тонкі інструменти, куплені за гроші; рвані кишені після укусу; рюкзак, який вовк тягне до лігва (розділ 6); вовк, що ламає речі в хаті одну за одною (розділ 7). «Години» в розділі 9 це здогад автора, а не досвід.
>
> Назви паперів у тексті: `HOURS` = [Hours.md](Hours.md), `FEAR` = [Fear.md](Fear.md), `BREAK` = [Break.md](Break.md), `REDESIGN` = [Redesign.md](Redesign.md), `REDESIGN_B` = [RedesignB.md](RedesignB.md), `LEAD` = [Lead.md](Lead.md). Номери рядків коду старі.

**Marks:** [C] fact from the code or `CurrentState.md`. [P] from the player or the brief. [J] my judgement. All new numbers are [J]: a paper model, not yet played.

## 0. The idea

Today the money lies at the door, weighs nothing, comes back, and has no use once the debt is covered. No system needs another.

The redesign rests on one chain:

**Real money is far away and heavy → it needs the cart and the whole day → it is broken → it needs the bench at night → the bench needs power and makes noise → noise brings the wolf to the wire → the wire eats fuel → fuel must be bought or fetched → so you go out again, to a place where the wolf may now sleep.**

| Minute | Wants | Fears | Decides |
|---|---|---|---|
| Morning | the best load for today | choosing too far | which big place, what to take along |
| Midday | six good pieces | a sleeping wolf, the clock | which pieces, one more or home |
| Dusk | to get the cart in | leaving it outside | drop the load or risk the dark |
| Night | finished pieces | the piece breaking, the wire, an empty tank | hammer or wait, one more blow or stop, bench or relic |
| Dawn | to pay | being short | sell now, or hold for repair |

## 1. Root causes

1. **Balance.**
   - A small place drops 1.95 things on average (25/55/20% for one, two or three) [C]. New goods cost $30 to $190 [C]. At an assumed $80 each, a place is worth about $155.
   - The first payment, 15% of $2,600 = $390 [C], is then three places. The whole debt is about 17.
   - Eleven places stand within 178 m [C], and the clock of day 1 waits up to 240 s for the first sale [C].
   - `PayAmount` accepts only what is due [C], so a rich player has nothing left to do.
2. **Bench.** It costs nothing, needs no material and takes almost every item. Three hits add 60%, and the first target is 17% of a 1.9 s lap [C]. By day the wolf sleeps, so a miss costs nothing. There is no decision in it.
3. **Cart.** Every item is one pocket slot, whatever it is [C]. Four slots are full after two places, and the next place is seconds from home.
4. **Big places.** Distance only raises the rare chance from 7% to 27% [C]. The screen also works against them: `NextSpot` always picks the nearest unsearched small place, and "Look around the big places" appears only when none is left [C].
5. **No fear.** By day the wolf sleeps in its den [C]. On night 1 it stays within 150 m of a den that is 670 m away [C, P]. After a bite it retreats for 10 to 12 s [C].
6. **Death.** It costs $150, returns full hearts, leaves the bag to be fetched, and skips the rest of the night [C]. It is a cheap bed that also heals.
7. **Generator.**
   - Six nights last 1,110 s at 0.2 fuel/s = 222 units [C]. After the starting 35 that is four cans, $320 for the whole game. A coil halves the burn.
   - Without power the wolf looks for a hidden player only after 70 s and then needs 20 s for the door [C]. A piece of scrap makes it give up once [C].
   - From midnight the bunk runs the clock nine times as fast [C].
8. **Respawn.** `SpotsAtDawn` refills three searched places within 230 m every dawn (solo) and does not remember earlier refills [C]. The same grave can come up again and again.
9. **The whole.** There are many systems, but each is optional and none feeds another. Skipping any of them costs nothing.

## 2. The loop in eight sentences

1. In the morning you choose one big place, because nothing near the cabin pays the debt.
2. You take the cart, because what is worth money there does not fit into a pocket.
3. You load six pieces and turn back in time, because a full cart is slow and dusk does not wait.
4. The pieces are broken and bring 40% as they are, so you invest in the bench and repair them at night.
5. Every blow adds value and strain, and a piece that takes too much breaks.
6. The bench needs the generator and its noise brings the wolf to the wire, so each night is a budget of fuel, noise and time.
7. A bite costs a pocket, a death costs half a day and one of two rescues, and the wolf sleeps next day where you took the most.
8. At dawn of days 3, 5 and 7 the collector takes his part, and whoever has paid everything may leave at once or stay to kill the wolf.

## 3. Economy

### Three kinds of goods

| Kind | How carried | As found | Repaired |
|---|---|---|---|
| Pocket things (existing small goods) | 1 slot | $10–30, fine ones $50–90 | not repairable |
| Heavy, **metal**: chainsaw, pump, outboard motor | arms or cart | $56 | $140 |
| Heavy, **electric**: valve radio, projector, switchboard | arms or cart | $80 | $200 |
| Heavy, **fine**: gramophone, sewing machine, mantel clock | arms or cart | $96 | $240 |

Scrap, old tools and coils become **parts**. They still sell, for $15 to $25.

### Money in the world (solo, placed once, never refilled)

| Where | Distance | Content | As found | All repaired |
|---|---|---|---|---|
| About 11 small places | under 180 m | one thing each | $200 | $200 |
| About 59 small places | farther | one thing each | $1,060 | $1,060 |
| Sawmill | 220 m | 9 metal | $504 | $1,260 |
| Depot | check per seed | 8 electric | $640 | $1,600 |
| Radio mast | check per seed | 4 electric | $320 | $800 |
| Village | 590 m | 12 fine | $1,152 | $2,880 |
| Den | 670 m | 2 gold bars at $500 | $1,000 | $1,000 |
| 4 quiet places | varies | one fine pocket thing | $240 | $240 |
| Relics, 6 nights | 100–320 m | 14 at $150 | $2,100 | $2,100 |
| Contracts, days 2–6 | varies | 5 at $90 | $450 | $450 |
| Crate or backpack, days 2–5 | roadside | 4 at about $100 | $400 | $400 |
| **Sum** | | | **$8,066** | **$11,990** |

A small place gives a supply or part (45%), junk (40%) or a fine thing (15%): about $18 in money. All seventy stay, so the forest does not feel empty, but they now feed the bench, the tank and your health instead of the debt.

### What comes new each day

| Day | Day length | Night length | Relics | Other |
|---|---|---|---|---|
| 1 | 480 s | 150 s | 1 | clock waits only while you are inside the fence |
| 2 | 480 s | 180 s | 2 | contract, crate |
| 3 | 450 s | 210 s | 2 | contract, backpack |
| 4 | 450 s | 240 s | 3 | contract, crate or backpack |
| 5 | 420 s | 240 s | 3 | contract, crate or backpack; collector takes gold from now on |
| 6 | 420 s | 270 s | 3 | contract |

### Debt

| Players | Total | Dawn 3 | Dawn 5 (sum) | Dawn 7 (sum) | Stock factor |
|---|---|---|---|---|---|
| 1 | $3,800 | $500 | $1,900 | $3,800 | 1.0 |
| 2 | $6,000 | $780 | $3,000 | $6,000 | 1.6 |
| 3 | $8,300 | $1,080 | $4,150 | $8,300 | 2.2 |
| 4 | $10,200 | $1,330 | $5,100 | $10,200 | 2.7 |

- Paying ahead is allowed at any time.
- The cheap first campaign goes. Each win adds 10%, up to 40%.
- "Greedy collector" shrinks to +5 and +10 points. "Fuel shortage" becomes 20 units at the start and cans at +25%.
- The figures for three and four players are the least certain ones here.

### Income of a solo player per day, including the night after it

| Day | Careless | Average | Strong |
|---|---|---|---|
| 1 | $250 | $400 | $800 |
| 2 | $350 | $600 | $1,000 |
| 3 | $400 | $800 | $1,280 |
| 4 | $400 | $900 | $1,280 |
| 5 | $350 | $950 | $1,300 |
| 6 | $300 | $950 | $1,300 |
| **Gross** | **$2,050** | **$4,600** | **$6,960** |
| Bench, fuel, medicine | $400 | $800 | $1,170 |
| **Net** | **$1,650** | **$3,800** | **$5,790** |

- **Careless:** has $440 at dawn 3, misses, misses again at dawn 5, and the run is over.
- **Average:** holds $720 against $500, then $1,480 against $1,400, then $1,900 against $1,900. One good or bad night decides, which is what "wins half the time" means here.
- **Strong:** has earned about $3,350 of $3,800 by dawn 5 and pays the rest that evening. He then leaves or hunts. Nobody waits out days.

**How the average is built:** one cart load a day, three pieces repaired per night at about 85% of full value, the rest sold as found.

## 4. The workbench

### Investment

| Stage | Cost | Part to bring | Repairs |
|---|---|---|---|
| Bare plank | – | – | nothing, it only sells |
| I. Vice | $120 | 1 old tools (they lie on the porch) | metal |
| II. Soldering iron | $220 | 2 coils | electric |
| III. Fine tools | $350 | watchmaker's roll, lies in the village | fine |

Stage I pays for itself with two good repairs. Buying II before dawn 3 is a real gamble against the first payment. Stage III needs a trip to the village before the village pays in full.

### Activity

A piece goes on the bench with the generator running. Two numbers matter: **points** (value) and **strain** (risk). Every piece has a hidden limit from 4 to 7.

| Action | Time | Noise | Effect |
|---|---|---|---|
| Careful blow | 8 s | 12 m | +1 point, +1 strain |
| Hard blow | 5 s | 45 m | +2 points, +2 strain |
| Missed needle | – | 45 m | no point, +1 strain |
| Fit a part (one per piece) | 4 s | 12 m | −2 strain |
| Stop | – | – | keep what you have |

| Points | 0 | 1 | 2 | 3 | 4 | 5 | 6 | Broken |
|---|---|---|---|---|---|---|---|---|
| Share of full value | 40% | 50% | 60% | 70% | 80% | 90% | **125%** | 15% |

**The decision.** Shortly before its limit the piece creaks. One more careful blow is then always safe. A second one breaks it one time in three. Because the sixth point jumps to 125%, that gamble is close to fair and depends on your cash, your parts and the hour.

**The night around it.** The wolf comes to hammering. When it is at the wire you can stop and stay quiet, throw junk to lead it away, or hammer on and pay in fuel. On the night of Hearing only careful blows make sense.

**Friends.** A second person holds the piece: the limit rises by one and blows take half the time. A third watches the wire or fetches a relic.

**For the programmer.** `mended` is already synchronized and survives the cart as `prefab|mended` [C]. Pack points, strain and limit into that one number. The limit must not depend on the item id, because unloading the cart creates a new id [C], and players would reroll it.

## 5. Distance, weight and the cart

- A heavy piece goes into the arms, one at a time. You cannot run or jump. `Burdened` already does exactly this [C].
- The cart takes six things. On the road it does 4.5 m/s empty and loses 0.25 m/s per piece, so 3.0 m/s when full. In the woods it does 2 m/s.

| Trip | By hand, one piece | With the cart, six pieces |
|---|---|---|
| Sawmill, 220 m | about 97 s for $56 | about 170 s for $336 |
| Village, 590 m | about 260 s for $96 | about 376 s for $576 |

A day holds two sawmill trips or one village trip. Small places bring about $50 a minute, a cart load $90 to $120 before repair.

**The cart is also the danger.** It squeaks 20 m far [C]. Where the wolf sleeps you leave it at the road and carry each piece out, crouching.

**The screen must lead there.** After the first sale and two small places, the goal becomes "Take the cart to the sawmill". This one change in `Choose` matters as much as the prices.

## 6. Wounds, bite, death, the end

**The wolf sleeps where you robbed.** On days 1 and 2 it sleeps in the den. From day 3 it sleeps at the big place from which you took the most the day before. Its sleeping behaviour (it growls, listens, and wakes when somebody moves) exists [C], but so far only visitors of the den meet it. The binoculars and the mast now have a purpose: they show where it lies.

**Bite.** Two hearts stay. Each bite also tears a pocket: what is in it falls out, and the pocket stays shut until you are treated. Dawn heals nothing. Treatment is the brew (three mushrooms), one village ration a day, or a medkit, now $120. The growl stays as it is.

**Death.**
- The rangers need half a day. Whoever dies at night wakes at noon, whoever dies by day wakes at dusk.
- You wake with one heart and a torn pocket.
- $300 is added to the debt.
- The wolf drags your bag to where it sleeps. You can get it back, but only from beside it.
- The skipped hours burn fuel, and the collector settles from the cash box before they are skipped.

**The rangers come only twice** when you play alone, and once more for every friend. After that the dead stay dead unless a friend has a defibrillator ($200).

**A run ends** with a death when no rescue is left and nobody stands, with the second missed payment, or with an open debt on day 7. The first missed payment still costs the generator for one night, which now means no fence and no bench.

A death costs an average player roughly $700 to $800 in money and lost time. One can be survived, two hardly.

## 7. The cabin at night

**One rule for the door:** it holds for 20 seconds. Scrap wedges and braces are deleted.

**One rule for the fence:** it holds as long as there is fuel, and every hit costs 6 units.

| Night | Rule | Hits without noise | Fence | Hits | Bench | Sum |
|---|---|---|---|---|---|---|
| 1 | Introductions | 1 | 30 | 6 | 10 | 46 |
| 2 | Light | 2 | 36 | 12 | 10 | 58 |
| 3 | Two of them | 3 | 42 | 18 | 12 | 72 |
| 4 | Hearing | 3 | 48 | 18 | 15 | 81 |
| 5 | The straggler | 4 | 48 | 24 | 15 | 87 |
| 6 | Siege | 8 | 54 | 48 | 15 | 117 |

**Need:** 461 units. Minus the starting 35, that is 8.5 cans.

**Supply:** the radio sells **one can a day** at $80 (two a day for three or four players). About three more lie in the forest. Every can is spoken for, and the sawmill and the truck want one too.

- Night 6 needs more than a full tank, so somebody has to refill in the yard during the siege.
- The coil no longer halves the burn. The generator still chokes once a night from night 3 on.

**Why running in is not enough.** Without power the wolf is inside after about 90 s. It breaks one unsold piece every five seconds, on the floor or on the cart in the yard, and then looks for you. The cabin finally holds something you can lose.

**Why go out at night.** A relic is $150, about the gain of two repaired metal pieces, and costs no fuel. Alone you do one or the other. With friends you do both, with fewer hands at home.

## 8. Ten ways to break this design

| # | Attempt | What stops it |
|---|---|---|
| 1 | Live off the near forest | $200 within 180 m, no refills |
| 2 | Loot while the clock of day 1 waits | it waits only inside the fence |
| 3 | Fetch the gold on day 1 and be done | the wolf sleeps on it, and the collector takes gold only from dawn 5 |
| 4 | Die to skip the night and heal | half a day lost, one heart, $300, one of two rescues |
| 5 | Sit in the dark without the generator | 70 s until it smells you, 20 s of door, then it smashes your goods |
| 6 | Buy a stock of fuel early | one can a day |
| 7 | Always repair everything | a piece takes about 45 s, a night fits three to five, a load has six |
| 8 | Reload to undo a broken piece | the limit belongs to the piece, and there is one autosave |
| 9 | Beat the wolf off with spear and flares, then collect relics in peace | today it stays away until dawn [C]; from night 3 it returns after 60 s |
| 10 | Sell heavy goods to the trader and skip the way home | he buys pocket things only |

**Watch in tests:** four players may be held back by the single bench, and three wolf hits in a row at a bad moment may feel unfair.

## 9. Deletions and build order

**Delete:** refills of small places, sockets and crates. Scrap wedge, door braces, ranger's map. Fuel-saving coil. All night jobs, and all day jobs except one simple contract. Double prices (the mast now announces +25% for one kind of goods). Daytime pay at the sawmill: the saw pays its $180 only after dark.

**Keep unchanged:** stalking, relic scent, night rules, voices, traps, bell, safe, truck, last hunt, stamina.

Effort is in person-hours for people who know the code. It is my estimate from reading the files.

| # | Work | Files | Hours | Line on the screen |
|---|---|---|---|---|
| 1 | All numbers, plus a console simulation of the three players | `CampaignRules.cs` | 4 | "He wants $500 at dawn of day 3." |
| 2 | Deletions | `.Spots`, `.Places`, `.Base`, `.Fittings`, `.Jobs` | 3 | "Searched. Nothing comes back here." |
| 3 | Heavy pieces, arms, cart speed | `LootItem.cs`, `PlayerInventory.cs`, `.Places` | 6 | "Too heavy for a pocket. The cart takes six." |
| 4 | Fixed stock per place | `CampaignState.cs`, `CampaignRules.cs` | 4 | "The sawmill: heavy metal goods, $56 to $140 each." |
| 5 | Bench stages and repair | `.Bench`, `CampaignToil.cs`, `.Fittings`, HUD ring | 10 | "It creaks. One more careful blow is safe." |
| 6 | Fuel, hits, one can a day | `.Base`, `CampaignHunt.cs` | 4 | "Every hit on the wire costs fuel." |
| 7 | Wolf sleeps where you robbed | `WerewolfAI.cs` (`BeginRest`, `FallAsleep`, `EnterGoingHome`), `CampaignHunt.cs` | 5 | "The wolf sleeps where you took the most yesterday." |
| 8 | Visits to the wire, wolf in the cabin | `CampaignHunt.cs`, `WerewolfAI.cs` | 6 | "No power. The door holds for twenty seconds." |
| 9 | Torn pockets | `PlayerHealth.cs`, `PlayerInventory.cs`, `.Night` | 5 | "It tore a pocket. A brew on the stove mends you." |
| 10 | Death, rescues, bag at the wolf | `CampaignState.cs` (`Raise`), `.Night`, `DeathBackpack.cs`, day clock | 6 | "The rangers found you. They will come once more." |
| 11 | Goals and words, paying ahead | `.Goals`, `.Debt` | 5 | "Take the cart to the sawmill." |
| 12 | Twelve props: nine heavy pieces, three bench stages | artists, `CampaignKit.asset`, `BorealCoop.asset` | 16 | – |
| 13 | Save marks, protocol 9, self-test, tuning by play | all | 10 | – |

**Sum: 84 hours**, a full day for ten people. Work 1 comes first. Then 2, 3, 4, 6, 7, 9, 10 and 12 run side by side. 5 needs 3, 8 needs 6, and 11 comes last. Until the props arrive, plain boxes stand in, as the kit already allows for other things [C].

**If time runs short,** cut in this order: the smashing of goods (8), the dragged bag (10), stage III (5). Never cut 2, 3, 4 or 11: they cure points 1, 3, 4 and 8.

**The old complaints stay cured:**

| Complaint | Why it stays cured |
|---|---|
| Did not know what to do | always one goal, now with a reason |
| Map felt empty | all seventy places stay |
| Day too short | days are longer than today |
| Stamina | unchanged |
| Nothing to do at night | bench or relic, every night |

**First test:** one person plays days 1 to 3 alone. With less than $300 or more than $1,000 earned on day 1, change the stock and prices in work 1 before touching anything else.
