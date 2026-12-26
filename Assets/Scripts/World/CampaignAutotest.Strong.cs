using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Job=DebtHunt.World.CampaignRules.Job;

namespace DebtHunt.World
{
    // The yardstick: somebody who knows the game and wants money. He runs whenever he has the breath, and of everything he could do now he does
    // what brings the most dollars for a second, the way home and the workbench included. He knows what a grave or a crate may hold, but not
    // what this one holds; he knows the big places from the map, the small ones from the question marks he has seen and from the goal line.
    internal sealed partial class CampaignAutotest
    {
        const int Casts=40;                                              // so many times he imagines what may lie there
        const float BenchTime=5.5f,SaleTime=2.5f,PickTime=1.5f,Doorway=1.5f;

        // Something he could do now.
        sealed class Prize
        {
            public string what="";
            public Vector3 at;
            public float seconds,cash,single;                            // work there; money that needs no pocket; what it brings alone for a second
            public string[][] finds;                                     // what may lie there, imagined so many times
            public Func<IEnumerator> go;
        }
        readonly List<Prize> prizes=new();
        readonly Dictionary<(int kind,int far),string[][]> chances=new();
        readonly Dictionary<string,float> nets=new();
        readonly Dictionary<int,float> pots=new();
        float perSecond=5;                                               // what a second of his time has been worth lately
        static readonly string[] nothing={};

        int BenchFrom => Mathf.Max(1,(int)(perSecond*BenchTime/(.2f*CampaignRules.Blows*self.hand)));

        // What a thing is worth in his pocket: its price, twice on its day, and what the workbench adds if it is worth the seconds.
        float Net(string prefab)
        {
            if(nets.TryGetValue(prefab,out float v)) return v;
            bool gold=prefab=="Loot_GoldBar";
            float one=gold ? State.StillOwed>0 ? CampaignRules.GoldCredit : Table(prefab) : Table(prefab)*(prefab==State.DoubleToday ? 2 : 1);
            foreach(bool night in new[]{false,true})
                if(State.Work(night) is var w && w.prefab==prefab && w.job is Job.Sell or Job.Trade or Job.Mast && !State.WorkDone(night) && !State.WorkFailed(night) && (!night || Day.IsNight)) one+=w.pay/(float)w.need;
            float gain=CampaignRules.Mendable(prefab) ? one*.2f*CampaignRules.Blows*self.hand-perSecond*BenchTime : 0;
            return nets[prefab]=one+Mathf.Max(0,gain);
        }
        int Table(string prefab) => State.TestPrefabs.TryGetValue(prefab,out var model) && model.CanBeSold ? model.Value : 0;
        float NetOf(LootItem item) => !item || Named(item,"ForestMushroom") ? 0 : item.mended>0 || atBench.ContainsKey(item) ? State.Worth(item) : Net(Plain(item));

        string[][] SpotChances(int i)
        {
            var spot=State.Spots[i];
            int far=Mathf.RoundToInt(Flat(spot.at,State.Home.transform.position)/50);
            if(chances.TryGetValue(((int)spot.kind,far),out var known)) return known;
            var all=new string[Casts][];
            for(int k=0;k<Casts;k++) all[k]=CampaignRules.Finds(spot.kind,new System.Random(k*7919+(int)spot.kind*31),(far*50-60)/440f).Select(Real_).ToArray();
            return chances[((int)spot.kind,far)]=all;
        }

        // One crate or one open place of a big site. The first time nearly all of them hold something, later hardly any.
        string[][] SiteChances(Kind kind,int n,bool old)
        {
            var rng=new System.Random((int)kind*97+n);
            var all=new string[Casts][];
            for(int k=0;k<Casts;k++)
                all[k]=Enumerable.Range(0,n).Where(_=>rng.NextDouble()<(old ? .07 : .97)).Select(_=>CampaignRules.Loot((WorldPoiKind)(int)kind,rng.Next(100),rng.Next(6))).ToArray();
            return all;
        }
        static string[][] Surely(string prefab) => Enumerable.Repeat(new[]{prefab},Casts).ToArray();

        // --- what there is to do -----------------------------------------------------------------------------------------

        void LookForPrizes()
        {
            prizes.Clear();
            bool night=Day.IsNight;
            var home=State.Home.transform.position;
            // The goal line names the next place, and at night the next relic.
            var aim=State.Aim;
            if(aim.id!=null && aim.id.StartsWith("search/",StringComparison.Ordinal)) marked.Add(int.Parse(aim.id.Substring(7)));
            if(aim.id=="relic" && aim.at is Vector3 glow)
                foreach(var pair in State.TestItems)
                    if(pair.Value && Dust(pair.Key) && !pair.Value.IsInInventory && !seen.ContainsKey(pair.Key) && Flat(pair.Value.transform.position,glow)<3) seen[pair.Key]=pair.Value;
            void Add(string what,Vector3 at,float seconds,string[][] finds,Func<IEnumerator> go,float cash=0)
            {
                if(night && Hunt.Out.Any(w=>Awake(w) && Flat(w.transform.position,at)<55)) return;
                // By day the wolf sleeps in its den, and whoever runs past wakes it.
                if(!night && Hunt.Ready && Flat(Hunt.Lair,at)<60) return;
                prizes.Add(new Prize {what=what,at=at,seconds=seconds,finds=finds,cash=cash,go=go});
            }
            foreach(var pair in seen)
            {
                var item=pair.Value;
                if(!item || item.IsInInventory || refused.Contains(item) || goldAtHome.Contains(item) || NetOf(item)<=0) continue;
                Add("picks up "+Plain(item),item.transform.position,PickTime,Surely(Plain(item)),()=>Fetch(item,"it pays"));
            }
            foreach(int i in marked)
            {
                if(State.Searched(i) || hopeless.Contains(i)) continue;
                var spot=State.Spots[i];
                Add("searches: "+WorldSpots.Name(spot.kind),spot.at,CampaignState.LabourAt(spot.kind).seconds+.9f,SpotChances(i),()=>Rummage(i));
            }
            foreach(var kind in outside)
            {
                var site=State.SiteOf(kind);
                if(!site || kind==Kind.Danger) continue;
                bool old=searched.Contains(site.Id) && Day.CurrentDay>1;
                var crates=Unopened(site).ToList();
                if(Flat(Feet,site.transform.position)<site.radius+10)
                {
                    // He is there. What he sees to be empty is empty.
                    searched.Add(site.Id);
                    for(int i=0;i<site.loot.Length;i++)
                    {
                        string id=site.Socket("loot/"+i);
                        if(looked.Contains(id)) continue;
                        var at=site.transform.TransformPoint(site.loot[i]);
                        if(Visible(at+Vector3.up*.1f,Sight*.7f)) { looked.Add(id); continue; }
                        Add("searches "+CampaignState.PlaceName(kind),at,PickTime,SiteChances(kind,1,old),()=>Peers(id,at,kind));
                    }
                    foreach(var crate in crates) Add("opens a crate, "+CampaignState.PlaceName(kind),crate.transform.position,.8f+PickTime,SiteChances(kind,1,old),()=>Opens(crate,kind));
                    continue;
                }
                int marks=Marks(site).Count();
                if(marks+crates.Count>0) Add("searches "+CampaignState.PlaceName(kind),site.transform.position,Mathf.Min(40,3+2.6f*marks+3.4f*crates.Count),SiteChances(kind,marks+crates.Count,old),()=>GoesTo(site));
            }
            foreach(bool dark in new[]{false,true})
            {
                var w=State.Work(dark);
                if(Asked(w,dark) && w.job!=Job.Case && Errand(w,dark) is Func<IEnumerator> go && State.WorkPlace(dark) is Vector3 at) Add("does the work of the "+(dark ? "night" : "day"),at,w.job==Job.Listen ? 24 : 2.5f,null,go,w.pay);
            }
            foreach(string id in new[]{CampaignState.Crate,CampaignState.Pack})
                if((int)State.Level(id)==1 && !looked.Contains(id) && !night && Day.PhaseProgress>.1f)
                    Add("looks for "+id,State.PoseOf(id).position,2.5f,id==CampaignState.Crate ? SiteChances(Kind.Storage,2,false) : Surely("Loot_OldTools"),()=>OpenFind(id),id==CampaignState.Crate ? 0 : 80);
            // Four numbers in four places, and behind them a bar of gold and a spear. The first number alone opens nothing.
            int numbers=Enumerable.Range(0,4).Count(k=>State.DigitKnown(k));
            if(!State.SafeOpen)
                for(int k=0;k<4;k++)
                    if(!State.DigitKnown(k) && Device(State.Home.Socket("note/"+(int)State.DigitAt(k))) is WorldDevice note && note && !looked.Contains(note.id))
                        Add("looks for a number of the safe",note.transform.position,2.5f,null,()=>Learns(note),(State.StillOwed>0 ? CampaignRules.GoldCredit : Table("Loot_GoldBar"))*(1+numbers)/10f);
            foreach(var bag in FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None))
                if(bag.StoredItemCount>0) Add("fetches his backpack",bag.transform.position,1.5f,null,()=>Empty(bag),bag.StoredItemCount*70);
        }

        static bool Awake(WerewolfAI w) => w.CurrentState is not (WerewolfState.Asleep or WerewolfState.Inactive or WerewolfState.GoingHome);

        // --- and what of it is best ---------------------------------------------------------------------------------------

        struct Way { public float value,seconds,score; public Prize first; public string line; }

        // Every way over up to four of them and home again. What counts is the money he brings home less what his time is worth.
        Way Outlook()
        {
            var home=State.Home.transform.position;
            float pace=Pace;
            float Goes(Vector3 a,Vector3 b) => Far(a,b)/pace;
            var held=Enumerable.Range(0,PlayerInventory.SlotCount).Select(i=>NetOf(Bag.GetSlot(i))).Where(v=>v>0).OrderByDescending(v=>v).ToArray();
            // A full pocket with nothing for sale in it is no pocket. Whatever is worth less than what he finds goes out.
            int slots=PlayerInventory.SlotCount;
            float left=Day.IsPaused ? 9999 : Day.PhaseTimeRemaining-(Day.IsNight ? 5 : 3);
            float way=AtHome ? 0 : Goes(Feet,home);
            var best=new Way {value=held.Sum(),seconds=way+(held.Length>0 ? SaleTime : 0),line="home"};
            best.score=best.value-perSecond*best.seconds;
            var here=Feet;
            Prize[] list;
            var row=new float[slots+1];
            float Pot(int set)
            {
                if(pots.TryGetValue(set,out float known)) return known;
                float sum=0,cash=0;
                for(int i=0;i<list.Length;i++) if((set>>i&1)!=0) cash+=list[i].cash;
                for(int k=0;k<Casts;k++)
                {
                    // The best ones that fit into the pockets.
                    for(int s=0;s<slots;s++) row[s]=s<held.Length ? held[s] : 0;
                    for(int i=0;i<list.Length;i++)
                    {
                        if((set>>i&1)==0 || list[i].finds==null) continue;
                        foreach(string one in list[i].finds[(k+17*i)%Casts])
                        {
                            float v=Net(one);
                            for(int s=0;s<slots;s++) if(v>row[s]) (v,row[s])=(row[s],v);
                        }
                    }
                    for(int s=0;s<slots;s++) sum+=row[s];
                }
                return pots[set]=sum/Casts+cash;
            }
            float Picks(Prize p) => p.finds==null || p.what.StartsWith("picks",StringComparison.Ordinal) ? 0 : PickTime*Mathf.Min(3,(float)p.finds.Average(f=>f.Count(o=>Net(o)>=30)));

            // Only the ones that are good alone take part in the longer ways.
            list=prizes.ToArray();
            pots.Clear();
            nets.Clear();
            float empty=held.Sum();
            var single=new Dictionary<int,float>();
            for(int i=0;i<list.Length;i++)
            {
                var p=list[i];
                float sum=0;
                for(int k=0;k<Casts;k++)
                {
                    for(int s=0;s<slots;s++) row[s]=s<held.Length ? held[s] : 0;
                    if(p.finds!=null) foreach(string one in p.finds[k]) { float v=Net(one); for(int s=0;s<slots;s++) if(v>row[s]) (v,row[s])=(row[s],v); }
                    for(int s=0;s<slots;s++) sum+=row[s];
                }
                float detour=Goes(here,p.at)+.5f*Mathf.Max(0,Goes(p.at,home)-way)+p.seconds+Picks(p);
                p.single=(sum/Casts+p.cash-empty)/Mathf.Max(.5f,detour);
            }
            list=list.Where(p=>p.single>0).OrderByDescending(p=>p.single).Take(12).ToArray();
            pots.Clear();
            var work=list.Select(p=>p.seconds+Picks(p)).ToArray();
            void Go(int set,Vector3 at,float spent,int depth,Prize first,string line)
            {
                for(int i=0;i<list.Length;i++)
                {
                    if((set>>i&1)!=0) continue;
                    float so=spent+Goes(at,list[i].at)+work[i],all=so+Goes(list[i].at,home)+Doorway+SaleTime;
                    if(all>left) continue;
                    int now=set|1<<i;
                    var head=first ?? list[i];
                    string told_=line==null ? list[i].what : line+" > "+list[i].what;
                    float value=Pot(now),score=value-perSecond*all;
                    if(score>best.score) best=new Way {value=value,seconds=all,score=score,first=head,line=told_};
                    if(depth<4) Go(now,list[i].at,so,depth+1,head,told_);
                }
            }
            Go(0,here,0,1,null,null);
            return best;
        }

        // With nothing in his hands: what is an hour worth today? The best way there is says it.
        Way Judged()
        {
            LookForPrizes();
            var way=Outlook();
            bool fresh=Enumerable.Range(0,PlayerInventory.SlotCount).All(i=>NetOf(Bag.GetSlot(i))<=0);
            for(int i=0;fresh && i<5 && way.first!=null;i++)
            {
                float was=perSecond;
                perSecond=Mathf.Clamp(way.value/Mathf.Max(1,way.seconds),.4f,60);
                if(Mathf.Abs(was-perSecond)<.05f*was) break;
                way=Outlook();
            }
            // Nothing is worth his time at the old price: then his time is cheaper now.
            for(int i=0;fresh && i<6 && way.first==null && prizes.Count>0 && perSecond>.4f;i++)
            {
                perSecond=Mathf.Max(.4f,perSecond*.6f);
                way=Outlook();
            }
            return way;
        }

        // --- what he does ------------------------------------------------------------------------------------------------

        IEnumerator Strives()
        {
            if(CampaignMenu.Open) CampaignMenu.Close();
            if(Body.IsDead) { yield return Pause(1,"dead"); yield break; }
            if(Threat() is WerewolfAI wolf) { yield return Escape(wolf); yield break; }
            if(CampaignTalk.On && State.Meeting) { yield return HearsHimOut(); yield break; }
            yield return Wait(self.wit);
            Glance();
            bool night=Day.IsNight,home=AtHome;
            if(home)
            {
                goldAtHome.RemoveAll(b=>!b);
                if(State.Visit==CampaignState.Call.Waiting && State.DueNow>0 && !State.Meeting)
                {
                    if(HasGold()) { yield return Attend("gives the collector gold",State.Home.Socket("collector"),"Loot_GoldBar"); yield return Wait(.3f); yield break; }
                    if(!Full && goldAtHome.FirstOrDefault(b=>!b.IsInInventory) is LootItem bar && bar)
                    {
                        refused.Remove(bar);
                        doing="gives the collector gold";
                        yield return Touch(bar);
                        yield return Frames(3);
                        if(!bar || bar.IsInInventory) { goldAtHome.Remove(bar); yield break; }
                        goldAtHome.Remove(bar);
                        Note($"the gold bar at {Spot3(bar.transform.position)} stays there: {halted}");
                        yield break;
                    }
                }
                if(ToMend(out int worn)) { yield return Mend(worn); yield break; }
                if(Wares()>0) { yield return Sell(); yield break; }
                if(HasGold() && !(State.CollectorHere && State.DueNow>0 && !State.Meeting)) { yield return Stows(); yield break; }
                if(State.CollectorHere && !State.Meeting && State.DueNow>Bank.CurrentMoney && goldAtHome.Count>0) { yield return Pause(1,"waits for the collector with his gold"); yield break; }
                if(State.CodeKnown && !State.SafeOpen && !State.CollectorHere) { yield return Attend("opens the safe",State.Home.Socket("safe"),""); yield return Wait(.6f); yield break; }
                if(Body.CurrentHearts<2 && Heal() is IEnumerator cure) { yield return cure; yield break; }
                // The fence costs money. He knows that a shut door is enough, but not in the last night.
                if(Day.CurrentDay>=CampaignRules.Nights)
                {
                    if(State.On(CampaignState.Choke)) { yield return Attend("clears the fuel line",State.Home.Socket("generator"),""); yield break; }
                    if(Engine() is IEnumerator fuel) { yield return fuel; yield break; }
                    if(Parcel() is LootItem parcel) { yield return Fetch(parcel,"a parcel"); yield break; }
                    if(Wanting(out int ware) && ware==0) { yield return Order(ware); yield break; }
                }
            }
            if(night && home && Lurks()) { yield return Inside_(); yield break; }
            var way=Judged();
            if(way.first!=null)
            {
                plan_=FormattableString.Invariant($"{way.line} (${way.value:0} in {way.seconds:0} s, a second is worth ${perSecond:0.0})");
                if(plan_!=planned) { planned=plan_; Write("      plan: "+plan_); }
                doing=way.first.what;
                yield return way.first.go();
                yield break;
            }
            if(!home) { yield return GoHome(Wares()>0 || HasGold() ? "with what he has" : "nothing left to look for"); yield break; }
            if(night) { yield return Inside_(); yield break; }
            yield return Sleep("waits for dusk, nothing left to look for");
        }
        string plan_="",planned="";

        // Twenty seconds of it he hears, then he presses E until the man is through.
        IEnumerator HearsHimOut()
        {
            doing="listens to "+CampaignTalk.Who;
            CampaignKeys.Rest();
            for(float t=0;t<18 && CampaignTalk.On && State.Meeting;t+=Time.deltaTime) yield return null;
            for(int i=0;i<12 && CampaignTalk.On && State.Meeting;i++)
            {
                yield return Touch(Device(State.Home.Socket("collector")));
                yield return Wait(.45f);
            }
        }

        // Behind the door, and it is shut.
        IEnumerator Inside_()
        {
            var door=Device(State.Home.Socket("door"));
            var bed=door.ClosedAt+door.Inward*3;
            doing="goes in for the night";
            if(!Indoors(Feet))
            {
                yield return March(bed,1.2f,()=>Body.IsDead ? "dead" : "",30);
                if(halted!="") yield break;
            }
            if(door.opened && !State.On(door.id+"/broken")) yield return Touch(door);
            CampaignKeys.Rest();
            Lamp(false);
            doing="sits in the cabin";
            // As soon as the wolf has gone he may go out again. When there is nothing he lies down.
            if(Lurks() || !State.Sleepy) { yield return Pause(2,"sits in the cabin"); yield break; }
            LookForPrizes();
            if(Outlook().first!=null) yield break;
            yield return Sleep("sits in the cabin");
        }

        // Gold is heavy in a pocket. It waits in the cabin for the collector.
        IEnumerator Stows()
        {
            doing="lays the gold down";
            var spot=State.Home.transform.TransformPoint(0,.12f,-.6f);
            if(!Indoors(Feet)) yield return March(spot,1.4f,Broken,30);
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                var bar=Bag.GetSlot(i);
                if(!Named(bar,"Loot_GoldBar")) continue;
                Bag.SelectSlot(i);
                yield return null;
                if(Bag.SelectedItem!=bar) continue;
                Bag.DropSelectedItem(true);
                goldAtHome.Add(bar);
                refused.Add(bar);
                yield return Wait(.25f);
            }
        }

        IEnumerator GoesTo(WorldPoi site)
        {
            doing="searches "+CampaignState.PlaceName(site.kind);
            var edge=site.transform.position+(Feet-site.transform.position).normalized*Mathf.Min(site.radius,site.radius*.8f+2);
            yield return March(State.Ground(edge,out var floor) ? floor : edge,3,BrokenByDay);
            if(halted is "no way" or "too long") foreach(int i in Enumerable.Range(0,site.loot.Length)) looked.Add(site.Socket("loot/"+i));
        }
        IEnumerator Peers(string id,Vector3 at,Kind kind)
        {
            doing="searches "+CampaignState.PlaceName(kind);
            looked.Add(id);
            yield return March(at,2.2f,()=>BrokenByDay() is {Length: >0} why ? why : Visible(at+Vector3.up*.1f,Sight*.7f) ? "seen" : "",40);
        }
        IEnumerator Opens(WorldDevice crate,Kind kind)
        {
            doing="opens a crate, "+CampaignState.PlaceName(kind);
            looked.Add(crate.id);
            yield return Touch(crate);
            if(crate.opened && leaf!=null) leaf.opened++;
            yield return Wait(.3f);
        }
    }
}
