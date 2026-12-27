# SECOND CAMPAIGN: why one plays it again

> Задум того, що починається з другої кампанії: ночі з колоди, папірці збирача, сліди минулої гри, умови складності. Розділи A, B, C збудовано, D ні. До кінця другу кампанію не зіграв ніхто, навіть бот на останньому коді.
>
> **Що в грі інакше, ніж тут написано.** Знижка за папірець не 15, 20 і 25 %, а своя для кожної речі, від 11 до 20 %. Лампи тремтять за 27 м, не за 25. Чинні числа в [CurrentState.md](../../Development/CurrentState.md).
>
> Людина, яка не дограла першу кампанію, нічого з цього не побачить. Чи відкривати це раніше, питання в [README.md](../README.md).

These rules come on top of [Rules.md](Rules.md) and make every campaign ask other questions. It changes counts, switches and orders of what exists; no new monsters, no new physics. Source of the ideas: [Hours.md](Hours.md) 2.1 to 2.4 (where it differs, this paper counts). Rules.md stays valid in everything.

Common rules: the first campaign of a player stays exactly as Rules.md has it, because it teaches; everything here begins with his second campaign (finished, won or lost), decided by the host's profile and saved with the campaign, so that guests, saves and tests see the same. Everything is dealt from the seed (`WorldRecipe`, new domains), never from `Random` at run time. Texts short and dry, one line when it matters, a goal or a prompt for everything one can do. Each part has its own scenario in the self-test (`deck`, `orders`, `legacy`).

## A. The nights are dealt
- Night 1: Introductions, Light or Hearing (always one act). Nights 2 to 5: four different cards of Light, Two of them, Hearing, The straggler (only with friends), Silence, Hunger, Dead wire, Voices. Night 6: always Siege. Number of acts, lengths and first signs belong to the number of the night (Rules.md section 6), the card changes the rules inside them. "Two of them" and "Siege" never stand on night 2.
- At dawn the radio names two cards, one of them is true: `Tonight: Silence or Hunger. The mast knows which.` The repaired radio mast (coil or a mended electric piece) tells which one, every day. This is the daily reason for the mast.
- New cards:
| Card | Rules | Line at dusk | What one does by day |
|---|---|---|---|
| Silence | no howl, no growl, no steps, no crows, cans on a wire still rattle; every lamp stutters when it is within 25 m; it walks a tenth slower | `Tonight it makes no sound. Watch your lamp: it stutters when it is near.` | buy cans on a wire |
| Hunger | twice as many relics; while anybody is outside the fence it always goes for people, its scent reaches half as far again | `Tonight twice as many relics glow, and it smells you from farther away.` | clear a way, set traps |
| Dead wire | in every act it bites the fuel line first; one spare part more each time to mend it | `Tonight it goes for the fuel line every time.` | bring parts, a trap at the line |
| Voices | it knocks and asks to be let in with the voice of a friend, two or three times; the radio lies all night; who opens lets it in | `Tonight it asks to be let in. Friends whistle first.` | agree on the whistle (`Q`) |
Alone, Voices uses the voice of the ranger or of the collector: "Open up. It is behind me."
- The bed: from the second campaign on it does not lie in the Den on days 1 and 2 either, but at one of Den, Sawmill, Village, Depot, Radio mast (never rank 1 on day 1). If the Den is empty, what lies there is free to take but eight rusty traps lie around it. Ravens as in Rules.md section 7.
- One other site is out of order in each campaign, one line on the wall map: Sawmill: the saw is loose, jams three times, pays double. Radio mast: runs without a coil but hums at night, 75 m. Village: the bell rings by itself once a night and draws the wolf there for one act (the cabin is spared that act). Depot: something scratches in two containers (one holds a fine piece, one a hornets' nest of a noise: 60 m).
- Files: `CampaignRules.Nights.cs` (new), `Rule(day)` reads the order set in `Bind`, `WorldRecipe.cs`, forecast in `.Listen.cs`/`.Finds.cs`, hooks in `.Siege.cs`, `CampaignHunt.cs`, `WerewolfAI.cs` (sound only).

## B. The collector wants a thing, too
- After the first talk and after the visits on days 3 and 5 two slips lie on the table in the cabin. Taking one with `E` is a promise until his next visit; the other one is gone. Nobody has to take one: `Two slips. Bring it by his next visit and he takes $400 off the debt.`
- Kept: 15 % of the whole debt is struck off (stage I), 20 % (II), 25 % (III), before what is due is reckoned. Broken: 5 % more debt. `A promise is a promise. Five percent.` Never the end of a campaign by itself.
- Things, dealt from the seed, one from a nearer site and one from a farther one, no thing twice in a campaign:
| Stage | Thing | Where | Boards | What it costs |
|---|---|---|---|---|
| I by day 3 | A television that works | mend one | 1 | the piece |
| I | A cash register that works | mend one | 1 | the piece |
| I | The saw blade | Sawmill, 12 s, loud | 3 | no saw money afterwards |
| I | The iron stove | Village, 8 s | 3 | no more rations there |
| II by day 5 | The bell | Village, 12 s | 4 | rings on the cart every 8 s, 60 m |
| II | The strongbox, unopened | Den | 3 | what is inside |
| II | A bust that works as a face: mended marble bust | mend one | 1 | the piece |
| II | Proof that it lives | the wolf | pocket | 20 s within 25 m of it with the camera in hand |
| III by day 7 | What it sleeps on | the wolf's bed, 8 s beside the sleeper | pocket | it may wake |
| III | Stepan's gold bar | the safe | pocket | $300 |
| III | Your generator | taken at dusk of day 6 | none | night 6 without fence and bench |
- Special heavy things (blade, stove, bell) are scenery until somebody works them loose with the cart within 6 m, then they are a word in the cart's cargo; only the yard unloads them. Goals and prompts lead there: `He wants the bell. Bring the cart to the Village.`
- Files: new `CampaignState.Orders.cs`, `CampaignRules.Orders.cs`, hooks in `.Debt.cs`, `.Places.cs`, `.Goals.cs`, `.Prompts.cs`, table in the cabin (`CampaignScenery`), models from the kit (bell and stove stand in the village already).

## C. The last run lies in the next one
- **Your own pack:** the dead man's backpack of day 3 is yours from the second campaign on. In it one thing you had in your pockets at the end of the last run (nothing heavy, no gold) and a slip: `Debtor: ANNA. World 8651. Taken on day 5, at the Sawmill. Same lender.` After a win: `Debtor: ANNA. Paid. Came back anyway.`
- **The doorpost:** beside the cabin door the last ten runs are cut into the wood, one line each, read with `E`.
- **The end card tells the story:** the host logs events with day, name, place and weight; the card prints the three heaviest: `Night 4: Anna opened the door. It was not Ben.` `Day 4: The television made it home on the last light.` `Night 6: Nobody had fuel.` About fifteen kinds of events, each with two wordings.
- **Clauses instead of the automatic increase:** after the first win the debt is $3,200 alone and stays there. Before a campaign the host may sign clauses in the lobby, each with points: The pack 2 (two wolves from night 1), Short fuel 1 (empty tank, cans a quarter dearer), Greedy 1 (payments 20 and 60 %), Fuel only 1 (the radio sells nothing but cans), No forecast 1, Long nights 2 (60 s more), No second chance 2 (the first missed payment ends it), No rangers 3 (no rescues). The forest conditions keep only weather and moon: Ordinary, Full moon, Fog, Downpour.
- Points of won campaigns add up to **Trust**, shown in the menu: 3: two sites out of order; 8: night 6 gets a second card of the deck; 15: the collector greets you by name. Trust never makes anybody stronger.
- Files: `CampaignProfile.cs`, `CampaignLobby.cs`, `CampaignState.Finds.cs` (pack), `CampaignState.Crew.cs` (deeds), end card in `CampaignMenu.*`, `CampaignRules.Clauses.cs` (new).

## D. Not built
Eight pages and the fifth ending; the load that comes loose off the road.

## Balance
Slips and clauses change the money. All numbers stand as constants in `CampaignRules.*.cs`. Targets of Rules.md section 13 stay: a slip must be a hard choice, not a gift (about as good as one more trip with the cart), and never a duty.
