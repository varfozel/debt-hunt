# Мідна котушка, злиток, ягоди

Влаштовано так само, як [`Finds`](../Finds/README.md). Програми потраплять у `wolf-pc/loot`. З тієї теки:

```
bash go.sh gold DH_LOOT_GOLD_BAR_V01        форма, маски, запікання, FBX
PXS=256 bash go.sh gold DH_LOOT_GOLD_BAR_V01   те саме швидко й грубо, на пробу
"$PY" deliver.py DH_LOOT_GOLD_BAR_V01       кладе в work/loot_in і порівнює зі старими файлами
```

Для котушки `go.sh` спершу рахує, як лягає дріт (`kit/coil_sim.py`). `NOSIM=1` пропускає цей крок, якщо дріт не мінявся. `look.py`, `look_post.py`, `pair.sh` і `v.sh` роблять картинки.
