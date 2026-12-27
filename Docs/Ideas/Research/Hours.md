# HOURS: why play this again tomorrow?

> Робочий папір від 26 грудня 2026, до перебудови правил: чому грати ще раз завтра. Згадки про інші ігри написано з пам'яті, посилань немає, їх ніхто не перевіряв. Описи «сьогодні» стосуються старої гри.
>
> **Збудовано**, часом в іншому вигляді: ночі з колоди й чотири нові карти, лігво в іншому місці, зіпсоване місце на карті, папірці збирача (як добровільна знижка, а не обов'язок), власний рюкзак, одвірок, картка з історією, умови й довіра, швидший візок. Усе це починається з другої кампанії, див. [SecondCampaign.md](SecondCampaign.md).
>
> **Не збудовано:** вісім сторінок і п'ятий фінал (2.5); своє питання на кожен день (розділ 3: торговець платить повну ціну в день 4, вовк неспокійний у день 5, порожнє лігво в день 6); речі для збирача, яких немає в грі: приймач щогли, терези торговця, повний візок дощок, мотор вантажівки; шкура вовка на стіні за 15 довіри.
>
> Назви паперів у тексті: `HOURS` = [Hours.md](Hours.md), `FEAR` = [Fear.md](Fear.md), `BREAK` = [Break.md](Break.md), `REDESIGN` = [Redesign.md](Redesign.md), `REDESIGN_B` = [RedesignB.md](RedesignB.md), `LEAD` = [Lead.md](Lead.md). Номери рядків коду старі.

[C] = fact from the code or `CurrentState.md`. [M] = memory of other games, unchecked. Everything unmarked is my judgement.

## 0. In short

The game changes its map from run to run, but not its questions. Every run has the same nights in the same order, the same wolf's bed, the same notes and the same payments. Five changes fix that, mostly by dealing out what already exists:

1. The collector wants a **thing** as well as money.
2. The nights are **dealt from a deck**, and at dawn you know only half of tonight's card.
3. The wolf **sleeps somewhere else** in each run, and one site is out of order.
4. Your last run **lies in the next one**, and harder contracts are your own choice.
5. Eight pages, found over several runs, lead to a **fifth ending**.

**Delete:**
- the dawn refill of searched places
- the automatic debt increase after every win
- Pack, Fuel shortage and Greedy as random forest conditions (they become contract clauses)
- "The straggler" when playing alone

## 1. What one hour exhausts

| What | Proof [C] | Consequence |
|---|---|---|
| Nights | `Rule(day)` is `(NightRule)(day-1)` | Same six, same order, in every world |
| Night 5 alone | `Victim(farthest)` has only one candidate | Solo, only the prowling distance changes (18–45 m instead of 30–80 m) |
| **Nights 5 and 6** | After the day 5 visit, `DueNow` is the whole debt. `PayIn` → `Credit` → `Clear` ends the campaign at once | A rich player finishes on day 5 and never sees the siege. That is 36 minutes of clock time |
| Whole run | Days total 34.5 min, nights 18.5 min | 53 minutes, less with the bunk |
| Near loot | 11 places planned within 58–178 m, 1.95 things each on average | About 21 things. The first payment is $390, or $19 per thing. The new sale goods start at $30 |
| Distance | Chance of a rare find is 7% near home, 27% at most | Little reason to go far |
| Same grave again | `SpotsAtDawn` refills 3 searched places within 230 m (solo) every dawn | Complaint 8, exactly |
| Safety | All nights burn 222 fuel. You start with 35 and a can holds 50 | Four cans, $320, before wolves touch the wire. With a coil, two cans |
| Day jobs | Day 1 is always "read a note". Days 2–6 use 5 of 7 jobs | 71% seen in one run |
| Night jobs | 4 of 7, then always "keep the generator running" | Seen in two runs |
| Story | 13 notes with fixed text and place. Only the safe digits change | Nothing new to read in run two |
| Small places | 16 kinds × 3 lines, about 70 places | Most lines seen in one run |
| Sites | The same 11 every time, the wolf always in the Den | The map is learned once |
| After a run | 6 perks, and a debt that grows 25% per win up to double | The only long-term change is a bigger number |

The release checklist still lists early full payment as a feature. The comment above `PayAmount` says the opposite was intended.

## 2. The five things

What other games suggest [M]:
- **Lethal Company and R.E.P.O.** live on hauling awkward things together under a quota.
- **Phasmophobia** makes every round a question to be answered from clues.
- **Deep Rock Galactic** multiplies a few mission types by place and hazard.
- **Inscryption's** Kaycee's Mod lets the player choose the difficulty.
- **Darkwood and DREDGE** are carried by authored discovery, which is strong but runs out.

The first four are cheap here. The fifth is affordable only in small doses.

### 2.1 The slip: he wants a thing, too

**Rule.** After the first talk and after the visits on days 3 and 5, two slips lie on the table. Take one with `E`. By the next visit he wants the money **and** that thing. Missing either one counts as one missed payment. He takes no money instead of the thing, so a rich player still has to go.

If nobody chooses before dusk, the upper slip counts. One slip always names one of the two nearer sites of its stage, the other one of the two farther.

**Heavy things** move only on the cart. They stand as scenery until the cart is within 6 m. Hold `E`, and they become a word in the cart's cargo, filling 2 to 4 of its 6 boards. Only the yard unloads them. No new physics or loose network object is needed.

| Stage | Thing | Where | Boards | Work | Its price |
|---|---|---|---|---|---|
| I, day 3 | Saw blade | Sawmill | 3 | 12 s, noise 26 m | No saw money afterwards |
| I | Radio receiver | Mast | 2 | 10 s, noise 26 m | No forecast, no radio voice |
| I | Iron stove | Village | 3 | 8 s | No more rations |
| I | Trader's scales | Shelter | pocket | Swap for a swamp relic | You must own a relic |
| II, day 5 | Strongbox | Depot, marked container | 3 | Tools or axe, noise 45 m | Costs the tool |
| II | The bell | Village | 4 | 12 s | Rings on the cart every 8 s, 60 m |
| II | A load of boards | Sawmill | 6 | One full saw run with fuel | Fills the whole cart |
| II | Proof that it lives | The wolf | pocket | 20 s within 25 m, camera in hand | You must find a camera |
| III, day 7 | Truck engine | Truck | 4 | 15 s, noise 45 m | No escape by truck |
| III | What it sleeps on | The wolf's bed | pocket | 8 s beside the sleeper | It may wake |
| III | Stepan's gold bar | Safe | pocket | All four digits | Worth $600 otherwise |
| III | Your generator | Cabin | none | He takes it at dusk of day 6 | The siege without a fence |

Four things in each of three stages make 64 different runs before anything else varies.

**Texts**
- On the table: `Two slips. Take one. He wants it by dawn of day 3, with the money.`
- Slip: `THE BELL FROM THE VILLAGE. It will ring all the way. That is not my problem.`
- Slip: `YOUR GENERATOR. For one night. You'll manage.`
- Goal: `Bring the cart to the Village. He wants the bell`
- At the thing, without the cart: `Too heavy to carry. Bring the cart`
- He leaves without it: `The money is right. The bell is not here. That counts.`

**The cart must be quicker.** The goal code plans with 2.6 m/s [C]. The Village is 590 m away, so there and back takes 454 s, longer than any day. Set 3.6 m/s on roads, which makes it 328 s. That fits days 1 to 3, and day 4 with 2 s to spare. A second player pushing gives 4.4 m/s, or 268 s. Tell them: `Two push faster than one.`

**Files**

| File | Change |
|---|---|
| `CampaignRules.cs` | Order table. `Collect` gets `bool goods` |
| `CampaignState.Debt.cs` | `Settle`. `Clear` only at the last visit |
| `CampaignState.Places.cs` | Cargo by weight instead of word count |
| `CampaignState.Goals.cs`, `Prompts.cs` | Goal and prompts |
| New `CampaignState.Orders.cs` | Choosing, loading, handing over |
| `CampaignKit.asset` | Props: blade, receiver, strongbox, engine, scales, slips. Bell and stove exist |

### 2.2 The nights are dealt

**Rule.** The first campaign keeps today's order, because it teaches. After that, night 1 is Introductions, Light or Hearing. Nights 2 to 5 are four different cards from the rest of the deck. Night 6 is always the Siege. That gives 3,360 orders for a group and 1,560 alone, where The straggler is left out.

**At dawn the radio names two cards, and one of them is true.** The repaired mast tells which. This gives the coil and the mast a daily purpose, and the day a plan.

| New card | Numbers | Line at dusk | What you do by day |
|---|---|---|---|
| Silence | No howl, growl or steps. Speed ×0.9 | `Tonight it makes no sound. Watch your lamp: it stutters when it is near.` | Buy cans on a wire, stay in pairs |
| Hunger | Twice the relics. Scent reach ×1.5 | `Tonight twice as many relics glow, and it smells them from farther away.` | Clear a route, place traps |
| Dead wire | The fuel line clogs three times, not once | `Tonight the fuel line clogs three times. Somebody has to go out.` | Scrap for the door, a flare by the generator |
| Voices | Three knocks. The radio always lies | `Tonight it asks to be let in. Friends whistle first.` | Agree on the whistle (`Q`) |

The stuttering lamp, the knock, the clogged line, the whistle and the lying radio all exist [C]. These cards mostly change counts and switches.

**Text at dawn:** `Tonight: Silence or Hunger. The mast knows which.`

**Files**
- `CampaignRules.cs`: `Rule` reads an order set at the start, as `Tier` already is. Also `Wolf`, `Title`, `Warning`, `Relics`.
- `WorldRecipe.cs`: new domain `Nights=24`.
- `CampaignState.cs`: set the order in `Bind`, so that guests have it too.
- `CampaignState.Finds.cs`, `Tricks.cs`, `Relics.cs`: several clogs and knocks, scent reach.
- `WerewolfAI.cs`: Silence in `BroadcastSound`, and no howl in `CampaignHunt.cs`.

### 2.3 Where does it sleep?

**Rule.** From the second campaign on, the wolf's bed is drawn from five sites: Den, Sawmill, Mast, Village, Depot. **Ravens circle over it by day.** Today they circle over the Den [C], so the clue already exists and only has to move.

- The bed's site has the sleeping wolf and one extra military case beside it.
- If the Den is empty, its gold and relics lie free, but eight rusty traps lie around it instead of three.
- An order for the bed's site becomes a burglary. The saw doesn't wake the wolf, but steps, doors and iron do [C].

In addition, **one other site is out of order** in each run:

| Site | What is different | Line on the cabin map |
|---|---|---|
| Sawmill | Jams three times, pays $360 instead of $180 | `The saw is loose. It pays double.` |
| Mast | Works without a coil, but hums at night, 75 m | `The mast is running. Nobody switched it on.` |
| Village | The bell rings by itself once a night and draws the wolf | `The bell rings at night. Nobody lives there.` |
| Depot | Something scratches in two containers | `Two of the containers are not empty.` |

**Text, once, on the first morning:** `Ravens circle where it sleeps. It is not always the Den.`

**Files**
- `CampaignHunt.cs`: `Setup` takes the bed from the seed, with the present 80 m and reachability checks. If they fail, it stays the Den.
- `CampaignRaven.cs` and scenery: where the ravens fly.
- `CampaignState.Traps.cs`, `Relics.cs`, `Jobs.cs`: these treat `Kind.Danger` as the bed and must ask `hunt.Lair` instead.
- `CampaignState.Places.cs`, `Listen.cs`: the four variants.

### 2.4 The trail you leave, and contracts you choose

**Your own pack.** On day 3 a dead man's backpack lies in the forest [C]. From the second campaign on it is **yours**. It holds one thing you had in your pockets when the last run ended, and a slip:

`Debtor: ANNA. World 8651. Taken on day 5, at the Sawmill. Same lender.`

After a win: `Debtor: ANNA. Paid. Came back anyway.`

**The doorpost.** The cabin wall shows the last ten runs, one line each. Reading it costs nothing and gives nothing.

**The end card tells the story.** The host logs events with day, name and place, and the card prints the three heaviest:
- `Night 4: Anna opened the door. It was not Ben.`
- `Day 4: The bell rang eleven times between the Village and the cabin.`
- `Night 6: Nobody had a generator. Ben had sold it.`

**Clauses replace the automatic increase.** After the first win the debt stays at the present second step ($4,200 alone). Before a game the host may sign clauses:

| Clause | Points | Effect |
|---|---|---|
| The pack | 2 | Two wolves from night 1 (exists) |
| Short fuel | 1 | Empty tank, cans cost double (exists) |
| Greedy | 1 | Payments of 25% and 70% (exists) |
| Fuel only | 1 | The radio sells nothing but cans |
| No forecast | 1 | The night's card is never announced |
| Long nights | 2 | Every night 60 s longer |
| No second chance | 2 | The first missed payment ends the run |
| No rangers | 3 | Nobody is carried home at dawn. Only a defibrillator helps. Alone, death ends the run |

Points from won runs add up as **Trust**. At 3, two sites are out of order. At 8, night 6 gets a second card. At 15, the collector greets you by name and a wolf's pelt hangs in the cabin. Trust never gives strength, so a new friend is never dead weight.

**Files:** `CampaignProfile.cs` (last run, ten lines, Trust), `CampaignLobby.cs` (clause row beside the perks), `CampaignState.Finds.cs` (pack), `CampaignState.Crew.cs` (`Deeds`, `Card`), `WorldCampaign` (clauses in the save), the ending page of `CampaignMenu`. The forest conditions shrink to Ordinary, Full moon, Fog and Downpour.

### 2.5 Eight pages and a fifth ending

Each page appears only in a certain situation, so no single run can show them all.

| # | Where | Text |
|---|---|---|
| 1 | The Den, when the wolf sleeps elsewhere | `The bed is cold. It moves when he moves it.` |
| 2 | Sawmill, when it sleeps there | `It came the week we stopped paying.` |
| 3 | Village, when the bell rings by itself | `We rang it to keep it here. Somebody has to.` |
| 4 | Mast, listening in on a Voices night | `I know this voice. It counts money.` |
| 5 | Under the sleeping wolf | `A collar. The tag has a debt number, not a name.` |
| 6 | In your own pack | `This is my handwriting. I never wrote this.` |
| 7 | Where he stood, after a missed payment | `He dropped a page. Every name is crossed out but his.` |
| 8 | The safe, the second time you ever open it | `The book is the leash. Put it where the beast sleeps.` |

Page 7 rewards failure. Pages 1 and 2 can never come in the same run.

**The ending.** With all eight pages, the crate that falls off his truck on day 2 also holds the **debt book**. On day 3 he asks: `Something of mine fell off here. You'd tell me.`
- **Give it back**, and the payment of day 5 is settled.
- **Keep it**, and two wolves hunt every night. Lay it in the wolf's bed before dusk of day 6. At dawn of day 7 the wolf waits at his truck, not at your door.

Ending: `NOBODY'S DEBT. The truck is still there. The engine is running. Nobody comes for you.`

**Files:** `CampaignNotes.cs`, `CampaignProfile.cs` (the note mask has room), `CampaignState.Finds.cs`, `Listen.cs` (`Feed` already checks what lies within 9 m of the bed), `Debt.cs`, `GameManager` (one new end state), the ending page.

## 3. No day repeats the last one

Searched places stay empty. With about 70 places nothing runs out, and the near ring is used up on day 1, so each day leads farther out. Every day also gets one question of its own:

| Day | Length | Only today | The question |
|---|---|---|---|
| 1 | 7:00 | First slips, near ring, ravens | Which slip, and where does it sleep? |
| 2 | 6:30 | The collector's crate lies by a road until dusk (exists) | Crate or order? The cart can't do both |
| 3 | 6:00 | He comes. New slips. Your own pack | Who fetches the pack, who starts the haul? |
| 4 | 5:30 | The trader pays **full** price, today only | Sell at the Shelter, or haul the order home? |
| 5 | 5:00 | He comes. Last slips. The wolf sleeps badly and stirs twice as often | Which freedom do you sell: truck, gold, generator? |
| 6 | 4:30 | **Its bed is empty.** The radio shop closes at half-time | Loot the bed, or fortify the cabin? |

Lines:
- Day 4: `The trader pays the full price today. Only today.`
- Day 5: `It sleeps badly. Every step counts double.`
- Day 6: `Its bed is empty today. The radio closes at noon.`

Day 6 is cheap: `SleepsInLair(day)` already exists and always returns true [C]. Day 5 halves the 14–26 s pause in `Stir`. Day 4 is one condition in `Sell`.

**Old complaints stay cured.** There is still always one goal, the clock still waits for the first sale, and stamina is untouched. The night keeps its relics and gains a reason that changes with every card.

## 4. What two players tell each other

A story needs a decision, somebody to blame and a visible result. These rules produce one:

1. **The bell on the cart.** One pulls, one walks ahead, and it rings every eight seconds.
2. **The whistle.** On a Voices night one stands outside and forgets to whistle. The other has to decide.
3. **"You sold the generator?"** The slip is taken by one person, and everybody pays for it.
4. **The receiver.** Whoever delivers it silences the group's own radios.
5. **Your friend's old pack** with his name on it, lying where he died last week.
6. **The end card**, which names who opened the door. People take screenshots of that.

Alone, points 1, 3, 5 and 6 work the same way.

## 5. Looked at and rejected

| Idea | Why not |
|---|---|
| Stronger characters from run to run | The game is already too easy, and it splits friends into strong and weak |
| More kinds of loot | The kinds are not the problem. Nothing depends on them |
| A second monster | The most expensive option. A moving bed and ten cards change the same wolf more cheaply |
| Random events every few minutes | Noise without a decision. One question a day is clearer |
| Daily challenge with a leaderboard | Needs a server and cheat protection |
| Endless mode | Stretches the hour instead of changing it |
| Paying off an order with money | Whoever is rich on day 1 would skip the game again |
| Quests from people in the forest | Needs voices, animation and writing. The slips do the same work |
| Procedural building interiors | Too big for now, and it endangers the wolf's navigation |

## 6. Order of work

I give sizes, not hours, because I have no measure of the team's speed. S = mostly numbers and conditions, M = one new file and several hooks, L = touches saving, network and screens.

| Step | What | Size | Needs |
|---|---|---|---|
| 1 | `Clear` only at the last visit. Delete the dawn refill | S | nothing |
| 2 | Deal the nights, four new cards, two named at dawn | M | nothing |
| 3 | The bed moves, ravens follow, one site out of order | M | nothing |
| 4 | Cart: weights, 3.6 m/s on roads, a second pusher | M | nothing |
| 5 | Slips and orders, stage I first, then II and III | L | 1, 4 |
| 6 | Days 4, 5 and 6 | S | 3 |
| 7 | Own pack, doorpost, story on the end card | M | nothing |
| 8 | Clauses and Trust. Delete the automatic increase | M | 2 |
| 9 | Pages and the fifth ending | M | 3, 5, 7 |

Steps 1 to 4 and 7 can run side by side. Artists start with blade, strongbox, engine and slips. **If time runs out, stop after step 6.** Steps 1 to 6 change every run, while 7 to 9 give reasons to come back.

**Before merging**
- Give new campaigns an edition mark. Old saves keep the old night order, the Den and their condition.
- Raise the network protocol from 8 to 9.
- Test the bed at all five sites on at least ten seeds: reachable, over 80 m from the cabin, no wolf in a wall.

**Depends on the others.** Orders force the trips even if money stays too easy, but money must become tight for day 4 to be a real choice. Fear needs the wolf and death work. "No rangers" is only a clause here, not the cure for complaint 6.

**How to tell that it worked.** After a second run, ask the player what was different. If he names the map, it failed. If he names a night, a slip or a person, it worked.
