using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    // What things are worth, what they weigh and what they need at the bench. The prices of the prefabs count no more: this table does.
    public static partial class CampaignRules
    {
        internal enum Craft : byte { None, Metal, Electric, Fine }

        internal readonly struct Good
        {
            public readonly int raw,full,parts,need,boards;
            public readonly bool heavy;
            public readonly Craft craft,machine;
            public Good(int raw,int full,int parts,int need=0,int boards=1,bool heavy=false,Craft craft=Craft.None,Craft machine=Craft.None)
            {
                this.raw=raw; this.full=full; this.parts=parts; this.need=need; this.boards=boards;
                this.heavy=heavy; this.craft=craft; this.machine=machine;
            }
        }
        static Good Pocket(int price,int parts) => new(price,price,parts);
        static Good Heap(Craft craft) => craft switch
        {
            Craft.Metal => new(20,130,2,1,1,true,craft),
            Craft.Electric => new(25,180,2,1,1,true,craft),
            _ => new(30,240,2,2,1,true,craft)
        };
        static readonly Dictionary<string,Good> goods=new(StringComparer.Ordinal)
        {
            {"Loot_Generator",Heap(Craft.Metal)}, {"Loot_ToolChest",Heap(Craft.Metal)}, {"Loot_Pump",Heap(Craft.Metal)},
            {"Loot_Television",Heap(Craft.Electric)}, {"Loot_Stove",Heap(Craft.Electric)}, {"Loot_Projector",Heap(Craft.Electric)},
            {"Loot_Register",Heap(Craft.Fine)}, {"Loot_Clock",Heap(Craft.Fine)}, {"Loot_Bust",Heap(Craft.Fine)},
            // It is not mended but opened, and what it is worth lies in it.
            {"Loot_Strongbox",new(60,600,2,1,3,true,Craft.Metal)},
            // What the collector asks for, see CampaignRules.Orders.cs. Only the cart knows these.
            {BladeWord,new(0,0,0,0,3,true)}, {StoveWord,new(0,0,0,0,3,true)}, {BellWord,new(0,0,0,0,4,true)},
            // Machines are bolted to the bench, nobody buys them.
            {"Loot_DrillPress",new(0,0,0,2,2,true,machine:Craft.Metal)},
            {"Loot_SolderSet",new(0,0,0,2,machine:Craft.Electric)}, {"Loot_JewelCase",new(0,0,0,2,machine:Craft.Fine)},
            {"Loot_ScrapMetal",Pocket(10,2)}, {"Loot_OldTools",Pocket(15,2)}, {"Loot_CopperCoil",Pocket(20,2)},
            {"Loot_Boots",Pocket(10,1)}, {"Loot_Kettle",Pocket(15,1)}, {"Loot_Brandy",Pocket(15,1)}, {"Loot_Antlers",Pocket(20,1)},
            {"Loot_Lamp",Pocket(25,1)}, {"Loot_Radio",Pocket(25,1)},
            {"Loot_Coins",Pocket(40,1)}, {"Loot_Glasses",Pocket(45,1)}, {"Loot_Candlestick",Pocket(50,1)}, {"Loot_Watch",Pocket(60,1)},
            {"Loot_Samovar",Pocket(60,1)}, {"Loot_Camera",Pocket(70,1)}, {"Loot_Violin",Pocket(80,1)},
            {"Loot_MilitaryCase",Pocket(90,0)}, {"Loot_GoldBar",Pocket(300,0)}, {"Loot_SwampArtifact",Pocket(70,0)},
            {"ForestMushroom",Pocket(5,0)}
        };
        static Good Of(string prefab) => prefab!=null && goods.TryGetValue(prefab,out var good) ? good : new(0,0,0);

        internal static Craft CraftOf(string prefab) => Of(prefab).craft;       // None: cannot be mended
        internal static Craft MachineFor(string prefab) => Of(prefab).machine;
        internal static bool Heavy(string prefab) => Of(prefab).heavy;          // fits no pocket
        internal static int Boards(string prefab) => Of(prefab).boards;
        internal static int Raw(string prefab) => Of(prefab).raw;
        internal static int Full(string prefab) => Of(prefab).full;
        // Taken apart. 0: cannot. For a heavy piece it is what the second crack leaves of it.
        internal static int PartsIn(string prefab) => Of(prefab).parts;
        // To mend it, or to bolt a machine to the bench.
        internal static int PartsFor(string prefab) => Of(prefab).need;
        internal static float WorkFor(string prefab)
        {
            var good=Of(prefab);
            return good.machine!=Craft.None ? 4 : prefab==Strongbox ? 40 : good.craft switch {Craft.Metal => 20, Craft.Electric => 30, Craft.Fine => 40, _ => 0};
        }

        // Low 16 bits describe work on a piece. A fault tag may be present above them.
        internal const int MostPolish=25,Whole=100;
        // The strongbox is opened, not mended: there is nothing to polish.
        internal static int PolishFor(string prefab) => prefab==Strongbox ? 0 : MostPolish;
        internal static int Pack(int done,int polish,int cracks) => done+polish*128+cracks*8192;
        internal static void Unpack(int mended,out int done,out int polish,out int cracks)
        {
            mended=WorkState(mended);
            done=mended%128;
            polish=mended/128%64;
            cracks=mended/8192;
        }

        // Without the buyer's rate.
        internal static int Worth(string prefab,int mended)
        {
            var good=Of(prefab);
            if(prefab==RadioGoods && WorkState(mended)==Whole) return RadioPrice;
            if(good.craft==Craft.None) return good.raw;
            Unpack(mended,out int done,out int polish,out int cracks);
            if(cracks>1) return 0;
            double worth=done<Whole ? good.raw : good.full*(1+Math.Min(polish,PolishFor(prefab))/100.0);
            return (int)Math.Round(cracks==1 ? worth*.7 : worth,MidpointRounding.AwayFromZero);
        }

        // --- where the money lies ------------------------------------------------------------------------

        // Names of one craft. What a build has no model for is left out where the pieces are dealt.
        internal static readonly string[] Metals={"Loot_Generator","Loot_ToolChest","Loot_Pump"},
            Electrics={"Loot_Television","Loot_Stove","Loot_Projector"},Fines={"Loot_Register","Loot_Clock","Loot_Bust"};
        internal static string[] Made(Craft craft) => craft switch
            {Craft.Metal => Metals, Craft.Electric => Electrics, Craft.Fine => Fines, _ => Array.Empty<string>()};

        // One player, two, three, four: how much there is, and how much is owed.
        internal static double Factor(int players) => Math.Clamp(players,1,4) switch {1 => 1, 2 => 1.5, 3 => 2, _ => 2.4};

        // Heavy pieces at the site of this rank by road, 1 the nearest. The piece beside the road to it is not among them.
        internal static int Pieces(int rank,Craft craft,int players)
        {
            int alone=(rank,craft) switch
            {
                (1,Craft.Metal) => 4,
                (2,Craft.Electric) => 4, (2,Craft.Metal) => 2,
                (3,Craft.Fine) => 3, (3,Craft.Electric) => 4,
                (4,Craft.Fine) => 6, (4,Craft.Electric) => 2,
                _ => 0
            };
            return (int)Math.Round(alone*Factor(players),MidpointRounding.AwayFromZero);
        }
        internal static string MachineAt(int rank) => rank switch
            {1 => "Loot_DrillPress", 2 => "Loot_SolderSet", 3 => "Loot_JewelCase", _ => null};
        internal static string AlsoAt(int rank) => rank is >0 and <4 ? "Canister" : rank==4 ? "Medkit" : null;
        internal const string Strongbox="Loot_Strongbox";
        internal const float RoadsideFrom=90,RoadsideTo=160;    // meters by road from the cabin

        // Crates and containers hold what the bench eats, and what somebody left behind.
        static readonly string[] stuff={"Loot_ScrapMetal","Loot_OldTools","Loot_CopperCoil"},
            junk={"Loot_Boots","Loot_Kettle","Loot_Brandy","Loot_Antlers","Loot_Lamp","Loot_Radio"};
        internal static string Crated(int roll,int pick) => roll<60 ? stuff[pick%stuff.Length] : junk[pick%junk.Length];

        // --- the cart ------------------------------------------------------------------------------------

        internal static int CartRoom(int players) => 4+2*Math.Clamp(players,1,4);
        // With a heavy thing in the arms. So slow that the cart is worth fetching.
        internal const float ArmsPace=2;
        internal const float OffRoad=2,Pushed=.8f;
        // Meters a second. An empty one can be trotted with.
        internal static float CartPace(int boards,bool road,bool pushed=false,bool wheels=false) => (road ? Math.Max(OffRoad,5-.25f*boards) : wheels ? WheelsOffRoad : OffRoad)+(pushed ? Pushed : 0);
    }
}
