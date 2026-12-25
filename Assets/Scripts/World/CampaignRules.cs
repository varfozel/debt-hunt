using System;

namespace DebtHunt.World
{
    public enum NightRule { First, Light, Pair, Hearing, Loner, Siege }
    public enum WorldCondition { Calm, FullMoon, Fog, Downpour, ShortFuel, Pack, Greedy }
    public enum Perk { None, QuietBoots, RedFilter, SpareCanister, Herbalist, FirstAid, WolfFur }

    // Numbers and decisions of a campaign. No engine types: a console test runs this file as it is.
    public static class CampaignRules
    {
        public const int Nights=6, LastMorning=Nights+1;
        public const int ReviveCost=150, GoldCredit=600, SawPay=180;
        public const int MushroomsPerBrew=3;
        public const float CollectorWait=75, DoorHold=20;
        public const float TankSize=100, StartFuel=35, CanisterFuel=50, FuelPerSecond=.25f;

        static readonly int[] debts={2300,3100,3900,4400};
        public static int Debt(int players) => debts[Math.Clamp(players,1,4)-1];

        // The collector comes at the dawn after nights 2, 4 and 6.
        public static bool IsVisit(int day) => day==3 || day==5 || day==LastMorning;
        public static int NextVisit(int day) => day<3 ? 3 : day<5 ? 5 : LastMorning;

        // Paid in by that morning, all visits together.
        public static int Due(int debt,int day,WorldCondition world=WorldCondition.Calm)
        {
            if(day>5) return debt;
            int percent=day<=3 ? 10 : 40;
            if(world==WorldCondition.Greedy) percent+=day<=3 ? 10 : 20;
            return (int)Math.Round(debt*percent/1000.0,MidpointRounding.AwayFromZero)*10;
        }

        public struct Visit { public int taken,missing; public bool cleared,strike,lost; }

        // The first empty hand costs the generator for one night. The second one, or the last visit, ends the run.
        public static Visit Collect(int debt,int paid,int balance,int day,int strikes,WorldCondition world=WorldCondition.Calm)
        {
            int due=Math.Max(0,Due(debt,day,world)-paid);
            int taken=Math.Min(due,Math.Max(0,balance));
            bool late=due>taken;
            return new Visit
            {
                taken=taken, missing=due-taken, cleared=paid+taken>=debt,
                lost=late && (strikes>0 || day>=LastMorning),
                strike=late && strikes==0 && day<LastMorning
            };
        }

        public static NightRule Rule(int day) => (NightRule)Math.Clamp(day-1,0,Nights-1);
        public static int Wolves(int day,WorldCondition world) =>
            world==WorldCondition.Pack || Rule(day) is NightRule.Pair or NightRule.Siege ? 2 : 1;
        // From the third day on he sleeps in the lair where he can be seen and woken.
        public static bool SleepsInLair(int day) => day>=3;

        public struct Senses { public float sight,hearing,speed,roam; }
        public static Senses Wolf(NightRule rule,WorldCondition world)
        {
            var s=new Senses {sight=1,hearing=1,speed=1,roam=0};
            switch(rule)
            {
                case NightRule.First: s.roam=150; break;
                case NightRule.Light: s.sight=2; break;
                case NightRule.Hearing: s.sight=0; s.hearing=2; break;
                case NightRule.Siege: s.sight=1.2f; s.hearing=1.2f; break;
            }
            switch(world)
            {
                case WorldCondition.FullMoon: s.speed=1.1f; s.sight*=1.25f; break;
                case WorldCondition.Fog: s.sight*=.6f; s.hearing*=1.25f; break;
                case WorldCondition.Downpour: s.hearing*=.6f; break;
            }
            return s;
        }

        // Things that appear in the forest at every dawn after the first.
        public static int Refill(int players) => 1+Math.Clamp(players,1,4);

        public static int RareChance(WorldPoiKind kind) => kind switch
        {
            WorldPoiKind.Danger => 35,
            WorldPoiKind.Radio => 60,
            WorldPoiKind.Storage => 15,
            WorldPoiKind.Sawmill => 15,
            WorldPoiKind.Settlement => 10,
            _ => 5
        };

        public static string Loot(WorldPoiKind kind,int roll,int pick)
        {
            bool rare=roll<RareChance(kind);
            return kind switch
            {
                WorldPoiKind.Sawmill => rare ? "Loot_MilitaryCase" : pick%2==0 ? "Loot_OldTools" : "Loot_ScrapMetal",
                WorldPoiKind.Radio => rare ? "Loot_GoldBar" : "Loot_CopperCoil",
                WorldPoiKind.Settlement => rare ? "Loot_MilitaryCase" : pick%3==0 ? "Loot_OldTools" : "Loot_ScrapMetal",
                WorldPoiKind.Storage => rare ? "Loot_MilitaryCase" : pick%2==0 ? "Loot_CopperCoil" : "Loot_OldTools",
                WorldPoiKind.Danger => rare ? "Loot_GoldBar" : "Loot_SwampArtifact",
                _ => rare ? "Loot_SwampArtifact" : pick%2==0 ? "Loot_OldTools" : "Loot_ScrapMetal"
            };
        }

        // What falls out of a case that was opened instead of sold.
        public static string CaseContents(int roll) => roll<28 ? "Medkit" : roll<56 ? "Flare" : roll<72 ? "HuntingWeapon" : null;

        public struct Ware { public string prefab,name,note; public int price; public bool team; }
        public static readonly Ware[] Shop=
        {
            new() {prefab="Canister",name="Каністра",note="Пів бака генератора або одна зміна пилорами",price=80},
            new() {prefab="Medkit",name="Аптечка",note="Повертає одне серце",price=60},
            new() {prefab="Flare",name="Фаєр",note="Осліплює вовка на кілька секунд",price=70},
            new() {prefab="HuntingWeapon",name="Електроспис",note="Ранить вовка. Осліпленого ранить учетверо сильніше",price=150},
            new() {prefab="Defibrillator",name="Дефібрилятор",note="Піднімає напарника біля його рюкзака",price=200,team=true}
        };

        public static readonly string[] Valuables=
            {"Loot_ScrapMetal","Loot_OldTools","Loot_CopperCoil","Loot_SwampArtifact","Loot_MilitaryCase"};

        // The radio mast announces it a day ahead. Gold and mushrooms never double.
        public static string DoublePrice(int stream,int day) =>
            Valuables[(int)(((uint)stream/7+(uint)day*2u)%(uint)Valuables.Length)];

        // The offset leaves the world of the first screen, 8651, without a condition.
        public static WorldCondition Condition(int stream) => (WorldCondition)((((uint)stream>>3)+6)%7);

        public static string Title(NightRule rule) => rule switch
        {
            NightRule.First => "Знайомство",
            NightRule.Light => "Світло",
            NightRule.Pair => "Двоє",
            NightRule.Hearing => "Слух",
            NightRule.Loner => "Одинак",
            _ => "Облога"
        };

        public static string Warning(NightRule rule) => rule switch
        {
            NightRule.First => "Вовк тримається лігва. Не шуміть біля нього.",
            NightRule.Light => "Сьогодні він бачить ліхтар удвічі далі.",
            NightRule.Pair => "Сьогодні їх двоє.",
            NightRule.Hearing => "Сьогодні він сліпий до світла, але чує вдвічі далі.",
            NightRule.Loner => "Сьогодні він іде за тим, хто найдалі від хатини.",
            _ => "Сьогодні вони прийдуть до хатини. Паркан тримає, поки є пальне."
        };

        public static string Title(WorldCondition world) => world switch
        {
            WorldCondition.FullMoon => "Повня",
            WorldCondition.Fog => "Туман",
            WorldCondition.Downpour => "Злива",
            WorldCondition.ShortFuel => "Мало пального",
            WorldCondition.Pack => "Зграя",
            WorldCondition.Greedy => "Жадібний колектор",
            _ => "Звичайний ліс"
        };

        public static string Note(WorldCondition world) => world switch
        {
            WorldCondition.FullMoon => "Уночі видно без ліхтаря, але вовк швидший і бачить далі.",
            WorldCondition.Fog => "Далі тридцяти метрів нічого не видно. Вовку теж, зате чує він краще.",
            WorldCondition.Downpour => "Дощ глушить кроки. Багаття не горять.",
            WorldCondition.ShortFuel => "Генератор порожній, каністра коштує вдвічі дорожче.",
            WorldCondition.Pack => "Два вовки з першої ночі.",
            WorldCondition.Greedy => "Перші дві виплати більші.",
            _ => "Без особливих умов."
        };

        public static string Title(Perk perk) => perk switch
        {
            Perk.QuietBoots => "Тихі чоботи",
            Perk.RedFilter => "Червоний фільтр",
            Perk.SpareCanister => "Запасна каністра",
            Perk.Herbalist => "Травник",
            Perk.FirstAid => "Своя аптечка",
            Perk.WolfFur => "Вовче хутро",
            _ => "Без переваги"
        };

        public static string Note(Perk perk) => perk switch
        {
            Perk.QuietBoots => "Кроки чути на третину ближче.",
            Perk.RedFilter => "Ліхтар тьмяніший, вовк бачить його вдвічі ближче.",
            Perk.SpareCanister => "Починаєш із каністрою.",
            Perk.Herbalist => "Відвар виходить із двох грибів.",
            Perk.FirstAid => "Починаєш з аптечкою.",
            Perk.WolfFur => "Вовк помічає тебе зблизька вдвічі пізніше.",
            _ => "Звичайний боржник."
        };

        public static string Source(Perk perk) => perk switch
        {
            Perk.QuietBoots => "Сплати борг і поїдь додому",
            Perk.RedFilter => "Прочитай шість записок",
            Perk.SpareCanister => "Втечи вантажівкою",
            Perk.Herbalist => "Вилікуй укус відваром",
            Perk.FirstAid => "Програй колектору",
            Perk.WolfFur => "Убий вовка",
            _ => ""
        };
    }

    // Same order as WorldPoi.Kind, which lives beside the engine code.
    public enum WorldPoiKind { Base, Sawmill, Radio, Settlement, Storage, Danger, Lookout, Camp, Shelter, Truck, Shed }
}
