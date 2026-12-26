using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using End=GameManager.RunState;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Six nights with their rules, the last hunt, and a record of where the wolves were every second of it.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Nights()
        {
            Quick();
            OpenTrack();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the hunt is ready",10,HuntIsReady());
            yield return Do("the next visit is paid",30,PayAhead());
            yield return Must("night 1",60,Evening());
            yield return Do("night 1: he keeps to his lair",400,FirstNight());
            yield return Do("night 1: what he sees without a lamp",600,Eyes());
            yield return Do("night 1: behind rocks and trunks",300,Hidden());
            yield return Do("night 1: thrown junk calls him",600,Thrown());
            yield return Must("dawn 2",300,Daybreak());
            yield return Must("night 2",60,Evening());
            foreach(var step in Stalking()) yield return step;
            yield return Do("night 2: he sees the lamp from afar, bites, lets go",600,LightNight());
            Hunt.Calm();                                                 // he would find whoever stays in the cabin for so long
            yield return Do("night 2: the bite growls",300,Growls());
            yield return Do("night 2: a light that is nobody's",300,WispNight());
            yield return Do("night 2: crows",120,CrowsRise());
            yield return Must("dawn 3",300,Daybreak());
            yield return Do("day 3: the bite is worse, the kettle heals it",60,Cured());
            yield return Do("day 3: he sleeps in the lair",1500,SleepingWolf());
            yield return Must("night 3",60,Evening());
            yield return Do("night 3: a walk with a lamp while two hunt",1500,NightWalk(240));
            yield return Do("night 3: the axe",200,AxeNight());
            yield return Do("night 3: the light of the yard",400,YardLit());
            yield return Do("night 3: whoever stays in the cabin is found",900,FoundInside());
            yield return Must("dawn 4: he is close when it gets light",400,Daybreak(true));
            yield return Do("day 4: the next visit is paid",30,PayAhead());
            yield return Must("night 4",60,Evening());
            yield return Do("night 4: blind and sharp of hearing",400,HearingNight());
            yield return Do("night 4: the artifact calls him",600,Lured());
            yield return Do("night 4: the door gives way",600,DoorTest(false));
            yield return Do("night 4: death, and dawn with its price",900,KilledByHim());
            yield return Must("night 5",60,Evening());
            yield return Do("night 5: he comes for the loner",900,LonerNight());
            yield return Do("night 5: a propped door takes one attack",600,DoorTest(true));
            yield return Do("night 5: a knock at the door",400,KnockAtDoor());                   // the last one with this door: he may break it
            yield return Do("night 5: flare and spear",900,FlareAndSpear());
            yield return Do("night 5: death with an empty box",300,PoorDeath());
            yield return Must("night 6",60,Evening(FenceOn));
            yield return Do("night 6: the fence holds while there is fuel",900,FenceHolds());
            yield return Do("night 6: without fuel they walk in",600,FenceDead());
            yield return Must("dawn 7",400,Daybreak());
            yield return Must("the last hunt",300,LastHuntBegins());
            yield return Do("the last hunt: flares, spear, victory",900,LastFight());
            yield return Do("the last hunt: the end",900,Ending(End.CompleteVictory));
            yield return Do("the record of the wolves",10,Record());
        }

        // --- the record --------------------------------------------------------------------------------

        sealed class Track
        {
            public Vector3 anchor,last;
            public float still,top,circles,opens;
            public bool stuck,under;
            public WerewolfState state;
            public int chases;
        }
        StreamWriter wolves;
        readonly Dictionary<WerewolfAI,Track> tracks=new();
        readonly Dictionary<string,int> noises=new();
        float sample,watched;
        int seconds,chases,stalks,stuckWolves,sunkWolves;
        float topSpeed,longStalk;
        bool guarded;                                                    // hearts come back at once, so a long test is not over after two bites

        void OpenTrack()
        {
            wolves=new StreamWriter(Path.Combine(folder,"wolves.csv"),false,new UTF8Encoding(false));
            wolves.WriteLine("time,day,night,wolf,state,x,y,z,ground,home,lair,health,player");
            NoiseSystem.OnNoiseEmitted+=Listen;
        }

        void CloseTrack()
        {
            if(wolves==null) return;
            NoiseSystem.OnNoiseEmitted-=Listen;
            wolves.Dispose();
            wolves=null;
        }

        readonly Queue<string> lately=new();                             // what was to be heard last, for the reason of a failure
        void Listen(Vector3 at,float radius,string tag)
        {
            noises.TryGetValue(tag,out int n);
            noises[tag]=n+1;
            if(lately.Count>7) lately.Dequeue();
            lately.Enqueue($"{tag} {radius:0} m at {Spot3(at)}, second {Time.time:0.0}");
        }
        int Noise(string tag) => noises.TryGetValue(tag,out int n) ? n : 0;

        static bool Walks(WerewolfState s) => s is WerewolfState.Patrol or WerewolfState.Investigate or WerewolfState.Chase or
            WerewolfState.Search or WerewolfState.RetreatAfterHit or WerewolfState.GoingHome;

        // Every frame, before the steps.
        void Watching()
        {
            if(!session || !session.Playing || !State || !State.Owner || !Hunt) return;
            if(guarded && Body && !Body.IsDead && Body.CurrentHearts<2) Body.Heal(1);
            if(friendGuarded && Friend is PlayerHealth friend && !friend.IsDead && friend.CurrentHearts<2) friend.Heal(1);
            if(wolves==null) return;
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf) continue;
                if(!tracks.TryGetValue(wolf,out var t)) tracks[wolf]=t=new Track {anchor=wolf.transform.position,last=wolf.transform.position};
                if(wolf.CurrentState!=t.state)
                {
                    if(wolf.CurrentState==WerewolfState.Chase) { t.chases++; chases++; }
                    if(wolf.CurrentState==WerewolfState.Stalking) stalks++;
                    t.state=wolf.CurrentState;
                }
                t.circles=t.state==WerewolfState.Stalking ? t.circles+Time.deltaTime : 0;
                longStalk=Mathf.Max(longStalk,t.circles);
            }
            watched+=Time.deltaTime;
            if((sample+=Time.deltaTime)<1) return;
            float dt=sample;
            sample=0;
            seconds++;
            int n=0;
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf) continue;
                n++;
                if(!wolf.IsActiveInWorld) continue;
                var t=tracks[wolf];
                var p=wolf.transform.position;
                float ground=State.Ground(p,out var floor) ? floor.y : float.NaN;
                wolves.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0:0},{1},{2},{3},{4},{5:0.0},{6:0.00},{7:0.0},{8:0.00},{9:0},{10:0},{11:0},{12:0}",
                    watched,Day.CurrentDay,Day.IsNight ? 1 : 0,n,wolf.CurrentState,p.x,p.y,p.z,ground,
                    Flat(p,State.Home.transform.position),Flat(p,Hunt.Lair),wolf.CurrentHealth,Flat(p,Feet)));
                float speed=Flat(p,t.last)/dt;
                t.last=p;
                if(wolf.CurrentState==WerewolfState.Chase && speed<20) topSpeed=Mathf.Max(topSpeed,speed);
                if(!Walks(wolf.CurrentState) || Vector3.Distance(p,t.anchor)>1.2f) { t.anchor=p; t.still=0; t.stuck=false; }
                else if((t.still+=dt)>30 && !t.stuck)
                {
                    t.stuck=true;
                    stuckWolves++;
                    Check($"wolf {n} moves on",false,FormattableString.Invariant($"{wolf.CurrentState} at {p.x:0.0} {p.y:0.0} {p.z:0.0} for 30 s, day {Day.CurrentDay}, second {watched:0} of the record, ")+Navigation(wolf));
                }
                bool under=!float.IsNaN(ground) && p.y<ground-1.2f || p.y<-60;
                if(under && !t.under)
                {
                    sunkWolves++;
                    Check($"wolf {n} stays above the ground",false,FormattableString.Invariant($"{wolf.CurrentState} at {p.x:0.0} {p.y:0.0} {p.z:0.0}, ground {ground:0.0}"));
                }
                t.under=under;
            }
        }

        static string Navigation(WerewolfAI wolf)
        {
            var agent=wolf.GetComponent<NavMeshAgent>();
            return !agent || !agent.enabled ? "no agent" : !agent.isOnNavMesh ? "off the mesh" :
                FormattableString.Invariant($"stopped {agent.isStopped}, path {agent.hasPath} {agent.pathStatus}, left {(agent.hasPath ? agent.remainingDistance : 0):0.0} m");
        }

        IEnumerator Record(int least=3)
        {
            Measure("seconds watched",seconds,"s");
            Measure("chases",chases);
            Measure("times he circled somebody",stalks);
            Measure("the longest of them",longStalk,"s");
            Measure("fastest chase",topSpeed,"m/s");
            Same("no wolf stood still for half a minute",stuckWolves,0);
            Same("no wolf fell through the world",sunkWolves,0);
            Check("somebody was chased at all",chases>least,chases);
            Check("he circles before he comes",stalks>least,stalks);
            Check("and makes up his mind in the end",longStalk<42,$"{longStalk:0} s");
            Around("a chase is as fast as it is meant to be",topSpeed,8.3,1.2);
            yield break;
        }

        // --- setting a scene ------------------------------------------------------------------------------

        WerewolfAI Wolf => Hunt.Out.FirstOrDefault();
        static bool Notices(WerewolfAI w) => w.CurrentState is WerewolfState.Alert or WerewolfState.Chase or WerewolfState.Stalking;
        string How(WerewolfAI w) => w ? FormattableString.Invariant($"{w.CurrentState}, {Flat(w.transform.position,Feet):0} m away, ")+Navigation(w) : "no wolf";
        void Lamp(bool on) { if(Me.GetComponent<PlayerFlashlight>().IsOn!=on) Me.GetComponent<PlayerFlashlight>().SetOn(on,false); }

        // As if he had been passing by. The noise at his own feet makes him plan his way from there.
        bool Bring(WerewolfAI wolf,Vector3 at)
        {
            var agent=wolf.GetComponent<NavMeshAgent>();
            if(!agent.enabled || !NavMesh.SamplePosition(at,out var hit,4,NavMesh.AllAreas) || !agent.Warp(hit.position)) return false;
            Physics.SyncTransforms();
            NoiseSystem.EmitNoise(hit.position,6,"Step");
            return true;
        }

        // Out of the way until his turn comes. While the player is still being put in place he would see him jump, and take that for running.
        void Away(WerewolfAI wolf)
        {
            var agent=wolf.GetComponent<NavMeshAgent>();
            if(agent.enabled && NavMesh.SamplePosition(Hunt.Lair,out var hit,12,NavMesh.AllAreas)) agent.Warp(hit.position);
            Physics.SyncTransforms();
        }

        // Behind the shut door, lamp out.
        void Inside(bool shut=true)
        {
            var door=Device(State.Home.Socket("door"));
            Lamp(false);
            if(shut && door.opened && !State.On(door.id+"/broken"))
            {
                Warp(door.ClosedAt+door.Inward*1.3f);
                State.Use(door.id,Me.gameObject);
            }
            Warp(State.Home.transform.TransformPoint(0,.12f,-.6f));
        }

        // The growl of a bitten player calls him from twice the distance on some nights.
        void Unbitten() => State.TestLevel(CampaignState.BiteId(Me),0);

        // The spear needs a moment between two shots.
        IEnumerator Loaded()
        {
            var spear=Bag.SelectedItem as HuntingWeaponItem;
            for(float t=0;spear && !spear.Ready && t<4;t+=Time.deltaTime) yield return null;
        }

        static readonly System.Reflection.FieldInfo listens=typeof(WerewolfAI).GetField("listening",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        static bool Listens(WerewolfAI wolf) => listens!=null && (float)listens.GetValue(wolf)>0;

        IEnumerator Peace(WerewolfAI wolf)
        {
            guarded=true;
            Unbitten();
            Inside();
            // He runs to where he saw the player last, and that can be the cabin, 350 m from here.
            yield return Until("he calms down",180,()=>wolf.CurrentState is WerewolfState.Patrol or WerewolfState.Investigate or WerewolfState.Asleep,()=>How(wolf));
        }

        Vector3 here,there;
        // Two places on a road with nothing between them, away from the cabin and the lair.
        IEnumerator Clearing(float distance)
        {
            var home=State.Home.transform.position;
            int tries=0;
            foreach(var road in State.Grid.routes)
                for(int i=2;i<road.points.Length-2 && tries<160;i++)
                {
                    if(Flat(road.points[i],home)<80 || Flat(road.points[i],Hunt.Lair)<80) continue;
                    for(int j=i+1;j<road.points.Length-2;j++)
                    {
                        if(Mathf.Abs(Flat(road.points[i],road.points[j])-distance)>2.5f) continue;
                        if(!State.Ground(road.points[i],out here) || !State.Ground(road.points[j],out there) ||
                            !NavMesh.SamplePosition(there,out var hit,2,NavMesh.AllAreas)) break;
                        there=hit.position;
                        tries++;
                        Warp(here);
                        yield return Frames(5);
                        if(Free(there+Vector3.up*2,Feet+Vector3.up*1.1f) && Free(Eye.transform.position,there+Vector3.up*1.4f)) yield break;
                        break;
                    }
                }
            Need($"a clear stretch of {distance} m",false,$"{tries} stretches of road tried");
        }

        bool Free(Vector3 from,Vector3 to)
        {
            var ray=to-from;
            int n=Physics.RaycastNonAlloc(new Ray(from,ray.normalized),floors,ray.magnitude,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(!floors[i].collider.transform.IsChildOf(Me.transform) && !floors[i].collider.GetComponentInParent<WerewolfAI>()) return false;
            return true;
        }

        // What the left mouse button does with the thing in the hand: the campaign is asked first, then the thing itself.
        bool Click()
        {
            var item=Bag.SelectedItem;
            Need("something is in the hand",item);
            if(State.UseHeld(Bag)) return true;
            if(!item.TryUse(Me.gameObject)) return false;
            Bag.ClearSelectedSlot();
            return true;
        }

        // --- dusk and dawn ----------------------------------------------------------------------------------

        IEnumerator HuntIsReady()
        {
            Need("wolves, routes, lair",Hunt && Hunt.Ready);
            Same("two wolves, one of them on call",WerewolfAI.All.Count,2);
            Check("no wolf by day",!Hunt.Out.Any());
            Measure("from the lair to the cabin",Flat(Hunt.Lair,State.Home.transform.position),"m");
            yield break;
        }

        IEnumerator PayAhead()
        {
            int due=State.DueNow,paid=State.PaidIn;
            Need("something is due",due>0,due);
            Money(due+300);
            Use(State.Home.Socket("pay"));
            yield return Frames(2);
            Same("paid up to the next visit",State.PaidIn,paid+due);
            Same("and not a dollar more",Bank.CurrentMoney,300);
        }

        // The clock then stands, so a night is as long as its test.
        IEnumerator Evening(Action before=null)
        {
            guarded=true;
            Day.SetPaused(false);
            EmptyPockets();
            Inside();
            before?.Invoke();
            int day=Day.CurrentDay,since=said.Count;
            Day.ForceStartNight();
            yield return Frames(3);
            Need($"night {day}",Day.IsNight && Day.CurrentDay==day,$"day {Day.CurrentDay}, night {Day.IsNight}");
            Same("wolves tonight",Hunt.Out.Count(),CampaignRules.Wolves(day,State.World));
            Spoke("the night says its rule",since,CampaignRules.Title(CampaignRules.Rule(day)));
            // The first night belongs to the lair. Later he is nearer, but never where somebody could see him appear.
            var starts=Hunt.Out.Select(w=>w.transform.position).ToArray();
            foreach(var at in starts)
            {
                float lair=Flat(at,Hunt.Lair),me=Vector3.Distance(at,Me.transform.position);
                if(CampaignRules.Rule(day)==NightRule.First) Check("he starts from the lair",lair<20,$"{lair:0} m from it");
                else Check("he sets out where nobody sees him",lair<20 || me>=108,$"{me:0} m from the cabin, {lair:0} m from the lair");
                Measure($"night {day}: he sets out from the cabin at",me,"m");
            }
            if(starts.Length>1)
                Check("not both from one place",Flat(starts[0],starts[1])>=55 || starts.All(p=>Flat(p,Hunt.Lair)<20),$"{Flat(starts[0],starts[1]):0} m between them");
            Day.SetPaused(true);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
        }

        // The rest of the night as the clock has it. Close: one of them stands fifty metres from the cabin when it gets light.
        IEnumerator Daybreak(bool close=false)
        {
            guarded=true;
            Inside();
            int day=Day.CurrentDay;
            Day.SetPaused(false);
            float time=0,limit=Day.PhaseTimeRemaining+3;
            bool placed=!close;
            trail.Clear();
            while(Day.IsNight && time<limit)
            {
                if(!placed && Day.PhaseTimeRemaining<1.5f)
                {
                    placed=true;
                    var home=State.Home.transform.position;
                    bool there=false;
                    for(int a=0;a<12 && !there;a++) there=Bring(Wolf,home+Quaternion.Euler(0,a*30,0)*Vector3.forward*52);
                    Check("he is near the cabin",there,How(Wolf));
                }
                Trail();
                time+=Time.deltaTime;
                yield return null;
            }
            Need("dawn comes by itself",!Day.IsNight && Day.CurrentDay==day+1,$"day {Day.CurrentDay}, night {Day.IsNight}, {Day.PhaseTimeRemaining:0} s left");
            // Whoever is seen runs home. He bites nobody and nothing holds him up.
            int hits=State.TestData.hits;
            var ways=new HashSet<WerewolfState>();
            Trail();
            if(close) Check("he runs",Hunt.Out.Any(),string.Join(", ",WerewolfAI.All.Select(How)));
            float run=0;
            while(Hunt.Out.Any() && run<120)
            {
                if(run<2 && run+Time.deltaTime>=2) NoiseSystem.EmitNoise(Feet,60,"HuntingWeapon");
                foreach(var wolf in Hunt.Out) ways.Add(wolf.CurrentState);
                run+=Time.deltaTime;
                yield return null;
                Trail();
            }
            if(run>0) Note($"seen for {run:0} s after dawn");
            Check("by day he only runs home",ways.All(w=>w==WerewolfState.GoingHome),string.Join(", ",ways));
            Same("nobody is bitten by day",State.TestData.hits,hits);
            yield return Frames(3);
            Same("he sleeps where he can be seen from the third day on",WerewolfAI.All.Count(w=>w.IsAsleep),CampaignRules.SleepsInLair(day+1) ? 1 : 0);
            Check("nobody hunts by day",!Hunt.Out.Any());
        }

        // Where each of them was last seen. Nobody may watch him dissolve.
        readonly Dictionary<WerewolfAI,Vector3> trail=new();
        void Trail()
        {
            foreach(var wolf in WerewolfAI.All)
            {
                if(wolf.IsActiveInWorld && !wolf.IsAsleep) { trail[wolf]=wolf.transform.position; continue; }
                if(!trail.Remove(wolf,out var at)) continue;
                float me=Vector3.Distance(at,Me.transform.position),lair=Flat(at,Hunt.Lair);
                Check("nobody sees him dissolve",me>=88 || lair<6,$"{me:0} m from the player, {lair:0} m from the lair");
            }
        }

        // --- one night after the other ---------------------------------------------------------------------------

        IEnumerator FirstNight()
        {
            var wolf=Wolf;
            Need("he is out",wolf);
            yield return Until("he leaves the lair",60,()=>Flat(wolf.transform.position,Hunt.Lair)>12,()=>How(wolf));
            float far=0;
            for(float t=0;t<150;t+=Time.deltaTime) { far=Mathf.Max(far,Flat(wolf.transform.position,Hunt.Lair)); yield return null; }
            Check("he keeps to his part of the forest",far is >15 and <230,$"{far:0} m from the lair at most");
            yield return Clearing(40);
            Bring(wolf,there);
            Look(here+(here-there)+Vector3.up*1.6f);
            Lamp(true);
            yield return Wait(1.2f);
            Check("a lamp at forty metres is too far tonight",!Notices(wolf),How(wolf));
            Lamp(false);
            Bring(wolf,there);
            yield return Until("he looks around and walks on",8,()=>wolf.CurrentState==WerewolfState.Patrol,()=>How(wolf));
            Check("a quiet player in the dark is not seen",!Notices(wolf),How(wolf));
            NoiseSystem.EmitNoise(wolf.transform.position+(here-there).normalized*30,20,"Step");
            Same("a step at thirty metres is too far for his ears",wolf.CurrentState,WerewolfState.Patrol);
        }

        IEnumerator LightNight()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            yield return Clearing(40);
            yield return Unhurt();
            guarded=false;
            notYet?.SetValue(wolf,0f);
            Bring(wolf,there);
            Look(here+(here-there)+Vector3.up*1.6f);
            Lamp(true);
            int hits=State.TestData.hits,since=said.Count;
            yield return Until("tonight he sees the lamp from forty metres",2,()=>Notices(wolf),()=>How(wolf));
            yield return Until("he comes and bites",25,()=>Body.CurrentHearts<2,()=>How(wolf));
            Same("one heart is left",Body.CurrentHearts,1);
            Same("one hit",State.TestData.hits,hits+1);
            Same("the bite is there",State.Bite(Me),1);
            Spoke("the bite is explained",since);
            Same("he lets go",wolf.CurrentState,WerewolfState.RetreatAfterHit);
            Lamp(false);
            yield return Until("and gives a chance to run",9,()=>Flat(wolf.transform.position,Feet)>18,()=>How(wolf));
            Same("no second bite meanwhile",Body.CurrentHearts,1);
            yield return Until("a wolf who let go comes back to hunting",14,()=>wolf.CurrentState!=WerewolfState.RetreatAfterHit,()=>How(wolf));
            guarded=true;
        }

        IEnumerator Growls()
        {
            if(!Check("still bitten",State.Bite(Me)>0)) yield break;
            guarded=true;
            Inside();
            int before=Noise("Bite");
            yield return Until("the bitten one growls once a minute",64,()=>Noise("Bite")>before);
            float t=0;
            while(Noise("Bite")<before+2 && t<70) { t+=Time.deltaTime; yield return null; }
            Around("and again after a minute",t,60,3);
        }

        IEnumerator WispNight()
        {
            guarded=true;
            yield return Clearing(12);
            yield return Until("a light in the forest",80,()=>State.WispAt!=Vector3.zero);
            Check("it shows in front of him, not beside him",Flat(State.WispAt,Feet) is >20 and <60,$"{Flat(State.WispAt,Feet):0} m");
            var first=State.WispAt;
            yield return Wait(3);
            Check("it waits for whoever is far behind",Flat(State.WispAt,first)<14,$"{Flat(State.WispAt,first):0.0} m in 3 s");
            int artifacts=State.TestItems.Values.Count(i=>Named(i,"Loot_SwampArtifact"));
            if(!State.Ground(State.WispAt,out var floor)) floor=State.WispAt;
            Warp(floor);
            yield return Frames(3);
            Same("who catches it finds what it guarded",State.TestItems.Values.Count(i=>Named(i,"Loot_SwampArtifact")),artifacts+1);
            Check("the light is gone",State.WispAt==Vector3.zero,State.WispAt);
        }

        IEnumerator CrowsRise()
        {
            guarded=true;
            var flocks=State.Scenery.Flocks;
            // The last one belongs to the backpack somebody finds on some days. Until then it is nowhere.
            if(!Check("flocks sleep in the forest",flocks.Count>1 && State.Scenery.PackFlock>0,flocks.Count)) yield break;
            int before=Noise("Crows");
            yield return Pass(flocks[0],2.2f);
            Same("walking underneath is safe",Noise("Crows"),before);
            yield return Pass(flocks[0],6.4f);
            Same("running wakes them",Noise("Crows"),before+1);
        }

        // Under the crowns from several sides, a tree may stand on one of them.
        IEnumerator Pass(Vector3 crown,float pace)
        {
            int before=Noise("Crows");
            for(int side=0;side<6 && Noise("Crows")==before;side++)
            {
                var way=Quaternion.Euler(0,side*60,0)*Vector3.forward;
                if(!State.Ground(crown-way*9,out var floor)) continue;
                Warp(floor);
                for(float t=0;t<14/pace && Noise("Crows")==before;t+=Time.deltaTime)
                {
                    Hull.Move((way*pace+Vector3.down*3)*Time.deltaTime);
                    yield return null;
                }
            }
        }

        IEnumerator Cured()
        {
            Same("a night makes the bite worse",State.Bite(Me),2);
            EmptyPockets();
            int cured=State.TestData.cured,need=State.BrewNeeds(Me);
            while(Bag.CountUnits("forest_mushroom")<need)
                Hold("ForestMushroom",Mathf.Min(need-Bag.CountUnits("forest_mushroom"),State.TestPrefabs["ForestMushroom"].MaxStackSize));
            Use(State.Home.Socket("stove"));
            yield return Frames(2);
            Same("the kettle heals it",State.Bite(Me),0);
            Same("it is written down",State.TestData.cured,cured+1);
        }

        IEnumerator SleepingWolf()
        {
            var wolf=WerewolfAI.All.FirstOrDefault(w=>w.IsAsleep);
            Need("he sleeps in the lair",wolf && Flat(wolf.transform.position,Hunt.Lair)<20);
            guarded=true;
            Day.SetPaused(true);
            var spot=Vector3.zero;
            for(int a=0;a<24 && spot==Vector3.zero;a++)
            {
                var p=wolf.transform.position+Quaternion.Euler(0,a*15,0)*Vector3.forward*9;
                if(NavMesh.SamplePosition(p,out var hit,1.5f,NavMesh.AllAreas) && Flat(hit.position,wolf.transform.position)>7) spot=hit.position;
            }
            Need("there is room beside him",spot!=Vector3.zero);
            // He must not fall or slide there. Whoever stumbles in the lair wakes him, and rightly so.
            if(State.Ground(spot,out var earth) && earth.y>spot.y-1) spot=earth;
            lately.Clear();
            float came=Time.time;
            Warp(spot);
            float woke=-1;
            for(float t=0;t<6;t+=Time.deltaTime) { if(woke<0 && !wolf.IsAsleep) woke=t; yield return null; }
            Check("a quiet guest does not wake him",wolf.IsAsleep,$"{How(wolf)}, awake after {woke:0.0} s, he came at second {came:0.0} to {Spot3(spot)}, now at {Spot3(Feet)}, the wolf lay at {Spot3(Hunt.Lair)}. Noises: {string.Join(" | ",lately)}");
            NoiseSystem.EmitNoise(wolf.transform.position,420,"Sawmill");
            yield return Frames(3);
            Check("the sawmill does not wake him",wolf.IsAsleep,How(wolf));
            // He stirs, growls and listens for a moment. Whoever stands still is safe.
            int since=said.Count;
            yield return Until("he stirs in his sleep",30,()=>Listens(wolf),()=>How(wolf));
            Spoke("whoever is beside him is warned",since);
            yield return Until("he settles again",4,()=>!Listens(wolf),()=>How(wolf));
            Check("whoever stood still did not wake him",wolf.IsAsleep,How(wolf));
            NoiseSystem.EmitNoise(Feet,14,"Step");
            yield return Frames(3);
            Check("steps do",!wolf.IsAsleep,How(wolf));
            yield return Until("he is angry",4,()=>Notices(wolf),()=>How(wolf));
            yield return BackToBed(wolf);
            Warp(spot);
            Look(wolf.transform.position+Vector3.up);
            yield return Until("he stirs once more",40,()=>Listens(wolf) || !wolf.IsAsleep,()=>How(wolf));
            Check("coming back without a sound does not wake him",wolf.IsAsleep,How(wolf));
            var aside=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(Feet-wolf.transform.position,Vector3.up)).normalized;
            for(float t=0;t<1 && wolf.IsAsleep;t+=Time.deltaTime) { Hull.Move((aside*1.2f+Vector3.down*2)*Time.deltaTime); yield return null; }
            Check("whoever moves while he listens wakes him",!wolf.IsAsleep,How(wolf));
            yield return BackToBed(wolf);
            Day.SetPaused(false);
        }

        // Nobody may see him appear in his bed, so he walks.
        IEnumerator BackToBed(WerewolfAI wolf)
        {
            Inside();
            yield return Until("he goes back to sleep",400,()=>wolf.IsAsleep,()=>How(wolf));
            Check("in his lair",Flat(wolf.transform.position,Hunt.Lair)<20,$"{Flat(wolf.transform.position,Hunt.Lair):0} m from it");
        }

        // A shut door is a respite, not a hiding place.
        IEnumerator FoundInside()
        {
            foreach(var wolf in Hunt.Out.ToArray()) yield return Peace(wolf);
            var door=Device(State.Home.Socket("door"));
            Need("the door is shut",!door.opened);
            FreeHand();
            // He counts from the moment he smelled somebody here for the first time. Where the player stood before does not count.
            (typeof(CampaignHunt).GetField("stays",BindingFlags.NonPublic|BindingFlags.Instance)?.GetValue(Hunt) as IDictionary)?.Clear();
            float t=0;
            int most=0;
            bool prey=false;
            while(t<600 && !State.On(door.id+"/broken"))
            {
                int now=Hunt.Out.Count(w=>w.CurrentState==WerewolfState.Breaking);
                most=Mathf.Max(most,now);
                if(now>0 && !prey) { prey=true; Measure("they come to the door after",t,"s"); }
                t+=Time.deltaTime;
                yield return null;
            }
            Check("they come to the door of whoever stays inside",prey,$"after {t:0} s: "+string.Join(", ",Hunt.Out.Select(How)));
            Check("not at once, there is time to breathe",t>60,$"{t:0} s");
            Same("one of them at the door, not both",most,1);
            Check("the door gives way in the end",State.On(door.id+"/broken") && door.opened,$"after {t:0} s");
        }

        // It has heard voices. Whoever opens has called the wolf to the doorstep.
        IEnumerator KnockAtDoor()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            var door=Device(State.Home.Socket("door"));
            Need("the door is shut",!door.opened);
            var home=State.Home.transform.position;
            int since=said.Count;
            float t=0;
            bool put=false;
            knockIn?.SetValue(State,4f);
            while(t<260 && !State.TestKnocked)
            {
                // Out of sight, but near enough to come.
                if(Flat(wolf.transform.position,home) is <60 or >300 || wolf.CurrentState is WerewolfState.Breaking or WerewolfState.Investigate)
                    for(int a=0;a<12;a++) if(Bring(wolf,home+Quaternion.Euler(0,a*30,0)*Vector3.forward*140)) { put=true; break; }
                t+=Time.deltaTime;
                yield return null;
            }
            if(!Check("somebody knocks",State.TestKnocked,$"not within {t:0} s, {How(wolf)}{(put ? ", he was kept away" : "")}")) yield break;
            Spoke("the player hears who it is",since);
            Warp(door.ClosedAt+door.Inward*1.3f);
            FreeHand();
            State.Use(door.id,Me.gameObject);
            yield return Frames(3);
            Need("he opens",door.opened);
            Same("and the wolf comes to the doorstep",wolf.CurrentState,WerewolfState.Lured);
            // Whoever knocked does not stand there like a post. He looks in, and sees who has opened.
            guarded=true;
            Warp(door.ClosedAt+door.Inward*2.6f);
            Look(door.ClosedAt+Vector3.up*1.2f);
            yield return Until("he is there",90,()=>Notices(wolf) || Flat(wolf.transform.position,door.ClosedAt)<3.5f,()=>How(wolf));
            float waits=0;
            while(waits<20 && !Notices(wolf)) { waits+=Time.deltaTime; yield return null; }
            Measure("he sees who has opened after",waits,"s");
            Check("he sees who has opened",waits<6,$"after {waits:0.0} s, {How(wolf)}");
            Inside();
            yield return Until("he has enough of it",120,()=>wolf.CurrentState!=WerewolfState.Lured,()=>How(wolf));
        }

        // The knock comes by chance. Where it would only disturb, there is none tonight.
        static readonly FieldInfo knockIn=typeof(CampaignState).GetField("knock",BindingFlags.NonPublic|BindingFlags.Instance),
            knockAt=typeof(CampaignState).GetField("atDoor",BindingFlags.NonPublic|BindingFlags.Instance);
        void NoKnock()
        {
            knockIn?.SetValue(State,float.PositiveInfinity);
            knockAt?.SetValue(State,0f);
        }

        // From place to place with a lamp, as somebody does who still needs a hundred dollars.
        IEnumerator NightWalk(float length)
        {
            Same("two of them",Hunt.Out.Count(),2);
            guarded=true;
            var sites=State.Grid.locations.Where(l=>l && l.kind!=Kind.Base && l.kind!=Kind.Danger).OrderBy(l=>Flat(l.transform.position,State.Home.transform.position)).ToArray();
            var gate=State.Scenery.Gates[0];
            Warp(gate.position+Vector3.ProjectOnPlane(gate.position-State.Home.transform.position,Vector3.up).normalized*3);
            Lamp(true);
            int before=chases,hits=State.TestData.hits,next=0;
            float time=0,walked=0,near=float.PositiveInfinity;
            var corners=new List<Vector3>();
            while(time<length)
            {
                var site=sites[next++%sites.Length];
                if(!Route(Feet,site.transform.TransformPoint(site.entrances.Length>0 ? site.entrances[0] : Vector3.zero),corners)) { time+=1; continue; }
                foreach(var corner in corners)
                {
                    float left=Flat(Feet,corner)/4*2+2;
                    while(Flat(Feet,corner)>.6f && time<length)
                    {
                        var way=Vector3.ProjectOnPlane(corner-Feet,Vector3.up).normalized;
                        var from=Feet;
                        Me.transform.rotation=Quaternion.LookRotation(way);
                        if(Hull.enabled) Hull.Move((way*4*Me.SpeedMultiplier+Vector3.down*3)*Time.deltaTime);
                        walked+=Flat(from,Feet);
                        time+=Time.deltaTime;
                        foreach(var wolf in Hunt.Out) near=Mathf.Min(near,Flat(wolf.transform.position,Feet));
                        if((left-=Time.deltaTime)<0) { Warp(corner); break; }   // the wolf himself may stand in the way
                        yield return null;
                    }
                    if(time>=length) break;
                }
            }
            Lamp(false);
            Measure("walked at night",walked,"m");
            Measure("chases on the way",chases-before);
            Measure("bites on the way",State.TestData.hits-hits);
            Measure("nearest wolf on the way",near,"m");
            // On one walk in five nobody finds him. But somebody has to pass near enough to be heard.
            Check("a walker with a lamp has company",chases>before || near<70,FormattableString.Invariant($"{chases-before} chases, nearest {near:0} m"));
        }

        IEnumerator AxeNight()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            yield return Clearing(10);
            EmptyPockets();
            Hold("Axe");
            Bring(wolf,Feet+(there-Feet).normalized*2.6f);
            float health=wolf.CurrentHealth;
            Look(wolf.transform.position+Vector3.up*1.2f);
            Click();
            yield return Frames(2);
            Same("he is dazed",wolf.CurrentState,WerewolfState.Stunned);
            Around("it hurts",health-wolf.CurrentHealth,20,.1);
            Same("the axe stays in him",Count("Axe"),0);
            yield return Until("he gets up again",6,()=>wolf.CurrentState!=WerewolfState.Stunned);
        }

        IEnumerator HearingNight()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            yield return Clearing(14);
            Bring(wolf,there);
            Look(there+Vector3.up*1.4f);
            Lamp(true);
            yield return Wait(1);
            Check("light in his face, and he does not see it",!Notices(wolf),How(wolf));
            Lamp(false);
            yield return Peace(wolf);
            yield return Clearing(35);
            Bring(wolf,there);
            yield return Until("he walks on",8,()=>wolf.CurrentState==WerewolfState.Patrol,()=>How(wolf));
            var at=wolf.transform.position+(here-there).normalized*30;
            NoiseSystem.EmitNoise(at,20,"Step");
            Same("a step at thirty metres is loud tonight",wolf.CurrentState,WerewolfState.Investigate);
        }

        IEnumerator Lured()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            yield return Clearing(40);
            EmptyPockets();
            int before=said.Count;
            Hold("Loot_SwampArtifact");
            for(float t=0;t<9 && said.Count==before;t+=Time.deltaTime) yield return null;
            Spoke("the relic tells on its carrier",before);
            Bring(wolf,there);
            // The whisper may just have called him. Then he looks around here first.
            yield return Until("he walks on",8,()=>wolf.CurrentState is WerewolfState.Patrol or WerewolfState.Search,()=>How(wolf));
            var bait=Bag.SelectedItem;
            Look(Vector3.Lerp(here,there,.4f)+Vector3.up);
            int since=said.Count;
            Click();
            yield return Frames(2);
            Check("the artifact lies on the ground",bait && !bait.IsInInventory && Count("Loot_SwampArtifact")==0);
            Same("he turns to it",wolf.CurrentState,WerewolfState.Lured);
            Spoke("the player learns what it does",since);
            var lies=bait ? bait.transform.position : Vector3.zero;
            Inside();                                                    // whoever stays is found
            yield return Until("he goes there",60,()=>wolf.CurrentState!=WerewolfState.Lured || Flat(wolf.transform.position,lies)<3.5f,()=>How(wolf));
            yield return Until("he has enough of it",CampaignHunt.Feast+6,()=>wolf.CurrentState!=WerewolfState.Lured,()=>How(wolf));
            yield return Frames(3);
            Check("he took it with him",!bait,bait ? $"it still lies at {bait.transform.position:0.0}, he was at {wolf.transform.position:0.0}" : "");
        }

        IEnumerator DoorTest(bool propped)
        {
            var wolf=Wolf;
            NoKnock();
            yield return Peace(wolf);
            var door=Device(State.Home.Socket("door"));
            EmptyPockets();
            if(!door.opened) { Warp(door.ClosedAt+door.Inward*1.3f); State.Use(door.id,Me.gameObject); yield return Frames(3); }
            Need("the door stands open",door.opened);
            if(propped) Hold("Loot_ScrapMetal");
            Warp(door.ClosedAt-door.Inward*2.6f);
            yield return Frames(3);
            Need("he stands in the yard",Bring(wolf,door.ClosedAt-door.Inward*5.4f));
            yield return Until("he notices who stands before him",6,()=>Notices(wolf),()=>How(wolf));
            FreeHand();
            Warp(door.ClosedAt+door.Inward*1.3f);
            State.Use(door.id,Me.gameObject);
            if(propped) { Pick("Loot_ScrapMetal"); State.Use(door.id,Me.gameObject); }
            Need("the door is shut in front of him",!door.opened && State.Propped(door)==propped);
            Inside(false);
            int bangs=Noise("DoorBreak"),hits=State.TestData.hits;
            yield return Until("he works on the door",40,()=>wolf.CurrentState==WerewolfState.Breaking,()=>How(wolf));
            if(propped)
            {
                yield return Until("he gives up",26,()=>wolf.CurrentState!=WerewolfState.Breaking,()=>How(wolf));
                Check("the door is still shut",!door.opened && !State.On(door.id+"/broken"));
                Check("the scrap is bent, it held only once",!State.Propped(door));
                Same("nobody was bitten",State.TestData.hits,hits);
            }
            else
            {
                yield return Until("it gives way",26,()=>State.On(door.id+"/broken"),()=>How(wolf));
                Check("the way is free",door.opened);
                float t=0;
                while(State.TestData.hits==hits && t<60)
                {
                    if((int)t!=(int)(t+Time.deltaTime) && (int)t%5==0) NoiseSystem.EmitNoise(Feet,14,"Step");
                    t+=Time.deltaTime;
                    yield return null;
                }
                Check("and he comes in",State.TestData.hits>hits,How(wolf));
            }
            Check("it was loud",Noise("DoorBreak")-bangs>=4,Noise("DoorBreak")-bangs);
        }

        IEnumerator KilledByHim()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            yield return Clearing(10);
            yield return Unhurt();
            EmptyPockets();
            Hold("Loot_ScrapMetal");
            Hold("Loot_OldTools");
            guarded=false;
            Money(500);
            int day=Day.CurrentDay,deaths=State.TestData.deaths,debt=Bank.TargetDebt,since=said.Count;
            var place=Feet;
            Day.SetPaused(false);
            for(int i=0;i<6 && !Body.IsDead;i++)
            {
                yield return Until("he can be hurt",30,()=>!Body.IsInvulnerable);
                int hearts=Body.CurrentHearts;
                float t=0;
                while(wolf.CurrentState is WerewolfState.RetreatAfterHit or WerewolfState.Stunned && t<20) { t+=Time.deltaTime; yield return null; }
                Warp(here);
                Bring(wolf,here+(there-here).normalized*3);
                yield return Until("he strikes",15,()=>Body.CurrentHearts<hearts || Body.IsDead,()=>How(wolf));
            }
            Need("dead",Body.IsDead);
            Same("the night goes on for a moment",Day.CurrentDay,day);
            Same("written down",State.TestData.deaths,deaths+1);
            Spoke("death is told",since);
            Check("the body does not move",!Me.IsMovementEnabled);
            var pack=Body.LastDeathBackpack;
            if(Check("his things lie in a backpack",pack,pack ? pack.transform.position : default)) Same("both of them",pack.StoredItemCount,2);
            Same("the pockets are empty",Enumerable.Range(0,PlayerInventory.SlotCount).Count(i=>Bag.GetSlot(i)),0);
            State.Caw(place);
            yield return Until("nobody has to wait for dawn",9,()=>Day.CurrentDay==day+1 && !Day.IsNight,()=>$"day {Day.CurrentDay}");
            yield return Frames(4);
            Check("alive again",!Body.IsDead && Body.CurrentHearts==2,Body.CurrentHearts);
            Check("he can walk",Me.IsMovementEnabled && Hull.enabled);
            Check("he sees with his own eyes",Eye && Eye.isActiveAndEnabled && Vector3.Distance(Eye.transform.position,Me.transform.position)<2);
            Check("he stands at the cabin",Standing(out var why) && Flat(Feet,State.Home.transform.position)<24,why);
            // On the morning of a visit the box is needed for him. Then the price goes on the debt.
            bool visit=day+1 is 3 or 5;
            Same("the box pays only when he does not come today",Bank.CurrentMoney,visit ? 500 : 500-CampaignRules.ReviveCost);
            Same("it costs what the rules say, and nothing more",Bank.TargetDebt,visit ? debt+CampaignRules.ReviveCost : debt);
            Spoke("the price is named",since,CampaignRules.ReviveCost.ToString());
            if(pack)
            {
                Check("he finds his backpack",Press(pack),pack.transform.position);
                yield return Frames(2);
                Check("and his things in it",Count("Loot_ScrapMetal")==1 && Count("Loot_OldTools")==1);
                Check("the empty backpack is gone",!pack);
            }
            Money(State.DueNow);
            EmptyPockets();
        }

        IEnumerator LonerNight()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            // The place farthest from him that is not the cabin.
            var goal=State.Grid.locations.Where(l=>l && l.kind!=Kind.Base && l.kind!=Kind.Danger).OrderByDescending(l=>Flat(l.transform.position,wolf.transform.position)).First();
            Warp(goal.transform.TransformPoint(goal.entrances.Length>0 ? goal.entrances[0] : Vector3.zero)+Vector3.up*.2f);
            float start=Flat(wolf.transform.position,Feet);
            Note($"{start:0} m between them at first");
            yield return Until("he comes for the loner, without light or noise",600,()=>Flat(wolf.transform.position,Feet)<55,()=>How(wolf));
        }

        IEnumerator FlareAndSpear()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            yield return Clearing(11);
            EmptyPockets();
            Hold("HuntingWeapon");
            Hold("Flare");
            Need("he stands before the spear",Bring(wolf,there));
            Need("the spear is in the hand",Pick("HuntingWeapon"));
            float health=wolf.CurrentHealth;
            Same("he is well",health,wolf.MaxHealth);
            Aim(wolf);
            Click();
            Around("a shot in the dark is a sting",health-wolf.CurrentHealth,((HuntingWeaponItem)Bag.SelectedItem).Damage,.1);
            Need("the flare is in the hand",Pick("Flare"));
            Aim(wolf);
            Click();
            yield return Frames(2);
            Same("the flare blinds him",wolf.CurrentState,WerewolfState.Stunned);
            Check("now he is open",wolf.IsExposed);
            Same("the flare is thrown",Count("Flare"),0);
            Need("the spear is in the hand again",Pick("HuntingWeapon"));
            int shots=0,since=said.Count;
            while(!wolf.Beaten && shots<8)
            {
                yield return Loaded();
                health=wolf.CurrentHealth;
                Aim(wolf);
                Click();
                shots++;
                if(shots==1) Around("a hard hit",health-wolf.CurrentHealth,((HuntingWeaponItem)Bag.SelectedItem).CriticalDamage,.1);
                yield return Frames(2);
            }
            Check("three hard hits are enough",wolf.Beaten && shots<=3,$"{shots} shots, {wolf.CurrentHealth:0} health");
            Spoke("everyone is told",since);
            yield return Until("he goes home",14,()=>wolf.CurrentState==WerewolfState.GoingHome,()=>How(wolf));   // the flare may daze him once more
            Same("he does not die before the last hunt",wolf.IsDead,false);
            Inside();
            yield return Until("he lies down in the lair",400,()=>wolf.IsAsleep,()=>How(wolf));
            Check("in the lair",Flat(wolf.transform.position,Hunt.Lair)<20,$"{Flat(wolf.transform.position,Hunt.Lair):0} m");
            NoiseSystem.EmitNoise(wolf.transform.position,40,"Step");
            yield return Wait(25);
            Check("and stays there until dawn",wolf.IsAsleep,How(wolf));
        }

        void Aim(WerewolfAI wolf)
        {
            Physics.SyncTransforms();
            Look(wolf.transform.position+Vector3.up*1.2f);
        }

        IEnumerator PoorDeath()
        {
            guarded=false;
            Money(40);
            int day=Day.CurrentDay,debt=Bank.TargetDebt;
            Day.SetPaused(false);
            yield return Dies();
            yield return Until("dawn",9,()=>Day.CurrentDay==day+1 && !Day.IsNight,()=>$"day {Day.CurrentDay}");
            yield return Frames(4);
            Same("the box is empty",Bank.CurrentMoney,0);
            Same("the rest goes on the debt",Bank.TargetDebt,debt+CampaignRules.ReviveCost-40);
            Check("alive",!Body.IsDead);
        }

        // --- the siege --------------------------------------------------------------------------------------------

        void FenceOn()
        {
            State.TestTank(CampaignRules.TankSize);
            if(!State.On(CampaignState.Power)) State.Use(State.Home.Socket("generator"),Near(State.Home.Socket("generator")));
            Need("the fence is live",State.On(CampaignState.Power));
            Inside();
        }

        // Somebody has to stand beside it.
        GameObject Near(string id)
        {
            if(Reach(Device(id),out var spot)>0) Warp(spot.foot);
            return Me.gameObject;
        }

        IEnumerator FenceHolds()
        {
            var home=State.Home.transform.position;
            float ring=State.Scenery.Ring,closest=float.PositiveInfinity,fuel=State.TestFuel,t=0;
            var seen=new HashSet<WerewolfAI>();
            var open=new List<float>();
            int sparks=Noise("ElectricFenceRepel"),hits=State.TestData.hits;
            while(t<420 && (seen.Count<2 || Noise("ElectricFenceRepel")<sparks+3))
            {
                foreach(var wolf in Hunt.Out)
                {
                    float d=Flat(wolf.transform.position,home)-ring;
                    closest=Mathf.Min(closest,d);
                    if(d<7) seen.Add(wolf);
                    // Nobody has a flare here, so whatever opens him is the wire.
                    var track=tracks[wolf];
                    if(wolf.IsExposed) track.opens+=Time.deltaTime;
                    else if(track.opens>0) { open.Add(track.opens); track.opens=0; }
                }
                t+=Time.deltaTime;
                yield return null;
            }
            Same("both come to the cabin",seen.Count,2);
            Check("the wire throws them back",Noise("ElectricFenceRepel")>=sparks+3,$"{Noise("ElectricFenceRepel")-sparks} times in {t:0} s");
            Check("nobody gets through",closest>-1.5f,$"{closest:0.0} m from the wire at the nearest");
            Check("the wire opens him for one shot, not for three",open.Count>0 && open.All(o=>o<1.2f),string.Join(", ",open.Select(o=>o.ToString("0.0",CultureInfo.InvariantCulture)))+" s");
            float used=fuel-State.TestFuel,alone=CampaignRules.FuelPerSecond*t*(State.On(CampaignState.Coil) ? .5f : 1);
            Check("every one of them costs fuel",used>alone*1.05f,$"{used:0.0} instead of {alone:0.0}");
            Same("nobody is hurt behind it",State.TestData.hits,hits);
        }

        IEnumerator FenceDead()
        {
            var home=State.Home.transform.position;
            float ring=State.Scenery.Ring;
            int since=said.Count;
            State.TestTank(.6f);
            yield return Until("the tank runs dry",8,()=>!State.On(CampaignState.Power));
            Spoke("everyone is told",since);
            var last=Hunt.Out.ToDictionary(w=>w,w=>w.transform.position);
            string way="";
            float worst=0,t=0;
            bool inside=false;
            while(t<300 && !inside)
            {
                foreach(var wolf in Hunt.Out)
                {
                    var p=wolf.transform.position;
                    float now=Flat(p,home);
                    if(last.TryGetValue(wolf,out var was) && Flat(was,home)>ring && now<=ring)
                    {
                        // How far beside the nearest gate he crossed the line.
                        float gap=State.Scenery.Gates.Min(g=>Mathf.Max(0,Flat(g.position,p)-g.width*.5f));
                        worst=Mathf.Max(worst,gap);
                        way+=FormattableString.Invariant($" {gap:0.0}");
                    }
                    last[wolf]=p;
                    inside|=now<ring-3;
                }
                t+=Time.deltaTime;
                yield return null;
            }
            Check("without current they walk in",inside,$"after {t:0} s");
            Check("through a gate, not through the wire",inside && worst<1.6f,"metres beside the gate:"+way);
            var caught=Hunt.Out.Where(w=>Flat(w.transform.position,home)<ring-1).ToArray();
            FenceOn();
            yield return Frames(3);
            Check("he flees and is no target for a free shot",caught.Length>0 && caught.All(w=>w.CurrentState==WerewolfState.RetreatAfterHit && !w.IsExposed),string.Join(", ",caught.Select(How)));
            Check("the current throws out whoever is inside",Hunt.Out.All(w=>Flat(w.transform.position,home)>ring-.6f),
                string.Join(", ",Hunt.Out.Select(w=>FormattableString.Invariant($"{Flat(w.transform.position,home)-ring:0.0}"))));
        }

        // --- the last hunt ----------------------------------------------------------------------------------------------

        IEnumerator LastHuntBegins()
        {
            string pay=State.Home.Socket("pay");
            Money(State.StillOwed+100);
            for(int i=0;i<4 && Bank.CurrentRunState==End.Playing;i++) { Use(pay); yield return Frames(2); }
            Need("free",Bank.CurrentRunState==End.DebtPaidDecision,Bank.CurrentRunState);
            EmptyPockets();
            State.Decide(true);
            yield return Frames(3);
            Same("the last hunt",Bank.CurrentRunState,End.EndlessHunt);
            Check("night that does not end",Day.IsNight && Day.IsPermanentNight);
            foreach(var prefab in new[]{"HuntingWeapon","Flare","Flare"})
            {
                var item=State.TestItems.Values.FirstOrDefault(i=>Named(i,prefab) && !i.IsInInventory && Flat(i.transform.position,State.Scenery.CratePosition)<4);
                if(!Check(prefab+" lies at the crate",item)) continue;
                Grab(prefab+" can be picked up",item);
                yield return Frames(2);
            }
            Need("armed",Count("HuntingWeapon")==1 && Count("Flare")==2,$"{Count("HuntingWeapon")} spears, {Count("Flare")} flares");
        }

        IEnumerator LastFight()
        {
            guarded=true;
            var wolf=Wolf;
            Need("one wolf who can die",wolf && Hunt.Out.Count()==1 && wolf.Mortal);
            yield return Until("the howl is over",12,()=>wolf.CurrentState!=WerewolfState.Howling);
            yield return Clearing(11);
            yield return Until("he comes by himself",600,()=>Flat(wolf.transform.position,Feet)<50,()=>How(wolf));
            int shots=0,thrown=0;
            for(int flare=0;flare<4 && !wolf.IsDead;flare++)
            {
                if(Count("Flare")==0) { Note("two flares were not enough"); Hold("Flare"); }
                float t=0;
                while(wolf.CurrentState==WerewolfState.RetreatAfterHit && t<14) { t+=Time.deltaTime; yield return null; }
                Warp(here);
                if(!Bring(wolf,there)) continue;
                Pick("Flare");
                Aim(wolf);
                Click();
                yield return Frames(2);
                Pick("HuntingWeapon");
                while(wolf.IsExposed && !wolf.IsDead && shots<30)
                {
                    yield return Loaded();
                    if(!wolf.IsExposed) break;
                    Aim(wolf);
                    Click();
                    shots++;
                    yield return Frames(2);
                }
                thrown++;
            }
            Check("dead",wolf.IsDead,$"{shots} shots, {wolf.CurrentHealth:0} health left");
            Check("the two flares by the crate are enough for one who does not miss",thrown<=2,$"{thrown} flares, {shots} shots");
        }
    }
}
