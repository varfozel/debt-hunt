using UnityEngine;

namespace DebtHunt.World
{
    // Somebody speaks to the player on this machine. There are no recorded voices, the HUD writes the words below the picture.
    internal static class CampaignTalk
    {
        internal static bool On { get; private set; }
        internal static string Who { get; private set; }="";
        internal static string Line { get; private set; }="";
        internal static int Index { get; private set; }
        internal static int Count { get; private set; }
        internal static float Since { get; private set; }    // Time.time when this line began

        // Long enough to be read aloud without haste.
        internal static float Lasts(string line) => Mathf.Clamp(1.5f+line.Length*.056f,2.6f,8.5f);

        internal static float Length(string[] lines)
        {
            float sum=0;
            foreach(var line in lines) sum+=Lasts(line);
            return sum;
        }

        // Which line belongs to this second, and how much of it is left.
        internal static int At(string[] lines,float time,out float left)
        {
            left=0;
            for(int i=0;i<lines.Length;i++)
            {
                float lasts=Lasts(lines[i]);
                if(time<lasts) { left=lasts-time; return i; }
                time-=lasts;
            }
            return -1;
        }

        internal static void Hear(string who,string[] lines,float time)
        {
            int i=time<0 ? -1 : At(lines,time,out _);
            if(i<0) { Quiet(); return; }
            if(On && Index==i && Line==lines[i]) return;
            On=true;
            Who=who;
            Line=lines[i];
            Index=i;
            Count=lines.Length;
            Since=Time.time;
        }

        internal static void Quiet()
        {
            On=false;
            Line="";
            Index=Count=0;
        }
    }
}
