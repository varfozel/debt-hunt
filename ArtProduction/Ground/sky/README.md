# Підлісок, опале листя й хмари

У робочій теці ([як](../../README.md)) це `work/forest_lab`.

- `build.py paint meshes` робить підлісок: текстури, меші, матеріали, список `Undergrowth.asset`. Форми лежать у `shapes.py`.
- `leaves.py`, `ferns.py`, `berry2.py` міняють готові меші лісової підстилки: опале листя, папороть і горошок, чорницю.
- `sky_new.py` це хмари, переписані з шейдера неба на Python, щоб підбирати їх без Unity. `sky.py` малює старі й нові поруч:

```
"$PY" sky.py sky.jpg old,final day:90:20 night:90:20
```

  Числа, які сподобалися, треба вручну перенести в шейдер неба.
- Решта (`parts.py`, `berry.py`, `covers.py`, `sheet.py`, `preview.py`, `sky_tone.py`) лише вимірює й показує.
