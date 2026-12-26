# Звідки взято файли гри

Перед публічною збіркою кожен рядок має мати джерело й дозвіл. Якщо додаєш модель, текстуру, звук чи шрифт з інтернету, одразу дописуй сюди: що це, посилання, автор, ліцензія.

**CC0** означає, що файл можна брати, змінювати й продавати у складі гри без згадки автора. Згадати його в титрах усе одно ввічливо.

## Чуже

| Що | Де лежить | Джерело | Ліцензія | Чи можна в гру |
| --- | --- | --- | --- | --- |
| Дерева, кущі, трава, каміння | `Assets/ZNS3D` | FREE 3D VEGETATION PACK, Unity Asset Store | Asset Store EULA | Так, у складі гри. **Викладати самі файли не можна**, тому репозиторій має бути приватним |
| Набори текстур `PH_*`: дошки `weathered_brown_planks`, іржа `rust_coarse_01`, бетон `concrete_wall_008`, багно `brown_mud_02`, кора `bark_brown_02`, мох `rock_moss_set_01`, підстилка `forest_leaves_02`, стежка `gravelly_sand` | `Assets/Art/Textures` | [Poly Haven](https://polyhaven.com), назви зі старого README | CC0 | Так |
| Поверхні хатини: дошки, камінь, тканини, іржа | `Assets/Art/Production/Interior`, `Assets/Art/Production/Textures` | Poly Haven: [bitumen](https://polyhaven.com/a/bitumen), [brown_leather](https://polyhaven.com/a/brown_leather), [brown_planks_03](https://polyhaven.com/a/brown_planks_03), [distressed_painted_planks](https://polyhaven.com/a/distressed_painted_planks), [fabric_pattern_05](https://polyhaven.com/a/fabric_pattern_05), [hessian_230](https://polyhaven.com/a/hessian_230), [hinoki_planks](https://polyhaven.com/a/hinoki_planks), [lichen_rock](https://polyhaven.com/a/lichen_rock), [old_planks_02](https://polyhaven.com/a/old_planks_02), [rock_pitted_mossy](https://polyhaven.com/a/rock_pitted_mossy), [rough_linen](https://polyhaven.com/a/rough_linen), [rusty_metal_02](https://polyhaven.com/a/rusty_metal_02), [weathered_brown_planks](https://polyhaven.com/a/weathered_brown_planks), [weathered_peeling_timber](https://polyhaven.com/a/weathered_peeling_timber), [weathered_planks](https://polyhaven.com/a/weathered_planks), [wood_peeling_paint_weathered](https://polyhaven.com/a/wood_peeling_paint_weathered), [wood_planks_grey](https://polyhaven.com/a/wood_planks_grey). ambientCG: [Fabric034](https://ambientcg.com/view?id=Fabric034), [Fabric066](https://ambientcg.com/view?id=Fabric066), [Moss002](https://ambientcg.com/view?id=Moss002), [Paper003](https://ambientcg.com/view?id=Paper003), [Metal021](https://ambientcg.com/view?id=Metal021), [Metal024](https://ambientcg.com/view?id=Metal024), [Metal025](https://ambientcg.com/view?id=Metal025), [Rust002](https://ambientcg.com/view?id=Rust002), [Rust004](https://ambientcg.com/view?id=Rust004), [PaintedMetal010](https://ambientcg.com/view?id=PaintedMetal010), [PaintedMetal012](https://ambientcg.com/view?id=PaintedMetal012), [PaintedMetal014](https://ambientcg.com/view?id=PaintedMetal014), [Cardboard004](https://ambientcg.com/view?id=Cardboard004) | CC0 | Так |
| Дрібні речі в хатині: відро, чоботи, валіза, будильник та інші | `Assets/Art/Production/Interior` | Моделі Poly Haven: [alarm_clock_01](https://polyhaven.com/a/alarm_clock_01), [bark_debris_01](https://polyhaven.com/a/bark_debris_01), [dustpan](https://polyhaven.com/a/dustpan), [fishermans_hat](https://polyhaven.com/a/fishermans_hat), [hanging_picture_frame_03](https://polyhaven.com/a/hanging_picture_frame_03), [metal_jug](https://polyhaven.com/a/metal_jug), [round_spectacles](https://polyhaven.com/a/round_spectacles), [rubber_boots](https://polyhaven.com/a/rubber_boots), [vintage_suitcase](https://polyhaven.com/a/vintage_suitcase), [wicker_basket_01](https://polyhaven.com/a/wicker_basket_01), [wooden_bowl_01](https://polyhaven.com/a/wooden_bowl_01), [wooden_bucket_01](https://polyhaven.com/a/wooden_bucket_01), [wooden_cutting_board](https://polyhaven.com/a/wooden_cutting_board), [wooden_spoon](https://polyhaven.com/a/wooden_spoon), [wooden_stool_02](https://polyhaven.com/a/wooden_stool_02), [yellow_onion](https://polyhaven.com/a/yellow_onion) | CC0 | Так |
| Земля в лісі, мох і камінь | `Assets/Art/VisualPrototype/Canopy/Ground`, `Assets/Campaign/Look/Stone` | Poly Haven: [forest_leaves_04](https://polyhaven.com/a/forest_leaves_04), [sparse_grass](https://polyhaven.com/a/sparse_grass), [brown_mud_03](https://polyhaven.com/a/brown_mud_03), [rock_boulder_dry](https://polyhaven.com/a/rock_boulder_dry), [mossy_rock](https://polyhaven.com/a/mossy_rock), [broken_wall](https://polyhaven.com/a/broken_wall). ambientCG: [Ground068](https://ambientcg.com/view?id=Ground068), [Ground086](https://ambientcg.com/view?id=Ground086), [Moss001](https://ambientcg.com/view?id=Moss001). Перефарбовані й перемішані. Великі тріщини на валунах повторюють рельєф каміння з `Assets/ZNS3D` | CC0 | Так |
| Форма тіл, облич і рук людей | `Assets/Art/Production/People` | Базова фігура [MakeHuman](http://www.makehumancommunity.org) з доповнення [MPFB 2](https://github.com/makehumancommunity/mpfb2), сильно змінена. Самої програми в грі немає | CC0 (дані) | Так |
| Тканини одягу й рукавиць | `Assets/Art/Production/People` | Poly Haven: [book_pattern](https://polyhaven.com/a/book_pattern), [brown_leather](https://polyhaven.com/a/brown_leather), [caban](https://polyhaven.com/a/caban), [curly_teddy_natural](https://polyhaven.com/a/curly_teddy_natural), [denim_fabric_04](https://polyhaven.com/a/denim_fabric_04), [fabric_leather_01](https://polyhaven.com/a/fabric_leather_01), [knitted_fleece](https://polyhaven.com/a/knitted_fleece), [poly_wool_herringbone](https://polyhaven.com/a/poly_wool_herringbone), [ribbed_corduroy](https://polyhaven.com/a/ribbed_corduroy), [rough_linen](https://polyhaven.com/a/rough_linen), [stretch_poplin](https://polyhaven.com/a/stretch_poplin). ambientCG: [Leather033C](https://ambientcg.com/view?id=Leather033C), [Fabric068](https://ambientcg.com/view?id=Fabric068) | CC0 | Так |
| Кроки по траві, каменю, землі, дереву | `Assets/Audio/Field` | Fantozzi, qubodup | CC0 | Так, посилання в [EnvironmentalAudio.md](../Art/EnvironmentalAudio.md) |
| Кроки по гравію | `Assets/Audio/Field` | Ali_6868 | CC0 | Так, там само |
| Птахи | `Assets/Audio/Field` | pauliuw | CC0 | Так, там само |
| Шум лісу | `Assets/Audio/Field` | TinyWorlds | CC0 | Так, там само |
| Скрип дерев, тріск вогню, вогнище | `Assets/Audio/Field` | Department64, AntumDeluge, pagdev | CC0 | Так, там само |
| Записи всередині звуків кампанії: `step_grass`, `step_dirt`, `step_gravel`, `step_stone`, `step_wood`, `step_wolf`, `bird`, `canopy`, `fire`, `hearth` | `Assets/Audio/Campaign` | Ті самі CC0-записи з `Assets/Audio/Field` (Fantozzi і qubodup, Ali_6868, pauliuw, TinyWorlds, pagdev), змішані з власним синтезом | CC0 | Так |
| Шрифти `DebtHunt-Text`, `DebtHunt-Strong`, `DebtHunt-Stamp` | `Assets/Campaign/Resources/Fonts` | Зроблені з [Inter](https://rsms.me/inter/), Rasmus Andersson | SIL OFL 1.1 | Так. Поруч має лежати `OFL.txt`, а назва шрифту не може бути «Inter» |
| Мережа Mirror 83 | `Assets/Mirror` | [Mirror](https://github.com/MirrorNetworking/Mirror) | MIT | Так, з текстом ліцензії |
| TextMesh Pro і шрифт Liberation Sans | `Assets/TextMesh Pro` | Unity, Red Hat | Unity Companion License, SIL OFL | Так |
| Пень біля вогнища: кора і спил | `Assets/Campaign/Props/DH_STUMP` | ambientCG: [Bark001](https://ambientcg.com/view?id=Bark001), [TreeEnd005](https://ambientcg.com/view?id=TreeEnd005) | CC0 | Так |
| Колоди на лісовозі: кора і спили | `Assets/Campaign/Props/DH_KIT_TRUCK_LOAD` | ambientCG: [Bark012](https://ambientcg.com/view?id=Bark012), [TreeEnd002](https://ambientcg.com/view?id=TreeEnd002), [TreeEnd003](https://ambientcg.com/view?id=TreeEnd003), [TreeEnd004](https://ambientcg.com/view?id=TreeEnd004), [TreeEnd005](https://ambientcg.com/view?id=TreeEnd005) | CC0 | Так |

## Своє

| Що | Де лежить | Як зроблено |
| --- | --- | --- |
| Хата, генератор, паркан, вантажівка, меблі, здобич | `Assets/Art/Production`, `ArtProduction` | Blender, сценарії в `Tools/Blender` |
| Боржники, колектор, руки від першої особи, їхній одяг і рухи | `Assets/Art/Production/People` | Власні сценарії Blender і Python, лежать у `ArtProduction/People`. Одяг пошитий і драпірований обчисленням, рухи обчислені, без захоплення руху. Обличчя не списані з реальних людей |
| Вовкулака: тіло, шерсть, рухи | `Assets/Art/Werewolf` | Власна модель з нуля, сценарії Blender і Python. Чужі моделі були лише прикладом рівня якості |
| Крук | `Assets/Art/Wildlife/Raven`, `Assets/Art/Production/People/Raven.prefab` | Власна модель, текстури й рухи |
| Обстановка хатини, її стіни зовні, сейф, капкан, дзвін та інші нові речі | `Assets/Art/Production/Interior`, `Assets/Campaign/Props` | Власна геометрія, сценарії Blender. Готові дрібниці й поверхні названі в таблиці вище |
| Торці колоди на візку лісопилки | `Assets/Campaign/Props/DH_LOG_CARRIAGE_V01` | ambientCG: [TreeEnd002](https://ambientcg.com/view?id=TreeEnd002), [TreeEnd003](https://ambientcg.com/view?id=TreeEnd003) | CC0 | Так |
| Небо, туман, трава, полум'я, промені ліхтарів | `Assets/Campaign/Look`, `Assets/Campaign/Shaders`, `Assets/Art/VisualPrototype/Canopy` | Власні шейдери, картинки для них обчислені |
| Дрібний реквізит | `Assets/Art/ProceduralProps` | Sculta, сценарії в `Tools/ArtPipeline/Sculta` |
| Старі прості моделі | `Assets/Art/Models` | Зроблені для проєкту |
| Музика й решта звуків кампанії | `Assets/Audio/Campaign` | Синтезовані для гри власними сценаріями на Python (`ArtProduction/Sounds`): голоси звірів і людей, струни, метал, дерево, мотори, вітер. Без готових семплів. Записи є лише в кроках, птахах, кронах і вогні, вони названі в таблиці вище |
| Музика `Music_*_Loop` і 18 звуків `SFX_*` зі старих сцен | `Assets/Audio/Music`, `Assets/Audio/SFX` | Синтезовані так само 26 грудня 2026. У `SFX_Step_Ground`, `SFX_Step_Wood` і `SFX_Werewolf_Step` є ті самі CC0-кроки. До того під цими назвами лежали файли невідомого автора з коміту `383a751`, вони лишилися тільки в історії git |
| Вітер `Breeze`, кроки `Dirt0–5` і `Wood0–5` | `Assets/Audio/Field` | `Breeze` синтезований. Кроки по землі зроблені з CC0-кроків по піску й каменю, кроки по дошках синтезовані, з тихим CC0-каменем у підборі |
| Земля, стежки, розстановка лісу | `Assets/Terrain`, код світу | Обчислюються з коду світу. Поверхні для землі змішує `ArtProduction/Ground` |
| Клуб диму, шум і папір: `Puff`, `Grain`, `PaperBump` | `Assets/Campaign/Textures` | Обчислені сценарієм `Tools/ArtPipeline/campaign_effects.py`, без чужих зображень |
| Шейдери вогню, диму й дощу, матеріали кампанії | `Assets/Campaign/Shaders`, `Assets/Campaign/Materials` | Написані для гри. Папір, метал і чорнило використовують стандартний шейдер Unity |
| Каністра та сокира в руках і на землі | `Assets/Prefabs/Loot` | Зібрані з власних моделей `DH_FUEL_CANISTER_V01` і `DH_AXE_V01` |

## Чи робив це штучний інтелект

Так. Код кампанії, сценарії для моделей, текстур, рухів і звуків, а також тексти гри від 25 грудня 2026 написав Claude, модель ШІ. Крамниці про це питають: Steam просить заповнити окремий розділ у картці гри. Відповідати треба чесно.

## Треба з’ясувати

Зараз відкритих питань немає. Якщо знайдеш файл, про який ніхто не знає, запиши його сюди: що це, де лежить і що треба з’ясувати. Якщо відповіді немає, файл треба замінити до першої публічної збірки.
