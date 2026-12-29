using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    public enum NightRule { First, Light, Pair, Hearing, Loner, Siege, Silence, Hunger, Wire, Voices }
    public enum WorldCondition { Calm, FullMoon, Fog, Downpour }
    public enum Perk { None, QuietBoots, RedFilter, SpareCanister, Herbalist, FirstAid, WolfFur }
    // Small places between the big ones. The order belongs to the saved games: add new ones at the end.
    public enum SpotKind { Tent, Well, Grave, Trailer, Freight, Hollow, Hide, Table, Woodpile, Pole, Shrine, Fuel, Cart, Rock, Cabinet, Pack }

    // Numbers and decisions of a campaign. No engine types, in the parts CampaignRules.*.cs neither: a console test runs them as they are.
    public static partial class CampaignRules
    {
        public const int Nights=6, LastMorning=Nights+1;
        // Counts the designs of the campaign. A saved game of another one cannot go on.
        public const int Edition=3;
        // Seconds. A day has room for one long way with the cart or two short ones, a night for one or two acts of the wolf, the last for three.
        static readonly float[] days={480,480,480,480,450,420},nights={150,210,210,240,240,300};
        public static float DayLength(int day) => days[Math.Clamp(day,1,Nights)-1];
        public static float NightLength(int day) => nights[Math.Clamp(day,1,Nights)-1];
        public static float NightLength(int day,Clause signed) => NightLength(day)+(signed.Has(Clause.LongNights) ? LongerNight : 0);
        // The clock of the first day waits for as long as everybody is inside the fence, but not for ever.
        public const float Grace=240;
        // Eighteen seconds at a run, and five standing still to have them again.
        public const float Stamina=100,StaminaDrain=5.5f,StaminaGain=20,StaminaPause=.5f,StaminaSpent=1.2f;
        public const int ReviveCost=150, SawPay=180;
        public const int MushroomsPerBrew=3;
        public const float MushroomsFrom=200;   // meters from the cabin
        public const int EscapeFrom=5;          // the first night in which nobody watches the road
        public const float CollectorWait=75, DoorHold=20, TowerHold=40;
        // Nobody falls asleep in the first half of a night: that one belongs to the wolf.
        public const float Midnight=.5f;
        // The last morning leaves time to sell first and then to pay.
        // Nothing is missing any more: he counts, and drives off.
        public const float CollectorCounts=10;
        public static float Wait(int day) => day>=LastMorning ? 120 : CollectorWait;
        // Hearts of the wolf in the last hunt, for every player.
        public const float LastHealth=240;
        public const float TankSize=100, StartFuel=50, CanisterFuel=75, FuelPerSecond=.2f;

        // The first debt is a small one. Whoever has won once is good for more, and there it stays: what makes it harder he signs himself.
        const int FirstDebt=2400,NextDebt=3200;
        // Not the factor of the goods: two share the walking best, four do not work twice as fast as two.
        static readonly double[] debtors={1,1.6,2,2.2};
        // How often the owner of the campaign had won before. Belongs to the campaign and is set when it starts.
        public static int Tier=1;
        public static int Debt(int players) => Debt(players,Tier);
        public static int Debt(int players,int tier)
        {
            return (int)Math.Round((tier<=0 ? FirstDebt : NextDebt)*debtors[Math.Clamp(players,1,4)-1]/10,MidpointRounding.AwayFromZero)*10;
        }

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
        public static int Due(int debt,int day,Clause signed=Clause.None)
        {
            if(day>5) return debt;
            bool greedy=signed.Has(Clause.Greedy);
            int percent=day<=3 ? greedy ? GreedyFirst : DueFirst : greedy ? GreedySecond : DueSecond;
            return (int)Math.Round(debt*percent/1000.0,MidpointRounding.AwayFromZero)*10;
        }

        // From the visit of day 5 on he takes the whole rest, not only what is due.
        public const int AllFrom=5;

        // Who pays in time is worth more to the buyer. `kept` counts the payments that were made in time.
        public static float Rate(int kept) => kept<=0 ? 1 : kept==1 ? 1.15f : 1.3f;
        public static int Paid(int worth,float rate) => (int)Math.Round(worth*(double)rate,MidpointRounding.AwayFromZero);

        public static float FuelAtStart(Clause signed) => signed.Has(Clause.ShortFuel) ? ShortTank : StartFuel;
        public static int CanPrice(int price,Clause signed) => signed.Has(Clause.ShortFuel) ? (int)Math.Round(price*(double)ShortCan/5,MidpointRounding.AwayFromZero)*5 : price;
        // The radio sends one can a day, two to a bigger crew.
        public static int CansADay(int players) => players>=3 ? 2 : 1;

        // Heavy pieces the buyer's van takes in one day, one player, two, three, four.
        static readonly int[] van={2,3,4,5},vanLater={3,4,6,7};
        public const int VanGrows=3; // from this day on he takes one more
        // How many of these places a piece fills. The strongbox is a choice: it, or a van full of other things.
        public static int VanPlaces(string prefab) => prefab==Strongbox ? 3 : 1;
        public static int VanHolds(int day,int players) => (day<VanGrows ? van : vanLater)[Math.Clamp(players,1,4)-1];

        // What the collector gives for goods at the door. He is no buyer: the van pays the whole price.
        public static int Pledged(int price) => price*4/5;

        // Which of these prices together come nearest to the sum from above. Empty: all of them are not enough.
        public static List<int> Cover(IReadOnlyList<int> prices,int sum)
        {
            var picked=new List<int>();
            int all=0;
            for(int i=0;i<prices.Count;i++) all+=prices[i];
            if(sum<=0 || all<sum) return picked;
            // By every total: the last thing that made it, 1 more than its number.
            var last=new int[prices.Count+1][];
            last[0]=new int[all+1];
            last[0][0]=-1;
            for(int i=0;i<prices.Count;i++)
            {
                last[i+1]=(int[])last[i].Clone();
                for(int total=all;total>=prices[i];total--)
                    if(last[i+1][total]==0 && last[i][total-prices[i]]!=0) last[i+1][total]=i+1;
            }
            int left=sum;
            while(last[prices.Count][left]==0) left++;
            for(int row=prices.Count;left>0;)
            {
                int i=last[row][left]-1;
                picked.Add(i);
                left-=prices[i];
                row=i;
            }
            return picked;
        }

        public struct Visit { public int taken,missing; public bool cleared,strike,lost; }

        // The first empty hand costs the generator for one night. The second one, or the last visit, ends the run.
        public static Visit Collect(int debt,int paid,int balance,int day,int strikes,Clause signed=Clause.None)
        {
            int due=Math.Max(0,Due(debt,day,signed)-paid);
            int taken=Math.Min(due,Math.Max(0,balance));
            bool late=due>taken,over=strikes>0 || day>=LastMorning || signed.Has(Clause.NoSecondChance);
            return new Visit
            {
                taken=taken, missing=due-taken, cleared=paid+taken>=debt,
                lost=late && over,
                strike=late && !over
            };
        }

        public static int Wolves(int day,Clause signed=Clause.None) =>
            signed.Has(Clause.Pack) || Rule(day) is NightRule.Pair or NightRule.Siege ? PackWolves : 1;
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
                case NightRule.Silence: s.speed=SilentPace; break;
            }
            switch(world)
            {
                case WorldCondition.FullMoon: s.speed*=1.1f; s.sight*=1.25f; break;
                case WorldCondition.Fog: s.sight*=.6f; s.hearing*=1.25f; break;
                case WorldCondition.Downpour: s.hearing*=.6f; break;
            }
            return s;
        }

        // What falls out of a case that was opened instead of sold.
        public static string CaseContents(int roll) => roll<35 ? "Medkit" : roll<70 ? "Flare" : roll<90 ? "HuntingWeapon" : null;

        public struct Ware { public string prefab,name,note; public int price; public bool team; }
        public static readonly Ware[] Shop=
        {
            new() {prefab="Canister",name="Fuel can",note="Three quarters of a tank for the generator",price=70},
            new() {prefab="Medkit",name="Medkit",note="Closes a wound and gives back a heart",price=100},
            new() {prefab="Flare",name="Flare",note="Blinds the wolf for a few seconds",price=70},
            new() {prefab="HuntingWeapon",name="Shock spear",note="Barely scratches the wolf. Once it is blind, every hit counts",price=150},
            new() {prefab="Defibrillator",name="Defibrillator",note="Brings a friend back at their backpack",price=200,team=true},
            new() {prefab="Trap",name="Bear trap",note="Lies on the ground and holds the wolf for a few seconds",price=60}
        };

        // Bought once, for the cabin and the cart. A machine comes with the next dawn: whoever does not want to look for it pays for the way.
        // own: every player buys it for himself, and only he has it.
        public struct Fitting { public string id,prefab,name,note; public int price; public bool own; }
        public const string BackpackId="own/backpack";
        public const string Tins="base/tins";
        public static readonly Fitting[] Fittings=
        {
            new() {id=Tins,name="Cans on a wire",note="They rattle when the wolf comes near the fence",price=50},
            new() {id="order/drill",prefab="Loot_DrillPress",name="Drill press",note="For metal: generators, pumps, tool chests",price=350},
            new() {id="order/solder",prefab="Loot_SolderSet",name="Soldering set",note="For televisions, stoves, projectors",price=350},
            new() {id="order/jewel",prefab="Loot_JewelCase",name="Jeweler's case",note="For clocks, busts, cash registers",price=350},
            new() {id=StrapId,name="Cargo strap",note="Holds one fragile thing on the cart",price=50},
            new() {id=AxleId,name="Quiet axle",note="The cart is heard 12\u00a0m away, not 20",price=60},
            new() {id=WheelsId,name="Strong wheels",note="Faster beside the road",price=90},
            new() {id=BackpackId,name="Hiking backpack",note="Four more slots, only for you",price=350,own=true}
        };
        // The trader has one can of his own, once.
        public const int TraderCan=60;

        // --- small places in the forest --------------------------------------------------------------

        // Nothing here is worth much: the money lies at the big sites. What the bench eats, what somebody left behind, what helps, what is fine.
        enum Sort { Stuff, Junk, Help, Fine }
        struct Hoard { public string always; public string[][] by; }
        static Hoard Of(string always,string stuff,string junk,string help,string fine) =>
            new Hoard {always=always,by=new[] {stuff.Split(' '),junk.Split(' '),help.Split(' '),fine.Split(' ')}};
        // Names of network items, "Loot_" left out where a name begins with a star. The cheap ones stand first.
        static readonly Hoard[] hoards=
        {
            /* Tent     */ Of(null,"*ScrapMetal *OldTools","*Boots *Kettle *Lamp","Flare Medkit","*Glasses *Camera"),
            /* Well     */ Of(null,"*ScrapMetal","*Kettle *Brandy","Flare","*Coins *Candlestick"),
            /* Grave    */ Of(null,"*OldTools","*Boots *Brandy","Flare","*Coins *Watch"),
            /* Trailer  */ Of(null,"*ScrapMetal *OldTools *CopperCoil","*Lamp *Radio","Flare Canister","*Samovar"),
            /* Freight  */ Of(null,"*ScrapMetal *OldTools *CopperCoil","*Kettle *Radio","Flare Canister","*Samovar *Camera"),
            /* Hollow   */ Of(null,"*ScrapMetal","*Brandy *Antlers","Flare","*Coins *Watch"),
            /* Hide     */ Of(null,"*OldTools","*Boots *Antlers","Flare Trap HuntingWeapon","*Glasses"),
            /* Table    */ Of(null,"*ScrapMetal","*Kettle *Brandy *Lamp","Medkit","*Candlestick *Samovar"),
            /* Woodpile */ Of(null,"*ScrapMetal *OldTools","*Boots *Antlers","Axe","*Coins *Watch"),
            /* Pole     */ Of("*CopperCoil","*ScrapMetal *OldTools","*Boots","Flare","*Glasses"),
            /* Shrine   */ Of(null,"*ScrapMetal","*Brandy *Lamp","Medkit","*Coins *Candlestick"),
            /* Fuel     */ Of("Canister","*ScrapMetal *OldTools","*Boots *Brandy","Flare","*Coins"),
            /* Cart     */ Of(null,"*ScrapMetal *OldTools","*Boots *Kettle *Antlers *Lamp","Flare Axe","*Samovar *Violin"),
            /* Rock     */ Of(null,"*OldTools","*Boots *Brandy *Radio","Medkit Flare","*Watch *Camera"),
            /* Cabinet  */ Of(null,"*OldTools","*Kettle *Lamp","Medkit","*Candlestick *Violin"),
            /* Pack     */ Of(null,"*OldTools *CopperCoil","*Boots *Radio","Medkit Flare","*Glasses *Camera")
        };
        public const float NearWoods=180;       // meters from the cabin. What lies nearer is poorer
        public const int SpotFinds=2;
        const int Double=30;                    // of a hundred places hold two things, the others one
        static readonly int[] nearShare={50,40,5,5},farShare={49,37,10,4};     // of a hundred things: stuff, junk, help, fine

        // What lies in all the small places of one forest. It is dealt from a deck and not thrown for every place anew, so no forest is rich
        // and none is bare. The same numbers give the same things.
        public static List<string>[] Hoards(int stream,IReadOnlyList<SpotKind> kinds,IReadOnlyList<float> meters)
        {
            var rng=new Random(stream);
            var all=new List<string>[kinds.Count];
            foreach(bool near in new[]{true,false})
            {
                var ring=new List<int>();
                for(int i=0;i<all.Length;i++) if(meters[i]<NearWoods==near) ring.Add(i);
                Shuffle(ring,rng);
                int twice=(int)Math.Round(ring.Count*Double/100.0),draws=ring.Count+twice;
                foreach(int i in ring) if(hoards[(int)kinds[i]].always!=null) draws--;
                var deck=new List<Sort>();
                var share=near ? nearShare : farShare;
                for(int s=0,sum=0;s<share.Length;s++)
                {
                    sum+=share[s];
                    while(deck.Count<(int)Math.Round(draws*sum/100.0)) deck.Add((Sort)s);
                }
                Shuffle(deck,rng);
                for(int n=0,card=0;n<ring.Count;n++)
                {
                    var hoard=hoards[(int)kinds[ring[n]]];
                    var list=all[ring[n]]=new List<string>();
                    if(hoard.always!=null) list.Add(Prefab(hoard.always));
                    while(list.Count<(n<twice ? 2 : 1))
                    {
                        var sort=deck[card++];
                        var from=hoard.by[(int)sort];
                        // The poor things are the common ones. Whoever goes far may hope for all of the fine ones alike.
                        int pick=rng.Next(from.Length);
                        if(near || sort is Sort.Stuff or Sort.Junk) pick=Math.Min(pick,rng.Next(from.Length));
                        list.Add(Prefab(from[pick]));
                    }
                }
            }
            return all;
        }
        static string Prefab(string name) => name[0]=='*' ? "Loot_"+name.Substring(1) : name;

        // Worth the walk: these make another sound when they fall out.
        public static bool Precious(string prefab) => prefab=="HuntingWeapon" || Raw(prefab)>=50;

        // What a find becomes in a build that has no model of it yet.
        public static string Stand(string prefab) => prefab is "Loot_Violin" or "Loot_Samovar" or "Loot_Candlestick" or "Loot_Camera" or "Loot_Watch" ?
            "Loot_CopperCoil" : prefab.StartsWith("Loot_",StringComparison.Ordinal) ? "Loot_ScrapMetal" : "Flare";

        // --- the night outside and the night at the workbench ------------------------------------------

        // Glowing relics, one more for every friend.
        public static int Relics(int day,int players) => ((day<3 ? 1 : 2)+Math.Clamp(players,1,4)-1)*(Ruled(day,NightRule.Hunger) ? HungerRelics : 1);
        // How far from the cabin they lie. The first night is short and forgiving.
        public static (float from,float to) RelicRing(int day) => day<=1 ? (60,145) : day==2 ? (75,220) : (90,320);

        // --- work the radio offers ----------------------------------------------------------------

        public enum Job { None, Sell, Read, Cook, Mast }
        // It pays in what the cabin needs: a fuel can, or parts.
        public struct Work { public Job job; public string prefab; public WorldPoiKind place; public int need,parts; public bool can; }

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
            if(day==1) return new Work {job=Job.Read,place=quiet[0],need=1,parts=2};
            var all=new[]
            {
                new Work {job=Job.Sell,prefab="Loot_ScrapMetal",need=3,can=true},
                new Work {job=Job.Sell,prefab="Loot_OldTools",need=2,can=true},
                new Work {job=Job.Cook,prefab="ForestMushroom",place=WorldPoiKind.Settlement,need=4,can=true},
                new Work {job=Job.Mast,prefab="Loot_CopperCoil",place=WorldPoiKind.Radio,need=1,can=true},
                new Work {job=Job.Read,place=quiet[1],need=1,parts=2}
            };
            Shuffle(all,rng);
            return all[day-2];
        }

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
        public const float TrapWolf=4.5f,TrapPlayer=3;
        public const int WildTraps=5,Traps=16;

        // Weather and moon, three forests of seven. The offset leaves the world of the first screen, 8651, without a condition.
        public static WorldCondition Condition(int stream) => (((uint)stream>>3)+6)%7 is var n and <=(uint)WorldCondition.Downpour ? (WorldCondition)n : WorldCondition.Calm;

        public static string Title(NightRule rule) => rule switch
        {
            NightRule.First => "Introductions",
            NightRule.Light => "Light",
            NightRule.Pair => "Two of them",
            NightRule.Hearing => "Hearing",
            NightRule.Loner => "On your heels",
            NightRule.Silence => "Silence",
            NightRule.Hunger => "Hunger",
            NightRule.Wire => "Dead wire",
            NightRule.Voices => "Voices",
            _ => "Siege"
        };

        public static string Warning(NightRule rule) => rule switch
        {
            NightRule.First => "Tonight it comes to the fence. Without fuel the wire is dead.",
            NightRule.Light => "Tonight it sees a flashlight from twice as far.",
            NightRule.Pair => "Tonight a second wolf is out there. It is quiet, and it comes for your goods, not for you.",
            NightRule.Hearing => "Tonight it hears twice as far. With the generator off and nobody moving, it listens and leaves.",
            NightRule.Loner => "Tonight it follows whoever is farthest from the cabin.",
            NightRule.Silence => "Tonight it makes no sound. Watch your lamp: it stutters when it is near.",
            NightRule.Hunger => "Tonight twice as many relics glow, and it smells you from farther away.",
            NightRule.Wire => "Tonight it goes for the fuel line every time.",
            NightRule.Voices => "Tonight it asks to be let in. Friends whistle first.",
            _ => "Tonight they come to the cabin. The fence holds as long as there is fuel."
        };

        // What everyone is told at dusk.
        public static string Dusk(int day) => $"Night {day}. {Title(Rule(day))}. {Warning(Rule(day))}"+(Second(day) is NightRule also ? $" {Title(also)}. {Warning(also)}" : "");

        public static string Title(WorldCondition world) => world switch
        {
            WorldCondition.FullMoon => "Full moon",
            WorldCondition.Fog => "Fog",
            WorldCondition.Downpour => "Downpour",
            _ => "Ordinary forest"
        };

        public static string Note(WorldCondition world) => world switch
        {
            WorldCondition.FullMoon => "You can see at night without a flashlight, but the wolf is faster and sees farther.",
            WorldCondition.Fog => "Nothing can be seen past thirty meters. The wolf sees no more than you, but it hears better.",
            WorldCondition.Downpour => "Rain muffles footsteps. Campfires will not light.",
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
