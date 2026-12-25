using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace DebtHunt.World
{
    // Local, opt-in traversal measurements. No spawning, gameplay writes or network messages.
    sealed class CampaignTraversal : IDisposable
    {
        const int Window=600;
        readonly WorldGrid grid;
        readonly HashSet<WorldChunk> visited=new();
        readonly HashSet<WorldPoi> sites=new();
        float[] frames,ordered;
        ProfilerRecorder draws,passes;
        WorldChunk previous;
        float next;
        int count,cursor,crossings;
        string display;
        GUIStyle style;

        public CampaignTraversal(WorldGrid world) => grid=world;

        public void Update(Vector3 position)
        {
            if(Input.GetKeyDown(KeyCode.F8))
            {
                if(frames!=null) { Dispose(); return; }
                frames=new float[Window];
                ordered=new float[Window];
                visited.Clear();
                sites.Clear();
                count=cursor=crossings=0;
                previous=null;
                next=Time.unscaledTime+.5f;
                display="Collecting data…";
                draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
                passes=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count");
                return;
            }
            if(frames==null) return;
            frames[cursor]=Time.unscaledDeltaTime*1000f;
            cursor=(cursor+1)%Window;
            count=Math.Min(count+1,Window);
            var tile=grid.At(position);
            if(tile && previous!=tile)
            {
                if(previous) crossings++;
                visited.Add(tile);
                previous=tile;
            }
            if(Time.unscaledTime<next) return;
            next=Time.unscaledTime+1;
            foreach(var poi in grid.locations)
                if((poi.transform.position-position).sqrMagnitude<=poi.radius*poi.radius) sites.Add(poi);
            display=Summary();
        }

        string Summary()
        {
            Array.Copy(frames,ordered,count);
            Array.Sort(ordered,0,count);
            float sum=0;
            for(int i=0;i<count;i++) sum+=ordered[i];
            float p50=ordered[Mathf.CeilToInt(count*.50f)-1],p95=ordered[Mathf.CeilToInt(count*.95f)-1];
            static string Counter(ProfilerRecorder counter) =>
                counter.Valid && counter.Count>0 ? counter.LastValue.ToString() : "—";
            long memory=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/(1024*1024);
            return $"F8    {grid.seed}    ·    {Screen.width} × {Screen.height}    ·    {count} frames\n"+
                $"{1000f*count/Mathf.Max(.01f,sum):F1} FPS    p50 {p50:F1} ms    p95 {p95:F1} ms\n"+
                $"Draw {Counter(draws)}    SetPass {Counter(passes)}    Unity {memory} MiB\n"+
                $"Sectors {visited.Count}/{grid.chunks.Length}    Crossings {crossings}    Places {sites.Count}/{grid.locations.Length}";
        }

        public void Draw()
        {
            if(frames==null) return;
            style??=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleLeft,fontSize=14,padding=new RectOffset(14,12,8,8)};
            GUI.Box(new Rect(Mathf.Max(4,Screen.width-415),105,398,100),display,style);
        }

        public void Dispose()
        {
            if(frames==null) return;
            if(count>0) Debug.Log("Campaign traversal\n"+Summary());
            if(draws.Valid) draws.Dispose();
            if(passes.Valid) passes.Dispose();
            ordered=frames=null;
        }
    }
}
