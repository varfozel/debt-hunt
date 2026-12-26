using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    // Which rule stands on which night, where the wolf sleeps on the first two days and what is out of order in this forest.
    // The first campaign of a player teaches, so its nights always come in the same order. All others are dealt out of the seed.
    public static partial class CampaignRules
    {
        public enum Deck { None, Taught, Alone, Friends }

        static readonly NightRule[] taught={NightRule.First,NightRule.Light,NightRule.Pair,NightRule.Hearing,NightRule.Loner,NightRule.Siege};
        static readonly NightRule[] openers={NightRule.First,NightRule.Light,NightRule.Hearing};
        static readonly NightRule[] cards={NightRule.Light,NightRule.Pair,NightRule.Hearing,NightRule.Silence,NightRule.Hunger,NightRule.Wire,NightRule.Voices,NightRule.Loner};
        static NightRule[] order=taught;
        static (NightRule one,NightRule other)[] names;
        // The second card of the last night, for whoever is trusted. Only cards that can stand beside two wolves.
        static readonly NightRule[] seconds={NightRule.Hunger,NightRule.Wire};
        static NightRule? second;
        public static NightRule? Second(int day) => day==Nights ? second : null;
        // One of the rules of that night, the first or the second one.
        public static bool Ruled(int day,NightRule by) => Rule(day)==by || Second(day)==by;

        public static bool Dealt => names!=null;
        public static NightRule Rule(int day) => order[Math.Clamp(day,1,Nights)-1];
        // What the radio names in the morning: one of the two is true, and nobody can tell which by where it stands.
        public static (NightRule one,NightRule other) Named(int day) => names==null ? (Rule(day),Rule(day)) : names[Math.Clamp(day,1,Nights)-1];

        // Set when a campaign is opened, on every machine from the same two numbers.
        public static void DealNights(Deck deck,int stream,bool more=false)
        {
            order=taught;
            second=null;
            names=null;
            if(deck<Deck.Alone) return;
            var rng=new Random(stream);
            var nights=new NightRule[Nights];
            nights[0]=openers[rng.Next(openers.Length)];
            nights[Nights-1]=NightRule.Siege;
            var pile=new List<NightRule>(cards);
            pile.Remove(nights[0]);
            if(deck==Deck.Alone) pile.Remove(NightRule.Loner);
            do Shuffle(pile,rng); while(pile[0]==NightRule.Pair);
            for(int i=1;i<Nights-1;i++) nights[i]=pile[i-1];
            var said=new (NightRule,NightRule)[Nights];
            for(int i=0;i<Nights;i++)
            {
                var truth=nights[i];
                said[i]=(truth,truth);
                if(i==Nights-1) continue;
                // Not one that has been already: that would give the truth away. Neither one that cannot stand here.
                var others=new List<NightRule>(i==0 ? openers : pile.ToArray());
                others.RemoveAll(r=>r==truth || i==1 && r==NightRule.Pair || i>0 && Array.IndexOf(nights,r,0,i)>=0);
                var lie=others[rng.Next(others.Count)];
                said[i]=rng.Next(2)==0 ? (truth,lie) : (lie,truth);
            }
            order=nights;
            names=said;
            if(more) second=seconds[rng.Next(seconds.Length)];
        }

        // Big sites 1 to 4 or the den, 0. Never the nearest one on the first day, and on the second day it has moved.
        public static int[] Beds(int stream,int nearest)
        {
            var rng=new Random(stream);
            var all=new List<int> {0,1,2,3,4};
            all.Remove(nearest);
            int first=all[rng.Next(all.Count)];
            if(nearest!=0) all.Add(nearest);
            all.Remove(first);
            return new[]{first,all[rng.Next(all.Count)]};
        }

        // One big site is out of order, and it is none where it sleeps in the first two days.
        public static int Strange(int stream,int[] beds)
        {
            var rng=new Random(stream);
            var all=new List<int> {1,2,3,4};
            foreach(int bed in beds) all.Remove(bed);
            return all[rng.Next(all.Count)];
        }

        // Another one for whoever is trusted. Where it slept first there would be too much at once.
        public static int Stranger(int stream,int[] beds,int strange)
        {
            var rng=new Random(stream);
            var all=new List<int> {1,2,3,4};
            all.Remove(strange);
            all.Remove(beds[0]);
            return all[rng.Next(all.Count)];
        }

        // When it knocks in a night of voices, in parts of that night. Two or three times.
        public static float[] Knocks(int stream)
        {
            var rng=new Random(stream);
            var all=new float[2+rng.Next(2)];
            float step=.86f/all.Length;
            for(int i=0;i<all.Length;i++) all[i]=.04f+step*(i+(float)rng.NextDouble()*.6f);
            return all;
        }

        // Seconds before the end of a shift at which a loose saw jams for the first, second and third time.
        public static float LooseJam(int stream,int n) => 48-17*n-new Random(unchecked(stream+n)).Next(9);

        // --- the numbers of the new cards ------------------------------------------------------------------

        public const float SilentPace=.9f,LampFear=18,LampFearSilent=27;   // the lamps begin to stutter so near to it, in meters
        public const int HungerRelics=2;
        public const float HungerScent=1.5f;
        public const int WireParts=1;               // so many more to splice the line
        public const float KnockAhead=85,KnockWaits=14;           // seconds in which a door that is opened lets it in
        public const float VoicesTalk=42;           // the radio lies again after so long

        // --- the numbers of the sites that are out of order ---------------------------------------------------

        public const int LooseJams=3,LoosePay=2;
        public const float MastHum=75,MastHumEvery=17,NestNoise=60,BellStays=48;
        public const int MastForGood=99;            // the day until which a mast runs that was mended with something electric
        public const int RustTraps=5;               // around an empty den, besides the three that always lie there

        public static string Forecast(int day,bool known)
        {
            if(!known && Dealt && day<Nights)
            {
                var (one,other)=Named(day);
                return $"Tonight: {Title(one)} or {Title(other)}. The mast knows which.";
            }
            return Second(day) is NightRule also ? $"Tonight: {Title(Rule(day))}, and {Title(also).ToLowerInvariant()}." : $"Tonight: {Title(Rule(day))}.";
        }

        // The night in a few words, for the card of the morning.
        public static string Brief(NightRule rule) => rule switch
        {
            NightRule.First => "It comes to the fence",
            NightRule.Light => "It sees a flashlight from twice as far",
            NightRule.Pair => "The second wolf is quiet. It comes for your goods",
            NightRule.Hearing => "It hears twice as far",
            NightRule.Loner => "It follows whoever is farthest out",
            NightRule.Silence => "It makes no sound. Watch your lamp",
            NightRule.Hunger => "It smells you from farther away",
            NightRule.Wire => "It goes for the fuel line every time",
            NightRule.Voices => "It asks to be let in. Friends whistle first",
            _ => "They come to the cabin"
        };

        // One line on the wall map. By number of the site.
        public static string StrangeLine(int site) => site switch
        {
            1 => "The saw is loose. It pays double.",
            2 => "The mast is running. Nobody switched it on.",
            3 => "The bell rings at night. Nobody lives there.",
            4 => "Two of the containers are not empty.",
            _ => ""
        };
    }
}
