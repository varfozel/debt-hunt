using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    public enum NightRule { First, Light, Pair, Hearing, Loner, Siege }
    public enum WorldCondition { Calm, FullMoon, Fog, Downpour, ShortFuel, Pack, Greedy }
    public enum Perk { None, QuietBoots, RedFilter, SpareCanister, Herbalist, FirstAid, WolfFur }
    // Small places between the big ones. The order belongs to the saved games: add new ones at the end.
    public enum SpotKind { Tent, Well, Grave, Trailer, Freight, Hollow, Hide, Table, Woodpile, Pole, Shrine, Fuel, Cart, Rock, Cabinet, Pack }

    // Numbers and decisions of a campaign. No engine types, in the parts CampaignRules.*.cs neither: a console test runs them as they are.
    public static partial class CampaignRules
    {
        public const int Nights=6, LastMorning=Nights+1;
        // Seconds. A day has room for three or four ways into the forest and back, a night for one or two.
        static readonly float[] days={420,390,360,330,300,270},nights={120,150,180,210,210,240};
        public static float DayLength(int day) => days[Math.Clamp(day,1,Nights)-1];
        public static float NightLength(int day) => nights[Math.Clamp(day,1,Nights)-1];
        // The clock of the first day waits until something has been sold, but not for ever.
        public const float Grace=240;
        // Eighteen seconds at a run, and five standing still to have them again.
        public const float Stamina=100,StaminaDrain=5.5f,StaminaGain=20,StaminaPause=.5f,StaminaSpent=1.2f;
        public const int ReviveCost=150, GoldCredit=600, SawPay=180;
        public const int MushroomsPerBrew=3;
        public const float CollectorWait=75, DoorHold=20, TowerHold=40;
        // Nobody falls asleep in the first half of a night: that one belongs to the wolf.
        public const float Midnight=.5f;
        // The last morning leaves time to sell first and then to pay.
        public static float Wait(int day) => day>=LastMorning ? 120 : CollectorWait;
        // Hearts of the wolf in the last hunt, for every player.
        public const float LastHealth=240;
        public const float TankSize=100, StartFuel=35, CanisterFuel=50, FuelPerSecond=.2f;
        // A wolf at the wire makes the generator work harder, and every touch costs a gulp at once.
        public const float FuelPerWolf=.4f, FuelPerTouch=1.5f;

        // The first debt is a small one. Whoever has won once is good for more: every win makes the next debt a quarter bigger, up to twice as big.
        static readonly int[] first={2600,4000,5200,6200},debts={4200,6200,8200,10000};
        public const int TopTier=5;
        // How often the owner of the campaign had won before. Belongs to the campaign and is set when it starts.
        public static int Tier=1;
        public static int Debt(int players) => Debt(players,Tier);
        public static int Debt(int players,int tier)
        {
            int i=Math.Clamp(players,1,4)-1;
            return tier<=0 ? first[i] : (int)Math.Round(debts[i]*(3+Math.Min(tier,TopTier))/200.0,MidpointRounding.AwayFromZero)*50;
        }
        public static int Raise(int tier) => 25*Math.Clamp(tier-1,0,TopTier-1); // in percent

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
            int percent=day<=3 ? 15 : 50;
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
            new() {prefab="Defibrillator",name="Defibrillator",note="Brings a friend back at their backpack",price=100,team=true},
            new() {prefab="Trap",name="Bear trap",note="Lies on the ground and holds the wolf for a few seconds",price=60}
        };

        // Bought once, for the cabin. Whoever invests has less for the collector.
        public struct Fitting { public string id,name,note; public int price; }
        public const string Braces="base/braces",Tins="base/tins",Flood="base/flood",Atlas="base/atlas";
        public static readonly Fitting[] Fittings=
        {
            new() {id=Braces,name="Door braces",note="The cabin door holds out twice as long",price=100},
            new() {id=Tins,name="Cans on a wire",note="They rattle when the wolf comes near the fence",price=50},
            new() {id=Flood,name="Yard light",note="The wolf keeps farther away. The generator burns a quarter more",price=140},
            new() {id=Atlas,name="Ranger's map",note="Every morning the map shows where things lie",price=120}
        };

        // --- small places in the forest --------------------------------------------------------------

        struct Hoard { public string always; public string[] common,rare; }
        static Hoard Of(string always,string common,string rare) =>
            new Hoard {always=always,common=common.Split(' '),rare=rare.Split(' ')};
        // Names of network items, "Loot_" left out where a name begins with a star.
        static readonly Hoard[] hoards=
        {
            /* Tent     */ Of(null,"*Boots *Lamp *Radio Flare Medkit *Brandy *Kettle","*Camera *Watch"),
            /* Well     */ Of(null,"*Coins *Kettle *Brandy *Coins","*Candlestick *GoldBar *Watch"),
            /* Grave    */ Of(null,"*Watch *Boots *Coins","*MilitaryCase *Candlestick *GoldBar"),
            /* Trailer  */ Of(null,"*ScrapMetal *OldTools *CopperCoil Canister *Lamp","*MilitaryCase *Samovar"),
            /* Freight  */ Of(null,"*OldTools *Radio *Kettle *ScrapMetal *Lamp","*Samovar *MilitaryCase"),
            /* Hollow   */ Of(null,"*Coins *Brandy *Antlers","*Watch *SwampArtifact"),
            /* Hide     */ Of(null,"*Antlers *Glasses Flare Trap","HuntingWeapon *Glasses"),
            /* Table    */ Of(null,"*Kettle *Brandy *Lamp","*Samovar *Camera"),
            /* Woodpile */ Of(null,"Axe *OldTools *Antlers *ScrapMetal","*Watch *Coins"),
            /* Pole     */ Of("*CopperCoil","*ScrapMetal *OldTools","*CopperCoil"),
            /* Shrine   */ Of(null,"*Coins *Candlestick","*GoldBar *Candlestick"),
            /* Fuel     */ Of("Canister","*ScrapMetal *OldTools","Canister"),
            /* Cart     */ Of(null,"*Boots *Kettle *Antlers *Lamp","*Violin *Samovar"),
            /* Rock     */ Of(null,"Medkit *Radio *Brandy *Boots","*Watch *Camera"),
            /* Cabinet  */ Of(null,"*Kettle *Candlestick *Lamp","*Violin *Samovar"),
            /* Pack     */ Of(null,"Medkit Flare *Glasses *Boots","*Camera *Watch")
        };
        public const int SpotFinds=3;

        // One to three things. `far` is 0 at the cabin and 1 at the other end of the map: whoever goes farther finds better things.
        public static List<string> Finds(SpotKind kind,Random rng,float far)
        {
            var h=hoards[(int)kind];
            var list=new List<string>();
            int roll=rng.Next(100),count=roll<25 ? 1 : roll<80 ? 2 : SpotFinds;
            if(h.always!=null) list.Add(h.always);
            while(list.Count<count)
            {
                bool rare=rng.NextDouble()<.07+.2*Math.Clamp(far,0f,1f);
                var from=rare ? h.rare : h.common;
                string one=from[rng.Next(from.Length)];
                // Never the same thing twice, unless there is nothing else to be had.
                if(list.Contains(one) && rng.Next(8)!=0) continue;
                list.Add(one);
            }
            for(int i=0;i<list.Count;i++) if(list[i][0]=='*') list[i]="Loot_"+list[i].Substring(1);
            return list;
        }

        // Worth the walk: these make another sound when they fall out.
        public static bool Precious(string prefab) => prefab is "Loot_GoldBar" or "Loot_MilitaryCase" or "Loot_SwampArtifact" or "Loot_Violin" or
            "Loot_Samovar" or "Loot_Candlestick" or "Loot_Camera" or "Loot_Watch" or "HuntingWeapon";

        // What a find becomes in a build that has no model of it yet.
        public static string Stand(string prefab) => prefab is "Loot_Violin" or "Loot_Samovar" or "Loot_Candlestick" or "Loot_Camera" or "Loot_Watch" ?
            "Loot_CopperCoil" : prefab.StartsWith("Loot_",StringComparison.Ordinal) ? "Loot_ScrapMetal" : "Flare";

        // --- the night outside and the night at the workbench ------------------------------------------

        // Glowing relics, one more for every friend.
        public static int Relics(int day,int players) => 2+Math.Clamp(players,1,4)+(day>=4 ? 1 : 0);
        // How far from the cabin they lie. The first night is short and forgiving.
        public static (float from,float to) RelicRing(int day) => day<=1 ? (60,150) : day==2 ? (75,220) : (90,320);
        // Every good blow at the workbench adds a fifth of the price.
        public const int Blows=3;
        public static int Mended(int value,int good) => value+value*Math.Clamp(good,0,Blows)/5;
        public static bool Mendable(string prefab) => prefab.StartsWith("Loot_",StringComparison.Ordinal) &&
            prefab is not ("Loot_GoldBar" or "Loot_MilitaryCase" or "Loot_SwampArtifact");

        // --- work the radio offers ---------------------------------------------------------------

        public enum Job { None, Sell, Haul, Read, Trade, Cook, Mast, Lamp, Fire, Saw, Watch, Case, Listen, Bell, Power }
        public struct Work { public Job job; public string prefab; public WorldPoiKind place; public int need,pay; }

        // The four quiet places. There is not much to carry away, but somebody wrote down a number.
        public static readonly WorldPoiKind[] Quiet={WorldPoiKind.Lookout,WorldPoiKind.Camp,WorldPoiKind.Shelter,WorldPoiKind.Shed};

        static void Shuffle<T>(IList<T> list,Random rng)
        {
            for(int i=list.Count-1;i>0;i--)
            {
                int j=rng.Next(i+1);
                (list[i],list[j])=(list[j],list[i]);
            }
        }

        // One stream for the whole campaign, so that nothing is offered twice.
        public static Work ByDay(int stream,int day,WorldPoiKind first=WorldPoiKind.Camp)
        {
            if(day<1 || day>Nights) return default;
            var rng=new Random(stream);
            var quiet=(WorldPoiKind[])Quiet.Clone();
            Shuffle(quiet,rng);
            // The first errand is a short way, and not to the tower, which may stand beside the den.
            int near=Array.IndexOf(quiet,first);
            (quiet[0],quiet[near])=(quiet[near],quiet[0]);
            if(day==1) return new Work {job=Job.Read,place=quiet[0],need=1,pay=110};
            var goods=new[]
            {
                new Work {job=Job.Sell,prefab="Loot_ScrapMetal",need=3,pay=90},
                new Work {job=Job.Sell,prefab="Loot_OldTools",need=3,pay=120},
                new Work {job=Job.Sell,prefab="Loot_CopperCoil",need=2,pay=120}
            };
            Shuffle(goods,rng);
            var all=new[]
            {
                goods[0], goods[1],
                new Work {job=Job.Haul,place=WorldPoiKind.Settlement,need=4,pay=170},
                new Work {job=Job.Trade,prefab="Loot_SwampArtifact",place=WorldPoiKind.Shelter,need=1,pay=250},
                new Work {job=Job.Cook,prefab="ForestMushroom",place=WorldPoiKind.Settlement,need=4,pay=130},
                new Work {job=Job.Mast,prefab="Loot_CopperCoil",place=WorldPoiKind.Radio,need=1,pay=240},
                new Work {job=Job.Read,place=quiet[1],need=1,pay=150}
            };
            Shuffle(all,rng);
            return all[day-2];
        }

        // From the second night on. In the siege everybody is at home, so the work is at home, too.
        public static Work ByNight(int stream,int day,WorldCondition world,bool bell=true)
        {
            if(day<2 || day>Nights) return default;
            if(Rule(day)==NightRule.Siege) return new Work {job=Job.Power,place=WorldPoiKind.Base,need=1,pay=250};
            var rng=new Random(stream^0x2f6e2b1);
            var hide=new[]{WorldPoiKind.Danger,WorldPoiKind.Storage,WorldPoiKind.Sawmill,WorldPoiKind.Settlement};
            var all=new List<Work>
            {
                new Work {job=Job.Lamp,place=WorldPoiKind.Lookout,need=1,pay=260},
                new Work {job=Job.Saw,place=WorldPoiKind.Sawmill,need=1,pay=150},
                new Work {job=Job.Watch,need=20,pay=240},
                new Work {job=Job.Case,prefab="Loot_MilitaryCase",place=hide[rng.Next(hide.Length)],need=1,pay=160},
                new Work {job=Job.Listen,place=WorldPoiKind.Radio,need=1,pay=260}
            };
            if(world!=WorldCondition.Downpour) all.Add(new Work {job=Job.Fire,place=WorldPoiKind.Camp,need=1,pay=170});
            if(bell) all.Add(new Work {job=Job.Bell,place=WorldPoiKind.Settlement,need=1,pay=180});
            Shuffle(all,rng);
            return all[day-2];
        }

        // --- the trader's swap ------------------------------------------------------------------------

        public struct Swap { public string want,give; public int count; }
        static readonly Swap[] swaps=
        {
            new() {want="Loot_ScrapMetal",give="Medkit",count=1},
            new() {want="Loot_OldTools",give="Flare",count=2},
            new() {want="Loot_CopperCoil",give="HuntingWeapon",count=1},
            new() {want="Loot_SwampArtifact",give="Canister",count=3},
            new() {want="Loot_MilitaryCase",give="Loot_GoldBar",count=1}
        };
        public static Swap SwapOf(int stream,int day) => swaps[(int)(((uint)stream/11+(uint)day*3u)%(uint)swaps.Length)];

        // Four digits, never the same one four times and never a year.
        public static int[] Code(int stream)
        {
            var rng=new Random(stream);
            var code=new int[4];
            do for(int i=0;i<4;i++) code[i]=rng.Next(10);
            while(code[0]==code[1] && code[1]==code[2] && code[2]==code[3] || code[0]==1 && code[1]==9);
            return code;
        }

        public const int SawPart=60,SawParts=3; // SawPay in all.
        public const float FloodFuel=1.25f,FloodReach=9;
        public const float TrapWolf=4.5f,TrapPlayer=3;
        public const int WildTraps=5,Traps=16;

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
