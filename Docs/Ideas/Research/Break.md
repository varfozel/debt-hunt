# BREAK.md

> Робочий папір від 26 грудня 2026: два проєкти правил зіграно на папері, знайдено дірки й злито в один. Коли його писали, [Redesign.md](Redesign.md) ще не було, а сам папір не має ні посилань, ні запусків гри. Усі числа розраховано, не зіграно. Позначка [C] у тексті це код до перебудови, чинні числа в [CurrentState.md](../../Development/CurrentState.md).
>
> **Збудовано** майже весь розділ 3, але з правками з Redesign.md: один вид роботи на верстаку замість двох, лампа в очі як безкоштовна відповідь, запас за відстанню дорогою, сирі речі дешевші, смерть $150. Чинні правила й числа в [Rules.md](Rules.md).
>
> **Не збудовано:** лишилося те саме, що в списку «Not built» наприкінці розділу 3, крім ночей із колоди, рюкзака, картки, замовлень і умов: їх додали пізніше.
>
> Назви паперів у тексті: `HOURS` = [Hours.md](Hours.md), `FEAR` = [Fear.md](Fear.md), `BREAK` = [Break.md](Break.md), `REDESIGN` = [Redesign.md](Redesign.md), `REDESIGN_B` = [RedesignB.md](RedesignB.md), `LEAD` = [Lead.md](Lead.md). Номери рядків коду старі.

**[C]** = fact from the code. **[B] [F] [H] [L]** = REDESIGN_B, FEAR, HOURS, LEAD. Everything unmarked, including all new numbers, is my judgement on paper and unplayed.

## 1. Playing the two designs

### 1a. REDESIGN_B, strong player alone

Assumed: depot 400 m away, stage III doesn't need stage II, and he stops every piece after two hard blows (4 points, 80%, no risk).

| Day | What he does | Cash after the night |
|---|---|---|
| 1 | 0:49 sawmill, 2:50 home with 6. Sells 3 raw ($168), buys the vice ($120), mends 3 in 45 s ($336), buys a can. Fetches the last 3, mends them by 6:40: **$640, first payment covered**. One relic. | $790 |
| 2 | Village, 376 s, 6 fine. Stage III ($350), can. Six pieces in 90 s: $1,152. One relic. | $1,662 |
| 3 | Pays $500. The wolf sleeps in the village, so he goes to the depot. Stage II, can, 6 electric: $960. One relic. | $1,972 |
| 4 | The wolf sleeps at the depot, so he goes to the village. $1,152, can, one relic. | $3,194 of $3,300 owed |
| 5–6 | One more relic or a few better blows, and it is over after about 43 minutes. **He never sees nights 5 and 6.** | – |

If he fits a part to every piece, he is done in night 3, after about 32 minutes.

- **Stops caring:** about the first payment at 6:40 on day 1, about the run in night 4.
- **Repeats:** two hard blows, 18 times or more.
- **Always right:** every bench stage, and a part for every piece.
- **Never right:** the medkit at $120 (a brew is free), the yard light (a quarter more burn on rationed fuel), the careful blow by day.
- **Can ignore:** torn pockets, because his money rides on the cart. Also the wolf's bed, by alternating sites.

**Arithmetic**
- The stock table ($8,066 / $11,990), the income columns and the fuel table (461 units) add up.
- The stock ceiling is too low. Six points pay 125%, so the real maximum is $13,625.
- The average player doesn't work out. His $800 of costs leaves $80 for days 5 and 6, which is one can. Five bought and three found cans give 435 units against 461 needed. If he buys the sixth, he is $80 short on the last morning.
- "A night fits three to five pieces" holds only for careful blows. With hard blows a piece takes 15 s, and night 2 fits ten.

### 1b. LEAD's loop with FEAR's nights

LEAD names no prices, so I count time, wounds and fuel. Cart at 2.6 m/s, as the goal code plans [C].

| Day | Length | What fits | What happens |
|---|---|---|---|
| 1 | 420 s | Sawmill and back: 210 s | Drill press and other goods. He mends quietly in the remaining 210 s, so nothing is left for the night. |
| 2 | 390 s | A site at 400 m: 348 s | One load. The village would need 494 s. |
| 3 | 360 s | A site at 400 m, 12 s to spare | Last far load. |
| 4 | 330 s | Only the sawmill, now empty | **He stops caring.** Relics are all that is left. |
| 5–6 | 300, 270 s | Nothing | He waits. |

- **Nights:** he stands at the generator and surges at the third spark. That costs 10 fuel, about $16, and the act is over.
- **Always right:** bolting a machine on. Selling one is right only in the last two days, so the choice is not real.
- **Never right:** the loud hammer. A load of six needs about 15 steps, or 180 s of quiet work, and night 3 alone has 210 s.
- **Can ignore:** the village, the jeweller's case and fine goods.

**Arithmetic**
- "There at a run, 107 s" forgets that **the cart has to get there too**.
- "One heart less for the rest of the run" starts from two hearts [C]. The second death leaves none, so "the third time nobody comes" is never reached.
- FEAR's tables (408 fuel, 199 s, door 32 and 52 s) are right, but surges are not counted.
- HOURS' counts (64 runs, 3,360 and 1,560 orders) are right. Its village trip on day 4 "with 2 s to spare" leaves out all loading.

## 2. The holes, worst first

| # | Hole | Smallest cure |
|---|---|---|
| 1 | **Paying ends the game early.** B allows it at any time: over in night 3 or 4. HOURS forbids it until day 7: two days with nothing at stake. | Leave the code as it is: only what is due can be paid [C `PayAmount`], and from dawn 5 the whole rest is due. Then he chooses to leave or stay. |
| 2 | **Crouch in the forest with the light off.** `Cornered` reports only people near a shut door or on the tower [C]. In the open he is found within 2 m. A dark cabin and an empty shelf cost almost nothing. No paper saw this. | Outside the live wire, whoever stays within 18 m for 45 s is reported, 20–40 m wrong. |
| 3 | **B's bench has a safe jackpot.** A part takes away 2 strain, so three hard blows give 6 points at 4 strain, the lowest possible limit. If a piece breaks only above its limit, 125% is certain. By day the noise costs nothing. | Drop points and strain, use LEAD's cracks (section 3). |
| 4 | **FEAR's surge solves the siege** for $16 an act. | One fuse, so one surge a night. |
| 5 | **The village is out of reach** at 2.6 m/s. | Cart 4.5 m/s empty, 3.0 full: 376 s. |
| 6 | **FEAR's wolf takes yard goods first.** One kettle outside the door saves everything inside. | It takes the most valuable heavy piece inside the fence or on the cart. |
| 7 | **The truck becomes the cheapest win.** Coil, tools and a can, from night 3 [C]. B keeps it unchanged. The harder paying gets, the more right the truck becomes. | From night 5, and a heavy electric piece instead of the coil. |
| 8 | **Free rescues** [C, most found by FEAR]: switching the power on throws the wolf out, the bunk skips half the night, reloading moves the wolf away. | Only the surge throws it out. No sleep at night. Save the act and its second. |
| 9 | **Side doors in the economy** [C]: the trader swaps a relic for three cans, cases can hold gold, the safe's bar is worth $600 in a pocket. | Delete swaps, take gold out of cases and small places, bar worth $300. |
| 10 | **Four players can't haul it.** B gives them 2.7 times the goods and one cart with six boards. That is 89 heavy pieces; the documented seed has 30 loot sockets in all. | Cart 6, 8, 10, 12 boards. Goods and debt ×1.5, 2, 2.4. |
| 11 | **B's wolf sleeps where you were yesterday**, so it is never where you go. | It sleeps where the most is **left**. |
| 12 | **Bites cost nothing or are a gift.** Pockets don't matter with a cart. LEAD's bite lets you run without tiring, so I would get bitten on purpose. | Bleeding from FEAR, and no advantage from a bite. |
| 13 | **The cure grows at the door.** The first three mushrooms always stand within 150 m [C]. | None within 200 m. |
| 14 | **The screen leads the wrong way.** `NextSpot` picks the nearest small place, big ones only when none is left [C]. | The goal names one big place each morning. |
| 15 | **HOURS' orders end runs by accident.** The bell fits only day 3, and a missing thing counts as a missed payment. | Not in this version. |

**LEAD's doubts, answered**
- *Reason to go on after he can pay?* Only if staying earns something: see "Leave or stay" below.
- *Does he understand raw prices?* Yes, if both stand on the thing: `Broken pump: $45. Mended: $130`.
- *What makes runs differ?* The wolf's bed follows the goods, so every route changes it. After the first win the nights are dealt.
- *Is quiet the only right way?* Yes in LEAD's version. No once slow work drinks fuel.

## 3. The merged design

**In one line:** far, heavy, broken things come home on the cart by day and are mended at night on fuel and spare parts, while the wolf comes in acts and takes the best of them.

### Where the papers contradict each other

| Question | Decision | Why |
|---|---|---|
| Pay ahead [B], or only at the end [H]? | Neither, keep today's code | Four nights are always played, and nobody has to wait two days |
| Buy bench stages [B], or haul machines [L]? | Haul them. They cannot be sold. | One rule gives the cart, the far places and the bench a purpose |
| Points and strain [B], or cracks [L]? | Cracks | Hole 3, and it reuses today's three blows |
| Fence holds with fuel [B], or only delays [F]? | Delays | Otherwise he fills up, shuts the door, and complaint 7 is back |
| Bed: yesterday's site [B], or drawn per run [H]? | Where the most is left | Can't be dodged, and differs from run to run by itself |
| Two-night bite clock [L]? | No, bleeding [F] | An unlucky bite must not end a friend's evening |
| Wake at noon [B], or beside the den [F]? | Alone: half a day later in the cabin. With friends: at the next dawn or dusk. | One heart beside the wolf means dying twice. A friend must not sit and watch for six minutes. |
| Bag beside the wolf [B, F]? | Gone at dawn. Until then a friend can fetch it. | Promise 4 |
| Days shrink [L], or stay long [B]? | They shrink, but later | The village fits through day 5, and on day 6 only in the dark |
| Tension gauge, window, false signs [F]? | Not today | Acts on a clock with changing gates already do the work |

### Time

| Day | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| Day (s) | 450 | 450 | 420 | 420 | 390 | 360 |
| Night (s) | 150 | 180 | 210 | 240 | 240 | 280 |

The clock of day 1 stands still only while he is inside the fence, for at most 240 s.

### Debt and players

| Players | First campaign | After the first win | Goods | Cart boards |
|---|---|---|---|---|
| 1 | $2,700 | $3,000 | ×1 | 6 |
| 2 | $4,050 | $4,500 | ×1.5 | 8 |
| 3 | $5,400 | $6,000 | ×2 | 10 |
| 4 | $6,500 | $7,200 | ×2.4 | 12 |

- Payments stay at 15, 50 and 100% [C]. Each further win adds 10%, at most +40%.
- Extra pieces for friends stand beside the first ones at the same socket. The rows for 3 and 4 players are the least certain.

**Leave or stay.** Whoever pays everything from dawn 5 on may leave at once. Or he stays until day 7: everything he earns then goes on the end card as his own, and the last hunt waits at the end.

### Goods (solo, placed once, never refilled)

| Place | Content | Raw, each | Mended, each | Sum mended |
|---|---|---|---|---|
| Sawmill, 220 m | 5 metal, **drill press** | $45 | $130 | $650 |
| Radio mast | 4 electric, **soldering set** | $60 | $180 | $720 |
| Depot | 8 electric, in sealed containers | $60 | $180 | $1,440 |
| Village, 590 m | 10 fine, **jeweller's case** | $80 | $240 | $2,400 |
| Den, 670 m | 1 chest, 3 boards | $600 | – | $600 |
| 11 small places under 180 m | junk, parts, fuel | – | – | about $200 |
| 59 small places farther out | the same, more fine things | – | – | about $1,350 |
| Relics 1, 2, 2, 3, 3, 3 | after dark, one more per friend | $140 | – | $1,960 |
| Safe | gold bar | $300 | – | $300 |
| Crate and backpack, days 2–5 | as today | – | – | about $240 |
| **All** | | **$6,395** | | **$9,860** |

- **Small places:** one thing (60%) or two (40%). Junk is $15, fine pocket things $60. The chance of a fine one is 5% under 180 m, 15% beyond. Fuel drums always hold one can, as today [C].
- **Cart on the road:** 4.5 m/s empty, 3.0 full, in even steps by load. In the woods 2.0. A second person pushing adds 1.0. Machines take 2 boards.
- **Without the cart:** one heavy piece in the arms, walking.

### Bench

One new number in the cabin: **spare parts**. At the bench `E` sells a pocket thing and `R` takes it apart. Scrap, tools and coils give 2 parts, everything else gives 1.

| Work | Metal | Electric | Fine |
|---|---|---|---|
| Machine it needs (2 parts to bolt on) | Drill press | Soldering set | Jeweller's case |
| Parts per piece | 1 | 1 | 2 |
| Steps | 2 | 3 | 4 |
| Slow, with placing | 28 s | 40 s | 52 s |
| Hammered, with placing | 16 s | 22 s | 28 s |

| Per step | Slow (hold `E`) | Hammer (`R`, three blows as today) |
|---|---|---|
| Time | 12 s | about 6 s |
| Noise | 12 m | 26 m, a miss 60 m |
| Risk | none | fewer than two good blows: a crack |
| Fuel, 0.4 a second | 4.8 | 2.4 |

The first crack costs 30%, the second leaves scrap. The generator must run.

**Neither way always wins.** At 75% good blows a hammered electric piece brings about $149 on average. Slow work brings $180, but takes nearly twice as long and burns $11 more fuel. With six pieces waiting, hammer. With two left, go slow.

### Night

| Night | Rule | First sign | Acts | Fence | Touches | Bench | Fuel |
|---|---|---|---|---|---|---|---|
| 1 | Introductions | 40 s | 1 | 30 | 12 | 10 | 52 |
| 2 | Light | 25 s | 2 | 36 | 24 | 29 | 89 |
| 3 | Two of them | 20 s | 2 | 42 | 24 | 29 | 95 |
| 4 | Hearing | 20 s | 2 | 48 | 24 | 29 | 101 |
| 5 | The straggler | 20 s | 2 | 48 | 24 | 29 | 101 |
| 6 | Siege | 15 s | 3 | 56 | 36 | 10 | 102 |
| **All** | | | **12** | **260** | **144** | **136** | **540** |

That is about 10 cans after the starting 35 units: six from the radio, four from the forest. I estimate four to six fuel places per map from the planner; check it.

**One act, 72 s**

| Second | What happens | Answer |
|---|---|---|
| 0 | Sign at one gate, never the same gate twice running | Go out or stay |
| 12, 22, 32 | Touches the wire, 4 fuel each | **Surge:** 3 s at the generator, 10 fuel, once a night. Ends the act. |
| 42 | Gate torn. In every second act it bites the fuel line first. | Trap or flare |
| 42–62 | Works on the door | Lean on it (`E`, up to 18 s): the door lasts 32 s |
| 62–72 | Inside: one bite or the best heavy piece, then it goes | Crouch away from the door and lose the piece |

- 30 s of quiet follow, 20 s in night 6.
- Gate, door and fuel line stay broken until mended: 1 part and 6 s each. A torn gate shortens the next act to 42 s.
- With no heavy piece to take, it takes a can. With no can, it wrecks the bench: 3 parts and 20 s.
- What it stole lies beside its bed in the morning.
- Night 4: if the generator is off and nobody moves, it listens and leaves.
- Caught ducking, it learns: it finds you within 1.6, then 2.5, then 4 m on later nights.
- In night 1 of a first campaign it never takes the last heart.

### Wolf by day, wounds, death

| Rule | Number |
|---|---|
| Bed | Den on days 1 and 2. From day 3 where the goods left are worth the most. Ravens circle there. |
| Bleeding after a bite | Scent within 60 m every 5 s until healed. Crouching in the dark hides it. |
| Bite | From the second dawn one heart at most, until the brew |
| Heart | Medkit $100, ration, brew |
| Death | +$300 on the next payment, pockets lost, one heart |
| Alone | Night death: wake at noon. Day death: wake at dusk. Skipped acts take their pieces, skipped hours burn fuel. |
| Rescues | 2 alone, 1 more per friend, 1 more in a first campaign. Then dead is dead, unless a friend has a defibrillator ($200). |

**Shop:** can $80 (one a day, two for 3–4 players), medkit $100, flare $70, spear $150, trap $60, cans on a wire $50, defibrillator $200.

### Does it add up?

| Alone | Average, first campaign ($2,700) | Perfect, later campaign ($3,000) |
|---|---|---|
| Day 1 | Press, 4 metal: $330 | 5 metal, relic: $790 |
| Day 2 | Mast: $480 | Village, unguarded: $1,100 |
| Dawn 3, after two cans | $650, pays $410 | $1,730, pays $450 |
| Day 3 | Depot: $790 | Mast: $860 |
| Day 4 | Village beside the wolf: $430 | Depot: $1,360 |
| Dawn 5 | $1,220 after one theft, pays $940 | Has earned $3,790 net and may leave |
| Days 5, 6 | Village $830, chest $670 | His own money |
| Dawn 7 | $1,620 against $1,350 | – |

The average player has $270 to spare, so one death nearly costs him the run. The perfect player can't leave before four nights.

### Delete

- Refills of small places, sockets and crates
- All day and night jobs, double prices, the trader's swaps
- Door braces, scrap wedge, yard light, ranger's map (the wall map shows what is left)
- The fuel-saving coil, the random clog, the surcharge for a wolf near the wire
- Sleeping at night, free door repair at dawn, the message that counts the seconds
- Saw pay by day; $180 after dark stays

### Build order

Sizes instead of hours, because I have no measure of the team's pace: **S** numbers or one function, **M** one or two files, **L** state with saving, network and screens.

| # | Work | Files | Size | Needs | Line on the screen |
|---|---|---|---|---|---|
| 1 | Numbers, and a console run of both columns above | `CampaignRules.cs` | M | – | – |
| 2 | Deletions, truck, gold, mushrooms | `.Spots` `.Places` `.Jobs` `.Listen` `.Items` | S | – | "Searched. Nothing comes back here." |
| 3 | Heavy pieces, arms, cart speed and boards | `LootItem` `PlayerInventory` `.Places` | L | 1 | "Too heavy for a pocket. Bring the cart." |
| 4 | Fixed stock per site, both prices in the prompt | `CampaignState.cs` | M | 1, 3 | "Broken pump: $45. Mended: $130." |
| 5 | Parts, machines, steps, cracks | `.Bench` `CampaignToil` `.Fittings` | L | 3 | "Slow is quiet and thirsty. Fast is loud and can crack it." |
| 6 | Torn gates, acts, surge, leaning, mending | new `.Siege`, `CampaignHunt` `WerewolfAI` `.Base` | L | 1 | "It is at the wire. Surge at the generator, once a night." |
| 7 | Theft of the best piece | `.Siege` `.Items` | M | 3, 6 | "It took the gramophone. It lies where the wolf sleeps." |
| 8 | Bed where the most is left, ravens | `CampaignHunt` `WerewolfAI` `CampaignRaven` | M | 4 | "It sleeps where the most is left. Watch the ravens." |
| 9 | Hiding outside, learning, starting near people in night 1 | `CampaignHunt` `WerewolfAI` | S | – | "It knows that trick now." |
| 10 | Bleeding, death, rescues | `.Night` `CampaignState.cs` `PlayerHealth` | L | 6 | "The rangers will come once more." |
| 11 | Goals: one big place each morning | `.Goals` | M | 3–6 | "Take the cart to the sawmill." |
| 12 | Saving acts and gates, protocol 9, new save edition | all | M | 3–10 | – |
| 13 | Props: three machines, about seven heavy pieces, chest, torn gate | artists, kit list | M | – | – |

- **At once, side by side:** 1, 2, 9, 13. **The chain that decides the day:** 3 → 5 → 11, and beside it 6 → 7 → 10.
- **If the day gets short,** cut in this order: 8 (the wolf stays in the Den), the fuel line in 6, the learning in 9. Never cut 3, 4, 5, 6 or 11.
- **Next version:** nights dealt from a deck after the first win, your own old pack, the story on the end card [all H].
- **Not built:** orders, clauses, pages, a fifth ending, window attacks, a tension gauge, torn pockets, a two-night bite clock.

**Where I would attack this version:** solo, bench and generator may pull so hard that nobody goes out for relics. And fuel is tight: if a map has only two fuel places, night 6 is dark for everybody.

## 4. Five things that must be true before the player gets it

1. **Money.** On ten seeds, everything within 180 m of the cabin sells for less than $300. The fastest tester holds less than $750 at dusk of day 1, and nobody can clear the debt before dawn of day 5.
2. **Distance.** On ten seeds, one person brings six pieces from the village by road in at most 390 s. At least 4 of 5 new testers take the cart out on day 1 without being told by us.
3. **Night.** Someone who shuts the door with the power on and does nothing loses a piece or a heart in at least 8 of 10 nights from night 2 on. Someone who crouches in the forest all night with the light off is found in at least 7 of 10.
4. **Bench.** Over ten nights with six pieces waiting, only slow or only hammered work earns at most 15% more than a mix. At least 4 of 5 new testers mend a piece within their first ten minutes and can say why raw things bring little.
5. **Stakes.** A death costs at least $500 in money, goods and lost time. Of ten solo first campaigns by average testers, four to six end paid, and at least eight reach day 3 alive.
