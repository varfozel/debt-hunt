using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    // What is worth telling at the end. Numbers belong to the saved games: add new ones at the end.
    public enum Tale { None, Died, LetIn, Taken, LetGo, LastLight, DarkRoad, Dry, Missed, Narrow, Scrapped, Sold, Surged, Raised, Safe, Wrecked, OneHeart, Quiet,
        Mended, FromItsBed, Kept, Broken, Line }

    public static partial class CampaignRules
    {
        public const int Told=3;           // lines on the card
        public const int Tight=30;         // dollars left after a payment that make it a close one

        // How heavy it weighs, 0 to 100. A thing adds what it is worth, a night how late it is.
        public static int Weight(Tale tale,int worth,int day)
        {
            int goods=Math.Clamp(worth/8,0,30);
            return tale switch
            {
                Tale.LetIn => 90, Tale.Raised => 78, Tale.Missed => 74, Tale.Died => 64+day*2, Tale.Broken => 60, Tale.LetGo => 52+goods, Tale.FromItsBed => 48+goods,
                Tale.Dry => 50+day*2, Tale.LastLight => 44+goods, Tale.DarkRoad => 42+goods, Tale.Kept => 58, Tale.Taken => 40+goods, Tale.Scrapped => 38+goods, Tale.Wrecked => 52,
                Tale.OneHeart => 46+day, Tale.Surged => 44+day, Tale.Safe => 48, Tale.Narrow => 45, Tale.Line => 30+day, Tale.Sold => 14+goods, Tale.Quiet => 20+day*2,
                Tale.Mended => 12, _ => 10
            };
        }

        // Two wordings each. `who` is a name or "You", `what` a thing, a place or a sum, `whom` a friend.
        public static string Tell(Tale tale,int wording,string who,string what,string whom)
        {
            string thing=Big(what);
            bool a=wording%2==0;
            return tale switch
            {
                Tale.Died => a ? $"{who} died {what}." : $"{who} never came back on foot. It ended {what}.",
                Tale.LetIn => a ? $"{who} opened the door. It was not {whom}." : $"{who} believed the voice at the door. It was not {whom}.",
                Tale.Taken => a ? $"It took {what}." : $"{thing} went into the forest between its teeth.",
                Tale.LetGo => a ? $"It had {what} in its jaws, and let go." : $"{thing} came back with teeth marks.",
                Tale.LastLight => a ? $"{thing} made it home on the last light." : $"The cart came in with {what}, and the dark right behind it.",
                Tale.DarkRoad => a ? $"{thing} came home through the dark." : $"Somebody pulled {what} home at night, and lived.",
                Tale.Dry => a ? "The tank ran dry in the middle of the night." : "Nobody had fuel.",
                Tale.Missed => a ? $"The collector wanted {what} more than there was." : $"{thing} short. The generator left on his truck.",
                Tale.Narrow => a ? $"The collector left {what} in the box." : $"The payment was made, with {what} to spare.",
                Tale.Scrapped => a ? $"{thing} cracked twice. That was the end of it." : $"{who} broke {what} for good.",
                Tale.Sold => a ? $"{thing} brought good money." : $"{who} sold {what}, and it was worth the way.",
                Tale.Surged => a ? "Everything went into the wire at once, and it ran." : "The surge threw it off.",
                Tale.Raised => a ? $"{who} would not leave {whom} lying there." : $"{who} brought {whom} back from the dead.",
                Tale.Safe => a ? $"{who} knew all four numbers of Stepan's safe." : $"{who} opened Stepan's safe.",
                Tale.Wrecked => a ? "It found nothing to take, and wrecked the bench." : "It took its temper out on the bench.",
                Tale.OneHeart => a ? $"{who} got away with one heart left." : $"One more bite, and {Small(who)} would not be reading this.",
                Tale.Quiet => a ? "It came, and it left with nothing." : "It came for the best of it, and got nothing.",
                Tale.Mended => a ? $"{thing} worked again, the first of many." : $"The bench gave back {what}.",
                Tale.FromItsBed => a ? $"{who} carried {what} away from its bed." : $"It slept, and {Small(who)} took {what} back.",
                Tale.Kept => a ? $"He was promised {what}, and he got it." : $"A promise was kept: {what}.",
                Tale.Broken => a ? $"He was promised {what}. He never saw it." : $"A promise was broken: {what}.",
                Tale.Line => a ? "It bit through the fuel line." : "The line was bitten, and the light went out.",
                _ => ""
            };
        }
        static string Big(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0])+s.Substring(1);
        static string Small(string who) => who=="You" ? "you" : who;

        // The heaviest ones, no kind twice, in the order in which they happened.
        public static List<int> Heaviest(IReadOnlyList<(Tale tale,int weight)> all)
        {
            var best=new List<int>();
            while(best.Count<Told)
            {
                int pick=-1;
                for(int i=0;i<all.Count;i++)
                {
                    if(best.Contains(i) || best.Exists(b=>all[b].tale==all[i].tale)) continue;
                    if(pick<0 || all[i].weight>all[pick].weight) pick=i;
                }
                if(pick<0) break;
                best.Add(pick);
            }
            best.Sort();
            return best;
        }
    }
}
