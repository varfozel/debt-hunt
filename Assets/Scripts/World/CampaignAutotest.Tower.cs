using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using Mirror;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Nobody sits a night through on the tower: he smells them, takes hold of the ladder and shakes them down.
    internal sealed partial class CampaignAutotest
    {
        static readonly FieldInfo screens=typeof(CampaignHud).GetField("active",BindingFlags.NonPublic|BindingFlags.Static),
            blackness=typeof(CampaignHud).GetField("curtainNow",BindingFlags.NonPublic|BindingFlags.Instance),
            smelled=typeof(CampaignHunt).GetField("stays",BindingFlags.NonPublic|BindingFlags.Instance);
        static float Dark() => screens?.GetValue(null) is CampaignHud hud && hud ? (float)blackness.GetValue(hud) : -1;
        Vector3 perch;
        bool Aloft => State.Scenery.OnTower(Me.transform.position);
        Vector3 Rungs => State.Scenery.LadderFoot.position;

        IEnumerable<Step> Treed()
        {
            Quick();
            frames=60;
            OpenTrack();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the hunt is ready",10,HuntIsReady());
            yield return Do("the next visit is paid",30,PayAhead());
            yield return Must("day 3",900,ToDay(3));
            yield return Must("night 3",60,Evening());
            yield return Do("night 3: whoever stays in the cabin is found",900,FoundInside());
            foreach(var step in OnTheTower()) yield return step;
        }

        IEnumerable<Step> OnTheTower()
        {
            yield return Do("the tower: he comes and shakes him down",600,ShakenDown());
            yield return Do("the tower: the other wolf",600,TheOtherOne());
            yield return Do("the tower: down the ladder in time",600,DownInTime());
            yield return Do("the tower: a flare from above",600,FlareFromAbove());
            yield return Do("the tower: with his eyes at the glass",600,EyesAtTheGlass());
            yield return Do("the tower: the pause at the last blow",600,PauseAtTheLast());
        }

        // So far from the ladder, with a way to it.
        Vector3 BeforeTheTower(float far)
        {
            var foot=State.Scenery.TowerFoot;
            for(int i=0;i<24;i++)
                if(State.Ground(foot+Quaternion.Euler(0,i*75,0)*Vector3.forward*far,out var floor) && NavMesh.SamplePosition(floor,out var hit,2,NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(hit.position,foot,NavMesh.AllAreas,passage) && passage.status==NavMeshPathStatus.PathComplete) return hit.position;
            return default;
        }

        // Up there, his 70 seconds not begun yet, and the wolf 25 m from the ladder. It ends with the first blow.
        // Has he heard something there, he looks around and finds him at once. Otherwise he has to smell him first.
        IEnumerator Besieged(WerewolfAI wolf,Vector3 stand,bool heard=true)
        {
            NoKnock();
            // As at dusk. After a chase from here to the cabin he would be busy with its door.
            Inside();
            Unbitten();
            guarded=true;
            Hunt.Calm();
            Hunt.Night(Day.CurrentDay,false,false);
            yield return Until("the howl is over",12,()=>Hunt.Out.Any() && Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling),()=>string.Join(", ",Hunt.Out.Select(How)));
            wolf=Wolf;
            Body.Heal(9);
            FreeHand();
            Warp(stand);
            Lamp(false);
            yield return Frames(6);
            Need("he stands on the tower",Aloft && Me.IsGrounded,$"{Spot3(Feet)}, grounded {Me.IsGrounded}");
            (smelled?.GetValue(Hunt) as IDictionary)?.Clear();
            var from=BeforeTheTower(25);
            Need("there is a way to the ladder",from!=default && (heard ? Bring(wolf,from) : wolf.GetComponent<NavMeshAgent>().Warp(from)));
            Physics.SyncTransforms();
            Check("he gets to the place before the ladder",Hunt.Treed(wolf,out var step,out _),FormattableString.Invariant($"{Flat(step,Rungs):0.00} m from it"));
            int blows=Noise("DoorBreak"),since=said.Count;
            float t=0,works=-1;
            while(t<500 && Noise("DoorBreak")==blows)
            {
                if(works<0 && Hunt.Out.Any(w=>w.Shakes)) { works=t; Measure("the tower: at the ladder after",t,"s"); }
                t+=Time.deltaTime;
                yield return null;
            }
            Need("he shakes the ladder",Noise("DoorBreak")>blows,FormattableString.Invariant($"after {t:0} s: ")+string.Join(", ",Hunt.Out.Select(How)));
            Measure(heard ? "the tower: he has heard something, the first blow after" : "the tower: nobody made a sound, the first blow after",t,"s");
            Check("not at once, there is time to look around",t>(heard ? 5 : 70),$"{t:0} s");
            yield return Frames(3);
            Spoke("the one up there is told",since);
        }

        // One at the ladder, the other one 20 m away. He hears every blow, and keeps out of the way.
        IEnumerator TheOtherOne()
        {
            if(Hunt.Out.Count()<2) { Note("only one hunts tonight"); yield break; }
            yield return Besieged(Wolf,perch);
            var first=Hunt.Out.FirstOrDefault(w=>w.Shakes);
            var other=Hunt.Out.FirstOrDefault(w=>w!=first);
            Need("two of them",first && other);
            var to=State.Scenery.TowerFoot;
            for(int i=0;i<16;i++) if(NavMesh.SamplePosition(to+Quaternion.Euler(0,i*67,0)*Vector3.forward*20,out var hit,2,NavMesh.AllAreas) && other.GetComponent<NavMeshAgent>().Warp(hit.position)) break;
            float near=999,beside=0;
            for(float t=0;t<34 && first.Shakes;t+=Time.deltaTime)
            {
                float d=Flat(first.transform.position,other.transform.position);
                near=Mathf.Min(near,d);
                if(d<2.2f) beside+=Time.deltaTime;
                yield return null;
            }
            Check("the other one does not stand inside him",beside<4,FormattableString.Invariant($"{beside:0} s nearer than 2.2 m, {near:0.0} m at the nearest, ")+How(other));
        }

        IEnumerator ShakenDown()
        {
            var hatch=Device(State.Key(Kind.Lookout,"hatch"));
            Need("somebody can stand on the tower",Reach(hatch,out var spot)>0);
            perch=spot.foot;
            yield return Besieged(Wolf,perch,false);
            var wolf=Hunt.Out.FirstOrDefault(w=>w.Shakes);
            Need("one of them has the ladder",wolf);
            Same("only one of them",Hunt.Out.Count(w=>w.Shakes),1);
            var to=Rungs-wolf.transform.position;
            to.y=0;
            Check("he stands before it",to.magnitude is >.9f and <1.9f && Vector3.Angle(to,wolf.transform.forward)<35,FormattableString.Invariant($"{to.magnitude:0.00} m away, turned {Vector3.Angle(to,wolf.transform.forward):0} degrees from it"));
            int blows=Noise("DoorBreak"),hits=State.TestData.hits,told=said.Count;
            string warning=said.LastOrDefault();
            guarded=false;
            Body.Heal(9);
            int hearts=Body.CurrentHearts;
            float t=0;
            while(t<60 && Hull.enabled && Aloft)
            {
                t+=Time.deltaTime;
                if(t>CampaignRules.TowerHold-3) Slow();                     // the screen counts real seconds
                yield return null;
            }
            Around("he holds out up there for",t,CampaignRules.TowerHold-1.2f,3);
            Measure("the tower: blows until the last one",Noise("DoorBreak")-blows);
            Same("nobody is bitten through the boards",State.TestData.hits,hits);
            Same("he is told once, not again just before he falls",said.Skip(told).Count(s=>s==warning),0);
            yield return Falls("he is thrown off",hearts,true);
            Quick();
            // And now he is after him.
            guarded=true;
            yield return Until("the wolf goes for him",12,()=>Notices(wolf) || State.TestData.hits>hits,()=>How(wolf));
            yield return WalksOff("after the fall");
        }

        bool Landed => Hull.enabled && Me.IsGrounded && !Aloft && State.Ground(Feet,out var floor) && Feet.y-floor.y<.6f;

        // From the last blow until he stands on the ground, and whether he stands there in one piece.
        IEnumerator Falls(string what,int hearts,bool real=false)
        {
            float top=Feet.y,dark=0,t=0;
            while(t<8 && !Landed)
            {
                t+=Time.deltaTime;
                top=Mathf.Max(top,Feet.y);
                dark=Mathf.Max(dark,Dark());
                yield return null;
            }
            State.Ground(Feet,out var floor);
            Need(what,Landed,FormattableString.Invariant($"after {t:0.0} s at {Spot3(Feet)}, {Feet.y-floor.y:0.0} m above the ground, capsule {Hull.enabled}, grounded {Me.IsGrounded}"));
            Measure("the tower: from the last blow to the ground",t,"s");
            Check($"{what}: beside the ladder, in nothing",Flat(Feet,Rungs) is >.6f and <4 && Mathf.Abs(Feet.y-floor.y)<.45f && Amiss()=="",FormattableString.Invariant($"{Flat(Feet,Rungs):0.0} m from it, {Feet.y-floor.y:0.00} m above the ground {Amiss()}"));
            if(real) Check($"{what}: it was dark for the moment",dark>.8f,dark);
            if(NetworkServer.active || !NetworkClient.active) Same($"{what}: it costs a heart",Body.CurrentHearts,hearts-1);
            else yield return Soon($"{what}: it costs a heart, the host has heard of it",2,()=>Body.CurrentHearts<hearts,()=>Body.CurrentHearts);
            yield return Soon($"{what}: he can see again",3,()=>Dark()<=.01f,()=>Dark());
            Check($"{what}: he may move",Me.IsMovementEnabled && Hull.enabled && !Body.IsDead);
        }

        IEnumerator WalksOff(string what)
        {
            if(!CampaignKeys.Listened) yield break;
            var from=Feet;
            float t=0;
            CampaignKeys.On=true;
            Me.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(Feet-State.SiteOf(Kind.Lookout).transform.position,Vector3.up));
            CampaignKeys.Stick=Vector2.up;
            while(t<4 && Flat(from,Feet)<2) { t+=Time.deltaTime; yield return null; }
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Check($"{what} he walks away",Flat(from,Feet)>=2,FormattableString.Invariant($"{Flat(from,Feet):0.0} m in {t:0.0} s"));
        }

        IEnumerator DownInTime()
        {
            yield return Besieged(Wolf,perch);
            var wolf=Hunt.Out.FirstOrDefault(w=>w.Shakes);
            yield return Wait(20);
            Check("he still stands up there",Aloft && wolf && wolf.Shakes,How(wolf));
            guarded=true;
            Use(State.Key(Kind.Lookout,"hatch"));
            yield return Until("he climbs down",6,()=>!Aloft && !State.Scenery.Climbing);
            Check("he stands at its foot",Hull.enabled && Me.IsMovementEnabled && Amiss()=="",$"{Spot3(Feet)} {Amiss()}");
            Measure("the tower: between him and the wolf at the foot",Flat(wolf.transform.position,Feet),"m");
            yield return Until("the wolf lets go of it",2,()=>!Hunt.Out.Any(w=>w.Shakes),()=>How(wolf));
            // The forty seconds would be over by now.
            float high=0;
            for(float t=0;t<26;t+=Time.deltaTime)
            {
                if(State.Ground(Feet,out var floor)) high=Mathf.Max(high,Feet.y-floor.y);
                yield return null;
            }
            Check("nobody is thrown any more",high<1.4f,FormattableString.Invariant($"{high:0.0} m above the ground at most"));
            Check("and nobody shakes an empty tower",!Hunt.Out.Any(w=>w.Shakes));
        }

        IEnumerator FlareFromAbove()
        {
            yield return Besieged(Wolf,perch);
            var wolf=Hunt.Out.FirstOrDefault(w=>w.Shakes);
            Need("a flare in the hand",Hold("Flare") && Pick("Flare"));
            Aim(wolf);
            yield return null;
            Click();
            yield return Until("it blinds him from above",3,()=>wolf.CurrentState==WerewolfState.Stunned,()=>How(wolf));
            Check("he has let go of the ladder",!wolf.Shakes);
            float t=0;
            while(t<30 && Aloft && Hull.enabled) { t+=Time.deltaTime; yield return null; }
            Check("the forty seconds begin anew",Aloft && t>=30,FormattableString.Invariant($"thrown off {t:0} s after the flare, ")+How(wolf));
        }

        IEnumerator EyesAtTheGlass()
        {
            string glass=State.Key(Kind.Lookout,"glass");
            Need("somebody can stand at the glass",Reach(Device(glass),out var spot)>0);
            yield return Besieged(Wolf,spot.foot);
            guarded=false;
            Body.Heal(9);
            int hearts=Body.CurrentHearts;
            Look(Device(glass).transform.position+Vector3.up);
            Use(glass);
            yield return Wait(.6f);
            Need("his eyes are at the glass",State.Peering && Eye.fieldOfView<20,$"peering {State.Peering}, view {Eye.fieldOfView:0}");
            float t=0;
            while(t<60 && Hull.enabled && Aloft) { t+=Time.deltaTime; yield return null; }
            yield return Falls("away from the glass",hearts);
            guarded=true;
            yield return Until("he sees with his own eyes",2,()=>!State.Peering && Eye.fieldOfView>40,()=>$"peering {State.Peering}, view {Eye.fieldOfView:0}");
        }

        // The menu stops the time of somebody who plays alone, in the middle of the fall.
        IEnumerator PauseAtTheLast()
        {
            if(!CampaignKeys.Listened) { Note("not tried, the keys are not ours"); yield break; }
            foreach(float at in new[]{0f,.2f,.7f})
            {
                yield return Besieged(Wolf,perch);
                Body.Heal(9);
                float t=0;
                while(t<60 && Hull.enabled && Aloft) { t+=Time.deltaTime; yield return null; }
                yield return Wait(at);
                paused=true;                                                // the test does not touch the time either
                CampaignKeys.On=true;
                CampaignKeys.Strike(KeyCode.Escape);
                yield return Frames(4);
                Check(FormattableString.Invariant($"{at} s after the last blow the menu is open and time stands"),CampaignMenu.Open && Time.timeScale==0,$"open {CampaignMenu.Open}, time {Time.timeScale}");
                var hung=Feet;
                yield return Rest(1);
                Check("nothing moves meanwhile",Vector3.Distance(hung,Feet)<.01f,$"{Spot3(hung)} then {Spot3(Feet)}");
                CampaignKeys.Strike(KeyCode.Escape);
                yield return Frames(4);
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                paused=false;
                Check("time runs again",!CampaignMenu.Open && Time.timeScale>0,$"open {CampaignMenu.Open}, time {Time.timeScale}");
                t=0;
                while(t<8 && !Landed) { t+=Time.deltaTime; yield return null; }
                Check("the fall goes on to the ground",Landed && Amiss()=="",$"{Spot3(Feet)}, up {Aloft}, capsule {Hull.enabled}, grounded {Me.IsGrounded} {Amiss()}");
                yield return Soon("and he can see again",3,()=>Dark()<=.01f,()=>Dark());
                Check("and may move",Me.IsMovementEnabled);
            }
        }

        // --- for two ---------------------------------------------------------------------------------------------------------

        // The guest is up there, the host far away. The blow comes from the host, the fall is the guest's own.
        IEnumerator HostTower()
        {
            if(!Day.IsNight) { Day.SetPaused(false); Day.ForceStartNight(); Day.SetPaused(true); }
            NoKnock();
            Inside();
            friendGuarded=false;
            foreach(var w in Hunt.Out) Away(w);
            Flag("dusk");
            yield return Meet("on-tower",90);
            yield return Soon("the host sees him up there",5,()=>State.Scenery.OnTower(Friend.transform.position),()=>Friend.transform.position);
            Friend.Heal(9);
            yield return Soon("somebody hunts",30,()=>Hunt.Out.Any() && Wolf.CurrentState is not (WerewolfState.Howling or WerewolfState.Stunned),()=>How(Wolf));
            var from=BeforeTheTower(25);
            var wolf=Wolf;
            Need("there is a way to the ladder",from!=default && Bring(wolf,from));
            yield return Soon("he shakes the ladder of the guest",60,()=>wolf.Shakes,()=>How(wolf));
            int hearts=Friend.CurrentHearts;
            Flag("shaking",hearts.ToString());
            double since=Time.timeAsDouble;
            yield return Soon("the host sees him fall",60,()=>Friend.transform.position.y<State.Scenery.TowerFoot.y+2.2f,()=>How(wolf));
            Around("after forty seconds and his way to it",Time.timeAsDouble-since,CampaignRules.TowerHold+5,5);
            wolf.ApplyFlareBlind(12,12);
            yield return Soon("it costs the guest a heart",3,()=>Friend.CurrentHearts==hearts-1,()=>Friend.CurrentHearts);
            yield return Meet("landed",60);
            Friend.Heal(9);
        }

        IEnumerator GuestTower()
        {
            yield return Meet("dusk",60);
            yield return Soon("it is night here, too",20,()=>Day.IsNight);
            Need("somebody can stand on the tower",Reach(Device(State.Key(Kind.Lookout,"hatch")),out var spot)>0);
            Lamp(false);
            Warp(spot.foot);
            yield return Rest(1);
            Need("he stands on the tower",Aloft && Me.IsGrounded,$"{Spot3(Feet)}, grounded {Me.IsGrounded}");
            Flag("on-tower");
            int hearts=0,since=said.Count;
            yield return Meet("shaking",120,t=>hearts=int.Parse(t));
            yield return Soon("the guest is told",14,()=>said.Count>since);
            yield return Soon("the last blow takes the guest over the edge",60,()=>!Hull.enabled || !Aloft);
            yield return Falls("the guest is thrown off",hearts,true);
            yield return WalksOff("after the fall");
            Flag("landed");
        }
    }
}
