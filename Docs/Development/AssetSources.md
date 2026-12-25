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
| Шрифти `DebtHunt-Text`, `DebtHunt-Strong`, `DebtHunt-Stamp` | `Assets/Campaign/Resources/Fonts` | Зроблені з [Inter](https://rsms.me/inter/), Rasmus Andersson | SIL OFL 1.1 | Так. Поруч має лежати `OFL.txt`, а назва шрифту не може бути «Inter» |
| Мережа Mirror 83 | `Assets/Mirror` | [Mirror](https://github.com/MirrorNetworking/Mirror) | MIT | Так, з текстом ліцензії |
| TextMesh Pro і шрифт Liberation Sans | `Assets/TextMesh Pro` | Unity, Red Hat | Unity Companion License, SIL OFL | Так |

## Своє

| Що | Де лежить | Як зроблено |
| --- | --- | --- |
| Хата, генератор, паркан, вантажівка, меблі, здобич | `Assets/Art/Production`, `ArtProduction` | Blender, сценарії в `Tools/Blender` |
| Дрібний реквізит | `Assets/Art/ProceduralProps` | Sculta, сценарії в `Tools/ArtPipeline/Sculta` |
| Старі прості моделі | `Assets/Art/Models` | Зроблені для проєкту |
| Земля, стежки, розстановка лісу | `Assets/Terrain`, код світу | Обчислюються з коду світу |
| Клуб диму, шум і папір: `Puff`, `Grain`, `PaperBump` | `Assets/Campaign/Textures` | Обчислені сценарієм `Tools/ArtPipeline/campaign_effects.py`, без чужих зображень |
| Шейдери вогню, диму й дощу, матеріали кампанії | `Assets/Campaign/Shaders`, `Assets/Campaign/Materials` | Написані для гри. Папір, метал і чорнило використовують стандартний шейдер Unity |
| Каністра та сокира в руках і на землі | `Assets/Prefabs/Loot` | Зібрані з власних моделей `DH_FUEL_CANISTER_V01` і `DH_AXE_V01` |

## Треба з’ясувати

| Що | Де лежить | Питання |
| --- | --- | --- |
| Музика: `Music_ChaseTension_Loop`, `Music_DayWind_Loop`, `Music_NightAmbient_Loop` | `Assets/Audio/Music` | Хто автор і чи можна продавати. Файли з’явилися в коміті `383a751` без пояснення |
| 18 звуків `SFX_*`: рик, рев і кроки вовка, генератор, паркан, монети, поранення та інші | `Assets/Audio/SFX` | Те саме |

Якщо відповіді немає, файл треба замінити до першої публічної збірки.
