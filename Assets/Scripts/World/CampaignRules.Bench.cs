using System;

namespace DebtHunt.World
{
    // The numbers of the workbench, and the tension of the work as it is felt in the hands.
    public static partial class CampaignRules
    {
        public const int StartParts=3,MachineParts=2,ScrapParts=2;
        // Below Slack the work crawls, above Taut it sings and the forest hears it, at Breaks it cracks.
        public const float Slack=40,Taut=75,Creaks=85,Breaks=100;
        // Seconds from nothing to a crack at an even pace, and from there back to nothing.
        public const float ClimbTime=3.8f,FallTime=1.6f,NumbTime=2;
        public const float SlowestClimb=.6f,FastestClimb=1.6f,Steadied=2/3f;
        public const float BenchQuiet=12,BenchLoud=45,BenchCrack=60;    // how far it is heard, meters

        // How fast the work goes on.
        public static float Pace(float tension) => tension<Slack ? .5f : tension<Taut ? 1 : 2;

        // Climbs while the hands push, falls while they rest. How fast it climbs changes every one to two seconds, so nobody can count it.
        public sealed class Strain
        {
            readonly Random dice;
            float left,climb=1;
            public float Level { get; private set; }
            public float Numb { get; private set; }     // seconds until the hands obey again
            public float Climb => climb;
            public Strain(int seed) => dice=new Random(seed);

            // True when it cracks.
            public bool Step(float dt,bool pushes,bool steadied)
            {
                if((left-=dt)<=0)
                {
                    left=1+(float)dice.NextDouble();
                    climb=SlowestClimb+(FastestClimb-SlowestClimb)*(float)dice.NextDouble();
                }
                if(Numb>0) { Numb=Math.Max(0,Numb-dt); Level=0; return false; }
                if(!pushes) { Level=Math.Max(0,Level-dt*Breaks/FallTime); return false; }
                Level+=dt*Breaks/ClimbTime*climb*(steadied ? Steadied : 1);
                if(Level<Breaks) return false;
                Level=0;
                Numb=NumbTime;
                return true;
            }
            // Whole again, or somebody else's work goes on in his hands.
            public void Set(float level) => Level=Math.Clamp(level,0,Breaks-15);
        }
    }
}
