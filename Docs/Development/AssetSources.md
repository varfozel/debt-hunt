# Звідки взято файли гри

Перед публічною збіркою кожен рядок має мати джерело й дозвіл. Якщо додаєш модель, текстуру, звук чи шрифт з інтернету, одразу дописуй сюди: що це, посилання, автор, ліцензія.

**CC0** означає, що файл можна брати, змінювати й продавати у складі гри без згадки автора. Згадати його в титрах усе одно ввічливо.

## Чуже

| Що | Де лежить | Джерело | Ліцензія | Чи можна в гру |
| --- | --- | --- | --- | --- |
| Дерева, кущі, трава, каміння | `Assets/ZNS3D` | FREE 3D VEGETATION PACK, Unity Asset Store | Asset Store EULA | Так, у складі гри. **Викладати самі файли не можна**, тому репозиторій має бути приватним |
| Набори текстур `PH_*`: дошки `weathered_brown_planks`, іржа `rust_coarse_01`, бетон `concrete_wall_008`, багно `brown_mud_02`, кора `bark_brown_02`, мох `rock_moss_set_01`, підстилка `forest_leaves_02`, стежка `gravelly_sand` | `Assets/Art/Textures` | [Poly Haven](https://polyhaven.com), назви зі старого README | CC0 | Так |
| Кроки по траві, каменю, землі, дереву | `Assets/Audio/Field` | Fantozzi, qubodup | CC0 | Так, посилання в [EnvironmentalAudio.md](../Art/EnvironmentalAudio.md) |
| Кроки по гравію | `Assets/Audio/Field` | Ali_6868 | CC0 | Так, там само |
| Птахи | `Assets/Audio/Field` | pauliuw | CC0 | Так, там само |
| Шум лісу | `Assets/Audio/Field` | TinyWorlds | CC0 | Так, там само |
| Скрип дерев, тріск вогню, вогнище | `Assets/Audio/Field` | Department64, AntumDeluge, pagdev | CC0 | Так, там само |
| Записи всередині звуків кампанії: `step_grass`, `step_dirt`, `step_gravel`, `step_stone`, `step_wood`, `step_wolf`, `bird`, `canopy`, `fire`, `hearth` | `Assets/Audio/Campaign` | Ті самі CC0-записи з `Assets/Audio/Field` (Fantozzi і qubodup, Ali_6868, pauliuw, TinyWorlds, pagdev), змішані з власним синтезом | CC0 | Так |
| Шрифти `DebtHunt-Text`, `DebtHunt-Strong`, `DebtHunt-Stamp` | `Assets/Campaign/Resources/Fonts` | Зроблені з [Inter](https://rsms.me/inter/), Rasmus Andersson | SIL OFL 1.1 | Так. Поруч має лежати `OFL.txt`, а назва шрифту не може бути «Inter» |
| Мережа Mirror 83 | `Assets/Mirror` | [Mirror](https://github.com/MirrorNetworking/Mirror) | MIT | Так, з текстом ліцензії |
| TextMesh Pro і шрифт Liberation Sans | `Assets/TextMesh Pro` | Unity, Red Hat | Unity Companion License, SIL OFL | Так |

## Своє

| Що | Де лежить | Як зроблено |
| --- | --- | --- |
| Хата, генератор, паркан, вантажівка, меблі, здобич | `Assets/Art/Production`, `ArtProduction` | Blender, сценарії в `Tools/Blender` |
| Дрібний реквізит | `Assets/Art/ProceduralProps` | Sculta, сценарії в `Tools/ArtPipeline/Sculta` |
| Старі прості моделі | `Assets/Art/Models` | Зроблені для проєкту |
| Музика й решта звуків кампанії | `Assets/Audio/Campaign` | Синтезовані для гри власними сценаріями на Python: голоси звірів і людей, струни, метал, дерево, мотори, вітер. Без готових семплів. Записи є лише в кроках, птахах, кронах і вогні, вони названі в таблиці вище |
| Музика `Music_*_Loop` і 18 звуків `SFX_*` зі старих сцен | `Assets/Audio/Music`, `Assets/Audio/SFX` | Синтезовані так само 26 грудня 2026. У `SFX_Step_Ground`, `SFX_Step_Wood` і `SFX_Werewolf_Step` є ті самі CC0-кроки. До того під цими назвами лежали файли невідомого автора з коміту `383a751`, вони лишилися тільки в історії git |
| Вітер `Breeze`, кроки `Dirt0–5` і `Wood0–5` | `Assets/Audio/Field` | `Breeze` синтезований. Кроки по землі зроблені з CC0-кроків по піску й каменю, кроки по дошках синтезовані, з тихим CC0-каменем у підборі |
| Земля, стежки, розстановка лісу | `Assets/Terrain`, код світу | Обчислюються з коду світу |
| Клуб диму, шум і папір: `Puff`, `Grain`, `PaperBump` | `Assets/Campaign/Textures` | Обчислені сценарієм `Tools/ArtPipeline/campaign_effects.py`, без чужих зображень |
| Шейдери вогню, диму й дощу, матеріали кампанії | `Assets/Campaign/Shaders`, `Assets/Campaign/Materials` | Написані для гри. Папір, метал і чорнило використовують стандартний шейдер Unity |
| Каністра та сокира в руках і на землі | `Assets/Prefabs/Loot` | Зібрані з власних моделей `DH_FUEL_CANISTER_V01` і `DH_AXE_V01` |

## Треба з’ясувати

Зараз відкритих питань немає. Якщо знайдеш файл, про який ніхто не знає, запиши його сюди: що це, де лежить і що треба з’ясувати. Якщо відповіді немає, файл треба замінити до першої публічної збірки.
