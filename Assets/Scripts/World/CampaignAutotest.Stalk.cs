using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // From a distance he does not come running. He circles whom he has found, and what that one does decides the rest: a lamp in his
    // face holds him off, a turned back, a runner and whoever comes too close draw him. And two things that keep him away from the yard.
    internal sealed partial class CampaignAutotest
    {
        static readonly FieldInfo notYet=typeof(WerewolfAI).GetField("nextStalk",BindingFlags.NonPublic|BindingFlags.Instance);
        static bool Stalks(WerewolfAI w) => w.CurrentState==WerewolfState.Stalking;
        static bool Comes(WerewolfAI w) => w.CurrentState is WerewolfState.Alert or WerewolfState.Chase;

        // By itself, for whoever changes how he moves: tools/autotest.sh stalk.
        IEnumerable<Step> Prowl()
        {
            Quick();
            OpenTrack();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the hunt is ready",10,HuntIsReady());
            yield return Must("day 2",60,ToDay(2));
            yield return Must("night 2",60,Evening());
            foreach(var step in Stalking()) yield return step;
            yield return Do("the record of the wolves",10,Record(1));
        }

        IEnumerable<Step> Stalking()
        {
            yield return Do("he circles: a lamp in his face holds him",300,HeldByLight());
            yield return Do("he circles: under the lamp he gives way",300,GivesGround());
            yield return Do("he circles: a turned back",300,TurnsHisBack());
            yield return Do("he circles: a runner",300,RunsFromHim());
            yield return Do("he circles: out of sight",300,OutOfSight());
            yield return Do("he circles: junk turns his head",300,JunkAside());
            yield return Do("he circles: ducked in the dark",300,DucksAway());
        }

        // So many metres apart on a clear line, face to face, and he has begun to circle. Behind the player there is as much room as he needs.
        IEnumerator Found(WerewolfAI wolf,float apart,float room=0)
        {
            Need("his patience can be set back",notYet!=null);
            yield return Peace(wolf);
            Away(wolf);
            yield return Clearing(apart+room);
            var line=Vector3.ProjectOnPlane(here-there,Vector3.up).normalized;
            if(room>0)
            {
                Need("there is ground on the line",State.Ground(there+line*apart,out var foot));
                Warp(foot);
            }
            notYet.SetValue(wolf,0f);
            Need("he stands there",Bring(wolf,there));
            for(float t=0;t<4 && !Notices(wolf);t+=Time.deltaTime) { Aim(wolf); Lamp(true); yield return null; }
            Need("he circles whom he has found",Stalks(wolf),How(wolf));
        }

        IEnumerator HeldByLight()
        {
            var wolf=Wolf;
            yield return Found(wolf,14);
            float near=999,t=0;
            int hits=State.TestData.hits;
            for(;t<9 && Stalks(wolf);t+=Time.deltaTime)
            {
                Aim(wolf);
                near=Mathf.Min(near,Flat(wolf.transform.position,Feet));
                yield return null;
            }
            Check("whoever keeps the light on him is left alone for a while",t>=9,$"{t:0.0} s, {How(wolf)}");
            Check("and he keeps his distance",near>6.5f,$"{near:0.0} m");
            for(;t<45 && Stalks(wolf);t+=Time.deltaTime) { Aim(wolf); yield return null; }
            Check("his patience has an end",!Stalks(wolf),$"{t:0} s, {How(wolf)}");
            Measure("he waited under the lamp for",t,"s");
            Note($"then: {wolf.CurrentState}");
            if(wolf.CurrentState!=WerewolfState.RetreatAfterHit) yield break;
            float from=Flat(wolf.transform.position,Feet);
            yield return Wait(4);
            Check("he thinks better of it and goes",Flat(wolf.transform.position,Feet)>from+6,$"{from:0} m, {How(wolf)}");
            Same("without a bite",State.TestData.hits,hits);
        }

        IEnumerator GivesGround()
        {
            var wolf=Wolf;
            yield return Found(wolf,12);
            var stood=wolf.transform.position;
            var line=Vector3.ProjectOnPlane(stood-Feet,Vector3.up).normalized;
            float t=0;
            for(;t<9 && Stalks(wolf);t+=Time.deltaTime)
            {
                Aim(wolf);
                Nearer(wolf,2.2f,7.5f);
                yield return null;
            }
            float back=Vector3.Dot(wolf.transform.position-stood,line);
            Check("under the lamp he gives way to whoever walks up to him",back>1.5f && Stalks(wolf),$"{back:0.0} m in {t:0.0} s, {How(wolf)}");
            Lamp(false);
            for(t=0;t<9 && Stalks(wolf);t+=Time.deltaTime)
            {
                Aim(wolf);
                Nearer(wolf,2.2f,3.6f);
                yield return null;
            }
            float close=Flat(wolf.transform.position,Feet);
            Check("in the dark nobody comes that close",Comes(wolf) && close is >2.5f and <6,$"{close:0.0} m after {t:0.0} s, {How(wolf)}");
        }

        // Toward him, but no closer than that.
        void Nearer(WerewolfAI wolf,float pace,float until)
        {
            var way=Vector3.ProjectOnPlane(wolf.transform.position-Feet,Vector3.up);
            Hull.Move(((way.magnitude>until ? way.normalized*pace : Vector3.zero)+Vector3.down*3)*Time.deltaTime);
        }

        IEnumerator TurnsHisBack()
        {
            var wolf=Wolf;
            yield return Found(wolf,13);
            for(float t=0;t<2;t+=Time.deltaTime) { Aim(wolf); yield return null; }
            Need("as long as he is looked at he only looks back",Stalks(wolf),How(wolf));
            float turned=0;
            while(turned<8 && !Comes(wolf))
            {
                Look(Feet+Vector3.ProjectOnPlane(Feet-wolf.transform.position,Vector3.up)+Vector3.up*1.6f);
                turned+=Time.deltaTime;
                yield return null;
            }
            Check("a turned back draws him",Comes(wolf),$"{turned:0.0} s, {How(wolf)}");
            Around("after a second and a half",turned,1.7,.7);
        }

        IEnumerator RunsFromHim()
        {
            var wolf=Wolf;
            yield return Found(wolf,10,16);
            var line=Vector3.ProjectOnPlane(here-there,Vector3.up).normalized;
            float t=0;
            for(;t<1.6f && Stalks(wolf);t+=Time.deltaTime)
            {
                Aim(wolf);
                Hull.Move((line*3.4f+Vector3.down*3)*Time.deltaTime);
                yield return null;
            }
            Check("whoever backs away with the lamp on him is not attacked",t>=1.6f,$"{t:0.0} s, {How(wolf)}");
            for(t=0;t<2 && !Comes(wolf);t+=Time.deltaTime)
            {
                Hull.Move((line*7+Vector3.down*3)*Time.deltaTime);
                yield return null;
            }
            Check("a runner draws him at once",Comes(wolf) && t<1.4f,$"{t:0.0} s, {How(wolf)}");
        }

        IEnumerator OutOfSight()
        {
            var wolf=Wolf;
            yield return Found(wolf,14);
            var stood=Feet;
            Inside();
            float t=0;
            while(t<9 && Stalks(wolf)) { t+=Time.deltaTime; yield return null; }
            Same("he looks for whoever is suddenly gone",wolf.CurrentState,WerewolfState.Search);
            Around("after a few seconds",t,4,1);
            if(lastSeen!=null) Check("where he saw him last",Flat((Vector3)lastSeen.GetValue(wolf),stood)<6,$"{Flat((Vector3)lastSeen.GetValue(wolf),stood):0.0} m from it");
        }

        // "Throw scrap or tools and it will go and look where they land." In the dark, and also with the lamp on him.
        IEnumerator JunkAside()
        {
            foreach(bool lamp in new[]{false,true})
            {
                var wolf=Wolf;
                string how=lamp ? "under the lamp" : "in the dark";
                yield return Found(wolf,12);
                EmptyPockets();
                Hold("Loot_ScrapMetal");
                Lamp(lamp);
                var before=OnGround();
                var line=Vector3.ProjectOnPlane(wolf.transform.position-Feet,Vector3.up).normalized;
                Look(Eye.transform.position+Quaternion.Euler(0,70,0)*line*9+Vector3.up*1.6f);
                int heard=Noise("Thrown");
                Click();
                yield return null;
                var thrown=Fresh(before);
                Need(how+": it flies",thrown);
                var lies=thrown.transform.position;
                for(float t=0;t<3 && Noise("Thrown")==heard;t+=Time.deltaTime) { Aim(wolf); yield return null; }
                if(Check(how+": he turns to where it came down",wolf.CurrentState==WerewolfState.Investigate,How(wolf)) && goesTo!=null)
                    Check(how+": and goes there",Flat((Vector3)goesTo.GetValue(wolf),lies)<8,$"{Flat((Vector3)goesTo.GetValue(wolf),lies):0.0} m from it");
                float looks=0;
                for(;looks<8 && wolf.CurrentState==WerewolfState.Investigate;looks+=Time.deltaTime) { Aim(wolf); yield return null; }
                Measure($"a crash holds him, {how}",looks,"s");
                Check(how+": long enough to get away",looks>2,$"{looks:0.0} s, {How(wolf)}");
            }
        }

        IEnumerator DucksAway()
        {
            if(!CampaignKeys.Listened) { Note("not tried without DHTEST"); yield break; }
            var wolf=Wolf;
            yield return Found(wolf,15.5f);
            Lamp(false);
            CampaignKeys.On=true;
            CampaignKeys.Hold(KeyCode.LeftControl);
            float t=0;
            while(t<9 && Stalks(wolf)) { Aim(wolf); t+=Time.deltaTime; yield return null; }
            bool low=Me.IsCrouching;
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Need("he crouched",low);
            Same("whoever ducks in the dark is lost to him",wolf.CurrentState,WerewolfState.Search);
            Around("after a few seconds",t,4.3,1.2);
        }

        // --- the yard ------------------------------------------------------------------------------------------------------------------------

        // The generator hums and he comes to look. He stops outside the wire, and in the light of the yard still farther away.
        IEnumerator YardLit()
        {
            var wolf=Wolf;
            yield return Peace(wolf);
            var home=State.Home.transform.position;
            float ring=State.Scenery.Ring,had=State.Level(CampaignRules.Flood);
            FenceOn();
            float dark=999,lit=999;
            foreach(bool light in new[]{false,true})
            {
                State.TestLevel(CampaignRules.Flood,light ? 1 : 0);
                yield return Frames(2);
                for(int i=0;i<4;i++)
                {
                    for(int a=0;a<12;a++) if(Bring(wolf,home+Quaternion.Euler(0,i*90+a*7,0)*Vector3.forward*(ring+34))) break;
                    yield return Until("he walks on",12,()=>wolf.CurrentState==WerewolfState.Patrol,()=>How(wolf));
                    if(wolf.CurrentState!=WerewolfState.Patrol) continue;
                    NoiseSystem.EmitNoise(State.Scenery.GeneratorPosition,75,"GeneratorHum");
                    if(!Check("the hum of the generator calls him",wolf.CurrentState==WerewolfState.Investigate,How(wolf))) continue;
                    var goal=(Vector3)goesTo.GetValue(wolf);
                    float t=0;
                    while(t<25 && wolf.CurrentState==WerewolfState.Investigate && Flat(wolf.transform.position,goal)>2.6f) { t+=Time.deltaTime; yield return null; }
                    if(wolf.CurrentState!=WerewolfState.Investigate) { Note($"on his way: {How(wolf)}"); continue; }
                    float away=Flat(wolf.transform.position,home)-ring;
                    if(light) lit=Mathf.Min(lit,away); else dark=Mathf.Min(dark,away);
                }
            }
            State.TestLevel(CampaignRules.Flood,had);
            string power=State.Home.Socket("generator");
            if(State.On(CampaignState.Power)) State.Use(power,Near(power));
            Inside();
            Measure("nearest to the live wire at night",dark,"m");
            Measure("nearest to the live wire in the light of the yard",lit,"m");
            Check("the light of the yard keeps him farther away",lit is >6.5f and <30 && dark<lit-1.5f,$"{lit:0.0} m, without it {dark:0.0} m");
        }
    }
}
