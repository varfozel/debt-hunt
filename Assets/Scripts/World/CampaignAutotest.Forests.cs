using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    // How far the work lies from the cabin, forest by forest, with the game's own roads and without growing a single tree.
    // -dhsweep 2000 looks at that many of the forests the menu can draw and writes near.txt: that is where CampaignRules.FirstWoods and
    // tests/near.txt come from. Without it: the marks, what the menu offers before and after the first win, and -dhenter N of each entered.
    internal sealed partial class CampaignAutotest
    {
        readonly Dictionary<int,float[]> forestWays=new();

        IEnumerable<Step> Forests()
        {
            Quick();
            int sweep=Argument("-dhsweep",0),enter=Argument("-dhenter",3);
            if(sweep>0) { yield return Do("many forests",7000,Sweep(sweep)); yield break; }
            yield return Do("the marks",3000,Marks());
            foreach(int won in new[]{0,1})
            {
                string who=won==0 ? "first" : "later";
                var drawn=new List<int>();
                yield return Do(who+" campaigns",1200,Offers(won,drawn));
                for(int i=0;i<enter && i<drawn.Count;i++)
                {
                    int code=drawn[i];
                    yield return Must($"{who} {code}: start",900,Enter(code));
                    yield return Do($"{who} {code}: its roads",60,SameWays(code));
                    yield return Do($"{who} {code}: leave",120,LeaveIfInside());
                }
            }
        }

        // Meters to the sites of rank 1 to 4. Null: there is no way to lay out this forest.
        float[] Ways(int code)
        {
            if(forestWays.TryGetValue(code,out var known)) return known;
            var go=new GameObject("Forest on paper");
            go.SetActive(false);
            float[] ways=null;
            try
            {
                var paper=go.AddComponent<WorldGrid>();
                WorldCampaign.Create(session.Grid.recipe,code).recipe.Apply(paper);
                _=new WorldLandscape(paper);
                ways=CampaignState.ByRoad(paper.routes,out _).Skip(1).Take(CampaignState.BigSites).OrderBy(m=>m).ToArray();
            }
            catch(InvalidOperationException e) { Note($"{code}: {e.Message}"); }
            Destroy(go);
            return forestWays[code]=ways;
        }

        static bool IsNear(float[] w) => w!=null && w[1]<=CampaignRules.FirstWay2 && w[2]<=CampaignRules.FirstWay3;
        static string Row(int code,float[] w) => code+" "+(w==null ? "none" : string.Join(" ",w.Select(m=>m.ToString("0.0",CultureInfo.InvariantCulture))));

        IEnumerator Sweep(int many)
        {
            yield return Wait(.5f);
            var codes=Enumerable.Range(0,many).Select(i=>CampaignRules.LowWood+(int)((long)i*(CampaignRules.HighWood-CampaignRules.LowWood)/many)).ToList();
            codes.Insert(0,session.Grid.seed);
            double from=Real;
            string all=Path.Combine(folder,"all.txt");
            foreach(int code in codes) { File.AppendAllText(all,Row(code,Ways(code))+"\n"); yield return null; }
            var good=codes.Where(c=>forestWays[c]!=null).ToArray();
            var near=good.Where(c=>IsNear(forestWays[c])).ToArray();
            File.WriteAllLines(Path.Combine(folder,"near.txt"),near.Select(c=>Row(c,forestWays[c])));
            for(int rank=0;rank<CampaignState.BigSites;rank++)
            {
                var row=good.Select(c=>forestWays[c][rank]).OrderBy(m=>m).ToArray();
                Note(FormattableString.Invariant($"rank {rank+1}: {row[0]:0} m, one of ten {row[row.Length/10]:0}, half {row[row.Length/2]:0}, nine of ten {row[row.Length*9/10]:0}, {row[^1]:0} m"));
            }
            Note($"the forest of the scene: {Row(codes[0],forestWays[codes[0]])}, near {IsNear(forestWays[codes[0]])}");
            Measure("forests looked at",codes.Count);
            Measure("no way to lay them out",codes.Count-good.Length);
            Measure("near ones",near.Length);
            Measure("one forest",(Real-from)/codes.Count*1000,"ms");
            Check("at least 40 near ones",near.Length>=40,near.Length);
        }

        IEnumerator Marks()
        {
            yield return Wait(.5f);
            var far=new List<string>();
            foreach(int code in CampaignRules.FirstWoods) { if(!IsNear(Ways(code))) far.Add(Row(code,Ways(code))); yield return null; }
            Check($"all {CampaignRules.FirstWoods.Length} marked forests are near",far.Count==0,string.Join("; ",far));
        }

        // The menu itself, as after every start of the game: what it offers, and what its dice give.
        IEnumerator Offers(int won,List<int> drawn)
        {
            int own=CampaignLobby.Last;
            Winner(won);
            string who=won==0 ? "first" : "later";
            var said=new List<string>();
            try
            {
                CampaignLobby.Last=0;
                for(int i=0;i<20;i++)
                {
                    var lobby=new CampaignLobby(session.Grid);
                    int offered=lobby.Offered,dice=lobby.Fresh();
                    int code=i%2==0 ? offered : dice;               // one takes what stands there, the next one presses the dice
                    Check($"{who} {i+1}: another one than last time",offered!=CampaignLobby.Last && dice!=CampaignLobby.Last && dice!=offered,$"last {CampaignLobby.Last}, offered {offered}, dice {dice}");
                    if(won==0) Check($"first {i+1}: both are near",IsNear(Ways(offered)) && IsNear(Ways(dice)),Row(offered,Ways(offered))+"; "+Row(dice,Ways(dice)));
                    said.Add($"{who} {i+1,2}: {Row(code,Ways(code))}");
                    drawn.Add(code);
                    CampaignLobby.Last=code;
                    yield return null;
                }
            }
            finally { CampaignLobby.Last=own; }
            Note("forest and meters by road to the sites of rank 1 to 4\n"+string.Join("\n",said));
            if(won>0) Check("after a win far ones turn up as well",drawn.Any(c=>!IsNear(Ways(c))));
        }

        IEnumerator SameWays(int code)
        {
            yield return Wait(.5f);
            var here=Enumerable.Range(1,CampaignState.BigSites).Select(rank=>State.Road(State.SiteOfRank(rank))).ToArray();
            var paper=Ways(code);
            Check($"{code}: the grown forest has the roads of the paper one",here.Zip(paper,(a,b)=>Mathf.Abs(a-b)).Max()<.5f,Row(code,here)+" and "+Row(code,paper));
        }
    }
}
