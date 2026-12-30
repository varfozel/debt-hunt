using System;
using System.Collections.Generic;
using System.Linq;

namespace DebtHunt.World
{
    // Repairs as work of the hands: what has to be done to each piece, how exact one has to be, and what good or bad work is worth.
    // Everything that is tuned about repairs stands in this file.
    public static partial class CampaignRules
    {
        // One way to use the hands. What it looks like for a certain piece is the "kind" of a step.
        internal enum Chore : byte { Fit, Clear, Bolts, Wires, Solder, Weld, Tune, Free, Stitch, Bend, Wipe, Keys, Dial, Pull }

        internal sealed class Step
        {
            internal Chore chore;
            internal string kind="";
            internal int least=1,most=1;        // how many bolts, wires, fragments: the dice decide between these two
            internal float seconds=5;           // what a calm hand needs. The clock of the host accepts no less than Hasty of it
            internal float room=1;              // more: easier to hit
            internal bool spared;               // the matching spare makes this step needless
            internal bool loud;                 // cannot be done quietly
            internal string words="",how="";    // what is to be done, and how the hand does it
        }
        internal const float Hasty=.18f;
        internal const float Steadied=1.45f;    // a friend holds the piece: so much more room
        internal const float Careless=.16f;     // what one plain mistake costs of a step, 1 is all of it

        const string Circles="Hold the left button and pull round",Drag="Drag with the left button. The wheel turns it",Along="Hold the left button and follow the line";

        // --- good and bad work -------------------------------------------------------------------------------

        // from: so many of a hundred points. price: percent of the full price.
        internal readonly struct Grade
        {
            internal readonly string name; internal readonly int from,price;
            internal Grade(string name,int from,int price) { this.name=name; this.from=from; this.price=price; }
        }
        internal static readonly Grade[] Grades={new("Rough",0,80),new("Fair",40,90),new("Clean",62,100),new("Fine",80,110),new("Flawless",93,125)};
        internal const int BoxMost=100;         // what lies in a strongbox gets no better by the way it was opened

        // Faults are kept in the save in 0 to 63 while the work goes on.
        internal const int MostFaults=63;
        internal static Grade GradeOf(int faults)
        {
            double points=100*(1-Math.Clamp(faults,0,MostFaults)/(double)MostFaults);
            var best=Grades[0];
            foreach(var g in Grades) if(points>=g.from) best=g;
            return best;
        }
        // One step more, of so many. fault: 0 nothing went wrong, 1 everything.
        internal static int Faulty(int before,float fault,int steps) => fault>0 ?
            Math.Min(MostFaults,before+(int)Math.Ceiling(Math.Min(1,fault)*MostFaults/Math.Max(1,steps)-.001)) : before;

        // The six bits that once held the polish: 0 to 25 are percent above the full price, as before, and from 32 on they are percent below it.
        internal static int Quality(int price) => price>=100 ? Math.Min(25,price-100) : 32+Math.Min(31,100-price);
        internal static int Percent(string prefab,int quality)
        {
            int percent=quality>=32 ? 132-quality : 100+Math.Min(quality,25);
            return prefab==Strongbox ? Math.Min(BoxMost,percent) : percent;
        }
        internal static string GradeName(int quality)
        {
            int percent=quality>=32 ? 132-quality : 100+quality;
            string name=Grades[0].name;
            foreach(var g in Grades) if(percent>=g.price) name=g.name;
            return name;
        }

        // --- what has to be done -------------------------------------------------------------------------------

        static readonly Step
            rebolt=new() {chore=Chore.Bolts,kind="head",least=4,most=6,seconds=10,words="Tighten the bolts, the lit one first",how=Circles+". Stop at the click"};

        static readonly Dictionary<string,Step[]> recipes=new(StringComparer.Ordinal)
        {
            {"Loot_Generator",new Step[]
            {
                new() {chore=Chore.Fit,kind="gasket",seconds=3,words="Lay the gasket over the studs",how=Drag},
                rebolt,
                new() {chore=Chore.Pull,kind="cord",least=1,most=3,seconds=3,loud=true,words="Start it",how="Hold the grip and pull it down fast"}
            }},
            {"Loot_ToolChest",new Step[]
            {
                new() {chore=Chore.Weld,kind="weld",seconds=8,loud=true,words="Weld the torn corner",how=Along+", slowly"},
                new() {chore=Chore.Stitch,kind="strap",least=5,most=7,seconds=8,words="Sew the handle on",how="Press on the lit hole and draw the thread to the next"}
            }},
            {"Loot_Pump",new Step[]
            {
                new() {chore=Chore.Clear,kind="gravel",least=4,most=6,seconds=5,words="Pick the gravel out",how="Drag every stone out of the ring"},
                new() {chore=Chore.Bend,kind="blades",least=2,most=3,seconds=5,spared=true,words="Bend the crooked blades straight",how="Drag the tip back to its mark"},
                new() {chore=Chore.Fit,kind="impeller",seconds=3,words="Set the impeller on its shaft",how=Drag},
                new() {chore=Chore.Bolts,kind="cover",least=3,most=3,seconds=6,words="Bolt the cover on",how=Circles+". Stop at the click"}
            }},
            {"Loot_Pump/seized",new Step[]
            {
                new() {chore=Chore.Wipe,kind="rust",least=4,most=5,seconds=6,spared=true,words="Rub the rust off the shaft",how="Hold the left button and rub"},
                new() {chore=Chore.Free,kind="shaft",least=2,most=3,seconds=11,words="Oil it, then rock it free",how="A drop on every lit point. Then swing the lever to and fro, and don't force it"}
            }},
            {"Loot_Television",new Step[]
            {
                new() {chore=Chore.Clear,kind="module",seconds=2,words="Pull the dead module out",how="Drag it out of the housing"},
                new() {chore=Chore.Wires,kind="leads",least=4,most=4,seconds=7,spared=true,words="Wire the old module anew",how="Drag every lead to the post with its letter"},
                new() {chore=Chore.Solder,kind="joints",least=2,most=3,seconds=7,spared=true,words="Solder the joints",how=Along},
                new() {chore=Chore.Fit,kind="module",seconds=3,words="Push the module in",how=Drag},
                new() {chore=Chore.Tune,kind="hold",seconds=5,words="Stop the picture from rolling",how="Turn the knob. Let go when it is right"}
            }},
            {"Loot_Television/screen",new Step[]
            {
                new() {chore=Chore.Clear,kind="glass",least=4,most=5,seconds=5,words="Take the broken glass out",how="Drag every piece out of the frame"},
                new() {chore=Chore.Solder,kind="joints",least=2,most=2,seconds=6,spared=true,words="Mend the neck of an old tube",how=Along},
                new() {chore=Chore.Fit,kind="tube",seconds=3,words="Set the tube in its frame",how=Drag},
                new() {chore=Chore.Tune,kind="picture",seconds=8,words="Find the picture",how="Turn both knobs. Let go when it is right"}
            }},
            {"Loot_Stove",new Step[]
            {
                new() {chore=Chore.Wires,kind="stove",least=4,most=4,seconds=11,words="Pull the burnt wire, then wire it as on the card",how="Drag the ends with the left button"},
                new() {chore=Chore.Keys,kind="burners",least=4,most=4,seconds=5,words="Switch every burner on, as the card counts them",how="Click"}
            }},
            {"Loot_Projector",new Step[]
            {
                new() {chore=Chore.Fit,kind="lens",seconds=3,words="Set the lens in its ring",how=Drag},
                new() {chore=Chore.Tune,kind="projector",seconds=13,words="Bring the picture on the wall into its frame and sharp",how="Turn the three knobs. Let go when it is right"}
            }},
            {"Loot_Register",new Step[]
            {
                new() {chore=Chore.Wires,kind="springs",least=4,most=5,seconds=10,words="Hook every spring to its lever",how="Drag it to the hook with its letter"},
                new() {chore=Chore.Keys,kind="till",least=3,most=4,seconds=6,words="Ring up the sum on the slip",how="Click the keys"}
            }},
            {"Loot_Clock",new Step[]
            {
                new() {chore=Chore.Fit,kind="gears",least=3,most=3,seconds=10,words="Close the train with the right wheels",how="Drag a wheel to an empty axle. They have to touch"},
                new() {chore=Chore.Tune,kind="beat",seconds=8,words="Make tick and tock equal",how="Turn the nut until it swings evenly. Let go when it is right"}
            }},
            {"Loot_Bust",new Step[]
            {
                new() {chore=Chore.Fit,kind="shards",least=4,most=5,seconds=15,words="Put the broken face together",how=Drag},
                new() {chore=Chore.Wipe,kind="glue",least=4,most=5,seconds=5,words="Wipe the glue off",how="Hold the left button and rub"}
            }},
            {Strongbox,new Step[]
            {
                new() {chore=Chore.Pull,kind="drill",seconds=7,loud=true,words="Drill at the mark",how="Hold the lever and bring it down slowly. Smoke means too fast"},
                new() {chore=Chore.Dial,kind="dial",least=3,most=3,seconds=14,loud=true,words="Bring the notch of the lit wheel to the top",how="Turn the dial. At the top turn the other way"}
            }},
            {RadioGoods,new Step[]
            {
                new() {chore=Chore.Solder,kind="joints",least=2,most=2,seconds=5,words="Solder the antenna wire on",how=Along},
                new() {chore=Chore.Tune,kind="radio",seconds=6,words="Find a station in the noise",how="Turn the knob. Let go when it is right"}
            }}
        };
        // Nothing is mended here, and nothing is worth more for it: a machine sits on the bench, or it does not.
        static readonly Step[] bolting={new() {chore=Chore.Bolts,kind="machine",least=3,most=3,seconds=7,room=1.3f,words="Bolt it to the bench",how=Circles+". Stop at the click"}};

        // A spare that was fitted is remembered beside the fault, so that the steps it saves stay saved.
        const int FittedBit=1<<20;
        internal static bool HasSpare(int state) => state>0 && (state & FittedBit)!=0;
        internal static int WithSpare(int state) => state | FittedBit;

        // What a piece carries beside the work: its fault and the spare. It is gone when the piece is whole.
        internal static int Kept(int work,int before) => WorkState(work) | (before & ~65535);

        static readonly Dictionary<string,Step[]> shorter=new(StringComparer.Ordinal);
        internal static Step[] Recipe(string prefab,int state)
        {
            if(prefab==null) return Array.Empty<Step>();
            if(MachineFor(prefab)!=Craft.None) return bolting;
            // Pieces from old saves carry no fault. They have the first one.
            string key=prefab=="Loot_Pump" && Fault(state)==Spare.Oil ? "Loot_Pump/seized" : prefab=="Loot_Television" && Fault(state)==Spare.Screen ? "Loot_Television/screen" : prefab;
            if(!recipes.TryGetValue(key,out var all)) return Array.Empty<Step>();
            if(!HasSpare(state)) return all;
            return shorter.TryGetValue(key,out var some) ? some : shorter[key]=all.Where(s=>!s.spared).ToArray();
        }

        // How much is done, in percent, when so many of the steps are. The first percent says that the parts are in it.
        internal static int DoneAfter(int step,int steps) => step>=steps ? Whole : Math.Max(1,step*Whole/steps);
        internal static int StepAt(int done,int steps)
        {
            if(done>=Whole) return steps;
            int step=0;
            while(step+1<steps && done>=DoneAfter(step+1,steps)) step++;
            return step;
        }
        internal static float Seconds(string prefab,int state) { float all=0; foreach(var s in Recipe(prefab,state)) all+=s.seconds; return all; }
        // What a spare saves, in seconds of work: said where one decides.
        internal static float Saved(string prefab,int state) => Seconds(prefab,state)-Seconds(prefab,WithSpare(state));

        // The machine a thing needs at the bench. The radio is no heavy piece and still has to be soldered.
        internal static Craft BenchCraft(string prefab) => prefab==RadioGoods ? Craft.Electric : CraftOf(prefab);
    }
}
