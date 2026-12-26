using System;

namespace DebtHunt.World
{
    // Lines the owner of a campaign may sign before it begins. Numbers and bits belong to the saved games: add new ones at the end.
    [Flags] public enum Clause { None=0, Pack=1, ShortFuel=2, Greedy=4, FuelOnly=8, NoForecast=16, LongNights=32, NoSecondChance=64, NoRangers=128 }

    // Harder terms by choice instead of a debt that grows by itself, and what they earn: trust. It opens other questions, never strength.
    public static partial class CampaignRules
    {
        public static readonly Clause[] Clauses={Clause.Pack,Clause.ShortFuel,Clause.Greedy,Clause.FuelOnly,Clause.NoForecast,Clause.LongNights,Clause.NoSecondChance,Clause.NoRangers};
        public const Clause AllClauses=(Clause)255;

        // --- the numbers of the clauses ---------------------------------------------------------------
        public const int PackWolves=2;                                  // every night, from the first one on
        public const float ShortTank=0,ShortCan=1.25f;                  // fuel at the start, and what a can costs
        public const int DueFirst=15,DueSecond=50,GreedyFirst=20,GreedySecond=60;   // percent of the debt, paid in by days 3 and 5
        public const float LongerNight=60;                              // seconds more for each night
        public const float LongerFuel=LongerNight*FuelPerSecond;        // what the engine drinks in them
        // FuelOnly: the radio sells cans and nothing else. NoSecondChance: the first missed payment ends it. NoRangers: no rescues at all.

        const int PackFuel=6;                                           // the touches of the second wolf
        public static int NightFuel(int day,Clause signed) => NightFuel(day)+(signed.Has(Clause.LongNights) ? (int)LongerFuel : 0)+
            (signed.Has(Clause.Pack) && Wolves(day)<PackWolves ? PackFuel : 0);
        internal static int RescuesFor(int people,bool first,Clause signed) => signed.Has(Clause.NoRangers) ? 0 : RescuesFor(people,first);

        // --- trust --------------------------------------------------------------------------------------
        public const int TrustSites=3,TrustNight=8,TrustName=15;        // two sites out of order, a second card for night 6, he greets you by name
        public static readonly int[] TrustSteps={TrustSites,TrustNight,TrustName};

        public static bool Has(this Clause all,Clause one) => (all&one)!=0;

        public static int Points(Clause all)
        {
            int sum=0;
            foreach(var one in Clauses) if(all.Has(one)) sum+=one switch { Clause.NoRangers => 3, Clause.Pack or Clause.LongNights or Clause.NoSecondChance => 2, _ => 1 };
            return sum;
        }

        public static string Title(Clause one) => one switch
        {
            Clause.Pack => "The pack",
            Clause.ShortFuel => "Short fuel",
            Clause.Greedy => "Greedy",
            Clause.FuelOnly => "Fuel only",
            Clause.NoForecast => "No forecast",
            Clause.LongNights => "Long nights",
            Clause.NoSecondChance => "No second chance",
            Clause.NoRangers => "No rangers",
            _ => ""
        };

        public static string Note(Clause one) => one switch
        {
            Clause.Pack => "Two wolves from the first night on.",
            Clause.ShortFuel => "The tank is empty, and a fuel can costs a quarter more.",
            Clause.Greedy => $"The first two payments are {GreedyFirst} and {GreedySecond}% of the debt instead of {DueFirst} and {DueSecond}.",
            Clause.FuelOnly => "The radio sells fuel cans and nothing else.",
            Clause.NoForecast => "Nobody tells you what kind of night it will be.",
            Clause.LongNights => "Every night lasts a minute longer.",
            Clause.NoSecondChance => "The first payment you miss is the last one.",
            Clause.NoRangers => "Nobody carries the dead home.",
            _ => ""
        };

        // "The pack, Greedy", for a slip of paper.
        public static string Names(Clause all)
        {
            string text="";
            foreach(var one in Clauses) if(all.Has(one)) text+=(text.Length>0 ? ", " : "")+Title(one);
            return text;
        }

        public static string NextTrust(int trust) =>
            trust<TrustSites ? $"At {TrustSites}, two places in the forest are out of order." :
            trust<TrustNight ? $"At {TrustNight}, night 6 gets a second rule." :
            trust<TrustName ? $"At {TrustName}, the collector knows your name." : "The collector knows your name.";
    }
}
