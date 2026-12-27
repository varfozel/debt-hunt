# RULES: the six-day game as it was designed

> Правила, за якими 26 грудня 2026 будували шестиденну гру, і пізніші рішення з причинами. Збудовано все, крім розділу 14 (там сказано, що саме). Виняток: «п'ять відмов» і цілі з розділу 13 перевірено лише частково, підсумки в [CurrentState.md](../../Development/CurrentState.md).
>
> Після двох годин гри за цими правилами вердикт був: сирий концепт, цікавий приблизно на пів години. Тобто це опис того, що є, а не зразок для довгої гри. Коли папір і код розходяться, правий код.

**In one line:** by day you haul far, heavy, broken things home on the cart; by night you mend them on fuel and spare parts; the wolf hears the work, comes in acts and takes the best of them.

The chain that must never break: real money is far and heavy → it needs the cart and most of a day → it is broken → it needs a machine at the bench, spare parts, power → the work is heard → the wolf comes to the wire → the wire eats fuel → fuel and parts come from the forest → you go out again, to the place where the wolf now sleeps.

Where the reasons are: [Break.md](Break.md) section 3 (base of this), [Redesign.md](Redesign.md) (corrections), [Fear.md](Fear.md), [Hours.md](Hours.md), [RedesignB.md](RedesignB.md). Where they differ from this paper, this paper counts. Sections 1 to 14 already hold most of the later changes; the last chapter lists every decision made after the first runs, with its reason.

## 1. Time and players
| Day | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| Day, s | 480 | 480 | 480 | 480 | 450 | 420 |
| Night after it, s | 150 | 210 | 210 | 240 | 240 | 300 |

- The clock of day 1 stands still only while everybody is inside the fence, 240 s at most.
- Players' factor F = 1 / 1.5 / 2 / 2.4 for the number of heavy pieces, the van and the relics; the DEBT goes by 1 / 1.6 / 2 / 2.2. Boards of the cart 6 / 8 / 10 / 12.
- No sleeping through the night any more. By day the bunk may bring the dusk nearer (as fast as today).

## 2. Where things are
The four big sites (Sawmill, Village, Depot, Radio mast) are sorted by the length of the ROAD from the cabin. What lies there depends on the rank, never on the kind of site, because distances change with every forest: near is poor, far is rich.

| Rank by road | Heavy pieces, alone (times F) | Machine for the bench | Also |
|---|---|---|---|
| 1 nearest | 4 metal, one more metal by the road to it, 90 to 160 m from the cabin | **drill press** (2 boards) | 1 fuel can |
| 2 | 4 electric, 2 metal | **soldering set** (goes into a pocket) | 1 fuel can |
| 3 | 3 fine, 4 electric | **jeweler's case** (goes into a pocket) | 1 fuel can |
| 4 farthest | 6 fine, 2 electric | none | medkit |
| Den | **strongbox** (3 boards, locked: $60 as found, drilled open $600) | none | as today without gold |

- Pieces stand where a cart gets near: in front of or just inside a door, on a loading dock, within about 25 m of the road. Existing loot sockets first, then free ground beside the buildings, found once and the same for everybody (seed). Extra pieces for friends stand beside the first ones.
- **Nothing ever comes back.** A searched place stays empty for the whole campaign: no refill of small places, sockets, crates, mushrooms near the cabin.
- About 70 small places stay. One thing (70 %) or two (30 %). Under 180 m from the cabin: 50 % parts stuff, 40 % junk, 5 % supplies, 5 % fine. Farther: 40 / 38 / 12 / 10 %. Fuel drums always hold one can; one of them stands for certain in the first ring. No gold, no military case in small places.
- Mushrooms grow only more than 200 m from the cabin.
- Relics after dark: 1, 1, 2, 2, 2, 2 (one more per friend), $70 each, rings as today.
- Targets, checked by the test "riches": everything within 180 m of the cabin brings less than $300; all small places of a forest together less than $1,300; all heavy pieces mended about $4,900 alone.

## 3. Things
| Class | Things (prefab `Loot_...`) | As found | Mended | Machine | Parts | Work |
|---|---|---|---|---|---|---|
| Metal | Generator, ToolChest, Pump (or another metal piece) | $20 | $130 | drill press | 1 | 20 s |
| Electric | Television, Stove, Projector (or radio transceiver) | $25 | $180 | soldering set | 1 | 30 s |
| Fine | Register (cash register), Clock, Bust | $30 | $240 | jeweler's case | 2 | 40 s |

- **Strongbox:** class Metal, needs the drill press, 1 part, 40 s of work (always loud: it is drilled), then it is open: $600. Cracks cost as with everything.
- All of these are HEAVY: they fit no pocket. Machines cannot be sold, dropped machines stay where they are.
- Pocket things have one price and are not mended. They are sold (`E` at the bench) or taken apart for parts (`R` at the bench). Parts stuff: scrap $10, old tools $15, coil $20: **2 parts** each. Junk: boots 10, kettle 15, brandy 15, antlers 20, lamp 25, radio 25: 1 part. Fine pocket things: coins 40, binoculars 45, candlestick 50, watch 60, samovar 60, camera 70, violin 80: 1 part. Military case $90 (wreck and hides only, no gold inside). Gold bar $300, exists once, in the safe. Relic $70.
- Heavy thing in the arms: one at a time, both hands, 2.0 m/s (crouch works), no running, no jump, no flashlight in that hand, no other slot while you hold it. `G` puts it down. The cart takes it from the arms with `E`.
- **Cart** on the road: 5.0 m/s empty (a trot, costs no stamina, `Burdened` off when empty), then .25 m/s less per board, 3.5 m/s with six. Off the road 2.0 at any load. Mud as today. A second player pushing from behind adds .8. A piece takes 1 board, a pocket thing 1, the drill press 2, the strongbox 3. It squeaks as today.

## 4. The bench
- **Machines are the investment.** The drill press, the soldering set and the jeweler's case are found (section 2), brought home and bolted on: 2 parts each, 4 s. Without its machine a class cannot be mended, only sold as found. They stand visibly on the bench. Whoever does not want to look for them may order one by radio: $350, delivered next dawn.
- **Parts** are one number in the cabin (a tin on the bench). At the start of a campaign there are 7.
- The piece lies ON the bench: from the arms with `E`. One piece at a time, everybody sees it. Work needs the generator running.
- **The work, one activity, no clicks:** hold `E`. While you hold, the work goes on and TENSION climbs; let go and it falls. 0 to 40 % tension: slow (x .5). 40 to 75: normal (x 1). 75 to 100: it sings, twice as fast (x 2), and the forest hears it. Over 100: a **crack**, the tension is gone and the hands need 2 s. Tension climbs 100 in about 3 s, falls in about 1.6 s, and the climb changes its pace every 1 to 2 s (.6 to 1.6 times), so that nobody can count it: one has to look and listen. The piece creaks from 85 on.
- First crack: the piece is worth 30 % less. Second crack: scrap (2 parts, no money).
- What is done stays done when you stop. At 100 % it is mended. Who goes on polishes: only the time above 75 counts, 1 % more per second, up to +25 %. Cracks still happen.
- Noise: 12 m below 75, 45 m above, a crack 60 m. At night every second above 75 brings the next visit of the wolf one second nearer.
- The generator burns .2 a second more while somebody works.
- A friend at the bench who holds `E` too: tension climbs a third slower.
- Sell from the bench: `R`. The price stands there before one decides: "Television. As found $25, mended $180". Heavy things are bought by daylight only and two a day (section 5); what is mended waits on the shelf or the floor until then and the wolf wants it.

## 5. Money
- **The buyer's van** comes by day and holds **two heavy pieces a day, three from day 3 on** (times F for friends: 3/4/5, from day 3 on 4/6/7). From dusk to dawn nobody buys heavy things: "Nobody drives out here at night." "The van is full. He comes again tomorrow." Pocket things and relics sell at any time. One sells at the bench as before, the piece is gone at once; the counter begins anew at dawn.
- On a dawn with a payment the collector takes mended pieces out of the cabin at the day's price when the cash is short (the cheapest set that covers it, no matter how many): nobody loses because something was finished at night.
- The buyer pays the plain price until the first payment was made in time, then 15 % more, after the second 30 % more. "Paid in time. From today he pays you a little more." So keeping goods can pay, and goods in the cabin are what the wolf wants.
- Debt alone: $2,400 until the first win (due 360 / 1,200 / 2,400), $3,200 after the first win and from then on (harder terms are signed by the players, [SecondCampaign.md](SecondCampaign.md) C); times F. Due 15, 50 and 100 % at dawn of days 3, 5 and 7, as today. Only what is due can be paid (as today); from the visit on day 5 the whole rest may be paid.
- **Leave or stay:** whoever has paid everything may leave at once. Or he stays: everything he earns until day 7 is his own and stands on the end card, and the last hunt waits.
- A missed payment costs the generator for one night (as today): that night there is no fence and no bench. The second ends the campaign.
- Shop: fuel can $70 (one a day, two with 3 or 4 players), medkit $100, flare $70, spear $150, trap $60, cans on a wire $50, defibrillator $200, a machine $350.
- Day jobs stay but pay 2 parts or one can instead of money. The conditions Greedy and Fuel shortage are clauses now ([SecondCampaign.md](SecondCampaign.md) C): a clause "Short fuel" means an empty tank at the start. The saw at the sawmill pays its $180 only after dark.

## 6. The night: the wolf comes in acts
| Night | Rule | First sign after | Acts |
|---|---|---|---|
| 1 | Introductions | 40 s | 1 |
| 2 | Light | 25 s | 2 |
| 3 | Two of them | 20 s | 2 |
| 4 | Hearing | 20 s | 2 |
| 5 | The straggler | 20 s | 2 |
| 6 | Siege | 15 s | 3 |

**Goods draw it.** What everything heavy at home (inside the fence, on the cart, on the bench) is worth as it stands at dusk: under $250 one act less than the table (at least one), over $1,200 one more. "It smells what you keep."
**An act nobody answers** (no refused touch, no surge, nobody leaned on the door, it was not hurt or caught) brings it back after 12 s for an extra visit, three such visits a night at most; not in night 1 of a first campaign.

One act, if nobody does anything (about 84 s), then 30 s of quiet (20 in night 6):
| Second | What happens | What the player can do |
|---|---|---|
| 0 | A sign at one gate, never the same gate twice running: crows go up, the cans rattle, the hares are silent | go out, or stay at the bench |
| 15, 28, 41 | It touches the wire: sparks, the lamps dip, 4 fuel each | **Lamp in its eyes** for 1.5 s (flashlight on it within 20 m): it lets this touch go. After two at one gate it runs round to another gate (a sign there, the touches go on), a third refusal in the same act ends the act. **Surge** at the generator: hold 3 s, 10 fuel, once a night, throws it off and ends the act |
| 52 | The gate is torn and stays open until mended (6 s, 1 part). In every second act it bites the fuel line first: the current is gone until mended (6 s, 1 part) and started again | trap, flare, spear, cans, bait as today; beating it off ends the act |
| 52 to 72 | It goes for the best heavy piece inside the fence. On the cart or in the yard: it takes it at once. Inside the cabin: it works on the door, 20 s | **Lean on the door** (hold `E`): it lasts 32 s and costs all your stamina |
| 72 to 84 | Inside: ONE bite or ONE thing, then it goes. Whoever crouches away from the door in the dark is found only within 2 m | hide and lose the piece, or stand in its way |

- With the power off there is no wire: every act begins at the door or at the cart. The free throw-out when the power comes back is gone, only the surge throws it out.
- Nothing heavy to take: it takes a fuel can. No can: it wrecks the bench (20 s and 3 parts to mend, machines stay).
- What it took lies beside its bed in the morning.
- The door stays broken until mended (8 s, 1 part), also at dawn. Scrap wedge and braces are gone.
- Night 3: two gates at the same time, one loud, one quiet. Night 4: with the generator off and nobody moving it walks through the yard, listens and leaves; running it comes. Night 6: two wolves.
- Outside the living wire nobody is safe by sitting still: who stays within 18 m for 45 s is reported to it, 20 to 40 m wrong. Caught ducking, it learns: it finds you within 1.6, then 2.5, then 4 m on later nights.
- Night 1: it sets out near the cabin so that it really arrives. In a first campaign it never takes the last heart that night.
- Fuel: tank 100, start 50, a can 75 (what does not fit is lost, the prompt says so). Burn .2 a second, work .2 more, a touch 4, the surge 10. The coil saves nothing any more, the random clog and the surcharge near the wire are gone. A night needs about 52, 95, 95, 101, 101, 102: the screen says before dusk how much tonight needs.

## 7. The wolf by day
Its bed is the Den on days 1 and 2. From day 3 on it lies at the big site where the goods still there are worth the most, decided at dawn. Ravens circle over it. It sleeps there as it sleeps in the Den today (stirs, listens, wakes from noise). Binoculars and mast show it. If the walk is too long or the ground is bad, it stays in the Den.

## 8. Wounds and death
- **Bite:** you bleed. Until you are treated the wolf gets your scent within 60 m every 5 s (crouching in the dark hides it), and from the second dawn you have one heart at most. No advantage from a bite: the speed after it x 1.25 for 3 s. Treatment: brew (3 mushrooms), medkit, one village ration a day. Dawn heals nothing. The growl stays.
- **Death:** everything you carried is lost (a friend may fetch the bag until dawn), one heart, $150 on the next payment. Alone: died at night, you wake at noon; died by day, you wake at dusk. The hours between are played out: fuel burns, acts still to come take their things, a visit of the collector is settled from the cash box. With friends: you wake at the next dawn or dusk.
- **Rescues:** 2 alone, 1 more per friend, 1 more in a first campaign, for the whole team. "The rangers will come once more." With none left the dead stay dead, unless a friend has a defibrillator. Everybody dead and none left: the campaign is lost.
- Quitting is no way out: the act, its second, torn gates, wounds and where one stood are saved.

## 9. What goes
Refills of every kind; three blows of the bench and the +20 % each; door braces, scrap wedge, yard light, ranger's map (the wall map shows sites and what is left there); fuel saving by coil; night jobs; double prices of the day; the trader's swaps (he buys pocket things for half, and fuel is $60 with him once); free door repair at dawn; sleeping at night; gold in cases, graves, shrines and wells; second gold bar; roasting mushrooms as a heart; the sentence that counts the seconds at the door; the wolf's routine growl on patrol (a sound must mean something).
The truck as an escape: from night 5 only, and it needs a mended or unmended ELECTRIC heavy piece instead of the coil.

## 10. The screen
Always one goal, with a reason and a distance; every new rule gets one line at the moment it is needed, once.
- Day 1, newcomer: talk → "Take the cart. What pays is heavy" → "Bring the cart to the Sawmill" (the site of rank 1) → at the roadside piece: "Too heavy for a pocket. The cart takes six" → at the site "Load the cart: 2 of 6. The drill press goes home first" → "Bring the cart home" (when it is full, or when the way home begins to eat the light: reckon with the real speed) → "Bolt the drill press to the bench" → "Start the generator. The bench needs power" → "Mend the tool chest: $20 now, $130 mended" → sell → "Tonight the fence needs 52 fuel. The tank holds 50".
- Every morning one big site by name: the one with the most still worth fetching that fits into this day, and where the wolf sleeps if it is there: "It sleeps where the most is left. Watch the ravens."
- Small places are offered on the way and when parts or fuel are short: "You need parts. Search a place."
- At night: which gate, what it does, what helps: "It is at the west gate. Your lamp in its eyes holds it off."
- Every morning card: what the night took, what was mended, what is due.

## 11. Files

Which file holds what is written in [CurrentState.md](../../Development/CurrentState.md), chapter "Where it is in the code".

## 12. Contracts between the parts of the code

This is how the parts were planned to call each other. Names in the code may have changed since.

```csharp
// CampaignRules.Goods.cs
internal enum Craft : byte { None, Metal, Electric, Fine }
internal static Craft CraftOf(string prefab);           // None: cannot be mended
internal static Craft MachineFor(string prefab);        // Loot_DrillPress -> Metal, Loot_SolderSet -> Electric, Loot_JewelCase -> Fine, else None
internal static bool Heavy(string prefab);              // fits no pocket
internal static int Boards(string prefab);              // 1, drill press 2, strongbox 3
internal static int Raw(string prefab), Full(string prefab);   // pocket things: both the same
internal static int PartsIn(string prefab);             // taken apart, 0: cannot
internal static int PartsFor(string prefab);            // to mend it
internal static float WorkFor(string prefab);           // seconds
internal static int Pack(int done,int polish,int cracks) => done+polish*128+cracks*8192;   // LootItem.mended, 0: as found
internal static void Unpack(int mended,out int done,out int polish,out int cracks);
internal static int Worth(string prefab,int mended);    // cracks 2: 0; done<100: Raw; else Full*(1+polish/100); one crack: *.7. Without the buyer's rate
// CampaignState (.Stock.cs / .Places.cs)
internal int Rank(int site);                            // 1..4, 0: not a big site
internal float Road(int site);                          // meters by road from the cabin
internal int PiecesLeft(int site), ValueLeft(int site); // heavy pieces still there, their mended value
internal int CartBoards, CargoBoards;                   // room, taken
internal bool CartHome;                                 // inside the fence
internal bool Best(out string word,out Vector3 at,out bool indoors);  // best heavy piece inside the fence: cart, floor or bench
internal bool Remove(string word,Vector3 at);           // takes it out of the world (the wolf has it)
internal LootItem Put(string word,Vector3 at);          // word = prefab|mended
// CampaignState, bench      Word("bench") = piece on the bench; Level("parts"); On("machine/1"), "machine/2", "machine/3" by Craft
internal int Parts; internal bool Spend(int parts);     // server or solo
internal bool Machine(CampaignRules.Craft craft);
// CampaignState, siege      Level("act") 0 none 1 sign 2 wire 3 torn 4 door 5 inside; Level("act/gate"); On("gate/N") torn; On("line") bitten; On("surged")
internal void Hot(float seconds);                       // the bench calls it for loud work at night
internal int TonightNeeds;                              // fuel, for the screen
internal bool Powered;                                  // fence and bench have current
// CampaignState, world
internal float BuyerRate;                               // 1, 1.15, 1.3
internal int Price(string prefab,int mended);           // what is paid now: Worth * BuyerRate
// CampaignState, life
internal int Rescues;                                   // still to come
internal bool Bleeding(PlayerHealth who);
// WerewolfAI, called by the siege; all of them only where the wolf is directed
internal void Prowl(Vector3 at);                        // go there, stand and look in
internal bool Reached(Vector3 at,float within=2);
internal void Touch(Vector3 wire);                      // leap at the wire, sparks, 6 m back, about 1.5 s
internal void Fetch(Vector3 at,string word);            // go there (through the broken door too), take it in the jaws: den.Seized(this,word)
internal void CarryOff(Vector3 to);                     // away with it: den.Carried(this,word) when out of sight; hurt or beaten: den.Dropped(this,word,Vector3 at)
internal void Bed(Vector3 at);                          // from now on it sleeps there
```
Edition: campaigns and saves of the old design cannot go on ("This campaign belongs to an older version. Start a new one."). Network `Protocol` becomes 9.

## 13. What must be true before a person plays it
1. **Money:** within 180 m less than $400; the fastest player holds less than $750 at dusk of day 1; nobody can clear the debt before the visit on day 5.
2. **Five refusals, each of them loses the campaign alone:** no fuel bought or fetched; no cart; nobody defends the cabin; nothing is mended; nobody goes beyond the near and middle woods.
3. **Distance:** six pieces from the site of rank 3 fit into day 3 by road in 9 of 10 forests; the site of rank 4 may need the dark.
4. **Night:** behind a shut door with the power on and nothing done, a piece or a heart is lost in at least 8 of 10 nights from night 2 on; crouching in the forest all night with the light off is found in at least 7 of 10.
5. **Bench:** only slow work and only hot work both earn less than a mix; a crack happens to a careful player about once in five pieces.
6. **A death** costs about $500 in money, goods and time. Alone, an average player wins about half of his first campaigns.
7. **Clear:** a newcomer takes the cart out on day 1 without being told, and mends his first piece within fifteen minutes.

## 14. Second wave, not part of the first build
Nights 2 to 5 dealt from a deck after the first win (Silence, Hunger, Dead wire, Voices are new), the radio names two cards at dawn; the collector's wishes (bring a named thing, part of the debt is gone, never a duty); your own pack from the last run, doorpost, story on the end card; clauses instead of the automatic increase; pages and a fifth ending; the load that comes loose off the road.

Most of this was built afterwards, see [SecondCampaign.md](SecondCampaign.md). Not built: pages, the fifth ending, the loose load.

## Decisions after the first runs, with their reasons

Rules and numbers changed on 26 December 2026, sorted by subject. Where a line differs from a section above, the line is newer. All figures come from the self-test of the game or from the paper model, never from people.

### Debt and money
- First campaign: debt $2,400 (360 / 1,200 / 2,400) and 50 fuel at the start.
- 7 parts at the start instead of 5, and the van takes 3 pieces a day from day 3 on instead of day 5. Reason: the newcomer sold 10 to 12 pieces and needs 16 to 19, and he had no parts in the first nights.
- The strongbox takes three places in the buyer's van, like the three boards on the cart; on days 1 and 2 the van is too small for it. Reason: by selling it for one place the strong player had the whole debt on day 4 in one of five forests.
- No polish on the strongbox, it is opened, not mended: $600 times the buyer's rate. With these numbers strong won 4 of 5 (107 to 1,107 over, never clear before dawn 5), average 2 of 3 (by 6 and 730), careless 0 of 1 (428 short).
- On a payment dawn the collector counts goods at 80 % of the day's price, cheapest set first, strongbox last. The surplus is not paid out, it counts for the next payment; at the last visit it is the player's own on the end card. The sell prompt warns when a small sale shuts an opened strongbox out of today's van.
- The sawmill pays only for what was sawn when the dawn interrupts it.
- A newcomer who follows the goals won 1 of 7 on the first list of near forests, paid 1,722 to 2,400, and was twice short, by 37 and 53. In all drawn forests up to then 3 of 10. The first and second payment were always met, and nobody died. He spends 280 to 820 of what he earns. The debt stayed 2,400. The rule for later: replay the seven forests with the repaired goals, and if fewer than three win, 2,250 (last payment 1,050). This replay was never made.
- Three more newcomer campaigns were lost (earned 2,237, 1,554 and 1,318), two of them by faults of the goals (to and fro between fuel drums and cart after the can of the day; lying down in the last seconds before dawn slept through the whole day). They say nothing about the debt. On a later code 0 of 4, two of them spoiled by faults that were repaired afterwards; the others were short by 53 and 163.
- 24 campaigns in eight near forests on one code: strong 8 of 8 (spare 46 to 660), attentive 6 of 8, average 6 of 8. Nobody had the whole debt before dawn 5, the earliest was 5.74. Measured with a fault of the quiet wolf (second gate torn at once, 6 of 8 grabs of night 3), repaired later: fewer thefts and more wins are to be expected.

### Forests and roads
- Until the first win a new campaign draws only from forests with the site of rank 2 within 450 m and rank 3 within 600 m by road. Measured in the game: at 555 m six pieces come home in one day with 33 s left, at 660 m they would not.
- The cart is as fast as the rule: 4.9 m/s empty, 3.45 with six. 6 to 12 % of a way lie beside the road at 2 m/s.
- Small events on the roads (hare, ravens, prints, gift, killed hare, branch, motor, gust): one after 22 to 30 s of walking with nothing, at least 40 s apart, at most 8 a day. None costs anything. Reason: a minute of walking had nothing to see, hear or decide.
- A bite knocks a heavy thing out of the arms. It lies at his feet, not cracked.
- Whatever fits a pocket never stops a player.

### Cabin and bench
- Heavy pieces get set places along the walls of the cabin, so that the floor stays free.
- At the bench the player is led to one standing point per piece, free as soon as he lets go or moves.
- After a heavy thing the hands stay empty until the player chooses. At the bench: hold `E` works on the piece, short `E` sells the thing in the hand.
- The bench answers from 2.5 m to somebody who has something for it, in the arms or in the pocket. The open leaf of the cabin door lies flat along the wall, because it stood in the way to the bench.
- A wrecked bench never blocks selling or taking a piece off.
- Machines are never carried off by the wolf.

### Fuel and generator
- A fuel can holds 75 instead of 50: one can a day keeps the fence through a night, bench and surge drink from the second.
- The need of fuel a goal reckons with is never more than a full tank holds.
- After an empty tank fuel comes first. At night there is no bench goal on fuel the fence needs until dawn.
- "Stop the generator" is asked once a day, and also when the player leaves with the cart while mendable pieces still wait at home: it burns .2 a second, up to 90 on a day's trip.

### The night
- The acts are spread over the whole night: act k at F + (k-1)(L-F-45)/n, up to 12 s either way, never sooner than 25 s after the last one ended (15 in night 6), last sign at least 70 s before dawn. The 30 s of quiet are gone. Extra visits after an unanswered act stay 12 s later. The screen says when the last act of tonight is over.
- Mended pieces left outside the fence within 80 m count at dusk like goods at home. The wolf takes one per visit, two a night at most, unless somebody stands within 25 m. Raw pieces outside stay safe, and so does everything in night 1 of a first campaign. A hint at the end of the day and a line in the morning say so. A piece in somebody's arms at home counts at dusk.
- A piece the wolf cannot reach is left out for that night; it takes the next best.
- Clawing at the door goes on where it was for 30 s; opening and shutting the door does not reset it.
- A wolf that crosses the doorstep always acts (piece on the bench if it heard work, else the best piece, bite whoever is in its way) and never stands about.
- In a first campaign the wolf's second blow in the cabin costs no heart, but knocks the piece out of the arms and the wolf takes it.
- Two wolves (nights 3 and 6): the quiet one goes for the goods, not for people, and bites only who stands within 3 m of its way or of the piece it wants. It has a weaker sign of its own. At least 2 s of sound before a bite in the yard. Target for a careful player: 1 thing lost in night 3, 1 to 2 in night 6; at most 1 and 2 bites.
- Two wolves, what is said: the goal stays with one gate until it is answered or torn. It changes only when the other wolf is through or two steps further; a new gate is named before it is called torn. While a wolf carries something the goal is the thief, except when the other one is inside the fence within 20 m of the player or he has one heart left. Never two orders at the same time. With one heart the advice stays "hide".
- "Gone for tonight" has two states only. Gone: no wolf within 60 m of the fence, whatever small noise there is at home. Called back: only by loud work (hot part of the bench), a shot, the truck's horn, breaking wood, or somebody outside the fence. The screen says at once what called it; one planned visit at most, then gone again.
- After "gone" nobody knocks at the door any more, because the knocker is the wolf. In night 1 of a first campaign leaving the fence does not call it back, because the goal sends the player out for the relic; loud things do.
- Once tonight's last act is over one may lie down and bring the dawn nearer (all players, not in night 6).
- With friends an act nobody answers costs per player beyond the first one more stolen and one more cracked piece ("It took the register and the clock and broke the television."). Model: friends who defend nothing then win 18 / 7 / 11 % (2 / 3 / 4 players), alone 18 % strong, 0 % average.
- The wisp leaves one relic a night at most.

### Goals and profiles
- A piece that has been begun is finished first, unless fuel, a wound or a payment comes before it.
- A single piece worth $250 or more is worth a day.
- Profiles of the old edition count as newcomers: campaigns, wins, Trust, past runs, hints and perks begin again; name, settings and read notes stay. Clauses can be signed only after a win.
