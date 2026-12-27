# Підтеки Props коротко

[`README.md`](README.md) (англійською) докладно описує десять дрібних речей із `make.py`, а також `split`, `stump`, `logs`, `spots`, `handcart`, `scrap`, `axe`, `fence`, `look`. Тут коротко про всі підтеки. Їх запускають із робочої теки ([як](../README.md)); `PROJECT` це проєкт, `OUT` це тека для результату, `*_in`.

| Тека | Що робить | Порядок | Програма |
| --- | --- | --- | --- |
| `spots` | шістнадцять малих місць лісу; спільні форми й фарби для інших | `bash work/spots/build.sh ВИД paint` | Python |
| `handcart`, `axe`, `fence` | візок, сокира, паркан | `paint.py`, далі `cart.py`, `axe.py`, `fence.py` | Python, Blender |
| `scrap` | металобрухт | `bash work/scrap/build.sh paint shape` | Python, Blender |
| `mushroom` | гриби, лісові й болотяні | `paint.sh`, далі `PAINT=1 build.sh forest swamp` | Python |
| `ring` | кострище холодне й тепле | `paint.py cold OUT` і `warm`, `ring.py`, `finish.py`; або `build.sh` | Python |
| `rations` | харчі | `paint.py OUT`, `rations.py PROJECT OUT` | Python |
| `boots` | пара чобіт у таборі | `build.sh`; форма береться зі знахідок | Python |
| `lamp` | штормова лампа з прозорим склом | `lamp.py PROJECT OUT` | Python |
| `bench` | машини на верстаку, бляшанка з деталями, перегризений шланг, сліди пазурів | `sheet.py OUT`, `make.py OUT` | Python; моделі сканів спрощує `pickit.py` у Blender |
| `heavy` | десять важких речей для візка | `bash go.sh НАЗВИ НАЗВИ`, `goods.py OUT` | Blender, Python; потрібні моделі Poly Haven |
| `logs` | колоди на лісовозі, повалені стовбури біля лігва | `paint_truck.py`, `load_truck.py`; `paint_wind.py`, `trunks.py` | Python, Blender |
| `stump` | пень біля вогнища | `paint.py`, `bake.py`, `finish.py`; або `all.sh` | Python, Blender |
| `split` | відокремлює рухомі частини готових речей: колеса, пилу | `split.py -- ЗАВДАННЯ PROJECT OUT` | Blender |
| `lib` | спрощені моделі Poly Haven (`.npz`), з яких складено харчі, каміння й каністри | `pick.py`, `lighter.py` | Blender |
| `look` | швидка картинка будь-якої моделі чи префаба | `flat.py`, `kitview.py` | Python |

Де на аркуші текстури лежить який шматок, у кожній теці каже `sheet.py`. Точні параметри стоять на початку кожної програми.

Деякі рядки `look` у файлах `build.sh` викликали нашу окрему копію проєкту, щоб зняти річ у Unity. Її тут немає. Після перенесення файлів у проєкт просто подивіться на річ у редакторі.
