# Debt Hunt

**Процедурна кампанія** — відкрийте `Assets/Scenes/DebtHuntWorld.unity` і натисніть **Play**. На вкладці **Соло** або **Створити сервер** виберіть збереження чи введіть новий код світу. Для **Приєднатися** потрібні адреса хоста, порт UDP (типово 7777) й однакова збірка гри. **F8** вмикає та завершує вимірювання продуктивності під час руху, **F10** повертає до меню.

Для повторної генерації використовуйте **Debt Hunt → Scene Builders → Build Full World**. [Стан кампанії та перевірки](Docs/Development/CurrentState.md) · [Інтеграція моделей](Docs/Development/Pass101Integration.md) · [Реєстр варіантів](Docs/Development/ProductionAssets.md).

**Debt Hunt** — кооперативний survival-горор від першої особи для **1–4 гравців**, розроблений на **Unity 6 (URP)** із мережевою архітектурою на **Mirror Networking**.

Команда гравців має вижити протягом **6 ігрових діб (~27 хвилин)** у похмурому хвойно-березовому лісі, збираючи цінний лут і природні ресурси, утримуючи оборону бази за допомогою паливного генератора та електропаркана, й сплатити спільний борг одним платежем — після чого обрати між **евакуацією** або **фінальним полюванням на Вовкулаку**.

---

## Зміст

1. [Огляд гри (Game Overview)](#1-огляд-гри-game-overview)
2. [Технічний стек та пакети](#2-технічний-стек-та-пакети)
3. [Використані 3D-асети, текстури та аудіо](#3-використані-3d-асети-текстури-та-аудіо)
4. [Детальний опис ігрових механік](#4-детальний-опис-ігрових-механік)
5. [Архітектура скриптів та проєкту](#5-архітектура-скриптів-та-проєкту)
6. [Керування та гарячі клавіші](#6-керування-та-гарячі-клавіші)
7. [Інструкція із запуску, генерації сцени та тестування кооперативу](#7-інструкція-із-запуску-генерації-сцени-та-тестування-кооперативу)

---

## 1. Огляд гри (Game Overview)

### Концепція та ігровий цикл
- **Кількість гравців:** 1–4 гравці в кооперативі (Host / Client через Mirror `KcpTransport`, порт `7777`).
- **Структура забігу:** 6 ігрових діб загальною тривалістю **27 хвилин** (1620 с). Із кожною добою світловий день скорочується, а небезпечна ніч подовжується.
- **Карта світу (`320 × 320 м`, Unity Terrain):**
  - **База (`Base_Prototype`)** біля південного краю карти (`X = 0, Y = 5, Z = -132`), ворітьми на північ у бік лісу: укриття з двосхилим дахом, генератор, електропаркан по периметру, термінал магазину/боргу, зона здачі луту та 4 точки спавну.
  - **5 ключових локацій**, з'єднаних стежками на Splatmap і **дерев'яними дорожніми вказівниками з 3D-табличками** на розвилках (біля виходу з бази, на центральній розвилці, західній та східній розвилках) для орієнтації без міні-карти:
    1. **Болото (`Location_Swamp`, `-45, 5, -45`)** — затоплена низина (`Y = 4.65 м`), уповільнює гравця (`×0.5`), створює гучний шум (`35 м`), багата на рідкісний лут і біолюмінесцентні болотні гриби.
    2. **Стара лісопилка (`Location_Sawmill`, `-105, 5, 10`)** — навіс із колодами, пильний стіл, сторожка, 4 точки палива та 4 точки звичайного луту.
    3. **Станція лісника (`Location_RangerStation`, `-75, 8.2, 95`)** — на підвищенні, оглядова вежа з теплим маяком-орієнтиром, будиночок лісника, 2 точки палива та 3 точки луту (включно з рідкісним на вежі).
    4. **Покинуте селище (`Location_Village`, `95, 5, -25`)** — 3 будинки з укриттями, двосхилими дахами й димарями, гараж/сарай, 3 точки палива та 4 точки луту.
    5. **Військовий бункер (`Location_Bunker`, `105, 5, 70`)** — бетонний портал і виріз у террейні (`TerrainData.SetHoles`), спуск на глибину `4 м` у підземні коридори й 3 кімнати з 2 точками палива та 4 точками рідкісного луту.
  - **Північні скелясті схили (`X = 25, Z = 128`)** — лігво Вовкулаки.
- **Фінал забігу:**
  - Якщо **6-та ніч завершується**, а спільний борг не сплачено — **Поразка**.
  - Після **одноразової виплати боргу** в `BaseTerminal` команда обирає:
    - **«Евакуюватися»** (`F1`) — негайна перемога.
    - **«Залишитися на полювання»** (`F2`) — вмикається постійна ніч (`FinalHuntManager`), а знищення Вовкулаки приносить **Повну перемогу**.

### Візуальний стиль та атмосфера (**Dark Stylized Realism**)
- **Динамічне освітлення, Skybox та експоненційний туман** (`FogMode.ExponentialSquared`):
  - **День (Day):** похмурий, але світлий атмосферний ліс — `Directional Light` `#C8DCE3` (інтенсивність `1.12–1.26`), `Skybox exposure` `0.85`, `Ambient Light` `#5E7882`, синьо-сірий туман `#4A6973` (щільність `0.015`).
  - **Сутінки (Dusk):** `Directional Light` інтенсивність `0.45`, туман `#27414B` (щільність `0.025`).
  - **Ніч (Night):** справжня темна ніч — місячне світло `#3A5C75` (інтенсивність `0.12`), `Skybox exposure` `0.15`, `Ambient Light` `#0A161E`, густий темно-бірюзовий туман `#0F222B` (щільність `0.042`, видимість ~15–20 м без світла).
- **Світловий контраст:** теплі бурштинові ліхтарі бази, точкові світильники у вікнах укриттів і маяк вежі лісника (**`#FF8C2A` / `#FF9B3D`** із м'якими тінями) + сині іскри електропаркана проти холодного біло-блакитного променя ліхтарика гравця (**`#DDF2FF`**).
- **Постобробка URP (`Global_PostProcess`):** `Volume` (`Is Global = true`) із профілем `Assets/Settings/DebtHunt_PostProcessProfile.asset`:
  - **Tonemapping (`ACES`)**, **Color Adjustments** (`contrast = 16`, `saturation = -8`) та **ShadowsMidtonesHighlights** (холодне синьо-зелене зміщення тіней).
  - М'який **Bloom** (`threshold = 0.80`, `intensity = 0.48`) для світіння вікон, ламп, фаєрів, болотних грибів та очей Вовкулаки в тумані.
  - Динамічна **Vignette** (`AtmospherePostProcessController`): базова `0.25`, посилюється до `~0.48` із пульсом серцебиття, коли у гравця залишається 1 серце.
- **VFX та частинки (`ParticleSystem` / `LineRenderer`):** електричні іскри вздовж увімкненого паркана бази (`ElectricSparks`), дим із кам'яного димаря укриття (`ChimneySmokeVFX`) та вихлопу працюючого генератора (`ExhaustSmokeVFX`), низький туман і біолюмінесцентні спори над болотом (`SwampMistVFX` / `SwampSporesVFX`), іскри горіння сигнального фаєра (`FlareSparksVFX`), електрична дуга й іскри пострілу електро-списа (`ElectroArcLine` / `ElectroImpactSparks`), темний слід вовкулаки (`ShadowSmokeTrail`).
- **Атмосферне аудіо (`AmbientAudioManager` + `GameAudioLibrary`):** плавний кросфейд між вітром у кронах дерев удень, тривожним нічним ембієнтом (далеке виття, тріск гілок) та **динамічною музичною темою погоні** (`Music_ChaseTension_Loop.wav`), яка автоматично наростає при переході Вовкулаки у фазу `Alert` / `Chase`, плюс 18 `.wav` звукових ефектів (кроки по землі/дереву/болоту, дихання після виснаження, гул генератора, тріск паркана, дзвін монет тощо).

---

## 2. Технічний стек та пакети

| Компонент | Версія / Деталі | Джерело |
| :--- | :--- | :--- |
| **Рушій** | **Unity 6 (`6000.0.34f1`, rev `5ab2d9ed9190`)** | `ProjectSettings/ProjectVersion.txt` |
| **Рендер-пайплайн** | Universal Render Pipeline (`com.unity.render-pipelines.universal`) **17.0.3** | `Packages/manifest.json` |
| **Мережа (Co-op)** | **Mirror Networking `v83.0.0`** + `KcpTransport` (`kcp2k`) + `NetworkTransformReliable` | `Assets/Mirror/` |
| **Навігація (AI)** | Unity AI Navigation (`com.unity.ai.navigation`) **2.0.5** (`NavMeshSurface`, `NavMeshObstacle`) | `Packages/manifest.json` |
| **UI та шрифти** | Unity uGUI (`com.unity.ugui`) **2.0.0** (включно з **TextMeshPro**) + динамічний кириличний `LiberationSans SDF Dynamic` | `Packages/manifest.json` |
| **Тестування кооперативу** | Multiplayer Play Mode (`com.unity.multiplayer.playmode`) **1.3.3** + Multiplayer Center **1.0.0** | `Packages/manifest.json` |
| **Введення** | Input System (`com.unity.inputsystem`) **1.11.2** + Legacy Input Manager (`Input.GetKey*`) | `Packages/manifest.json` |
| **Додаткові модулі** | `com.unity.timeline` **1.8.7**, `com.unity.visualscripting` **1.9.5**, `TerrainModule`, `ParticleSystemModule`, `AnimationModule` | `Packages/manifest.json` |

---

## 3. Використані 3D-асети, текстури та аудіо

### Імпортовані пакети 3D-моделей (`Assets/ZNS3D/`)
Усі `.mat` файли пакетів `ZNS3D` (початково HDRP/Lit) автоматично конвертуються утилітом `AssetLibraryUtility` у **`Universal Render Pipeline/Lit`** зі збереженням карт Albedo/Normal та ввімкненим двостороннім `Alpha Clipping` для листя й трави.

| Пакет / Шлях | Асети | Де використовуються в грі |
| :--- | :--- | :--- |
| `Assets/ZNS3D/FREE_VEGETATION_PACK/` | `PREFABS/Pine_Tree.prefab` (`Pine_Tree.fbx`), текстури кори й хвої | Хвойні дерева лісу — частина з ~920 реальних 3D-дерев без примітивів (випадковий поворот по Y, масштаб `0.85–1.25`, стовбуровий `CapsuleCollider`, `WindSway`) |
| `Assets/ZNS3D/FREE_VEGETATION_PACK/` | `PREFABS/Oak_Tree.prefab` (`Oak_Tree.fbx`), текстури кори й листя | Листяні дерева вздовж стежок і на узліссях (масштаб `0.85–1.25`) |
| `Assets/ZNS3D/PLANE_TREE/` | `PREFABS/Plane_Tree.prefab` (`Plane_Tree.fbx`), світла плямиста кора й листя | Високі світлокорі дерева переднього плану (контрастують із темними соснами, масштаб `0.85–1.25`) |
| `Assets/ZNS3D/FREE_VEGETATION_PACK/` | `PREFABS/Shrub.prefab` (`Shrub.fbx`), гілки й листя | 210 диких лісових кущів підліску + візуал кущів ягід `Assets/Prefabs/BerryBush.prefab → Visual/FoliageVisual` |
| `Assets/ZNS3D/FREE_VEGETATION_PACK/` | `PREFABS/Grass_1..4.prefab` (`Grass_1..4.fbx`) | Суцільний 3D-килим трави через `TerrainData.detailPrototypes` (`512×512`, GPU Instancing) + 780 кущиків трави/папороті вздовж стежок і навколо дерев |
| `Assets/ZNS3D/FREE_VEGETATION_PACK/` | `PREFABS/Rock_1..3.prefab` (`Rock_1..3.fbx`), `Rocks_BaseMap/Normal/MaskMap` | 165 скупчень мохового каміння уздовж стежок, локацій і на північних схилах |
| `Assets/ZNS3D/FREE_VEGETATION_PACK/` | `TEXTURES/TERRAIN/GRASS`, `ROCKY_GROUND`, `SOIL_GROUND` | Шари `TerrainLayer` (`TL_ForestFloor`, `TL_MossWetGround`, `TL_TrailDirt`) на 320×320 м Terrain |
| `Assets/ZNS3D/FREE_VEGETATION_PACK/` | `PREFABS/Female_Base.prefab` | Референсний манекен масштабу з пакета (ігнорується автопідбором персонажа) |

### Завантажені CC0 PBR-текстури (`Assets/Art/Textures/` — Poly Haven, 1K)
8 повних безшовних PBR-наборів (Albedo + Normal + Roughness + AO — 32 файли) автоматично підхоплюються `StylizedTextureUtility.cs` із прив'язкою `_BaseMap`, `_BumpMap` та `_OcclusionMap` у URP Lit:
- `PH_WoodPlanks_*` (`weathered_brown_planks`) — стіни/підлоги будинків, укриття, ящики, вказівники.
- `PH_RustyMetal_*` (`rust_coarse_01`) — дахи, генератор, електропаркан, бочки, уламки.
- `PH_WeatheredConcrete_*` (`concrete_wall_008`) — військовий бункер, портал, фундаменти.
- `PH_SwampMud_*` (`brown_mud_02`) — багнюка та берег болота (`TL_SwampMud`).
- `PH_TreeBark_*` (`bark_brown_02`) — кора дерев, колоди лісопилки.
- `PH_MossyStone_*` (`rock_moss_set_01`) — каміння з мохом, димарі, скелі.
- `PH_ForestFloor_*` (`forest_leaves_02`) — лісова підстилка з хвоєю й листям.
- `PH_TrailDirt_*` (`gravelly_sand`) — ґрунтові стежки між локаціями.

### Стилізовані 3D-моделі (`Assets/Art/Models/` — 19 low-poly `.obj`)
Автоматично нормалізуються по габаритах кореневого колайдера та вставляються у дочірній контейнер **`Visual`** через `AssetLibraryUtility` (із призначенням групових URP-матеріалів та `enableInstancing = true`):
- Інтерактивні предмети, персонаж і спорядження: `HunterCharacter_Model.obj`, `DeathBackpack_Model.obj`, `FuelCanister_Model.obj`, `ForestMushroom_Model.obj`, `SwampMushroom_Model.obj`, `BerryCluster_Model.obj`, `Medkit_Model.obj`, `Flare_Model.obj`, `Defibrillator_Model.obj`, `HuntingWeapon_Model.obj`.
- Об'єкти бази, підлісок, реквізит локацій і монстр: `BaseGenerator_Model.obj`, `BaseTerminal_Model.obj`, `LootDropCrates_Model.obj`, `StreetLampPost_Model.obj`, `FallenMossyLog_Model.obj` (125 повалених колод у лісі), `Werewolf_Model.obj` (2.4 м згорблений силует + 2 червоні очі, що світяться в темряві), `WoodenCrate_Model.obj`, `MetalBarrel_Model.obj`, `CampLantern_Model.obj`.

### Процедурні фолбек-текстури та матеріали
- **`Assets/Textures/Stylized/`** (генеруються `StylizedTextureUtility.cs` як фолбек та для `BirchBark`, `WetMoss`, `SoftParticle`).
- **`Assets/Terrain/`**: `DebtHunt_TerrainData.asset`, `Mat_DebtHuntTerrain.mat`, 4 шари `TL_ForestFloor`, `TL_MossWetGround`, `TL_SwampMud`, `TL_TrailDirt`.
- **`Assets/Materials/`**: URP-матеріали (`BasePrototype`, `ForestPrototype`, `Stage3..6`, `VFX`: `Mat_Particle_ElectricSpark`, `Mat_Particle_ShadowSmoke`, `Mat_Particle_SmokeSoft`, `Mat_Particle_SwampMist`, `Mat_Particle_SwampSpore`).
- **`Assets/Animations/`**: `Werewolf_Animator.controller` (стани `Idle`, `Walk`, `Run`, `Attack`, `Stunned`, `Dead`).

### Ігрові префаби (`Assets/Prefabs/`)
Усі інтерактивні та мережеві префаби мають **корінь із `NetworkIdentity`, `Collider` і скриптом**, а всю геометрію — у дочірньому контейнері **`Visual`** (fallback-геометрія автоматично замінюється, щойно відповідні 3D-моделі додано в `Assets/ZNS3D/`):

| Префаб | Мережа / Логіка на корені | Вміст контейнера `Visual` |
| :--- | :--- | :--- |
| `Assets/Prefabs/PlayerNetworked.prefab` | `NetworkIdentity`, `NetworkTransformReliable` (ClientToServer), `CharacterController`, `PlayerController`, `PlayerInteraction`, `PlayerInventory`, `PlayerHealth`, `PlayerFlashlight`, `FuelCarrier`, `NetworkPlayerSetup` | Стилізований аватар для напарників (капсула + візор); окремо `Main Camera` (`renderPostProcessing = true`, `PlayerCamera`, `AudioListener`, `Spot Light`, `HandHoldPoint`) |
| `Assets/Prefabs/Werewolf.prefab` | `NetworkIdentity`, `NetworkTransformReliable` (ServerToClient), `NavMeshAgent`, `CapsuleCollider`, `AudioSource`, `WerewolfAI`, `ShadowSmokeTrail` | `Werewolf_Model.obj` (~2.4 м) + 2 червоні очі з Bloom + `Animator` (`Werewolf_Animator.controller`) |
| `Assets/Prefabs/BerryBush.prefab` | `NetworkIdentity`, `SphereCollider`, `BerryBush` | Реальний 3D-кущ `ZNS3D/Shrub` (`FoliageVisual`) + `BerriesVisual` (червоні ягоди) + `WindSway` |
| `Assets/Prefabs/FuelCanister.prefab` | `NetworkIdentity`, `BoxCollider`, `FuelCanister` (`+50` палива) | `FuelCanister_Model.obj` (металева каністра з ручкою й горловиною) |
| `Assets/Prefabs/DeathBackpack.prefab` | `NetworkIdentity`, `BoxCollider`, `DeathBackpack` | Помітний рюкзак із помаранчевим клапаном |
| `Assets/Prefabs/Loot/ForestMushroom.prefab` | `NetworkIdentity`, `SphereCollider`, `LootItem` (`forest_mushroom`, `$20`, стак 20) | `ForestMushroom_Model.obj` (група з 3 лісових грибів) |
| `Assets/Prefabs/Loot/SwampMushroom.prefab` | `NetworkIdentity`, `SphereCollider`, `LootItem` (`swamp_mushroom`, `$50`, стак 20, `Rare`) | `SwampMushroom_Model.obj` (кластер біолюмінесцентних болотних грибів) |
| `Assets/Prefabs/Loot/BerryCluster.prefab` | `NetworkIdentity`, `SphereCollider`, `LootItem` (`berry_cluster`, `$25`, стак 20) | `BerryCluster_Model.obj` (гроно червоних ягід із листям) |
| `Assets/Prefabs/Loot/Medkit.prefab` | `NetworkIdentity`, `BoxCollider`, `MedkitItem` (+1 серце) | `Medkit_Model.obj` (польовий кейс із об'ємним червоним хрестом) |
| `Assets/Prefabs/Loot/Defibrillator.prefab` | `NetworkIdentity`, `BoxCollider`, `DefibrillatorItem` | `Defibrillator_Model.obj` (портативний AED із бічними електродами) |
| `Assets/Prefabs/Loot/Flare.prefab` | `NetworkIdentity`, `CapsuleCollider`, `FlareItem` | `Flare_Model.obj` (сигнальний фаєр із запалом) |
| `Assets/Prefabs/Loot/HuntingWeapon.prefab` | `NetworkIdentity`, `BoxCollider`, `HuntingWeaponItem` | `HuntingWeapon_Model.obj` (електро-спис із 4 тесла-котушками) |
| `Assets/Prefabs/Loot/Loot_*.prefab` (6 шт.) | `NetworkIdentity`, `Collider`, `LootItem` (стак 1) | `ScrapMetal` ($50), `OldTools` ($85), `CopperCoil` ($120), `SwampArtifact` ($220), `MilitaryCase` ($300), `GoldBar` ($420) |

### Аудіо (`Assets/Audio/` — 21 `.wav` кліп + `GameAudioLibrary`)
Усі звуки збережені як готові `.wav` файли та автоматично прив'язуються до `GameAudioLibrary`, `AmbientAudioManager`, `BaseGenerator`, `ElectricFence` і `WerewolfAI` під час генерації сцени (із процедурним фолбеком у разі відсутності кліпу):
- **`Assets/Audio/SFX/` (18 кліпів):**
  - Рух та виживання: `SFX_Step_Ground.wav`, `SFX_Step_Wood.wav`, `SFX_Step_Swamp.wav` (автовизначення поверхні), `SFX_Breath_Tired.wav` (дихання після виснаження спринту), `SFX_Flashlight_Click.wav`, `SFX_Player_Hurt.wav`.
  - База: `SFX_Generator_Hum.wav` (3D-луп дизеля), `SFX_Fence_Crackle.wav` (3D-тріск електропаркана).
  - Предмети й спорядження: `SFX_Pickup_Loot.wav`, `SFX_Pickup_Forage.wav`, `SFX_Sell_Coins.wav`, `SFX_Flare_Hiss.wav`, `SFX_ElectroSpear_Shot.wav`, `SFX_Defib_Zap.wav`.
  - Вовкулака: `SFX_Werewolf_Growl.wav`, `SFX_Werewolf_Roar.wav`, `SFX_Werewolf_Step.wav`, `SFX_Werewolf_Stun.wav`.
- **`Assets/Audio/Music/` (3 безшовні лупи):** `Music_DayWind_Loop.wav`, `Music_NightAmbient_Loop.wav`, `Music_ChaseTension_Loop.wav` (динамічна тема погоні).

---

## 4. Детальний опис ігрових механік

### 4.1 Цикл дня і ночі (`DayNightCycle`)
Забіг триває **6 ігрових діб** (~27 хв). Сервер синхронізує поточний день, фазу, таймер і прогрес освітлення, плавно змінюючи кут/колір `Directional Light`, `Skybox exposure`, `RenderSettings.ambientLight` та експоненційний туман (`#4A6973` → `#27414B` → `#0F222B`):

| Доба | Світла фаза (День) | Темна фаза (Ніч) | Разом |
| :---: | :---: | :---: | :---: |
| **День 1** | `03:30` (210 с) | `01:00` (60 с) | `04:30` |
| **День 2** | `03:00` (180 с) | `01:30` (90 с) | `04:30` |
| **День 3** | `02:30` (150 с) | `02:00` (120 с) | `04:30` |
| **День 4** | `02:00` (120 с) | `02:30` (150 с) | `04:30` |
| **День 5** | `01:30` (90 с) | `03:00` (180 с) | `04:30` |
| **День 6** | `01:15` (75 с) | `03:15` (195 с) | `04:30` |
| **Усього** | **13:45** | **13:15** | **27:00** |

Події `OnDayStarted(int)` та `OnNightStarted(int)` керують респавном луту й грибів, відновленням ягід, відродженням викуплених гравців, появою/відходом Вовкулаки та кросфейдом аудіо.

### 4.2 Економіка, лут, збиральництво та стакування (`GameManager`, `LootItem`, `PlayerInventory`, `LootDropZone`, `BerryBush`)
- **Інвентар на 4 слоти (`PlayerInventory`):** синхронізується через Mirror `SyncList<uint> syncedSlotNetIds` і `[SyncVar] stackCount` на `LootItem`.
- **Стакування до 20 одиниць:**
  - Звичайний/рідкісний лут і спорядження мають `maxStackSize = 1`.
  - Природні ресурси мають `maxStackSize = 20`: при підборі спершу заповнюється наявний слот із тим самим `itemTypeId`, залишок переноситься в наступний вільний слот або лишається на землі.
  - **`G`** викидає 1 одиницю зі стаку; **`Shift + G`** викидає весь стак із поточним `stackCount`.
  - `GameHUD` показує лічильник кількості (`Лісовий гриб x12`) та сумарну вартість (`$240 ($20/шт)`).
- **Кущі ягід (`BerryBush`):** 30 кущів уздовж стежок і на узліссях. Взаємодія `[E]` викликає `[Command(requiresAuthority = false)] CmdHarvest(NetworkIdentity)`: сервер переводить `[SyncVar] hasBerries = false` (приховує червоні ягоди на всіх клієнтах) і додає 1–2 ягоди в стак гравця (або спавнить `BerryCluster` на землю при переповненні). Щоранку на сервері ягоди відновлюються з шансом **70%**.
- **Ціни ресурсів і луту:**
  - Природні (стак до 20): **Лісовий гриб** (`forest_mushroom`, `$20`), **Лісові ягоди** (`berry_cluster`, `$25`), **Болотний гриб** (`swamp_mushroom`, `$50`, `Rare`).
  - Звичайний лут (Лісопилка, Селище, Станція лісника): **Металобрухт** (`$50`), **Старі інструменти** (`$85`), **Мідна котушка** (`$120`).
  - Рідкісний лут (Болото, Бункер, Вежа лісника): **Болотний артефакт** (`$220`), **Військовий кейс** (`$300`), **Золотий злиток** (`$420`).
- **Продаж (`LootDropZone`):** рахує суму як `item.Value * item.StackCount` і поповнює спільний рахунок команди `GameManager.CurrentMoney`.
- **Масштабування спільного боргу (`GameManager`):**
  - 1 гравець — **`$1000`**, 2 гравці — **`$1500`**, 3 гравці — **`$2000`**, 4 гравці — **`$2500`**.
  - Виплата здійснюється **одним платежем** у `BaseTerminal`.

### 4.3 База, оборона та фінальний баланс (`GameBalanceConfig`, `BaseGenerator`, `ElectricFence`, `FuelCanister`)
Усі ключові константи балансу винесено в єдиний ScriptableObject **`Assets/Settings/GameBalanceConfig.asset`**:
- **Паливна економіка генератора (`BaseGenerator`):**
  - Бак: `100` од., стартовий запас: **`35` од.** (`140 с` роботи — вистачає на Ніч 1 і частину Ночі 2).
  - Витрата: **`0.25 од./с`**. Одна каністра (`FuelCanister`, **`+50` палива**) дає **`200 с`** роботи — тобто **~1.5–2 ночі** за економного використання (вимикання генератора вдень).
  - На HUD постійно відображається статус і шкала палива генератора (із пульсуючим попередженням при ≤ 25 с).
- **Живлення систем бази:**
  - Вмикає теплі бурштинові лампи (`#FF9B3D`), вікна з Emission (`PoweredWindow`), дим із вихлопу (`ExhaustSmokeVFX`) та 3D-гул (`SFX_Generator_Hum.wav`). Коли палива лишається **≤ 25 секунд**, лампи й вікна починають тривожно блимати.
  - Вмикає 6 секцій **електропаркана (`ElectricFence`)**: фізичний колайдер, сині іскри (`ElectricSparks`), 3D-тріск (`SFX_Fence_Crackle.wav`), свічення дротів і **`NavMeshObstacle` (`carving = true`)**, блокуючи прохід Вовкулаки на базу.
  - Коли генератор вимикають або паливо закінчується — вирізання зникає, і монстр негайно проривається всередину.
  - **Захисний розряд (`RepelFromBase`):** якщо гравці вмикають генератор, коли Вовкулака вже всередині бази, його відкидає за паркан, оглушує на `4 с` і робить вразливим на `6 с`.
  - Увімкнений генератор кожні `8 с` видає гул (`55 м`), приманюючи Вовкулаку патрулювати вздовж зовнішнього периметра бази.
- **Формули масштабування для 1–4 гравців (`GameBalanceConfig`):**
  - **Цільовий борг:** `1000 + 500 × (N − 1)` → **`$1000` / `$1500` / `$2000` / `$2500`**.
  - **HP Вовкулаки (Фінальне полювання):** `100 + 40 × (N − 1)` → **`100` / `140` / `180` / `220` HP**.
  - **Витривалість (Stamina):** `100` од., витрата при спринті `22/с` (~4.5 с бігу, під адреналіном `×0.55`), регенерація `16/с` після `0.75 с`, виснаження `1.6 с` зі звуком важкого дихання.

### 4.4 Виживання гравця, світло, шум і реанімація (`PlayerController`, `PlayerHealth`, `PlayerFlashlight`, `NoiseSystem`, `DeathBackpack`)
- **Єдина шина шуму (`NoiseSystem.EmitNoise`):**

| Джерело шуму | Радіус |
| :--- | :---: |
| Присідання / тихий крок (`Ctrl` / `C`, швидкість `2 м/с`) | `1.0 м` |
| Звичайна ходьба (`4 м/с`) | `6.0 м` |
| Стрибок / приземлення (`Space`) | `10.0 м` |
| Спринт (`Left Shift`, `7 м/с`) | `14.0 м` |
| Клацання ліхтарика (`F`) / збір ягід (`BerryBush`) | `3.0 м` / `2.5 м` |
| Використання аптечки (`MedkitItem`) | `4.0 м` |
| Поранення гравця / розряд електропаркана | `12.0 м` / `20.0 м` |
| Сигнальний фаєр / постріл електро-списа / розряд дефібрилятора | `24.0 м` / `26.0 м` / `28.0 м` |
| Рух по болоту (`SwampZone`) / гул генератора (`BaseGenerator`) | `35.0 м` / `55.0 м` |

- **Game Feel та зручність керування (`PlayerCamera`, `PlayerController`, `LootItem`):**
  - Плавний **head-bobbing** при ходьбі/спринті/присіданні (перемикається в Inspector через `EnableHeadBob`).
  - Фізична **інерція ліхтарика та рук** при поворотах мишею й русі.
  - Відгук при пораненні: **червоний спалах екрана** (`DamageFlashOverlay`), **тремтіння камери** (`TriggerCameraShake`) та звук удару (`SFX_Player_Hurt.wav`).
  - Плавна анімація підбору предмета в руки та автовизначення поверхні кроків (земля / дерево / болото).
- **Ліхтарик (`PlayerFlashlight`):** `Spot Light` (`#DDF2FF`, дальність `38 м`, кут `52°`), синхронізований `[SyncVar]`. Надає `IsOn`, `LightRange`, `SpotAngle`, `LightOrigin`, `IsPointInLightCone(...)` для сенсора Вовкулаки.
- **Здоров'я на 2 серця (`PlayerHealth`):**
  - `TakeDamage(1)` знімає 1 серце, вмикає вікно невразливості (`3 с`), адреналін (`×1.4` до швидкості на `3 с`) і посилює віньєтку на екрані.
  - **Аптечка (`MedkitItem`):** при натисканні ЛКМ відновлює 1 серце і витрачається.
- **Смерть, рюкзак (`DeathBackpack`) і два способи повернення:**
  - При `0` серцях гравець переходить у режим очікування (блокуються рух, взаємодія, інвентар і ліхтарик), каністра падає поруч, а всі предмети з `PlayerInventory` (зі збереженням `stackCount`) переносяться в заспавнений `DeathBackpack`.
  - **Польова реанімація (`DefibrillatorItem`):** `[E]` або ЛКМ по `DeathBackpack` миттєво оживляє напарника на місці з **1 серцем**, створюючи яскравий спалах і гучний шум `28 м`.
  - **Викуп на ранок (`BaseTerminal`):** оплата **`$150`** зі спільного рахунку — загиблий відроджується на базі з повними **2 серцями** при `DayNightCycle.OnDayStarted`.

### 4.5 ШІ Вовкулаки (`WerewolfAI`)
Працює авторитативно на сервері (`isServer`) поверх `NavMeshAgent` (запеченого по `TerrainCollider`, будівлях і спуску в бункер), із **захистом від застрягань** на схилах/кутах паркану/пандусі бункера, **плавним обертанням і процедурним нахилом/хитанням корпусу**, транслюючи позицію, стани, анімацію та звуки всім клієнтам:
- **`Inactive` (День):** прихований у північному лігві (`X = 25, Z = 128`).
- **`Patrol` (Ніч):** патрулює 5 локацій лісу, центральну розвилку та зовнішній периметр бази (приманюється гулом генератора й миттєво проривається на базу, щойно генератор глухне).
- **`Investigate`:** реагує на події `NoiseSystem.OnNoiseEmitted`, якщо перебуває в межах радіусу шуму.
- **`Alert` (Телеграф виявлення, `0.65–0.85 с`):** помітивши ліхтарик, близького гравця чи гучний звук (фаєр/постріл/дефібрилятор/болото), Вовкулака на мить завмирає, відхиляється назад із загрозливим риком і розвертається до цілі перед ривком (запускає музичну тему погоні).
- **`Chase`:** швидка погоня (`8.3 м/с`) за променем ліхтарика (`IsPointInLightCone` + `Physics.Raycast`) або прямою видимістю. Якщо вимкнути ліхтарик, присісти й розірвати видимість на `4.5 с` — переходить у `Search`.
- **`Search` (`4.5 с`):** добігає до останньої відомої позиції гравця, зупиняється й сканує околиці поворотами корпусу `±62°` перед поверненням до патрулювання.
- **`RetreatAfterHit` (Правило 2 сердець):** після першого удару, якщо гравець вижив (лишилось 1 серце), Вовкулака підбирає валідовану NavMesh-точку на відстані **25–35 м** у тумані й відступає на **10–12 секунд**.
- **`Stunned`:** оглушення від електропаркана (`4 с`) або сигнального фаєра (`4.5 с`), що переводить монстра у стан вразливості (`IsExposed`).

### 4.6 Магазин терміналу та фінальне полювання (`BaseTerminal`, `BaseTerminalUI`, `FinalHuntManager`)
- **Асортимент магазину:**

| Предмет | Ціна | Призначення |
| :--- | :---: | :--- |
| **Аптечка (`Medkit`)** | `$60` | Відновлює `+1` серце (ЛКМ) |
| **Аварійна каністра (`FuelCanister`)** | `$80` | Заправляє генератор (`+50` палива ≈ 1.5–2 ночі) |
| **Сигнальний фаєр (`Flare`)** | `$70` | Кидок (ЛКМ) — осліплює Вовкулаку в радіусі `16 м` (`4.5 с` стану + `7 с` вразливості) |
| **Мисливський електро-спис (`HuntingWeapon`)** | `$150` | Багаторазова зброя (ЛКМ): `10` шкоди в тіні, **`40` критичної шкоди** по осліпленому/оглушеному монстру |
| **Дефібрилятор (`Defibrillator`)** | `$200` | Одноразове миттєве воскресіння напарника біля `DeathBackpack` (1 серце, шум `28 м`) |
| **Викуп напарника** | `$150` | Відродження загиблого гравця на базі наступного ранку (2 серця) |

- **Фінальне полювання:** HP Вовкулаки масштабується сервером за формулою `100 + 40 × (гравці − 1)` (`100` / `140` / `180` / `220 HP`; на HUD з'являється смужка здоров'я та статус `ЗАХИЩЕНИЙ` / `ВРАЗЛИВИЙ`). У режимі `FinalHuntManager` вмикається постійна ніч без таймера поразки; після обнулення HP Вовкулаки забіг завершується перемогою.

### 4.7 Мережева архітектура на Mirror Networking
- **`DebtHuntNetworkManager`** (наслідує `Mirror.NetworkManager` + `KcpTransport`, `maxConnections = 4`): спавнить `PlayerNetworked.prefab` по 4 точках `SpawnPoints`, автоматично масштабує цільовий борг при підключенні/відключенні клієнтів і тримає список `spawnPrefabs` для всіх динамічних об'єктів.
- **Поділ відповідальності (`isLocalPlayer` / `isServer`):**
  - `NetworkPlayerSetup` вимикає `Camera` та `AudioListener` на віддалених гравцях і приховує `Visual`-тіло на локальному гравці; прив'язує локального гравця до `GameHUD` та `InteractionUI`.
  - Введення (`PlayerController`, `PlayerCamera`, `PlayerInteraction`, `PlayerInventory`, `PlayerFlashlight`) активне лише для `isLocalPlayer`.
  - Авторитативна симуляція світу (`GameManager`, `DayNightCycle`, `BaseGenerator`, `ResourceSpawner`, `BerryBush`, `WerewolfAI`, `PlayerHealth`, `DeathBackpack`, `BaseTerminal`) виконується на `isServer` із синхронізацією через `[SyncVar]`, `SyncList<uint>`, `[Command(requiresAuthority = false)]`, `[ClientRpc]` та `[TargetRpc]`.

---

## 5. Архітектура скриптів та проєкту

### Дерево директорій
```text
Debt Hunt/
├── README.md
├── Packages/manifest.json
├── ProjectSettings/ProjectVersion.txt
└── Assets/
    ├── Animations/           # Werewolf_Animator.controller
    ├── Art/
    │   ├── Models/           # 13 стилізованих low-poly .obj моделей (предмети, генератор, вовкулака, реквізит)
    │   └── Textures/         # 8 наборів 1K CC0 PBR-текстур із Poly Haven (32 файли: Albedo, Normal, Roughness, AO)
    ├── Audio/
    │   ├── Music/            # 3 безшовні лупи (денний вітер, нічний ембієнт, тема погоні)
    │   └── SFX/              # 18 звукових ефектів (кроки, дихання, генератор, паркан, монети, зброя, вовкулака)
    ├── Editor/               # 10 Editor-білдерів і утиліт (One-Click генерація, URP-апгрейдер, PBR-текстури)
    ├── Materials/            # URP-матеріали (BasePrototype, ForestPrototype, Stage3..6, VFX)
    ├── Mirror/               # Mirror Networking v83.0.0 + KcpTransport
    ├── Prefabs/              # Мережеві префаби гравця, вовкулаки, каністри, куща, рюкзака та Loot/
    ├── Scenes/               # SampleScene.unity, TerrainScene.unity
    ├── Scripts/
    │   ├── AI/               # WerewolfAI
    │   ├── Base/             # BaseGenerator, BaseTerminal, ElectricFence, FuelCanister, FuelCarrier, LootDropZone, PoweredWindow
    │   ├── Economy/          # Legacy-компоненти економіки (DebtManager, MoneyManager, SellStation)
    │   ├── Interaction/      # IInteractable, PlayerInteraction
    │   ├── Inventory/        # LootItem, PlayerInventory, DeathBackpack, MedkitItem, DefibrillatorItem, FlareItem, HuntingWeaponItem, ...
    │   ├── Networking/       # DebtHuntNetworkManager, NetworkPlayerSetup, NetworkSessionManager
    │   ├── Player/           # PlayerController, PlayerCamera, PlayerFlashlight, PlayerHealth
    │   ├── UI/               # GameHUD, BaseTerminalUI, DebtOutcomeUI, LobbyUI, InteractionUI, ...
    │   └── World/            # GameManager, DayNightCycle, ResourceSpawner, BerryBush, SwampZone, NoiseSystem, FinalHuntManager, AmbientAudioManager, AtmospherePostProcessController, WindSway, *SpawnPoint
    ├── Settings/             # URP Pipeline & DebtHunt_PostProcessProfile.asset
    ├── Terrain/              # DebtHunt_TerrainData.asset, Mat_DebtHuntTerrain.mat, 4 TerrainLayer
    ├── Textures/Stylized/    # Процедурні Albedo + Normal Map текстури
    └── ZNS3D/                # Імпортовані 3D-паки FREE_VEGETATION_PACK та PLANE_TREE
```

### Runtime-скрипти (`Assets/Scripts/` — 53 скрипти)

| Файл | Клас / Інтерфейс | Призначення та ключові методи / події |
| :--- | :--- | :--- |
| `AI/WerewolfAI.cs` | `WerewolfAI` | ШІ Вовкулаки (FSM на 8 станів із `Alert` та `Search`, анти-застрягання, процедурний нахил/крок, масштабовані `100–220 HP`). `UpdateHealthForPlayerCount()`, `RepelFromBase()`, `ApplyFlareBlind()`, `TakeWeaponDamage()`, `IsChasingPlayer` |
| `Base/BaseGenerator.cs` | `BaseGenerator` | Паливний генератор бази: витрата палива, заправка, живлення паркану/ламп/вікон, блимання ≤25 с, відкидання монстра. `Interact()`, `AddFuel()`, `SetRunning()`, `ApplyPowerState()` |
| `Base/BaseTerminal.cs` | `BaseTerminal` | Точка взаємодії терміналу бази та серверна видача покупок. `Interact()`, `CmdRequestPurchaseItem()` |
| `Base/ElectricFence.cs` | `ElectricFence` | Секція електропаркана: перемикання колайдера, `NavMeshObstacle` (`carving`), матеріалів та `ParticleSystem` іскор. `SetPowered()` |
| `Base/FuelCanister.cs` | `FuelCanister` | Інтерактивна каністра палива (+40). `Interact()`, `OnPickedUp()`, `OnDropped()`, `Consume()` |
| `Base/FuelCarrier.cs` | `FuelCarrier` | Компонент гравця для перенесення/скидання (`G`) каністри. `TryPickupCanister()`, `TryConsumeCanister()`, `DropCanister()` |
| `Base/LootDropZone.cs` | `LootDropZone` | Зона продажу луту (`value * stackCount`) із поповненням балансу в `GameManager`. `Interact()`, `GetInteractionPrompt()` |
| `Base/PoweredWindow.cs` | `PoweredWindow` | Тепле бурштинове вікно (`#FF9B3D`), що реагує на `BaseGenerator` і мерехтіння при низькому паливі. `ApplyState()`, `SetAllPowered()` |
| `Interaction/IInteractable.cs` | `IInteractable` | Базовий інтерфейс взаємодії (`Interact(GameObject)`, `GetInteractionPrompt()`). Скрипт і `Collider` завжди на одному `GameObject` |
| `Interaction/PlayerInteraction.cs` | `PlayerInteraction` | Raycast від камери локального гравця, оновлення `InteractionUI` та виклик `Interact` на `[E]`. `SetInteractionEnabled()` |
| `Inventory/LootItem.cs` | `LootItem` | Базовий мережевий предмет луту зі стакуванням (`itemTypeId`, `maxStackSize`, `[SyncVar] stackCount`). `TotalValue`, `TryUse()`, `SetStackCountAuthoritative()`, `OnStackChanged` |
| `Inventory/PlayerInventory.cs` | `PlayerInventory` | 4-слотовий мережевий інвентар (`SyncList<uint>`), автостакування до 20, викидання `G` / `Shift+G`, продаж. `TryAddItem()`, `ServerAddResourceByPrefab()`, `DropSelectedItem()`, `SellAllLoot()`, `ExtractAllItems()`, `OnInventoryChanged` |
| `Inventory/DeathBackpack.cs` | `DeathBackpack` | Рюкзак загиблого гравця зі збереженням `stackCount`, забиранням речей клієнтами та польовою реанімацією. `Initialize()`, `TransferItemsTo()`, `RequestServerFieldRevive()` |
| `Inventory/MedkitItem.cs` | `MedkitItem` | Аптечка (`LootItem`): лікує `+1` серце на ЛКМ, генерує шум `4 м`. `TryUse()` |
| `Inventory/DefibrillatorItem.cs` | `DefibrillatorItem` | Одноразовий дефібрилятор: воскрешає власника `DeathBackpack` з 1 серцем + спалах + шум `28 м`. `TryUse()`, `TryReviveBackpack()` |
| `Inventory/FlareItem.cs` | `FlareItem` | Сигнальний фаєр: кидок по балістиці, світло, шум `24 м`, осліплення `WerewolfAI`. `TryUse()` |
| `Inventory/HuntingWeaponItem.cs` | `HuntingWeaponItem` | Мисливський електро-спис: постріл `SphereCast` (`10` / `40` крит. шкоди), спалах, шум `26 м`. `TryUse()` |
| `Networking/DebtHuntNetworkManager.cs` | `DebtHuntNetworkManager` | Кастомний `Mirror.NetworkManager`: спавн по `SpawnPoints`, динамічне масштабування боргу, подія `OnSessionUpdated` |
| `Networking/NetworkPlayerSetup.cs` | `NetworkPlayerSetup` | Розділення локального й віддалених гравців (`Camera`, `AudioListener`, `Visual`, прив'язка `GameHUD` та `InteractionUI`) |
| `Networking/NetworkSessionManager.cs` | `NetworkSessionManager` | Обгортка запуску/зупинки Host, Client (IP/Port), списку підключених гравців. `StartHost()`, `StartClient()`, `Disconnect()` |
| `Player/PlayerCamera.cs` | `PlayerCamera` | Керування поворотом камери мишею від першої особи (лише для локального власника, блокується при відкритому UI) |
| `Player/PlayerController.cs` | `PlayerController` | Рух `CharacterController` (ходьба, спринт, присідання, стрибок, адреналін, болото) + генерація кроків у `NoiseSystem`. `TriggerAdrenalineBoost()`, `SetSpeedMultiplier()` |
| `Player/PlayerFlashlight.cs` | `PlayerFlashlight` | Ліхтарик (`F`) із `[SyncVar]` і конусом світла для детекції монстром. `Toggle()`, `IsPointInLightCone()`, `OnFlashlightToggled` |
| `Player/PlayerHealth.cs` | `PlayerHealth` | 2 серця, невразливість 3 с, адреналін 3 с, смерть (`DeathBackpack`), відродження, дебаг `K`/`B`. `TakeDamage()`, `Heal()`, `Die()`, `RespawnWithHearts()`, `OnHealthChanged` |
| `UI/GameHUD.cs` | `GameHUD` | Головний HUD: день/фаза/таймер, гроші/борг, 2 серця, ліхтарик, індикатор шуму, 4 слоти зі стаками, шкала боса Вовкулаки. `BindLocalPlayer()`, `RefreshAll()` |
| `UI/BaseTerminalUI.cs` | `BaseTerminalUI` | Інтерактивне вікно терміналу (борг, викуп `$150`, магазин 5 товарів, закриття на `Esc`). `Open()`, `Close()` |
| `UI/DebtOutcomeUI.cs` | `DebtOutcomeUI` | Екран вибору після сплати боргу (`F1` евакуація / `F2` фінальне полювання) та екрани перемоги/поразки |
| `UI/LobbyUI.cs` | `LobbyUI` | Стартове меню кооперативу (`Host`, `Join IP`, порт, статус гравців, перемикання на `F9`) |
| `UI/InteractionUI.cs` | `InteractionUI` | Текстова підказка прицілювання по `IInteractable` у центрі екрана (`Show()`, `Hide()`) |
| `World/GameBalanceConfig.cs` | `GameBalanceConfig` | Централізований `ScriptableObject` балансу (`Assets/Settings/GameBalanceConfig.asset`): ціни, борг, паливо (`0.25/с`, `+50`), stamina, болото, HP Вовкулаки (`100+40×(N-1)`) |
| `World/GameAudioLibrary.cs` | `GameAudioLibrary` | Центральна бібліотека 18 SFX і 3 Music `.wav` кліпів із хелперами `Play2D()` та `Play3D()` |
| `World/GameManager.cs` | `GameManager` | Економіка (`[SyncVar]` гроші, борг `$1000–$2500`), стан забігу, облік загиблих і викуплених гравців. `AddMoney()`, `SpendMoney()`, `TryPayFullDebt()`, `TryPayRevive()`, `ChooseStayForHunt()`, `OnEconomyChanged` |
| `World/DayNightCycle.cs` | `DayNightCycle` | 6-денний цикл дня/ночі, синхронізація фаз, освітлення, туман `ExponentialSquared`, постійна ніч, дебаг `N`/`M`. `OnDayStarted`, `OnNightStarted`, `OnFinalNightEnded`, `EnterPermanentNight()` |
| `World/ResourceSpawner.cs` | `ResourceSpawner` | Серверний спавн 6–8 каністр на старті та ранковий респавн луту, аптечок і лісових/болотних грибів на порожніх точках |
| `World/BerryBush.cs` | `BerryBush` | Інтерактивний кущ ягід (`[SyncVar] hasBerries`), `CmdHarvest(NetworkIdentity)`, 70% ранкове відновлення на сервері |
| `World/SwampZone.cs` | `SwampZone` | Тригер болота: уповільнює гравця (`×0.5`) і періодично генерує шум `35 м` у `NoiseSystem` |
| `World/NoiseSystem.cs` | `NoiseSystem` | Центральна статична шина шуму. `EmitNoise(pos, radius, tag)`, `OnNoiseEmitted`, `GetRecentNoiseRadius()` |
| `World/FinalHuntManager.cs` | `FinalHuntManager` | Оркеструє режим фінального полювання (постійна ніч, активація Вовкулаки, фіксація повної перемоги при вбивстві) |
| `World/AmbientAudioManager.cs` | `AmbientAudioManager` | Денний вітер і нічний ембієнт (гул, далеке виття, тріск гілок), синхронізований із `DayNightCycle` |
| `World/AtmospherePostProcessController.cs` | `AtmospherePostProcessController` | Динамічне посилення `Vignette` і знебарвлення при 1 серці / смерті локального гравця + перевірка URP post-processing на камері |
| `World/WindSway.cs` | `WindSway` | Процедурне похитування дерев і кущів від вітру зі зсувом фази по світовій позиції |
| `World/FuelSpawnPoint.cs`, `LootSpawnPoint.cs`, `MushroomSpawnPoint.cs` | Точки спавну | Маркери спавну палива, луту (`Common`/`Rare`) та грибів (`Forest`/`Swamp`) із перевіркою `IsEmpty` та gizmos |
| `Economy/*`, `Inventory/Inventory.cs`, `ItemData.cs`, `ItemPickup.cs`, `UI/HUDManager.cs`, `InventoryUI.cs`, `SellUI.cs` | Допоміжні / ранні прототипні скрипти | Початкові базові заготовки (замінені розширеною системою `GameManager` / `PlayerInventory` / `GameHUD` / `LootDropZone`) |

### Editor-скрипти та утиліти (`Assets/Editor/` — 10 скриптів)

| Файл | Пункт меню Unity | Призначення |
| :--- | :--- | :--- |
| `FullSceneGenerator.cs` | `DebtHunt/Generate Full Scene (One-Click)` | Майстер-генератор повної робочої сцени з нуля (навіть на порожній сцені): чистить дублікати, конвертує ZNS3D у URP, запускає всі 7 етапів, створює `Global_PostProcess` і `AmbientAudioManager` та виводить звіт перевірки |
| `BasePrototypeBuilder.cs` | `DebtHunt/Build Base Prototype` | Будує `Base_Prototype` 25×25 м у `(0, 5, -132)` ворітьми на північ: електропаркан з іскрами, укриття з двосхилим дахом, димарем і теплими вікнами, генератор, термінал, зону луту, 2 каністри та 4 точки спавну |
| `ForestPrototypeBuilder.cs` | `DebtHunt/Build Forest Prototype` | Створює 320×40×320 м `Terrain`, рельєф, 4 `TerrainLayer` + Splatmap стежок/болота, виріз бункера (`SetHoles`), 5 локацій, реальні ZNS3D дерева/камені/траву/кущі ягід, точки грибів/палива/луту та `ResourceSpawner` |
| `Stage2SetupBuilder.cs` | `DebtHunt/Setup Stage 2 (Cycle, Economy & HUD)` | Налаштовує `GameManager`, `DayNightCycle`, `Stage2_HUD` і `Stage2_OutcomePanel` із кириличним TMP-шрифтом |
| `Stage3SetupBuilder.cs` | `DebtHunt/Setup Stage 3 (Survival, Light & Noise)` | Додає `PlayerHealth`, `PlayerFlashlight`, префаби `Medkit` і `DeathBackpack`, оновлює блок виживання на HUD |
| `Stage4SetupBuilder.cs` | `DebtHunt/Setup Stage 4 (Werewolf AI & NavMesh)` | Налаштовує `NavMeshObstacle` на паркані, запікає `NavMeshSurface` по `TerrainCollider` і бункеру, створює `Werewolf.prefab` (`Animator` + `ShadowSmokeTrail`), точки патруля та північне лігво; додає меню `Debug/Force Night` і `Force Next Day` |
| `Stage5SetupBuilder.cs` | `DebtHunt/Setup Stage 5 (Shop, Defibrillator & Final Hunt)` | Створює префаби `Defibrillator`, `Flare`, `HuntingWeapon`, `FinalHuntManager`, `TerminalDeliveryPoint`, UI магазину `Stage5_TerminalUI` та бос-бар Вовкулаки; додає `Debug/Add $1500` |
| `Stage6MultiplayerBuilder.cs` | `DebtHunt/Setup Stage 6 (Co-op Mirror Networking)` | Збирає `PlayerNetworked.prefab`, додає `NetworkIdentity` на префаби й об'єкти сцени, налаштовує `DebtHuntNetworkManager` + `KcpTransport`, реєструє всі `spawnPrefabs` і створює `Stage6_LobbyUI` |
| `AssetLibraryUtility.cs` | `DebtHunt/Tools/Upgrade ZNS3D Materials to URP` | Автопошук 3D-асетів у `Assets/ZNS3D`, конвертація HDRP/Standard → URP Lit та автонормалізація `Bounds` усередині `Visual` |
| `StylizedTextureUtility.cs` | *(внутрішня утиліта)* | Генерація процедурних безшовних PBR-текстур (Albedo + Normal Map) та матеріалів частинок VFX |

---

## 6. Керування та гарячі клавіші

### Ігрове керування

| Клавіша | Дія |
| :--- | :--- |
| **`W` `A` `S` `D`** | Рух гравця |
| **`Миша`** | Поворот камери |
| **`Left Shift`** | Спринт (швидкість `7 м/с`, гучний шум `14 м`) |
| **`Left Ctrl` / `C`** | Присідання / тихий крок (`2 м/с`, мінімальний шум `1 м`) |
| **`Space`** | Стрибок (шум приземлення `10 м`) |
| **`E`** | Взаємодія (підбір луту/грибів/каністр, збір ягід із кущів, генератор, продаж луту, відкриття терміналу, рюкзак/дефібрилятор) |
| **`F`** | Увімкнути / вимкнути ліхтарик (шум клацання `3 м`) |
| **`1` `2` `3` `4` / `Колесо миші`** | Перемикання між 4 слотами інвентарю |
| **`ЛКМ (Mouse0)`** | Використати активний предмет (аптечка, кидок фаєра, постріл електро-списа, дефібрилятор) |
| **`G`** | Викинути каністру (якщо в руках) або **1 одиницю** зі стаку вибраного слоту |
| **`Shift + G`** | Викинути **весь стак** із вибраного слоту |
| **`Esc`** | Закрити вікно терміналу магазину |
| **`F1` / `F2`** | Після сплати боргу: `F1` — Евакуюватися, `F2` — Залишитися на фінальне полювання |
| **`F9`** | Відкрити / приховати меню мережевого підключення (`LobbyUI`) |

### Дебаг-клавіші та меню розробника (Play Mode)

| Клавіша / Меню | Дія |
| :--- | :--- |
| **`N`** *(або `DebtHunt → Debug → Force Night`)* | Примусово викликати Ніч (вихід Вовкулаки) |
| **`M`** *(або `DebtHunt → Debug → Force Next Day`)* | Примусово почати наступний День (респавн луту, грибів, ягід і викуплених гравців) |
| **`K`** | Завдати локальному гравцю `-1` серце (тест невразливості, віньєтки, аптечки, смерті та `DeathBackpack`) |
| **`B`** | Одиночний тест викупу (`$150`) після смерті гравця |
| **`DebtHunt → Debug → Add $1500 (Play Mode)`** | Додати `$1500` на спільний рахунок команди для швидкого тесту магазину, виплати боргу та фінального полювання |

---

## 7. Інструкція із запуску, генерації сцени та тестування кооперативу

### Крок 1. Генерація повної сцени в один клік
1. Відкрийте проєкт у **Unity `6000.0.34f1`**.
2. Відкрийте робочу сцену (наприклад, `Assets/Scenes/TerrainScene.unity`, `SampleScene.unity` або створіть нову порожню через **File → New Scene**).
3. У верхньому меню виберіть **`DebtHunt → Generate Full Scene (One-Click)`** та підтвердьте генерацію.
4. Дочекайтеся завершення прогрес-бару й перевірте в **Console** підсумок перевірок `[OK]` (без `[WARN]`).
5. Збережіть сцену (**`Ctrl + S`**).

### Крок 2. Запуск у режимі одиночної гри або кооперативу (2–4 гравці)
- **Одиночний тест / Host:** натисніть **Play** у Unity Editor → у меню `Stage6_LobbyUI` натисніть **Host**. Персонаж заспавниться на південній базі, а в правому нижньому куті з'явиться індикатор сесії (`F9` перемикає меню).
- **Тест кооперативу через Unity Multiplayer Play Mode (рекомендовано):**
  1. У верхньому меню відкрийте **Window → Multiplayer → Multiplayer Play Mode**.
  2. Активуйте 1–3 віртуальні клони (**Player 2**, **Player 3**, **Player 4**).
  3. Натисніть **Play**: в основному вікні натисніть **Host**, у вікнах клонів залиште адресу `localhost` (порт `7777`) і натисніть **Join**.
  4. Переконайтеся, що цільовий борг автоматично масштабувався (`$1500` для 2 гравців, `$2000` для 3, `$2500` для 4).
- **Тест кооперативу через білд (LAN / локально):**
  1. Додайте збережену сцену в **File → Build Profiles** і зберіть білд.
  2. Запустіть один екземпляр як **Host**, а на інших ПК/вікнах введіть IP-адресу хоста (`localhost` на одному ПК) і натисніть **Join**.

### Крок 3. Безпечна заміна 3D-моделей у контейнерах `Visual`
> **Головне правило Mirror Networking:** ніколи не видаляйте й не замінюйте кореневий `GameObject` префаба, на якому знаходяться `NetworkIdentity`, `Collider` і скрипти (`LootItem`, `FuelCanister`, `BerryBush`, `MedkitItem`, `WerewolfAI`, `PlayerController`).

Існує два безпечні способи підключити нові `.fbx` / `.glb` 3D-моделі:
1. **Автоматичний (через `AssetLibraryUtility`):**
   - Імпортуйте пакет моделей у `Assets/ZNS3D/` (або іншу папку в `Assets/`) зі зрозумілими назвами (`canister`, `mushroom`, `medkit`, `flare`, `defib`, `rifle`/`spear`, `werewolf`, `cabin`/`house`, `fence`, `cart`).
   - Запустіть **`DebtHunt → Generate Full Scene (One-Click)`** — генератор сам конвертує матеріали в URP Lit, прибере зайві внутрішні колайдери й автоматично піджене масштаб і позицію моделі всередині `Visual` під габарити кореневого колайдера.
2. **Ручний (у Prefab Mode за 5 секунд):**
   - Відкрийте потрібний префаб у `Assets/Prefabs/` (наприклад, `FuelCanister.prefab`, `Medkit.prefab` або `Werewolf.prefab`).
   - Видаліть старі примітиви **тільки всередині дочірнього об'єкта `Visual`** (для `BerryBush` — усередині `Visual/FoliageVisual`, залишивши `Visual/BerriesVisual`).
   - Перетягніть вашу 3D-модель всередину `Visual`, видаліть із неї зайві колайдери (залишивши кореневий `Collider`) і збережіть префаб.
   - Для `Werewolf.prefab` призначте створений `Assets/Animations/Werewolf_Animator.controller` на `Animator` нової моделі та прив'яжіть кліпи анімацій до станів `Idle`, `Walk`, `Run`, `Attack`, `Stunned`, `Dead`.
