namespace DebtHunt.World
{
    // The Ukrainian book. One line for a sentence: English => Ukrainian, without the stop at the end. {0} is what stands there in the game,
    // {0:a} the same as an object, {0:g} as "of what", {0:one/few/many} the word that goes with the number. {0#} takes numbers only.
    // How a sentence is looked up: CampaignWords.cs.
    internal static partial class CampaignUkrainian
    {
        internal static readonly string[] Books={Screen,Prompts,Goals,Says,Menus,Notes,Lands};

        // Things, places and people: English | who | whom | of whom
        internal const string Nouns=@"
saw motor|двигун пилорами|двигун пилорами|двигуна пилорами
forest mushroom|лісовий гриб|лісовий гриб|лісового гриба
medkit|аптечка|аптечку|аптечки
flare|фаєр|фаєр|фаєра
shock spear|електроспис|електроспис|електросписа
spear|спис|спис|списа
defibrillator|дефібрилятор|дефібрилятор|дефібрилятора
fuel can|каністра|каністру|каністри
axe|сокира|сокиру|сокири
bear trap|капкан|капкан|капкана
trap|капкан|капкан|капкана
scrap metal|металобрухт|металобрухт|металобрухту
scrap|брухт|брухт|брухту
old tools|старі інструменти|старі інструменти|старих інструментів
tools|інструменти|інструменти|інструментів
copper coil|мідна котушка|мідну котушку|мідної котушки
copper coils|мідні котушки|мідні котушки|мідних котушок
coil|котушка|котушку|котушки
swamp relic|болотяна реліквія|болотяну реліквію|болотяної реліквії
swamp relics|болотяні реліквії|болотяні реліквії|болотяних реліквій
relic|реліквія|реліквію|реліквії
military case|військовий кейс|військовий кейс|військового кейса
military cases|військові кейси|військові кейси|військових кейсів
case|кейс|кейс|кейса
gold bar|золотий злиток|золотий злиток|золотого злитка
gold|золото|золото|золота
army boots|армійські черевики|армійські черевики|армійських черевиків
boots|черевики|черевики|черевиків
copper kettle|мідний чайник|мідний чайник|мідного чайника
kettle|чайник|чайник|чайника
bottle of brandy|пляшка бренді|пляшку бренді|пляшки бренді
brandy|бренді|бренді|бренді
storm lamp|гасова лампа|гасову лампу|гасової лампи
lamp|лампа|лампу|лампи
antlers|роги|роги|рогів
transistor radio|транзисторне радіо|транзисторне радіо|транзисторного радіо
radio|радіо|радіо|радіо
jar of coins|банка монет|банку монет|банки монет
coins|монети|монети|монет
binoculars|бінокль|бінокль|бінокля
pocket watch|кишеньковий годинник|кишеньковий годинник|кишенькового годинника
watch|годинник|годинник|годинника
old camera|старий фотоапарат|старий фотоапарат|старого фотоапарата
camera|фотоапарат|фотоапарат|фотоапарата
silver candlestick|срібний свічник|срібний свічник|срібного свічника
candlestick|свічник|свічник|свічника
samovar|самовар|самовар|самовара
violin|скрипка|скрипку|скрипки
small generator|малий генератор|малий генератор|малого генератора
generator|генератор|генератор|генератора
tool chest|ящик для інструментів|ящик для інструментів|ящика для інструментів
water pump|водяний насос|водяний насос|водяного насоса
pump|насос|насос|насоса
television|телевізор|телевізор|телевізора
electric stove|електроплита|електроплиту|електроплити
stove|плита|плиту|плити
projector|проєктор|проєктор|проєктора
cash register|касовий апарат|касовий апарат|касового апарата
register|касовий апарат|касовий апарат|касового апарата
grandfather clock|підлоговий годинник|підлоговий годинник|підлогового годинника
clock|годинник|годинник|годинника
marble bust|мармурове погруддя|мармурове погруддя|мармурового погруддя
bust|погруддя|погруддя|погруддя
strongbox|залізна скриня|залізну скриню|залізної скрині
drill press|свердлильний верстат|свердлильний верстат|свердлильного верстата
soldering set|паяльний набір|паяльний набір|паяльного набору
jeweler's case|набір ювеліра|набір ювеліра|набору ювеліра
saw blade|полотно пилки|полотно пилки|полотна пилки
iron stove|чавунна піч|чавунну піч|чавунної печі
bell|дзвін|дзвін|дзвона
mushrooms|гриби|гриби|грибів
televisions|телевізори|телевізори|телевізорів
electric stoves|електроплити|електроплити|електроплит
projectors|проєктори|проєктори|проєкторів
small generators|малі генератори|малі генератори|малих генераторів
tool chests|ящики для інструментів|ящики для інструментів|ящиків для інструментів
water pumps|водяні насоси|водяні насоси|водяних насосів
cash registers|касові апарати|касові апарати|касових апаратів
grandfather clocks|підлогові годинники|підлогові годинники|підлогових годинників
marble busts|мармурові погруддя|мармурові погруддя|мармурових погрудь
proof|доказ|доказ|доказу
what it sleeps on|його підстилка|його підстилку|його підстилки
Stepan's gold bar|Степанів золотий злиток|Степанів золотий злиток|Степанового золотого злитка
your generator|твій генератор|твій генератор|твого генератора
television that works|справний телевізор|справний телевізор|справного телевізора
cash register that works|справний касовий апарат|справний касовий апарат|справного касового апарата
saw blade from the Sawmill|полотно пилки з Лісопилки|полотно пилки з Лісопилки|полотна пилки з Лісопилки
iron stove from the Village|чавунна піч із Села|чавунну піч із Села|чавунної печі із Села
bell from the Village|дзвін із Села|дзвін із Села|дзвона із Села
strongbox from the den, unopened|невідчинена залізна скриня з лігва|невідчинену залізну скриню з лігва|невідчиненої залізної скрині з лігва
marble bust that works as a face|мармурове погруддя з цілим обличчям|мармурове погруддя з цілим обличчям|мармурового погруддя з цілим обличчям
proof that it lives|доказ, що він живий|доказ, що він живий|доказу, що він живий
power module|блок живлення|блок живлення|блока живлення
screen|екран|екран|екрана
impeller|крильчатка|крильчатку|крильчатки
oil|мастило|мастило|мастила
antenna wire|антенний дріт|антенний дріт|антенного дроту
radio or a TV with sound|радіо або телевізор зі звуком|радіо або телевізор зі звуком|радіо або телевізора зі звуком
TV with dead power|телевізор без живлення|телевізор без живлення|телевізора без живлення
pump with a seized shaft|насос із заклиненим валом|насос із заклиненим валом|насоса із заклиненим валом
small generator or rattling pump|малий генератор або насос, що торохтить|малий генератор або насос, що торохтить|малого генератора або насоса, що торохтить
Cabin|Хатина|Хатину|Хатини
Sawmill|Лісопилка|Лісопилку|Лісопилки
Radio mast|Радіощогла|Радіощоглу|Радіощогли
Village|Село|Село|Села
Depot|Склад|Склад|Складу
Den|Лігво|Лігво|Лігва
Lookout|Вежа|Вежу|Вежі
Camp|Табір|Табір|Табору
Shelter|Навіс|Навіс|Навісу
Truck|Вантажівка|Вантажівку|Вантажівки
Woodshed|Дровітня|Дровітню|Дровітні
crossroads|роздоріжжя|роздоріжжя|роздоріжжя
north gate|північна брама|північну браму|північної брами
south gate|південна брама|південну браму|південної брами
east gate|східна брама|східну браму|східної брами
west gate|західна брама|західну браму|західної брами
northeast gate|північно-східна брама|північно-східну браму|північно-східної брами
northwest gate|північно-західна брама|північно-західну браму|північно-західної брами
southeast gate|південно-східна брама|південно-східну браму|південно-східної брами
southwest gate|південно-західна брама|південно-західну браму|південно-західної брами
gate|брама|браму|брами
abandoned tent|покинутий намет|покинутий намет|покинутого намету
old well|стара криниця|стару криницю|старої криниці
nameless grave|безіменна могила|безіменну могилу|безіменної могили
broken trailer|зламаний причіп|зламаний причіп|зламаного причепа
lost freight|загублений вантаж|загублений вантаж|загубленого вантажу
hollow tree|дуплисте дерево|дуплисте дерево|дуплистого дерева
hunter's hide|мисливська засідка|мисливську засідку|мисливської засідки
laid table|накритий стіл|накритий стіл|накритого столу
woodpile|стос дров|стос дров|стосу дров
fallen power pole|повалений стовп|повалений стовп|поваленого стовпа
wayside shrine|придорожня капличка|придорожню капличку|придорожньої каплички
fuel drums|бочки з пальним|бочки з пальним|бочок із пальним
overturned cart|перекинутий віз|перекинутий віз|перекинутого воза
camp under a rock|стоянка під скелею|стоянку під скелею|стоянки під скелею
cabinet in the woods|шафа в лісі|шафу в лісі|шафи в лісі
lost backpack|загублений рюкзак|загублений рюкзак|загубленого рюкзака
collector|збирач|збирача|збирача
ranger|єгер|єгеря|єгеря
friend|друг|друга|друга
your friend|твій друг|твого друга|твого друга
wolf|вовк|вовка|вовка
bench|верстак|верстак|верстака
workbench|верстак|верстак|верстака
fuel line|паливний шланг|паливний шланг|паливного шланга
cargo strap|стяжка|стяжку|стяжки
quiet axle|тиха вісь|тиху вісь|тихої осі
strong wheels|міцні колеса|міцні колеса|міцних коліс
hiking backpack|туристичний рюкзак|туристичний рюкзак|туристичного рюкзака
cans on a wire|бляшанки на дроті|бляшанки на дроті|бляшанок на дроті
rest in goods|решта речами|решту речами|решти речами
";

        // The screen of the walk. The first lines hold numbers the engine puts in by itself.
        const string Screen=@"
{0} m => {0} м
{0#} m => {0} м
{0} of {1} => {0} з {1}
{0#} of {1#} => {0} з {1}
${0} of ${1} => ${0} з ${1}
${0#} of ${1#} => ${0} з ${1}
Waiting for the others. {0} of {1} lying down => Чекаємо на інших. Лягли {0} з {1}
You are a raven. Space: up. Shift: down. Left button: caw. Dawn in {0}:{1:00} => Ти ворон. Пробіл: вгору. Shift: вниз. Ліва кнопка: каркнути. Світанок за {0}:{1:00}.
You are a raven. Space: up. Shift: down. Left button: caw. You'll be back at dawn => Ти ворон. Пробіл: вгору. Shift: вниз. Ліва кнопка: каркнути. Повернешся на світанку
You are a raven. Space: up. Shift: down. Left button: caw. You're back in about a minute => Ти ворон. Пробіл: вгору. Shift: вниз. Ліва кнопка: каркнути. Повернешся приблизно за хвилину
{0} x{1#} => {0} x{1}
one => 1
two => 2
three => 3
none => жодної
you => ти
Cash => Готівка
Wolf => Вовк
Crate => Ящик
Crows => Ворони
Ruts => Колії
Tree => Дерево
until dark => до темряви
until dawn => до світанку
until dark. It waits while you are home => до темряви. Час стоїть, доки ти вдома
Debt paid => Борг сплачено
Your backpack => Твій рюкзак
It can't see a thing. Strike now => Він нічого не бачить. Бий зараз
The trap has your boot => Капкан схопив твій черевик
E: put them down => E: опустити
E: get up => E: встати
Hold => Тримай
Let go => Відпусти
Hold to work => Тримай, щоб працювати
Cracked => Тріщина
Next => Далі
Space => Пробіл
THE LAST NIGHT => ОСТАННЯ НІЧ
NIGHT {0} OF {1} => НІЧ {0} З {1}
THE LAST MORNING => ОСТАННІЙ РАНОК
DAY {0} OF {1} => ДЕНЬ {0} З {1}
NIGHT {0#} => НІЧ {0}
DAY {0#} => ДЕНЬ {0}
COLLECTION DAY => ДЕНЬ ВИПЛАТИ
You are bleeding. It smells you from 60 meters. A brew, a medkit or a ration stops it => Ти стікаєш кров'ю. Він чує тебе за 60 метрів. Допоможе відвар, аптечка або пайок
Still bleeding. One heart is all you have until it stops => Кров не спиняється. Доки так, у тебе лише одне серце
THIS MORNING => ЦЬОГО РАНКУ
Put it down => Поставити
The buyer's van comes by day => Фургон покупця їздить удень
The buyer's van is full for today => Фургон покупця на сьогодні повний
The buyer's van takes {0} more today => Фургон покупця сьогодні візьме ще {0}
1 spare part => 1 запасна деталь
{0} spare parts => {0} {0:запасна деталь/запасні деталі/запасних деталей}
The collector is coming. Have ${0} ready => Їде збирач. Приготуй ${0}
The collector is coming. The payment is ready => Їде збирач. Платіж готовий
The collector is waiting for ${0} => Збирач чекає на ${0}
He is waiting for {0} => Він чекає на {0:a}
The collector is counting the money => Збирач рахує гроші
Payment made. ${0} of the debt left => Платіж зроблено. Лишилося ${0} боргу
${0} due by the last morning => ${0} до останнього ранку
${0} due by dawn of day {1}, ${2} in all => ${0} до світанку дня {1}, усього ${2}
The collector has it. No fence and no bench tonight => Він у збирача. Сьогодні ні паркана, ні верстака
The fuel line is bitten through. The fence is dead => Паливний шланг перегризено. Паркан знеструмлено
The fence is dead. Pour the can into the generator => Паркан знеструмлено. Залий каністру в генератор
The tank is empty. The fence is dead => Бак порожній. Паркан знеструмлено
Switched off. The fence is dead => Вимкнено. Паркан знеструмлено
Until dawn it needs {0}. The tank holds {1}: keep the can at hand => До світанку треба {0}. У баку {1}: тримай каністру напоготові
Tonight needs {0}. The tank holds {1}: keep a can at hand => На ніч треба {0}. У баку {1}: тримай каністру напоготові
Pour the can. Until dawn it needs {0}, the tank holds {1} => Залий каністру. До світанку треба {0}, у баку {1}
Pour the can. Tonight needs {0}, the tank holds {1} => Залий каністру. На ніч треба {0}, у баку {1}
Until dawn it needs {0}. The tank holds {1} => До світанку треба {0}. У баку {1}
Tonight needs {0}. The tank holds {1} => На ніч треба {0}. У баку {1}
Enough until dawn => До світанку вистачить
Enough for tonight: {0} => На ніч вистачить: {0}
It sees lamps from afar => Він бачить ліхтарі здалеку
Two wolves tonight => Сьогодні вовків двоє
It hears twice as far => Він чує вдвічі далі
It follows whoever is out there => Він іде за тим, хто надворі
It makes no sound => Його не чути
More relics, a keener nose => Більше реліквій, гостріший нюх
It goes for the fuel line => Він полює на паливний шланг
It asks to be let in => Він проситься всередину
They come to the cabin => Вони йдуть до хатини
Gives back a heart. You're not hurt now => Повертає серце. Зараз ти не поранений
Get a heart back and stop the bleeding => Повернути серце й спинити кров
Throw it. Blinds a wolf nearby => Кинути. Засліплює вовка поруч
Fire. Only a blind wolf feels it => Постріл. Діє лише на засліпленого вовка
Bring a friend back at their backpack => Повернути друга біля його рюкзака
One blow stops the wolf, but costs you the axe => Один удар спиняє вовка, але сокиру втратиш
Throw it as bait. The wolf will go to it => Кинути як приманку. Вовк піде до неї
Open it. It may be empty => Відкрити. Може бути порожній
Set the trap. It holds the wolf => Поставити капкан. Він утримає вовка
Throw it to make a noise. Or take it apart for parts at the bench => Кинути, щоб зробити шум. Або розібрати на деталі на верстаку
Throw them to make a noise. Or take them apart, break a seal, fix the truck => Кинути, щоб зробити шум. Або розібрати, зламати пломбу, полагодити вантажівку
Throw it to make a noise. Or take it apart, or mend the radio mast with it => Кинути, щоб зробити шум. Або розібрати, або полагодити нею радіощоглу
Throw it to make a noise. It sells at the workbench. You can't run with it => Кинути, щоб зробити шум. Продається на верстаку. З ним не побіжиш
For the generator, the sawmill or the truck => Для генератора, лісопилки або вантажівки
Throw them to make a noise. Or sell them at the workbench => Кинути, щоб зробити шум. Або продати на верстаку
Throw it to make a noise. Or sell it at the workbench => Кинути, щоб зробити шум. Або продати на верстаку
For the stove in the cabin. A brew takes {0} => Для печі в хатині. На відвар треба {0}
MENDED => ПОЛАГОДЖЕНО
DEEP RUTS => ГЛИБОКІ КОЛІЇ
TIE LOADS => ЗАКРІПИ ВАНТАЖ
{0}  {1#} m => {0}  {1} м
Nothing out there but forest. Turn back => Там лише ліс. Повертай назад
";

        // What a thing answers when he looks at it. The key before it is not written here.
        const string Prompts=@"
Hold to inspect => Тримай, щоб оглянути
Your pockets are full => Кишені повні
Your arms are full. G puts it down => Руки зайняті. G: поставити
Let go of the cart first => Спершу відпусти візок
Pick up: {0}, ${1}, rare => Підібрати: {0}, ${1}, рідкісне
Pick up: {0}, ${1} => Підібрати: {0}, ${1}
Take the axe. Good for one container or one blow => Взяти сокиру. На один контейнер або один удар
Take the fuel can. For the generator, the sawmill or the truck => Взяти каністру. Для генератора, лісопилки або вантажівки
Bring back {0}. The shock will be loud => Повернути до життя: {0}. Розряд буде гучний
Empty backpack of {0} => Порожній рюкзак. Власник: {0}
Take the things out of the backpack of {0} ({1}) => Забрати речі з рюкзака ({1}). Власник: {0}
Take the defibrillator. Brings a friend back at their backpack => Взяти дефібрилятор. Повертає друга біля його рюкзака
The flare is burning => Фаєр горить
Take the flare. Left button: throw it and blind the wolf => Взяти фаєр. Ліва кнопка: кинути й засліпити вовка
Take the shock spear. Left button: fire => Взяти електроспис. Ліва кнопка: постріл
Take the medkit. Left button: get a heart back => Взяти аптечку. Ліва кнопка: повернути серце
Take the bear trap. Left button: set it on the ground => Взяти капкан. Ліва кнопка: поставити на землю
Put the {0} down here => Поставити тут: {0}
The bench is wrecked => Верстак розтрощено
Mending it takes the {0} => Для ремонту потрібен {0}
Mending it takes {0}. The tin holds {1} => Для ремонту треба {0}. У бляшанці {1}
The bench has no power. Start the generator => Верстак без живлення. Запусти генератор
1 part => 1 деталь
{0} parts => {0} {0:деталь/деталі/деталей}
Take {0} in your hand => Взяти в руку: {0}
The bench has a {0} already => На верстаку вже є {0}
Bolting it on takes {0}. The tin holds {1} => Щоб прикрутити, треба {0}. У бляшанці {1}
Bolting it on takes {0}. Take something apart first => Щоб прикрутити, треба {0}. Спершу щось розбери
Hold to bolt the {0} to the bench. Takes {1} => Тримай: прикрутити {0:a} до верстака. Треба {1}
Put the {0} on the bench. The {1} makes room => Покласти на верстак {0:a} замість {1:g}
Put the {0} on the bench => Покласти на верстак {0:a}
Sell {0}: ${1} => Продати {0:a}: ${1}
Sell {0} for ${1} => Продати {0:a} за ${1}
Sell {0} ${1} => Продати {0:a} за ${1}
R for {0} => R: розібрати, {0}
Take it apart: {0} => Розібрати: {0}
Sell everything in your pockets: ${0} => Продати все з кишень: ${0}
Workbench. {0} in the tin. Bring something heavy => Верстак. У бляшанці {0}. Принеси щось важке
Hold to steady the {0} => Тримай: притримати {0:a}
Steady it => Притримати
Bolt the {0} to the bench. Takes {1} => Пригвинтити {0:a} до верстака. Потрібно: {1}
Mend it => Відремонтувати
Mend it. Takes {0} => Відремонтувати. Потрібно: {0}
Drill it open => Висвердлити замок
Drill it open. Takes {0} => Висвердлити замок. Потрібно: {0}
{0}. {1} work, ${2} => {0}. {1} робота, ${2}
{0}, cracked. {1} work, ${2} => {0} з тріщиною. {1} робота, ${2}
{0} work => {0} робота
Rough => Груба
Fair => Посередня
Clean => Чиста
Fine => Добра
Flawless => Бездоганна
E mends it with {0} => E: відремонтувати, потрібно {0}
{0}. E mends it with {1} => {0}. E: відремонтувати, потрібно {1}
{0} from a radio or a TV with sound => {0}, донор: радіо або телевізор зі звуком
{0} from a small generator or rattling pump => {0}, донор: малий генератор або насос, що торохтить
Fit {0} from a radio or a TV with sound => Поставити: {0}, донор: радіо або телевізор зі звуком
Fit {0} from a small generator or rattling pump => Поставити: {0}, донор: малий генератор або насос, що торохтить
Saves {0} of {1} steps => Менше кроків на {0} із {1}
Fit {0} x{1}. Saves {2} of {3} steps => Поставити: {0}, є {1}. Менше кроків на {2} із {3}
Fit {0}. Saves {1} of {2} steps => Поставити: {0}. Менше кроків на {1} із {2}
Mend it on the bench to sell for ${0}. Needs {1} => Полагодити на верстаку, щоб продати за ${0}. Потрібно: {1}
Hold to mend the {0} => Тримай: лагодити {0:a}
The collector wants this one => Цю річ хоче збирач
Sell {0}, ${1}. It fills {2} places of the van => Продати {0:a}, ${1}. У фургоні займе місць: {2}
Sell {0}, ${1}. Then the van has no room for the strongbox today => Продати {0:a}, ${1}. Тоді для залізної скрині сьогодні не буде місця
Sell it: ${0}. The van takes {1} more today => Продати: ${0}. Фургон сьогодні візьме ще {1}
Sell it: ${0} => Продати: ${0}
{0}, cracked. Mended, ${1} => {0} з тріщиною. Справно, ${1}
{0}, cracked. Open, ${1} => {0} з тріщиною. Відчинено, ${1}
{0}. Mended, ${1} => {0}. Справно, ${1}
{0}. Open, ${1} => {0}. Відчинено, ${1}
{0}, cracked. {1}% done, now ${2}, mended ${3} => {0} з тріщиною. Готово {1}%, зараз ${2}, після ремонту ${3}
{0}. {1}% done, now ${2}, mended ${3} => {0}. Готово {1}%, зараз ${2}, після ремонту ${3}
{0}, cracked. {1}% done, now ${2}, open ${3} => {0} з тріщиною. Готово {1}%, зараз ${2}, відчинена ${3}
{0}. {1}% done, now ${2}, open ${3} => {0}. Готово {1}%, зараз ${2}, відчинена ${3}
{0}, cracked. As found ${1}, mended ${2} => {0} з тріщиною. Зараз ${1}, після ремонту ${2}
{0}. As found ${1}, mended ${2} => {0}. Зараз ${1}, після ремонту ${2}
{0}, cracked. As found ${1}, open ${2} => {0} з тріщиною. Зараз ${1}, відчинена ${2}
{0}. As found ${1}, open ${2} => {0}. Зараз ${1}, відчинена ${2}
{0}, cracked => {0} з тріщиною
Take it => Забрати
Take it back => Забрати назад
Hold to drill it open. Takes {0} => Тримай: просвердлити. Треба {0}
Hold to drill it open => Тримай: просвердлити
Hold to mend it. Takes {0} => Тримай: полагодити. Треба {0}
Hold to mend it => Тримай: полагодити
Bolt it to the bench => Прикрути до верстака
Get up => Встати
Lie down until dawn => Лягти до світанку
Lie down until dusk => Лягти до сутінків
Not while it is still out there => Не зараз: він іще там
Not while somebody is outside the fence => Не зараз: хтось за парканом
Listen. The mast is running, and nobody switched it on => Слухати. Щогла працює, хоч ніхто її не вмикав
Listen. The mast is running => Слухати. Щогла працює
Wire up {0}. The mast runs for good then => Під'єднати {0:a}. Тоді щогла працюватиме завжди
The winding is burned out. A copper coil lasts until tomorrow, a mended electric piece for good => Обмотка згоріла. Мідної котушки вистачить до завтра, справної електричної речі назавжди
Search the backpack. You know this strap => Обшукати рюкзак. Ти знаєш цей ремінь
Break open the lender's crate => Зламати ящик кредитора
The crate is empty => Ящик порожній
Search the backpack => Обшукати рюкзак
Nothing left in the backpack => У рюкзаку порожньо
{0} belongs on your workbench => {0}: місце на твоєму верстаку
It belongs on your workbench => Його місце на твоєму верстаку
Lift {0}: ${1} => Підняти {0:a}: ${1}
Lift {0} => Підняти {0:a}
Take {0} => Взяти {0:a}
Only good for parts => Годиться лише на деталі
Mended, ${0} => Справно, ${0}
Open, ${0} => Відчинено, ${0}
As found ${0}, mended ${1} => Зараз ${0}, після ремонту ${1}
As found ${0}, opened ${1} => Зараз ${0}, відчинена ${1}
Let go of the cart => Відпустити візок
Mushrooms are better off in your pocket => Грибам краще в кишені
Put {0} on the cart ({1} of {2}) => Покласти на візок {0:a} ({1} з {2})
It takes {0} boards => Займе {0} {0:місце/місця/місць}
Fragile => Крихке
Empty your hand to pull it => Звільни руку, щоб тягти
No room on the cart. {0} of {1} boards are taken => На візку немає місця. Зайнято {0} з {1}
Somebody is pulling the cart. Walk behind it and push => Хтось тягне візок. Іди позаду й штовхай
Pull the cart => Тягти візок
Pull the cart ({0} of {1}) => Тягти візок ({0} з {1})
R takes {0} off => R: зняти {0:a}
Hold: lean on the door => Тримай: підперти двері
Keep holding => Тримай далі
Hold: surge. It throws the wolf off, once a night, for {0} fuel => Тримай: розряд. Відкидає вовка, раз на ніч, за {0} пального
{0}: takes {1}, you have {2} => {0}: треба {1}, у тебе {2}
Hold: mend the fuel line, {0} => Тримай: полагодити шланг, {0}
Hold: set the bench right, {0} => Тримай: відновити верстак, {0}
Hold: mend the door, {0} => Тримай: полагодити двері, {0}
Hold: mend the gate, {0} => Тримай: полагодити браму, {0}
Mend the door => Полагодити двері
Mend the gate => Полагодити браму
Everything into the wire => Усе в дріт
Splice the fuel line => Зростити шланг
Hang the door => Навісити двері
Sell storm lamp for ${0} => Продати гасову лампу за ${0}
Keep it for parts or sell it later => Лишити на деталі або продати згодом
Leave the forest. You owe nothing more => Покинути ліс. Ти більше нічого не винен
Nothing is due before the next visit. ${0} of the debt left => До наступного візиту платити не треба. Лишилося ${0} боргу
The cash box is empty. Sell what you find at the workbench => Каса порожня. Продавай знахідки на верстаку
Pay in ${0}. The collector is waiting for ${1} => Внести ${0}. Збирач чекає на ${1}
Pay in ${0}. ${1} still due by day {2} => Внести ${0}. Ще ${1} до дня {2}
Buy his only fuel can: ${0}. For what fits a pocket he pays half => Купити його єдину каністру: ${0}. За дрібне платить половину
Trader. He pays half for what fits a pocket => Торговець. Платить половину за те, що влазить у кишеню
Sell everything but the gold for ${0} => Продати все, крім золота, за ${0}
Sell everything for ${0} => Продати все за ${0}
Close => Зачинити
Open. Whistle with Q first: a friend whistles back => Відчинити. Спершу свисни (Q): друг свисне у відповідь
Open => Відчинити
Empty => Порожньо
Open the crate => Відкрити ящик
The bell is still swinging => Дзвін іще гойдається
Ring the bell. The wolf will come to it => Бити у дзвін. Вовк прийде на звук
Ring the bell => Бити у дзвін
Look through the binoculars => Подивитися в бінокль
The tank is full: {0}% => Бак повний: {0}%
Pour the can. The tank takes {0} of {1} => Залити каністру. У бак увійде {0} з {1}
Pour in the fuel can. Tank at {0}% => Залити каністру. У баку {0}%
Stop the generator. Tank at {0}% => Заглушити генератор. У баку {0}%
The tank is empty. You need a fuel can => Бак порожній. Потрібна каністра
Start the generator. Tank at {0}%, tonight needs {1} => Запустити генератор. У баку {0}%, на ніч треба {1}
Start the generator. Tank at {0}% => Запустити генератор. У баку {0}%
Radio: order supplies => Радіо: замовити припаси
Look at the map => Подивитися на мапу
Read what is cut into the wood => Прочитати вирізане на дереві
Read the note again => Перечитати записку
Read the note => Прочитати записку
Stove. A brew takes {0} mushrooms, you have {1} => Піч. На відвар треба {0} {0:гриб/гриби/грибів}, у тебе {1}
Make a brew. It stops the bleeding => Зварити відвар. Він спинить кров
Make a brew. Gives back a heart => Зварити відвар. Поверне серце
Stove. A brew closes wounds => Піч. Відвар гоїть рани
The collector. You owe him nothing today => Збирач. Сьогодні ти йому нічого не винен
Pay ${0}. He is waiting for ${1} => Заплатити ${0}. Він чекає на ${1}
He is waiting for ${0}. The cash box is empty => Він чекає на ${0}. Каса порожня
Free the log => Звільнити колоду
The saw is running. ${0} every twenty seconds => Пилорама працює. ${0} кожні двадцять секунд
Saw. It pays after dark only => Пилорама. Платять лише вночі
Everything is sawn for tonight => На сьогодні все розпиляно
Fill it up and start it. ${0} for a minute, and the whole forest will hear => Заправити й запустити. ${0} за хвилину, і почує весь ліс
Saw. It needs a fuel can => Пилорама. Потрібна каністра
The fire is burning => Вогнище горить
The wood is soaked through => Дрова геть мокрі
No more brushwood today => На сьогодні хмизу більше немає
Light the fire. It can be seen from far away => Запалити вогнище. Його видно здалеку
The pot takes {0} mushrooms, you have {1} => У казан треба {0} {0:гриб/гриби/грибів}, у тебе {1}
Put {0} mushrooms in the pot. Pays {1} => Покласти в казан {0} {0:гриб/гриби/грибів}. Плата: {1}
No rations left today => На сьогодні пайків немає
Eat. Gives back a heart and stops the bleeding => Поїсти. Поверне серце й спинить кров
Rations. For the wounded only => Пайки. Лише для поранених
Take the axe => Взяти сокиру
The container is empty => Контейнер порожній
Break the seal. Something scratches inside => Зламати пломбу. Усередині щось шкребеться
Sealed. Something scratches inside => Опломбовано. Усередині щось шкребеться
Break the seal. The tools won't survive it => Зламати пломбу. Інструменти цього не переживуть
Break the seal. The axe won't survive it => Зламати пломбу. Сокира цього не переживе
Sealed. You need tools or an axe => Опломбовано. Потрібні інструменти або сокира
Quiet. Somebody is listening => Тихо. Хтось слухає
Listen in for 20 seconds. You will know where the wolf is => Слухати 20 секунд. Дізнаєшся, де вовк
The mast is working => Щогла працює
Replace the winding => Замінити обмотку
The winding is burned out. It needs a copper coil => Обмотка згоріла. Потрібна мідна котушка
The engine is warming up. Stay close => Двигун прогрівається. Будь поруч
Use {0} on the truck => Поставити на вантажівку {0:a}
Truck. It still needs: {0} => Вантажівка. Ще потрібно: {0}
something electric and heavy => щось електричне й важке
something electric and heavy, old tools, fuel can => електроприлад, старі інструменти, каністра
something electric and heavy, old tools => щось електричне й важке, старі інструменти
something electric and heavy, fuel can => щось електричне й важке, каністра
The truck runs. The road is watched until the night of day {0} => Вантажівка на ходу. За дорогою стежать до ночі дня {0}
The truck runs. By day they would see you. Leave after dark => Вантажівка на ходу. Удень тебе побачать. Їдь, коли стемніє
Start it and go. Everyone has to be close => Завести й поїхати. Усі мають бути поруч
Climb the tower => Вилізти на вежу
Climb down => Злізти
Put out the lamp => Погасити лампу
Light the lamp. It can be seen from everywhere => Засвітити лампу. Її видно звідусіль
Hold to clear the road. Half of it is done => Тримай: розчистити дорогу. Половину зроблено
Hold to clear the road. It is heard {0} m away, and two are faster => Тримай: розчистити дорогу. Чути за {0} м, удвох швидше
Clear the road => Розчистити дорогу
Loose and fragile: {0}. The radio sells a cargo strap => Незакріплене й крихке: {0}. Стяжку продають по радіо
Loose and fragile: {0} => Незакріплене й крихке: {0}
Take the strap off {0} => Зняти стяжку: {0}
Strap down {0} => Закріпити {0:a}
Move the strap from {0} to {1} => Перекинути стяжку: {0} → {1}
Then it is heard {0} m away, not {1} => Тоді його чути за {0} м, а не за {1}
The wolf hears it {0} m away, the bell {1} m => Вовк чує візок за {0} м, дзвін за {1} м
The wolf hears it {0} m away => Вовк чує візок за {0} м
Take the bear trap. Mind your feet => Взяти капкан. Бережи ноги
Spring the bear trap => Розрядити капкан
Take the bear trap => Взяти капкан
A bear trap. It has snapped shut => Капкан. Він захлопнувся
A bear trap. The wolf bent it => Капкан. Вовк його погнув
Read the letter from the safe => Прочитати листа із сейфа
Dial {0} and open the safe => Набрати {0} і відчинити сейф
Stepan's safe. The code: {0} => Степанів сейф. Код: {0}
Searched. Nothing comes back here => Обшукано. Тут більше нічого не з'явиться
Hold to {0} => Тримай: {0}
The van takes {0} today => Фургон сьогодні бере {0}
The van has room for {0} more today => У фургоні сьогодні є місце ще на {0}
{0} needs {1} places => {0} займає місць: {1}
Nobody drives out here at night => Уночі сюди ніхто не їздить
The van is full. He comes again tomorrow => Фургон повний. Він приїде завтра
Bolt to the bench for {0} => Прикрутити до верстака за {0}
Workshop equipment => Обладнання майстерні
Repairs metal goods and opens strongboxes => Лагодить металеве й відчиняє залізні скрині
Repairs televisions, stoves and projectors => Лагодить телевізори, плити й проєктори
Repairs registers, clocks and busts => Лагодить касові апарати, годинники й погруддя
Already installed => Уже встановлено
Clear signal => Чистий сигнал
At the bench, recover its power module => На верстаку: вийняти блок живлення
Dismantle at the bench for {0} => Розібрати на верстаку: {0}
${0} each => ${0} за штуку
At the bench: sell or scrap for {0} each => На верстаку: продати або розібрати, {0} за штуку
Ruined => Зіпсовано
Only useful for parts => Годиться лише на деталі
Mended => Справно
Opened => Відчинено
Ready to sell for ${0} => Можна продати за ${0}
1 cart space => 1 місце на візку
1 cart space, fragile => 1 місце на візку, крихке
{0} cart spaces => {0} {0:місце/місця/місць} на візку
{0}% complete => готово {0}%
Locked => Замкнено
Broken => Зламано
Sell now ${0} => Зараз ${0}
Mended ${0} => Справне ${0}
Opened ${0} => Відчинена ${0}
{0} (installed) => {0} (є)
{0} (needed) => {0} (потрібно)
power => живлення
{0} + power => {0} + живлення
${0} to ${1} => з ${0} до ${1}
Yields {0} => На запчастини: {0}
{0} from a radio or a TV with sound or {1} => {0}, донор: радіо або телевізор зі звуком; або {1}
{0} from a small generator or rattling pump or {1} => {0}, донор: малий генератор або насос, що торохтить; або {1}
{0} from a {1} or {2} => {0}, донор: {1}; або {2}
{0} x{1#} or {2} => {0} x{1} або {2}
{0} from a {1} => {0}, донор: {1}
Power light dead => Індикатор живлення не горить
Sound but shattered glass => Звук є, скло розбите
Impeller rattles => Крильчатка торохтить
Shaft seized => Вал заклинило
Static. Antenna snapped => Шипіння. Антена зламана
Dismantle {0} for {1} ({2} stored) => Розібрати {0:a}: {1} (у запасі {2})
Lay {0} on the bench => Покласти на верстак {0:a}
Fix to sell for ${0}. Needs {1} => Полагодити й продати за ${0}. Треба: {1}
E takes it back => E: забрати назад
Fit {0} for {1}% progress => Поставити: {0}. Одразу {1}% роботи
He wants {0} by dawn of day {1} => Він хоче {0:a} до світанку дня {1}
He wants {0} by the last morning => Він хоче {0:a} до останнього ранку
${0} off the debt => ${0} з боргу
Promise it. The other slip is gone then, and a broken promise costs {0}% => Пообіцяти. Тоді другий папірець зникне, а порушена обіцянка коштує {0}%
Mended, and not for sale => Полагоджений і не на продаж
Takes three boards on the cart. The saw pays nobody after that => Займе три місця на візку. Пилорама більше нікому не заплатить
Takes three boards on the cart. No more rations in the Village => Займе три місця на візку. У Селі більше не буде пайків
Takes four boards on the cart, and it rings all the way => Займе чотири місця на візку й дзвонитиме всю дорогу
Takes three boards on the cart. Opened at the bench it would bring $600 => Займе три місця на візку. Відчинена на верстаку, вона дала б $600
Twenty seconds within 25 m of it, camera in hand. He lends you the camera => Двадцять секунд за 25 м від нього з фотоапаратом у руці. Фотоапарат він позичить
Eight seconds at its bed. It may wake up => Вісім секунд біля його лежанки. Він може прокинутися
It is in the safe. The bench would pay $300 for it => Він у сейфі. На верстаку за нього дали б $300
His men fetch it at dusk of day 6. No fence and no bench that night => Його люди заберуть генератор у сутінках дня 6. Тієї ночі ні паркана, ні верстака
Hold: pull out what it sleeps on. It may wake up => Тримай: витягти його підстилку. Він може прокинутися
He takes it when he comes. Until then the wolf wants it too => Він забере це, коли приїде. До того на це полює і вовк
Hold: work {0} loose. Takes {1} boards => Тримай: зняти {0:a}. Займе {1} {1:місце/місця/місць}
He wants {0}. The cart needs {1} free boards => Він хоче {0:a}. На візку треба {1} {1:вільне місце/вільні місця/вільних місць}
He wants {0}. Too heavy to carry: bring the cart => Він хоче {0:a}. Заважке для рук: привези візок
The blade is gone. This saw pays nobody any more => Полотна немає. Ця пилорама більше нікому не заплатить
The stove is gone, and the rations with it => Печі немає, і пайків разом із нею
Only the post is left => Лишився самий стовп
Pull it out, a little at a time => Тягни потроху
Work it loose => Розхитуй
search the tent => обшукати намет
wind up the bucket => витягти відро
Dig => Копати
look under the tarp => зазирнути під брезент
pry the crate open => зламати ящик
reach in => просунути руку
search the hide => обшукати засідку
search the table => обшукати стіл
look behind the logs => зазирнути за дрова
cut the cable loose => зрізати кабель
take the offering => взяти пожертву
shake the cans => струснути каністри
search the load => обшукати вантаж
search the bedding => обшукати постіль
open the cabinet => відчинити шафу
search the backpack => обшукати рюкзак
";
    }
}
