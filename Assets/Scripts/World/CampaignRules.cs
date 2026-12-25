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
        // The last morning leaves time to sell and to pay.
        public static float Wait(int day) => day>=LastMorning ? 120 : CollectorWait;
        // Hearts of the wolf in the last hunt, for every player.
        public const float LastHealth=240;
        public const float TankSize=100, StartFuel=35, CanisterFuel=50, FuelPerSecond=.25f;
        // A wolf at the wire makes the generator work harder, and every touch costs a gulp at once.
        public const float FuelPerWolf=.4f, FuelPerTouch=1.5f;

        static readonly int[] debts={2300,3100,3900,4400};
        public static int Debt(int players) => debts[Math.Clamp(players,1,4)-1];

        // Whoever joins later shares only the days that are left, and brings only that part of the bigger debt.
        public static int Joined(int before,int now,int day,bool night)
        {
            int left=Math.Clamp(Nights-day+(night ? 0 : 1),0,Nights);
            return (int)Math.Round((Debt(now)-Debt(before))*left/(Nights*10.0),MidpointRounding.AwayFromZero)*10;
        }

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
        // By day he sleeps in the lair, where he can be seen and woken.
        public static bool SleepsInLair(int day) => true;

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
        public static int Refill(int players)
        {
            int n=Math.Clamp(players,1,4);
            return n<3 ? 1+n : 2*n;
        }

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
        public static string CaseContents(int roll) =>
            roll<26 ? "Medkit" : roll<52 ? "Flare" : roll<74 ? "HuntingWeapon" : roll<90 ? "Loot_GoldBar" : null;

        public struct Ware { public string prefab,name,note; public int price; public bool team; }
        public static readonly Ware[] Shop=
        {
            new() {prefab="Canister",name="Fuel can",note="Half a tank for the generator, or one run of the sawmill",price=80},
            new() {prefab="Medkit",name="Medkit",note="Gives back one heart",price=60},
            new() {prefab="Flare",name="Flare",note="Blinds the wolf for a few seconds",price=70},
            new() {prefab="HuntingWeapon",name="Shock spear",note="Barely scratches the wolf. Once it is blind, every hit counts",price=150},
            new() {prefab="Defibrillator",name="Defibrillator",note="Brings a friend back at their backpack",price=100,team=true}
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
            NightRule.First => "Introductions",
            NightRule.Light => "Light",
            NightRule.Pair => "Two of them",
            NightRule.Hearing => "Hearing",
            NightRule.Loner => "The straggler",
            _ => "Siege"
        };

        public static string Warning(NightRule rule) => rule switch
        {
            NightRule.First => "The wolf keeps close to its den. Don't make noise near it.",
            NightRule.Light => "Tonight it sees a flashlight from twice as far.",
            NightRule.Pair => "Tonight a second wolf is out there.",
            NightRule.Hearing => "Tonight it is blind to light, but it hears twice as far.",
            NightRule.Loner => "Tonight it follows whoever is farthest from the cabin.",
            _ => "Tonight they come to the cabin. The fence holds as long as there is fuel."
        };

        // What everyone is told at dusk.
        public static string Dusk(int day) => $"Night {day}. {Title(Rule(day))}. {Warning(Rule(day))}";

        public static string Title(WorldCondition world) => world switch
        {
            WorldCondition.FullMoon => "Full moon",
            WorldCondition.Fog => "Fog",
            WorldCondition.Downpour => "Downpour",
            WorldCondition.ShortFuel => "Fuel shortage",
            WorldCondition.Pack => "The pack",
            WorldCondition.Greedy => "Greedy collector",
            _ => "Ordinary forest"
        };

        public static string Note(WorldCondition world) => world switch
        {
            WorldCondition.FullMoon => "You can see at night without a flashlight, but the wolf is faster and sees farther.",
            WorldCondition.Fog => "Nothing can be seen past thirty meters. The wolf sees no more than you, but it hears better.",
            WorldCondition.Downpour => "Rain muffles footsteps. Campfires will not light.",
            WorldCondition.ShortFuel => "The generator is empty, and a fuel can costs twice as much.",
            WorldCondition.Pack => "Two wolves from the first night on.",
            WorldCondition.Greedy => "The first two payments are bigger.",
            _ => "No special conditions."
        };

        public static string Title(Perk perk) => perk switch
        {
            Perk.QuietBoots => "Quiet boots",
            Perk.RedFilter => "Red filter",
            Perk.SpareCanister => "Spare can",
            Perk.Herbalist => "Herbalist",
            Perk.FirstAid => "Own medkit",
            Perk.WolfFur => "Wolf fur",
            _ => "No perk"
        };

        public static string Note(Perk perk) => perk switch
        {
            Perk.QuietBoots => "Your steps carry a third less far.",
            Perk.RedFilter => "Your flashlight is dimmer, and the wolf sees it from half as far.",
            Perk.SpareCanister => "You start with a fuel can.",
            Perk.Herbalist => "The brew takes only two mushrooms.",
            Perk.FirstAid => "You start with a medkit.",
            Perk.WolfFur => "Up close, the wolf notices you from half as far.",
            _ => "An ordinary debtor."
        };

        public static string Source(Perk perk) => perk switch
        {
            Perk.QuietBoots => "Pay the debt and go home",
            Perk.RedFilter => "Read six notes",
            Perk.SpareCanister => "Escape in the truck",
            Perk.Herbalist => "Cure a bite with the brew",
            Perk.FirstAid => "Lose to the collector",
            Perk.WolfFur => "Kill the wolf",
            _ => ""
        };
    }

    // Same order as WorldPoi.Kind, which lives beside the engine code.
    public enum WorldPoiKind { Base, Sawmill, Radio, Settlement, Storage, Danger, Lookout, Camp, Shelter, Truck, Shed }
}
