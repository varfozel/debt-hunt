# LEAD: what the new rules must give the player, and first leanings

> Записка від 26 грудня 2026, до перебудови правил: що нові правила мусять дати гравцеві, до чого схилялися і в чому сумнівалися.
>
> **Збудовано:** усі п'ять обіцянок, машини як важкі речі, крадіжка найкращого, приблизно такий цикл «удень возиш, уночі лагодиш».
>
> **Не збудовано:** укус як годинник на дві ночі, що дає силу й веде до кінця; два способи роботи з ударом у потрібну мить; річ із 1–4 кроками, де кожен просить свою деталь (дріт, пружину, скло, шкіру, лампи).
>
> Назви паперів у тексті: `HOURS` = [Hours.md](Hours.md), `FEAR` = [Fear.md](Fear.md), `BREAK` = [Break.md](Break.md), `REDESIGN` = [Redesign.md](Redesign.md), `REDESIGN_B` = [RedesignB.md](RedesignB.md), `LEAD` = [Lead.md](Lead.md). Номери рядків коду старі.

A merged design must keep these five:
1. The forest near the cabin is poor (trifles, fuel, parts). A place that was searched stays empty for ever.
2. The big money is far away: heavy things that fit no pocket and go only on the cart.
3. The workbench has to be built up, and every repair needs parts, time, noise and fuel. The thing can be spoiled.
4. Death and bites leave a trace. What you carried is lost, a bite does not pass by itself.
5. Doors do not stop the wolf. Without the generator it comes into the cabin.

## The loop I lean to
By day you fetch, by night you mend, and the wolf hears you mending.

Day: one expedition, one decision where to. The village is 590 m away. There at a run 107 s, loading 40 s, back with a full cart at 2.6 to 2.8 m/s 210 to 225 s: that fits into days 1 to 3 (420, 390, 360 s) and no longer into days 4 to 6 (330, 300, 270 s) unless one comes home in the dark. So the shrinking days close the far places by themselves. To be caught by dusk with a loaded cart is the best moment of the game: leave it, or pull on?

Night: things as found bring a third or a quarter of their price. Mending happens mostly at night, when nobody can go far, and it is heard outside. Fence, fuel and wolf are the price of the work. The other way to spend a night is to run for relics, then nobody is at home.

Bench: its machines are heavy goods themselves. The drill press stands in the sawmill, the soldering set at the radio tower, the jeweller's case in the village. Haul one home and choose: sell it, or bolt it to the bench and mend a whole class of things from then on. For those who cannot find it the radio sells it dearly.

Work at the bench, two ways for every step, both exist in the code already: hold E, quiet and slow (about 12 s), or strike with R when the needle is in the field, quick and loud (about 3 s); a miss cracks the thing. Two cracks and it is scrap. A thing has 1 to 4 steps and may ask for a part (wire, spring, glass, leather, tubes).

Bite: a clock of two nights. Until then one hears and sees more at night, runs without tiring and draws the wolf; after that the run is over. The cure needs something that grows only where nobody likes to go.

Death alone: found at dawn, everything carried is lost, one heart less for the rest of the run, the wolf had the cabin for itself. The third time nobody comes.

Raid: a wolf that gets in takes the best unsold thing in its jaws and carries it into the forest, and wrecks something of the bench.

## Models that can be had
Free CC0 models (Poly Haven), good quality, not all of them in the project: compressor, field generator, welding cart, barrel stove, radio transceiver, two drill presses, grandfather clock, cash register, spinning wheel, film projector, marble bust, chandelier, mirror, treasure chest, microscope, bench vice, tool chest, lamps, multimeter, blowtorch, suitcase, metal detector, crutches, wheelchair, bolt cutters, crowbar.

## My doubts
- The strong player: finite goods in the world (about ten heavy ones, about sixteen broken small ones) cap him, but does he still have a reason to play on after he can pay?
- The average player: does he understand on day 1 that raw things are worth little and why?
- A run of six days is about one hour. What makes the second, third and tenth run different?
- Does the quiet way at the bench become the only right one?
