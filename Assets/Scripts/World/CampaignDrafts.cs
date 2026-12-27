using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace DebtHunt.World
{
    // Pictures that are painted point by point: the handwriting of the notes, the signs of the screen, the glass of the lamp. That takes
    // seconds and needs nothing of the engine, so other threads do it while the forest grows. Whoever wants one takes it, or paints it himself.
    static class CampaignDrafts
    {
        const int Painters=3;       // the forest wants the other threads
        static readonly Dictionary<string,Task<Color32[]>> drafts=new();
        static bool begun;

        internal static void Begin()
        {
            if(begun) return;
            begun=true;
            var work=new ConcurrentQueue<Task<Color32[]>>();
            void Ask(string name,Func<Color32[]> paint) => work.Enqueue(drafts[name]=new Task<Color32[]>(paint));
            for(int i=0;i<CampaignNotes.All.Length;i++) { int note=i; Ask("Note "+note,()=>CampaignNotes.Written(note)); }
            foreach(string name in HudArt.Names) Ask(name,()=>HudArt.Painted(name));
            Ask("Lens",PlayerFlashlight.Glass);
            for(int i=0;i<Painters;i++) Task.Run(()=> { while(work.TryDequeue(out var one)) one.RunSynchronously(); });
        }

        internal static bool Ready
        {
            get
            {
                foreach(var one in drafts.Values) if(!one.IsCompleted) return false;
                return true;
            }
        }

        internal static Color32[] Take(string name,Func<Color32[]> paint)
        {
            if(!drafts.Remove(name,out var one)) return paint();
            try { return one.Result; }
            catch(Exception e) { Debug.LogException(e); return paint(); }
        }
    }
}
