# REDESIGN.md: other games, and where I disagree with BREAK.md section 3

> Робочий папір від 26 грудня 2026: порівняння з іншими іграми й незгоди з [Break.md](Break.md). Він неповний: дослідження Tarkov, Content Warning і Barotrauma не зроблено. Посилання варто відкрити самому: частину сторінок автор бачив лише в переказі пошуковика, це позначено. Позначка [C] у тексті це код до перебудови, чинні числа в [CurrentState.md](../../Development/CurrentState.md).
>
> **Збудовано:** дешевші реліквії, запас за довжиною дороги, набір для паяння в кишеню, натяг замість двох кнопок, лампа в очі, смерть $150, ціна, що росте після вчасних виплат, дешеві сирі речі, самоперевірка з п'ятьма відмовами.
>
> **Не збудовано:** вантаж, який псується на дорозі (1.6). Модель на папері до репозиторію не додано, її числа годяться лише для порівняння правил між собою.
>
> Назви паперів у тексті: `HOURS` = [Hours.md](Hours.md), `FEAR` = [Fear.md](Fear.md), `BREAK` = [Break.md](Break.md), `REDESIGN` = [Redesign.md](Redesign.md), `REDESIGN_B` = [RedesignB.md](RedesignB.md), `LEAD` = [Lead.md](Lead.md). Номери рядків коду старі.

This is not a full paper of 13 sections; BREAK.md stands in for that. It holds only what BREAK.md does not say.

**How sure is each thing?**
- **[C]** read in the code. **[data]** from 6000 generated forests.
- **[read]** I read the page through a summarising reader. **[extract]** I saw only a search engine's summary, not the page. Open the link before quoting it to anybody.
- **[model]** my small simulation. The skill of its players is invented by me. Use it to compare rules, never as a forecast.
- Everything else is my judgement.

## 1. Where I disagree, most important first

### 1.1 The woods alone still pay the debt (complaint 4 is back)
From BREAK's own goods table, with no cart, no bench and no big site:

| Relics 14 x $140 | Safe | Crate and backpack | Near places | Far small places | Sum | Debt |
|---|---|---|---|---|---|---|
| $1,960 | $300 | $240 | $200 | $1,350 | **$4,050** | $2,700 |

- That is 1.5 times the debt. Such a player also has nothing to fear at home: he owns no heavy piece to steal and no bench he would miss.
- BREAK worries that nobody will go out for relics. I expect the opposite. In my model, running for relics every night did as well as playing everything (93% against 91% wins).
- **Change:** relics $90, far small places a third poorer. The woods then hold about $2,900, and nobody finds all of it.

### 1.2 Stock is tied to the kind of site, but distance changes with every seed
Trip with the cart at BREAK's speeds (4.5 m/s out, 3.0 back, my 60 s for loading) [data]:

| Site | Near forest (10%) | Median | Far forest (90%) |
|---|---|---|---|
| Sawmill | 235 m, 190 s | 282 m, 216 s | 340 m, 248 s |
| Village | 246 m, 196 s | 525 m, 351 s | 846 m, **530 s** |
| Depot | 246 m, 196 s | 545 m, 362 s | 887 m, **552 s** |
| Radio mast | 508 m, 342 s | 740 m, **471 s** | 1111 m, **677 s** |

- In one forest in ten the richest site, the village with $2,400, is next door. In another it does not fit into any day.
- The mast does not fit into even the longest day (450 s) in the median forest. BREAK's average player goes there on day 2, and its soldering set takes two boards, so he must bring the cart.
- BREAK's own test 2 (six pieces from the village in 390 s) holds up to about 594 m. By interpolation about 4 forests in 10 fail it.
- **Change:** deal the stock by road distance, nearest site poorest, farthest richest. Let the soldering set go in a pocket: on foot the median mast takes about 325 s.

### 1.3 The slow way at the bench is complaint 2 again, only slower
- "Hold E for 12 s, risk none", up to four times per piece, has no decision in it and no way to fail. A careful player will do only that.
- **Change:** one activity instead of two buttons. While E is held the work moves and strain climbs; let go and it falls. Near the top it creaks, works twice as fast and is heard outside. Over the top is a crack. Quiet or quick is then a choice made every second. It is one more number on the ring that exists.

### 1.4 The wolf at the wire has no free answer
- BREAK offers one surge a night, then a trap or a flare. A player without money can only watch.
- The code already has the answer [C]: `Watched(out lit)` in `WerewolfAI.cs`, about line 1368. Whoever faces him within 26 m, better with a lamp on him, holds him off while he stalks.
- **Change:** a lamp in his eyes for 2 s before a touch saves that touch. It costs no money, only leaving the bench: the drill or the gate.
- Not checked: whether the fence panels block that line of sight.

### 1.5 One death ends the average run
- BREAK's average player has $270 to spare. A death costs $300, plus pockets, a heart, stolen pieces and skipped time. So his column describes only a run without a death, and "wins half" cannot hold.
- **Change:** keep today's $150 [C, `ReviveCost`]. The other losses are frightening enough.

### 1.6 The way home is about three minutes of nothing
- 525 m at 3.0 m/s is 175 s of pulling with no decision. This is the longest single activity of a day.
- **Change:** make the load itself vulnerable on the way. Off the road or down a steep bank, the top piece can take a crack. The crack exists already in BREAK's bench. "Keep to the road. The load is not tied down."

### 1.7 A night survived pays nothing
- It costs about 90 fuel and earns nothing by itself. See Darkwood and Lethal Company below.
- **Change:** the buyer pays 80% at first, 100% after the first payment made on time, 130% after the second. "Paid in time. From today he pays the full price."
- It also delays a strong player. At a debt of $2,600 he held the whole sum by dawn 4 in 8% of runs instead of 31%, while the average player hardly lost (43% against 47%) [model, an early version].
- BREAK needs this: its perfect player has $2,510 to $2,590 of the $2,700 by dawn 4.

## 2. What the model taught me about my own first draft

I let a strong player refuse one thing at a time. My first draft failed: he won anyway.

| He refuses | First draft wins | After the changes |
|---|---|---|
| to buy fuel | 99% | not known: 64%, but the machines still ran without current |
| the cart | 93% | 25% |
| to defend the cabin | 91% | 41% |
| to mend | 86% | 15% |
| to leave the near and middle woods | 56% | 0% |

- **What cured it:** jobs pay in fuel and parts instead of cash; once the wire is down every further visit takes another piece; things as found bring a quarter instead of a third; heavy things worth more, small ones less.
- **For BREAK:** it already deletes the jobs. Its raw price is still a third. I would go to a quarter.
- **Give the test bot these five refusals.** Each one must lose. BREAK's section 4 does not test the cart, the village or the woods.
- **What I did not solve:** in my last version no debt served both players. At $2,000 the average one won 44%, but the strong one had it all by dawn 4 in 33% of runs. At $2,400 it was 24% and 8%.
- **The clock matters most.** Wasting about 10% more of the day took the average player from 63% to 42% wins. Twice as many cracks cost only 8 points. Tune day length and debt first.

## 3. Other games

| Game | What makes it work there | For us |
|---|---|---|
| **Darkwood** [read] | At night you cannot leave the hideout and must defend it. Living through it earns standing with the trader, which opens dearer goods. Dying at night costs that reward. Dying while scavenging costs half the inventory, marked on the map. Harder modes limit lives. | 1.7. Death there takes the reward and part of the load, not five things at once: 1.5. |
| **Darkwood, fuel** [extract] | The same gasoline runs the generator and the table saw. A night burns about 80 units, and a full tank lasts more than two nights. | Fence and bench on one tank is a proven conflict. Ours is tighter: about 90 of 100 a night. |
| **DREDGE** [read] | Time is the resource, not fuel. The team dropped a fuel system because refuelling felt like busywork. The minigames cannot fail; good timing only adds reward. | A warning for ten cans a run: make pouring one short act. A minigame without failure works there because skill speeds it up. Ours needs that too: 1.3. |
| **DREDGE, night** [extract] | Nobody is forced out at night, but the better catches are there and some exist only then. | Relics are the right idea, but not at this price: 1.1. |
| **R.E.P.O.** [extract] | Valuables lose value with every knock against a wall, the floor or another thing. The cart and the extraction platform are safe surfaces. No source gave a percentage. | 1.6. The haul is the game because the load can suffer. |
| **Lethal Company** [extract] | First quota 130, then growing faster each time, without a ceiling. Weight slows you, large things take both hands. One guide says the buyer pays less until the deadline, so you keep your loot and risk losing it. | 1.7. Selling later for more, with the wolf after the goods, is a decision. |
| **Pacific Drive** [extract] | By default a failed run costs what you found on it, some of your gear and perhaps parts of the car. Dying, abandoning and quitting each have their own penalty. | Lose the trip, not the whole stock. Quitting must not be a way out, see section 4. |
| **The Long Dark** [extract] | Losing to a wolf at good health is usually not fatal. It costs blood, infection and clothes, and treatment takes several doses and time. | Supports BREAK's bleeding: a wound frightens through the hours after it. |
| **Final Fantasy XIV, crafting** [extract] | Each working step costs 10 of an item's 35 to 80 durability. At zero, unfinished, the materials are lost. | One small pool to spend on "finish" or "improve" makes the decision: 1.3. |

**Links**
- Darkwood: https://en.wikipedia.org/wiki/Darkwood , https://darkwood.fandom.com/wiki/Gasoline , https://gamerjournalist.com/how-to-survive-the-night-in-darkwood/ , https://steamah.com/darkwood-useful-tips-and-hidden-mechanics-guide/
- DREDGE: https://www.gamedeveloper.com/design/trawling-in-the-deep-how-black-salt-games-made-spooky-fishing-rpg-i-dredge-i- , https://koru-cottage.com/dredge-developer-interview/
- R.E.P.O.: https://patchcrazy.co.uk/repo-valuable-item-guide-and-best-items/ , https://dotesports.com/indies/news/how-to-extract-in-r-e-p-o , https://repo-2025horror.fandom.com/wiki/Valuables
- Lethal Company: https://lethal-company.fandom.com/wiki/Profit_Quota , https://bloxodes.com/articles/lethal-company-how-to-meet-profit-quota , https://dungeonpath.com/posts/lethal-company/scrap-and-loot-guide/ (the search did not say which page makes the price claim)
- Pacific Drive: https://goonhammer.com/pacific-drive-a-challenging-run-based-ride-through-the-zone-if-you-want-it-to-be , https://steamdb.info/patchnotes/17931940 , https://steamdb.info/patchnotes/13791521 (one of the two holds the penalty settings)
- The Long Dark: https://thelongdark.fandom.com/wiki/Afflictions , https://breezewiki.discard.no/thelongdark/wiki/Wolf
- Final Fantasy XIV: https://www.icy-veins.com/ffxiv/crafting-basics-in-ffxiv

**Not done:** Tarkov, Content Warning and Barotrauma. The two Fandom pages I tried to open (Lethal Company, R.E.P.O.) refused.

## 4. Code facts BREAK.md could not find, or does not mention

- **Cart speed** [C]: `CampaignScenery.Effects.cs`, lines 844 to 851. Walking 4 m/s x .82 on the road, x .58 off it, and `Burdened` forbids running even with an empty cart. BREAK's 4.5 m/s empty needs `Burdened` off while nothing lies on it.
- **Why the fence is total safety today** [C]: `Cornered` in `CampaignHunt.cs` skips everybody for whom `powered && Flat(here)<ring`. That is the condition to change.
- **Quitting saves the load** [C]: `Survivor` in `WorldRecipe.cs` stores no position. Quit and reload brings a player home with full pockets. BREAK covers only the wolf's side of reloading.
- **A second cheap heart** [C]: two mushrooms roasted on a stick, `CampaignState.Listen.cs`, about line 200. BREAK's list of hearts does not have it; delete it or price it.
- **Prices today** (from [Content.md](Content.md), two of them confirmed in prefabs): boots 30, kettle 40, brandy 45, scrap 50, lamp 60, antlers 70, radio 75, old tools 85, coins 90, binoculars 95, watch 110, coil 120, camera 130, candlestick 140, samovar 160, violin 190, relic 220, military case 300, gold bar 420.
- **Loot sockets per site** (layout export of 24 December, may be out of date): sawmill 3, mast 1, village 7 or 8, depot 7 or 8, den 1 or 2, each roadside site 1. The mast needs three new ones for BREAK's four pieces, the sawmill two.
- **Fuel places**, BREAK's open question: the planner puts one in the inner ring for certain. The others come from the roadside deck, one kind in eight, never from the woods. That gives about four to six, but only one is guaranteed. Put a fixed can at the sawmill and the depot.
