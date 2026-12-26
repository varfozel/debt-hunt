using System;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The real money of a campaign: heavy pieces at the big sites, the poor ones near, the good ones far. Dealt once, nothing ever comes back.
    public sealed partial class CampaignState
    {
        internal const int BigSites=4;
        int[] ranks;            // by number of the place, 1 the nearest by road
        float[] roads;          // meters by road from the cabin
        List<Vector3>[] ways;   // the road itself, from the cabin on

        internal int Rank(int site)
        {
            if(ranks==null) Survey();
            return site>=0 && site<ranks.Length ? ranks[site] : 0;
        }
        internal float Road(int site)
        {
            if(ranks==null) Survey();
            return site>=0 && site<roads.Length ? roads[site] : 0;
        }
        // The big site of this rank.
        internal int SiteOfRank(int rank)
        {
            for(int i=1;i<=BigSites;i++) if(Rank(i)==rank) return i;
            return 0;
        }

        const int RoadKnots=7;
        // Shortest ways over the net of roads. Seven knots, so the plain way of doing it is good enough.
        internal static float[] ByRoad(WorldGrid.Route[] routes,out int[] back)
        {
            const int knots=RoadKnots;
            var far=new float[knots];
            back=new int[knots]; // the road that led there, 1 more than its number, below zero: walked from its end
            for(int i=1;i<knots;i++) far[i]=float.PositiveInfinity;
            var length=new float[routes.Length];
            for(int r=0;r<routes.Length;r++)
                for(int i=1;i<routes[r].points.Length;i++) length[r]+=Vector3.Distance(routes[r].points[i-1],routes[r].points[i]);
            for(int round=0;round<knots;round++)
                for(int r=0;r<routes.Length;r++)
                {
                    int a=(int)routes[r].from,b=(int)routes[r].to;
                    if(far[a]+length[r]<far[b]) { far[b]=far[a]+length[r]; back[b]=r+1; }
                    if(far[b]+length[r]<far[a]) { far[a]=far[b]+length[r]; back[a]=-r-1; }
                }
            return far;
        }

        void Survey()
        {
            const int knots=RoadKnots;
            var routes=Grid.routes;
            var far=ByRoad(routes,out var back);
            roads=new float[Grid.locations.Length];
            ways=new List<Vector3>[Grid.locations.Length];
            var home=Home.transform.position;
            for(int i=0;i<roads.Length;i++)
            {
                ways[i]=new();
                if(i>=knots-1 || float.IsInfinity(far[i]))
                {
                    // Places beside a road have no knot of their own. As far as the wheel turns is near enough for them.
                    roads[i]=Vector3.Distance(home,Grid.locations[i].transform.position)*1.2f;
                    continue;
                }
                roads[i]=far[i];
                for(int at=i,n=0;at!=0 && n<knots;n++)
                {
                    var road=routes[Mathf.Abs(back[at])-1];
                    bool forward=back[at]>0;
                    // From the far end to the near one, the whole list is turned round at the end.
                    for(int k=0;k<road.points.Length;k++) ways[i].Add(road.points[forward ? road.points.Length-1-k : k]);
                    at=(int)(forward ? road.from : road.to);
                }
                ways[i].Reverse();
            }
            var order=new List<int>();
            for(int i=1;i<=BigSites && i<roads.Length;i++) order.Add(i);
            order.Sort((a,b)=>roads[a]!=roads[b] ? roads[a].CompareTo(roads[b]) : a.CompareTo(b));
            var sorted=new int[Grid.locations.Length];
            for(int i=0;i<order.Count;i++) sorted[order[i]]=i+1;
            ranks=sorted;
        }

        // --- what is still there ---------------------------------------------------------------------------

        int[] left,worths;
        float counted=-1;
        internal int PiecesLeft(int site) { Count(); return site>=0 && site<left.Length ? left[site] : 0; }
        internal int ValueLeft(int site) { Count(); return site>=0 && site<worths.Length ? worths[site] : 0; }

        // Every machine has all the things of the world, so a guest counts for himself. What lies there counts, whoever put it down.
        void Count()
        {
            if(left!=null && Time.unscaledTime<counted+.5f && Time.unscaledTime>=counted) return;
            counted=Time.unscaledTime;
            left??=new int[Grid.locations.Length];
            worths??=new int[Grid.locations.Length];
            Array.Clear(left,0,left.Length);
            Array.Clear(worths,0,worths.Length);
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || !CampaignRules.Heavy(item.Prefab) || CampaignRules.Full(item.Prefab)==0) continue;
                int site=SiteAt(item.transform.position);
                if(site<1) continue;
                left[site]++;
                CampaignRules.Unpack(item.mended,out _,out _,out int cracks);
                worths[site]+=cracks>1 ? 0 : cracks==1 ? CampaignRules.Full(item.Prefab)*7/10 : CampaignRules.Full(item.Prefab);
            }
        }

        // The big site or the den whose ground this is, 0: none.
        internal int SiteAt(Vector3 p)
        {
            for(int i=1;i<=BigSites+1 && i<Grid.locations.Length;i++)
            {
                var way=p-Grid.locations[i].transform.position;
                float reach=Grid.locations[i].radius+25;
                if(way.x*way.x+way.z*way.z<reach*reach) return i;
            }
            return 0;
        }

        // --- the wolf's share ------------------------------------------------------------------------------

        internal bool Fenced(Vector3 p)
        {
            p-=Home.transform.position;
            float ring=scenery.Ring-.3f;
            return p.x*p.x+p.z*p.z<ring*ring;
        }

        static string Written(string prefab,int mended) => mended==0 ? prefab : prefab+"|"+mended;

        // The best heavy piece inside the fence: on the cart, on the floor or on the bench. What somebody carries is not among them,
        // and no machine either, because nobody would pay for one.
        static Vector3 OnTop(WorldDevice table) => table.transform.position+Vector3.up*.95f;
        // Up on its boards, not under it.
        Vector3 CartLoad => scenery.Cart.position+scenery.Cart.forward*.5f+Vector3.up*.75f;
        internal bool Best(out string word,out Vector3 at,out bool indoors,bool onBench=true)
        {
            word=null;
            at=default;
            indoors=false;
            int best=0;
            bool Better(string prefab,int mended)
            {
                if(!CampaignRules.Heavy(prefab)) return false;
                // Of two that sell for the same the finer one.
                int worth=CampaignRules.Worth(prefab,mended)*1000+CampaignRules.Full(prefab);
                if(worth<1000 || worth<=best) return false;
                best=worth;
                return true;
            }
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && Fenced(item.transform.position) && !Beyond(item.transform.position) && Better(item.Prefab,item.mended))
                {
                    word=Written(item.Prefab,item.mended);
                    at=item.transform.position;
                }
            if(CartHome && !Beyond(CartLoad))
                foreach(string load in cargo)
                    if(Better(Loaded(load,out int mended),mended))
                    {
                        word=load;
                        at=CartLoad;
                    }
            string bench=Word("bench");
            if(onBench && bench.Length>0 && devices.TryGetValue(Home.Socket("sale"),out var table) && !Beyond(OnTop(table)) && Better(Loaded(bench,out int done),done))
            {
                word=bench;
                at=OnTop(table);
            }
            SpecialBest(ref best,ref word,ref at);
            if(word==null) return false;
            indoors=Indoors(at);
            return true;
        }

        // Out of the world, the wolf has it. False: it is not there any more.
        internal bool Remove(string word,Vector3 at)
        {
            if(!ownsCampaign || string.IsNullOrEmpty(word)) return false;
            string prefab=Loaded(word,out int mended);
            if(SpecialRemoved(prefab,at,out bool gone)) return gone;
            LootItem nearest=null;
            float limit=6*6;
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || item.mended!=mended || item.Prefab!=prefab) continue;
                float d=(item.transform.position-at).sqrMagnitude;
                if(d<limit) { limit=d; nearest=item; }
            }
            dirty=true;
            if(nearest) { nearest.OnSold(); return true; }
            var t=scenery.Cart;
            int load=t && (t.position-at).sqrMagnitude<6*6 ? cargo.LastIndexOf(word) : -1;
            if(load>=0)
            {
                cargo.RemoveAt(load);
                PublishCargo();
                return true;
            }
            if(Word("bench")!=word || !devices.TryGetValue(Home.Socket("sale"),out var table) || (table.transform.position-at).sqrMagnitude>6*6) return false;
            SetWord("bench","");
            return true;
        }

        // A thing out of its word, on free ground at this place or close by. Also for what the wolf brought to its bed.
        internal LootItem Put(string word,Vector3 at)
        {
            if(!ownsCampaign || string.IsNullOrEmpty(word)) return null;
            string prefab=Loaded(word,out int mended);
            if(SpecialPut(prefab,at)) return null;
            if(!prefabs.TryGetValue(prefab,out var model)) { Debug.LogWarning("Nothing to put down as "+prefab); return null; }
            // The floor of the cabin first, the ground below it only when there is nothing above.
            if(Physics.Raycast(at+Vector3.up*.4f,Vector3.down,out var under,3,~0,QueryTriggerInteraction.Ignore)) at=under.point;
            else if(Ground(at,out var floor)) at=floor;
            return Give(prefab,FreeBeside(at,model),1,mended);
        }
    }
}
