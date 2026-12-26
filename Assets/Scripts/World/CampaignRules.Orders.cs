using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    // The slips: the collector wants a thing, too. What he may ask for, what it is worth to him, what it costs those who promise it.
    public static partial class CampaignRules
    {
        // The numbers are saved: add new ones at the end.
        internal enum Want : byte { None, Television, Register, Blade, Stove, Bell, Strongbox, Bust, Proof, Bedding, Gold, Generator }

        // Percent of the whole debt. What a kept promise strikes off stands with each thing below; a broken one puts this on top.
        internal const int SlipFine=5;
        internal const float CartNear=6;                        // meters from the cart to what is too heavy for anybody's arms
        internal const int SlipLure=200;                        // what the wolf thinks blade, stove and bell are worth: more than a mended television, less than a clock
        internal const float ProofRange=25,ProofTime=20,ProofAim=40;    // meters, seconds, degrees off the way he looks
        internal const float BeddingWakes=.1f;                  // for every two seconds of work beside it
        internal const float SlipBeat=2,BellEvery=8,BellReach=60;
        internal const string BladeWord="Slip_Blade",StoveWord="Slip_Stove",BellWord="Slip_Bell";

        internal struct Order
        {
            internal string word;       // its prefab, or its word on the cart
            internal bool mended,special;
            internal int off;           // percent of the whole debt: about what the thing is worth, and the trouble
            internal float work,noise;  // seconds to get it loose, meters it is heard meanwhile
            internal string wants,the,cost;
        }
        static readonly Order[] orders=
        {
            default,
            new() {word="Loot_Television",off=11,mended=true,wants="a television that works",the="the television",cost="Mended, and not for sale"},
            new() {word="Loot_Register",off=14,mended=true,wants="a cash register that works",the="the cash register",cost="Mended, and not for sale"},
            new() {word=BladeWord,off=13,special=true,work=12,noise=45,wants="the saw blade from the Sawmill",the="the saw blade",cost="Takes three boards on the cart. The saw pays nobody after that"},
            new() {word=StoveWord,off=11,special=true,work=8,noise=26,wants="the iron stove from the Village",the="the iron stove",cost="Takes three boards on the cart. No more rations in the Village"},
            new() {word=BellWord,off=15,special=true,work=12,noise=45,wants="the bell from the Village",the="the bell",cost="Takes four boards on the cart, and it rings all the way"},
            new() {word=Strongbox,off=20,wants="the strongbox from the den, unopened",the="the strongbox",cost="Takes three boards on the cart. Opened at the bench it would bring $600"},
            new() {word="Loot_Bust",off=14,mended=true,wants="a marble bust that works as a face",the="the marble bust",cost="Mended, and not for sale"},
            new() {off=13,wants="proof that it lives",the="the proof",cost="Twenty seconds within 25 m of it, camera in hand. He lends you the camera"},
            new() {off=17,work=8,noise=4,wants="what it sleeps on",the="what it sleeps on",cost="Eight seconds at its bed. It may wake up"},
            new() {word="Loot_GoldBar",off=15,wants="Stepan's gold bar",the="the gold bar",cost="It is in the safe. The bench would pay $300 for it"},
            new() {off=18,wants="your generator",the="the generator",cost="His men fetch it at dusk of day 6. No fence and no bench that night"}
        };
        internal static Order Slip(Want want) => orders[Math.Clamp((int)want,0,orders.Length-1)];
        internal static Want SpecialOf(string word) => word switch {BladeWord => Want.Blade, StoveWord => Want.Stove, BellWord => Want.Bell, _ => Want.None};

        static readonly Want[][] stages=
        {
            Array.Empty<Want>(),
            new[]{Want.Television,Want.Register,Want.Blade,Want.Stove},
            new[]{Want.Bell,Want.Strongbox,Want.Bust,Want.Proof},
            new[]{Want.Bedding,Want.Gold,Want.Generator}
        };
        internal static Want[] Wants(int stage) => stages[Math.Clamp(stage,0,3)];
        internal static int StageFor(int visit) => visit<=3 ? 1 : visit<=5 ? 2 : 3;

        // Two of them, one from the nearer half and one from the farther. `there` is sorted by the road and holds only what this forest still has.
        internal static (Want near,Want far) DealSlips(int stream,IReadOnlyList<Want> there)
        {
            if(there.Count==0) return default;
            if(there.Count==1) return (there[0],Want.None);
            var rng=new Random(stream);
            // Three of them: the middle one goes with either.
            int half=there.Count/2+(there.Count%2)*rng.Next(2);
            return (there[rng.Next(half)],there[half+rng.Next(there.Count-half)]);
        }

        internal static int Struck(int debt,Want want) => (int)Math.Round(debt*Slip(want).off/1000.0,MidpointRounding.AwayFromZero)*10;
        internal static int SlipPenalty(int debt) => (int)Math.Round(debt*SlipFine/1000.0,MidpointRounding.AwayFromZero)*10;
    }
}
