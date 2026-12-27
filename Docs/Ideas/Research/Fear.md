# FEAR.md

> Робочий папір від 26 грудня 2026, до перебудови правил: чому вовк перестає лякати після першої ночі й що з цим робити. Посилань немає, згадки про інші ігри з пам'яті, автор гру не запускав. Розділ 1 описує стару гру. Позначка [C] у тексті це код до перебудови, чинні числа в [CurrentState.md](../../Development/CurrentState.md).
>
> **Збудовано:** прихід по діях, розірвані ворота, перекушена лінія, розряд генератора, підперті двері, крадіжка до лігва, кровотеча, обмежені порятунки, вовк учиться на схованці, стан нападу у збереженні. Числа інші, чинні в [Rules.md](Rules.md).
>
> **Не збудовано:** вікна, віконниці й дошки (розділ 3); пробудження біля лігва й похід по рюкзак просто з-під вовка (розділ 4); шкала напруги, неправдиві знаки й підлаштування під гравця (розділ 5); річ, яку вовк кладе на видноті й стереже (ніч 5); перевага капкана, ракети й кинутого брухту, що слабшає з кожним разом (розділ 7).
>
> Назви паперів у тексті: `HOURS` = [Hours.md](Hours.md), `FEAR` = [Fear.md](Fear.md), `BREAK` = [Break.md](Break.md), `REDESIGN` = [Redesign.md](Redesign.md), `REDESIGN_B` = [RedesignB.md](RedesignB.md), `LEAD` = [Lead.md](Lead.md). Номери рядків коду старі.

**[C]** = fact from the code. **[M]** = memory, unchecked. Everything unmarked, including all new numbers, is my judgement and needs playtesting.

## 0. The idea

Today safety is a place. It should be something you rent by the minute, with fuel and with your hands. Three rules carry this:

1. **The fence delays. It does not stop.** The wolf comes in acts, and each act can be fought, fooled or endured.
2. **What the wolf takes lies in its den.** That covers goods, cargo and your bag.
3. **The rangers come only a few times.** After that, dead is dead.

## 1. Why the wolf stops frightening after one night

| Proof | Where |
|---|---|
| **With power on, nothing can reach you.** The gates are cut out of the navigation mesh, people inside the ring are skipped, and the door cannot be attacked because no path leads to it. This holds in the siege too. | [C] `CampaignHunt.Fence`, `Cornered`, `DoorBetween` |
| **Night 1 has no wolf.** It starts in the lair and roams 150 m around it. The typical den is 670 m away: 134 s at patrol speed 5, in a night of 120 s. | [C] `SetOut`, `NextTarget`, `CampaignRules.Wolf` |
| **Night 1 relics are free.** They lie 60–150 m from the cabin. Even three in the pocket call the wolf from only 255 m, and it stays at least 370 m away. That is 3 × $220 = $660; the first payment is $390. | [C] `RelicRing`, `Pull`, `Due` |
| **Safety is cheap.** All six nights burn 222 units. After the 35 you start with, that is four cans ($320), or two with a coil. | [C] `FuelPerSecond`, `nights` |
| **You can sleep through it.** From midnight the hours run nine times as fast. | [C] `CampaignState.Bunk` |
| **The generator fault is two key presses**, 8 m from the middle of the cabin, once a night on nights 3–5. | [C] `UseGenerator`, `TroubleAtDusk` |
| **One piece of scrap beats a whole door attack.** The wolf works for 20 s, the scrap bends, the wolf leaves. | [C] `CampaignHunt.Break` |
| **The game reads out your safety margin:** "That takes it twenty seconds." | [C] `UnderAttack` |
| **One trick ends every chase.** Break the line of sight, crouch, light off: it must come within 1.6 m and gives up after about 4 s. It never learns. | [C] `UpdateChase` |
| **A bite helps you escape.** 3 s invulnerable at up to 9.8 m/s against its 8.3, while it retreats. | [C] `PlayerHealth`, `EnterRetreatAfterHit` |
| **Death is a bargain.** $150, less than one relic. Alone, the night is skipped after 7 s and you wake with full hearts. | [C] `Raise`, `Wiped`, `Respawn` |

The stalking itself (cover, freezing when watched, the twig before the leap) is good. Keep it. The wolf is not weak; it is simply never allowed to matter.

**What other games suggest [M], to be checked:**

| Game | Idea used here |
|---|---|
| Alien: Isolation | One level knows everything and only hints; the other hunts with its own senses. A tension gauge sends it away. |
| Amnesia: The Bunker | Fuel is time, and the dark makes the beast bolder. |
| Darkwood | The night happens to your house, and you prepare its openings by day. |
| The Forest | The first defeat wakes you in the enemy's home. |
| Lethal Company | A wipe costs what the team has gathered. |
| Don't Starve | Hounds are heard before they are seen. |

## 2. The six nights

New lengths: 150, 180, 210, 240, 240 and 300 s (now 120–240). An **act** is one visit: sign, wire, opening, inside, away.

| Night | It wants | Dusk line | First sign | Acts |
|---|---|---|---|---|
| 1 Introductions | to learn the cabin | "It has smelled you. Tonight it only looks." | 40 s | 1 |
| 2 Light | darkness | "It hates the light. It will go for the generator." | 25 s | 2 |
| 3 Two of them | to split your attention | "One knocks. The other one works." | 20 s | 2 |
| 4 Hearing | whatever makes a noise | "It is blind tonight. It hears the generator." | 20 s | 2 |
| 5 The straggler | you, outside | "It will take something. It wants you to follow." | 20 s | 2 |
| 6 Siege | the cabin | "Tonight they come in. Hold until dawn." | 15 s | 3 |

| Night | Hiding in the cabin | At the bench | Outside |
|---|---|---|---|
| 1 | Breath at the window, claws along the wall, one try at the door. Takes one thing from the yard. | A missed blow brings it to the nearest window. | It follows and shows itself once. In a first campaign it never takes the last heart. |
| 2 | Bites through the fuel line. Then the lamps are out and the door is next. | The lamp goes out in the middle of the work. | A flashlight is seen from twice as far (exists). The dark cabin is your warning. |
| 3 | Loud blows at the door while the second wolf goes to the window or generator. | The hammer hides the quieter wolf. | One hunts you, the other visits the cabin. |
| 4 | Generator running: it comes straight in. Generator off and nobody moving: it walks through the yard, listens and leaves. | Every blow is heard: 24 m for a good one, 90 m for a miss [C: 12 and 45, doubled]. | Walk, don't run. Thrown junk works best tonight. |
| 5 | Steals the best thing it can reach, puts it down 60–120 m away in plain sight and waits beside the path. | It takes what lies on the bench first. | It waits between you and the door, not behind you. |
| 6 | Two wolves and three acts, each on a different opening. | Possible only between acts. | The cabin falls faster, but bait can cost them a whole act. |

Night 4 turns the lesson around: the running generator is the danger. That keeps the routine from settling.

## 3. The siege of the cabin

### One act if nobody does anything

| Second | What happens | What you notice |
|---|---|---|
| 0 | Sign | Crows, cans on the wire, or the hares go quiet |
| 12, 22, 32 | It touches the wire at one gate, 4 fuel each time | Sparks on that side, lamps dip |
| 42 | It is through | The post snaps, the hum changes |
| 42–62 | It works on an opening | Blows, splinters, the leaf shudders |
| 62–72 | It is inside | Breath, claws on boards |
| 72 | It leaves | Something is dragged away |

A torn gate stays open. If nobody mends it, the next act skips the wire and lasts only 42 s. **Mending wins time, and dawn wins the night.** On night 2, two full acts would need 199 s, but the night has only 180.

**Inside there is one rule: one bite or one thing, then it goes.** Whoever crouches in the dark, away from the door, is found only within 2 m (already so in the code). He loses a thing, not a heart.

### Openings

| Opening | Holds | Better |
|---|---|---|
| Door | 20 s | Braces: 40 s. Scrap: +15 s, once a night |
| Window, open | 4 s | Shutter 10 s, boarded 20 s |
| Fuel line | 6 s | A trap beside it |

Through a window the wolf only reaches in, 1.5 m deep, and bites whoever stands there. It enters by the door alone. This saves a climbing animation and reuses the reach-through-a-gap attack in `Corners()`. The exterior model has windows; the artists must say which two can be used.

### What your hands do

| Work | Time | Costs |
|---|---|---|
| Lean on the door (hold `E`) | up to 18 s | All your stamina. The door wears at a third of the speed: 20 s become 32, 40 become 52 |
| Close a shutter | 3 s | – |
| Board a window | 6 s | One plank, from a woodpile |
| Pour fuel | 4 s | One can |
| Clear the line, then restart | 4 + 5 s | – |
| **Surge** at the generator | 3 s | 10 fuel. Throws off a wolf that is at the wire now and ends the act |
| Mend a gate | 6 s | One scrap metal |
| Mend the door | 8 s | One plank. No longer free at dawn |

The surge is the heart of it. The answer to the wire stands outside, in the dark, while the wolf is at the wire. Leave the door open and you get back faster, but so does it. Alone you cannot lean, shutter and surge at once; you choose. Friends split up, so with three or four players two wolves come from night 3 on.

### Fuel

Burn stays at 0.2 a second. A touch costs 4 instead of 1.5. The surcharge for a wolf near the wire goes.

| Night | Burn | Touches | Total |
|---|---|---|---|
| 1 | 30 | 12 | 42 |
| 2 | 36 | 24 | 60 |
| 3 | 42 | 24 | 66 |
| 4 | 48 | 24 | 72 (almost nothing if dark) |
| 5 | 48 | 24 | 72 |
| 6 | 60 | 36 | 96 |
| **All** | 264 | 144 | **408** |

That is eight cans instead of four, or five with a coil. The starting 35 units no longer last through night 1, so `NightFuel` in the goals must use these numbers and say so before dusk.

### What it takes, in this order

1. Goods in the yard and on the cart
2. Goods in the cabin
3. A fuel can
4. If there is nothing: it wrecks the bench (10 s and one scrap to mend)

One thing per act; two in the siege. Everything lies in the den next morning, beside the sleeping wolf, whose stirring and listening already exist (`Stir`). This also gives the den and the long road a purpose by day.

## 4. Wounds, bite and death

| State | Now [C] | New |
|---|---|---|
| One heart lost | No lasting effect | **Bleeding:** until healed, the wolf gets your scent within 60 m every 5 s, by the same call as a relic. Crouching in the dark still hides it. |
| Just bitten | ×1.4 speed; it retreats 10–12 s (script default) | ×1.25 speed; from night 3 it is back after 5–7 s |
| Bite | Growling that gets louder | The same, and from the second dawn one heart fewer until the brew |
| Death, money | $150 | A tenth of the whole debt, added to the **next** payment |
| Death, things | The bag stays where you fell | The bag lies in the den |
| Death, time | The night is skipped | The night is played out without you: fuel burns and the remaining acts take their things |
| Waking | Cabin, full hearts | One heart; where, see below |

**Rescues** belong to the whole team: number of players plus one, so two alone and five for four players. A first campaign has one more. The line on screen: "The rangers will come twice more."

**Alone.** You wake at dawn 30 m from the den. Your bag lies beside the wolf. You can creep in for it, or walk home with empty pockets. On mornings when the collector comes, the rangers bring you to the cabin instead, because 670 m cannot be walked in his 75 s.

**In a team.** The bag stays for 60 s, and in that time a defibrillator brings the friend back (exists). After that the wolf drags the bag away. The dead friend flies as a crow until dawn (exists) and wakes in the cabin with one heart; one rescue is gone. With no rescue left, he stays a crow until somebody uses a defibrillator.

**The run is over for good** when everybody is dead and no rescue is left, on the second missed payment, on an unpaid day 7, or on death in the last hunt. The last three exist already.

**For beginners** (first campaign, `Tier` 0):
- Night 1 never takes the last heart.
- The first death costs no money, wakes you in the cabin and leaves the bag halfway along the road.
- After a death, the next night has one act fewer, but never none.

## 5. The director

**Upper level.** It knows where everybody is, starts acts and picks openings. It tells the wolf only a place that is 20–40 m wrong.
**Lower level.** The existing `WerewolfAI`, with its own eyes, ears and nose. It never cheats.

Tension runs from 0 to 100 per player; the highest one counts.

| Event | Tension |
|---|---|
| Wolf within 15 m, and seen | +10 a second |
| Within 15 m, unseen | +6 |
| 15–30 m | +3 |
| Blows on door or window | +5 |
| Chase | +12 |
| Power out | +2 |
| Bitten | +35 at once |
| Wolf farther than 60 m, all quiet | −2 |

| Phase | Begins | What it does |
|---|---|---|
| Quiet | Dusk, or after a release | Nothing but the forest |
| Build | First-sign time reached, or below 25 for 40 s with an act left | One sign, then the wire |
| Peak | 80 or more | The act goes on, but no second threat is added |
| Release | Act over, or 100 for 8 s | It leaves audibly, stays beyond 60 m for 30 s (night 6: 20 s) |

**Variety:**
- Never the same opening twice in a row.
- In 7 of 10 cases, not the opening you stand at.
- From night 2, one sign in five is false.
- If somebody is outside, the act goes to him in 7 of 10 cases.

**Adjustment.** After a night without a lost heart or thing, the first sign comes 5 s earlier and the wire holds one touch fewer. It goes no further than that.

**Silence is part of it.** Remove the wolf's routine growl every 6–11 s on patrol [C `UpdateAmbientAudio`]. A sound should always mean something.

## 6. How to win by being clever

| Idea | Why it works | Price |
|---|---|---|
| Surge at the third touch | Ends the act | 10 fuel and a walk outside |
| Mend after every act | The clock runs out before the wolf does | Scrap, 6 s outside |
| Dark house on night 4 | Nothing to hear | No bench, no fence |
| Relic as bait | It eats for 30 s [C] | $220 |
| Feed the den before dusk | It stays near home [C]; in the siege only one wolf comes | Two relics |
| Trap at the torn gate | Holds it 4.5 s [C], time for flare and spear | $60 |
| Beat it off | At zero health it stays away until dawn [C] | Flares, spear, courage |
| Follow it on night 5 | It guards what it stole and can be lured off | You are outside |

## 7. Ten ways to make it harmless

| The cold-blooded player | Answer |
|---|---|
| 1. Sits behind the live fence | The fourth touch goes through |
| 2. Sleeps from midnight | No sleeping at night; the bunk works by day only |
| 3. Lets it in and switches the power on, which throws it out for nothing [C `Fence`, `RepelFromBase`] | Only the surge throws it out, for 10 fuel, once every 20 s |
| 4. Feeds the door with scrap | +15 s, once a night |
| 5. Dies on purpose to skip the night or heal | The night is played out; one rescue, one heart, a tenth of the debt |
| 6. Sells everything before dusk | Then it takes the fuel can or wrecks the bench |
| 7. Run, duck, repeat | It learns each night: ducked, you are found within 1.6, then 2.5, then 4 m, and it searches 4.5, 8, then 12 s. "It knows that trick now." |
| 8. Sits in another house or on the tower | Found after 35 s instead of 70; doors there hold 10 s |
| 9. Chains traps, flares and thrown junk (junk keeps its price [C]) | It walks round traps after the first; flares blind for 100, 60, then 30%; junk fools it twice a night |
| 10. Quits and reloads during an act, which puts the wolf at least 110 m away in most cases [C `SetOut`] | Save the act, its second and the torn gates |

## 8. Build order

Sizes: **S** = numbers or one function; **M** = new logic in one or two files; **L** = new state with network, save and prompts. I give no hours because I don't know the team's pace.

| # | Work | Files | Size | Needs |
|---|---|---|---|---|
| 1 | Numbers; night 1 wolf sets out near people | `CampaignRules.cs`, `CampaignHunt.cs` | S | – |
| 2 | No sleep at night; doors stay broken | `CampaignState.Bunk.cs`, `.Base.cs` | S | – |
| 3 | Torn gates: one flag per gate, respected by `Barred`, `OnWire`, `Cornered`, `Fence` | `CampaignHunt.cs` | M | 1 |
| 4 | Acts and director | new `CampaignState.Siege.cs`, called from `TickNight` | L | 3 |
| 5 | The wolf attacks window and fuel line. `Breaking` already has a second kind of target, the ladder | `WerewolfAI.cs` | M | 3 |
| 6 | Hands: surge, lean, shutters, mending. `CampaignToil.Begin` already does timed holds | `CampaignToil.cs`, `WorldDevice.cs`, `.Base.cs`, `.Places.cs` | M | 3 |
| 7 | Theft and the heap in the den | new `CampaignState.Den.cs`, `.Items.cs` | M | 4 |
| 8 | Death, rescues, waking at the den, bleeding | `CampaignState.cs` (`Raise`), `.Night.cs` (`Wiped`), `.Crew.cs`, `PlayerHealth.cs`, save data | L | 7 |
| 9 | It learns; limits on flares, traps, junk | `WerewolfAI.cs`, `.Traps.cs`, `.Items.cs` | M | – |
| 10 | Goals and one-line hints | `CampaignState.Goals.cs`, HUD | M | 4, 6, 8 |
| 11 | Sounds: post snapping, changed hum, dragging, claws on a wall, breath at glass | `CampaignKit.asset` | M | – |
| 12 | Art: shutter (whole, broken), boarded window, torn gate post, bitten fuel line, drag marks, blood, heap in the den | artists | M | – |

**In parallel from the start:** 1, 2, 9, 11, 12. **The critical chain:** 3 → 4 → 7 → 8.
**If the day gets short:** ship 1–6, 10 and 11, plus the new price of death without the den. Bleeding, learning and false signs can follow.

**Delete:**
- Sleeping at night
- The random generator fault (now the wolf causes it)
- The fuel surcharge for a wolf near the wire
- Free door repair at dawn
- The free throw-out when the power comes on
- The message that counts the seconds at the door
- The patrol growl

**Agree with the other designers:**
- *Economy:* a tenth of the debt per death and eight cans per run must fit the new prices.
- *Bench:* it should need power, or night 4 loses its choice.

**Check in playtests:**
- Does a player who stays indoors go out to the generator at least once by night 3?
- Does a first-time player reach day 3 alive?
- After night 2, can he say what the wolf wanted?
