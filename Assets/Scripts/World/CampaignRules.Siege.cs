using System;

namespace DebtHunt.World
{
    // The numbers of the night: when the wolf comes, what it does to the fence, and what every answer costs.
    public static partial class CampaignRules
    {
        static readonly int[] acts={1,2,2,2,2,3},firstSign={40,25,20,20,20,15},nightFuel={52,89,95,101,101,102};
        static int Night(int day) => Math.Clamp(day,1,Nights)-1;
        public static int Acts(int day) => acts[Night(day)];
        public static float FirstSign(int day) => firstSign[Night(day)];
        public static float QuietAfter(int day) => day>=Nights ? 20 : 30;
        // Fuel for a whole night: the engine, every touch of the wire, one surge, and some work at the bench.
        public static int NightFuel(int day) => nightFuel[Night(day)];

        // Seconds of one act. The sign, then three touches of the wire, then the gate. ActLength: when nobody does anything.
        public const float TouchFirst=15,TouchEvery=13,TearAfter=11,TearAt=52,ActLength=84;
        public const int Touches=3;
        // The second wolf keeps quiet: no crows, and one touch late, then its gate gives way in the same moment.
        public const float QuietTouch=41;
        // Goods draw it: what the heavy things at home are worth as they stand at dusk.
        public const int PoorHome=250,RichHome=1200,ExtraVisits=3;
        public static int Acts(int day,int home) => home>RichHome ? Acts(day)+1 : home<PoorHome ? Math.Max(1,Acts(day)-1) : Acts(day);
        // An act that nobody answers brings it back soon.
        public const float Unanswered=12;
        // Nobody is at home: how often it goes after those outside. The cabin still gets its visit, at the latest this long before dawn.
        public const double Follows=.7;
        public const float LastCall=ActLength+10;
        public const float HuntsFor=70;

        public const float TouchFuel=4,BrushFuel=1.5f,SurgeFuel=10,WorkFuel=.2f;
        public const float LampHold=1.5f,LampReach=20,LampAim=15;    // seconds, meters, degrees off the middle of the light
        public const int LampTurns=2;                               // then another gate, and the next refusal ends the act
        public const float DoorLeaned=32;                           // DoorHold, when somebody leans on it the whole time
        // Loud work after the last act calls it once more.
        public const float LoudCalls=40;

        public struct Repair { public float seconds; public int parts; }
        public static readonly Repair MendGate=new() {seconds=6,parts=1},MendLine=new() {seconds=6,parts=1},
            MendDoor=new() {seconds=8,parts=1},MendBench=new() {seconds=20,parts=3},Surge=new() {seconds=3,parts=0};

        // Whoever sits still outside the wire: reported after so many seconds within so many meters, then again and again, every time closer.
        public const float SitsFor=45,SitsWithin=18,SitsAgain=10;
        public static (float from,float to) Wrong(int report)
        {
            float half=(float)Math.Pow(.5,Math.Max(0,report));
            return (20*half,40*half);
        }
    }
}
