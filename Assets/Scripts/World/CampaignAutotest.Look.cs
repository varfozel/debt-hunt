using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Pictures of the new things where they really stand: DebtHunt.exe -dhtest look
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Look()
        {
            Slow();
            yield return Must("start",1200,Enter(report.seed));
            yield return Must("a picture",120,Film(1280,720));
            yield return Do("by day",3600,LookByDay());
            yield return Do("from the bunk",900,LookFromBunk());
            yield return Do("the people",1800,LookAtPeople());
            yield return Do("at night",2400,LookByNight());
            yield return Do("the wolf",2400,LookAtWolf());
            yield return Do("leave",300,LeaveIfInside());
        }

        // The things hang on the scenery, on the door or on the fence.
        static Transform Named(string name) => GameObject.Find(name) is {} go ? go.transform : null;
        void Lay(string id,Vector3 at,float turn,int value)
        {
            State.TestLevel(id,0);
            State.TestLevel(id+"/x",at.x);
            State.TestLevel(id+"/y",at.y);
            State.TestLevel(id+"/z",at.z);
            State.TestLevel(id+"/r",turn);
            State.TestLevel(id,value);
        }

        IEnumerator LookByDay()
        {
            var home=State.Home.transform;
            var scenery=State.Scenery;
            yield return Hour(false,.4f);
            yield return Screened("l00_screen");
            yield return Portrait("l17_inside_day",home.TransformPoint(1.4f,.2f,-1.9f),home.TransformPoint(.7f,1.35f,2.1f),.5f);
            var safe=scenery.Safe;
            yield return Portrait("l01_safe",safe.position-safe.forward*1.45f+safe.right*.25f,safe.position+Vector3.up*.35f,.5f);
            State.TestLevel("base/safe",1);
            yield return Rest(2.2f);
            yield return Portrait("l02_safe_open",safe.position-safe.forward*1.45f+safe.right*.25f,safe.position+Vector3.up*.35f,.5f);

            foreach(string id in new[]{CampaignRules.Braces,CampaignRules.Tins,CampaignRules.Flood}) State.TestLevel(id,1);
            yield return Frames(3);
            var braces=Named("DH_BRACES_V01");
            Note("braces "+(braces ? home.InverseTransformPoint(braces.position).ToString("0.00") : "none"));
            if(braces) yield return Portrait("l03_braces",home.TransformPoint(.35f,.12f,-1.3f),braces.position+Vector3.up*1.1f,.5f);
            var tins=Named("DH_TINS_V01");
            if(tins) yield return Shoot("l04_tins",tins.TransformPoint(.9f,.75f,-2.6f),tins.position,58,.5f);
            yield return Shoot("l05_gable",home.TransformPoint(4,2.2f,-9),home.TransformPoint(0,2.6f,-3),50,.5f);

            var bell=scenery.Bell;
            if(bell) yield return Shoot("l06_bell",Tripod(bell.position+Vector3.up*1.3f,6,bell.eulerAngles.y+150,1.6f,1.3f),bell.position+Vector3.up*1.35f,52,.5f);
            else Note("no bell in this village");

            var tower=State.SiteOf(Kind.Lookout).transform;
            yield return Portrait("l07_binoculars",tower.TransformPoint(.25f,6.36f,1.3f),scenery.Binoculars.position+Vector3.up*.95f,.5f);
            string glass=State.devices.First(d=>d.Value.action==WorldDevice.Action.Glass).Key;
            Face(scenery.Binoculars.position+scenery.Binoculars.forward*40+Vector3.up*1.5f);
            State.Use(glass,Me.gameObject);
            yield return Until("the eyes are at the glass",240,()=>State.Peering);
            for(int i=0;i<4;i++) { Expose(); yield return null; }
            for(double end=Real+1.2;Real<end;) { Expose(); yield return null; }
            Expose();
            Develop(Path.Combine(Pictures,"l08_through_the_glass.jpg"));
            Warp(tower.TransformPoint(.25f,6.36f,1.3f)+Vector3.forward*.5f);
            yield return Until("the glass is down",240,()=>!State.Peering);
            yield return Frames(3);

            var trap=scenery.TrapBodies.FirstOrDefault(t=>t.gameObject.activeSelf);
            if(trap)
            {
                yield return Shoot("l09_trap",trap.position+new Vector3(1.1f,1.6f,1.5f),trap.position,50,.5f);
                State.TestLevel(CampaignState.TrapIds[System.Array.IndexOf(scenery.TrapBodies,trap)],CampaignState.Snapped);
                yield return Frames(2);
                yield return Shoot("l10_trap_shut",trap.position+new Vector3(1.1f,1.6f,1.5f),trap.position,50,.5f);
            }
            var road=Longest();
            var side=Vector3.Cross(Vector3.up,Along(road,64)-Along(road,60)).normalized;
            if(State.Ground(Along(road,60)+side*3.2f,out var beside))
            {
                Lay(CampaignState.Crate,beside,35,1);
                yield return Frames(2);
                yield return Shoot("l11_crate",Tripod(beside+Vector3.up*.4f,4.2f,Quaternion.LookRotation(-side).eulerAngles.y+25,1.6f,.8f),beside+Vector3.up*.35f,55,.5f);
            }
            if(State.Ground(Along(road,75)+side*24,out var deep))
            {
                Lay(CampaignState.Pack,deep,200,1);
                yield return Rest(1);
                yield return Shoot("l12_pack",Tripod(deep+Vector3.up*.4f,6.5f,Quaternion.LookRotation(-side).eulerAngles.y,1.6f,1),deep+Vector3.up*.4f,50,.5f);
            }
        }

        // His own view from the pillow: first the eyes are still open, then the hours run.
        IEnumerator LookFromBunk()
        {
            yield return Hour(false,.35f);
            FenceOn();
            string bunk=State.devices.First(d=>d.Value.action==WorldDevice.Action.Bunk).Key;
            var me=Near(bunk);
            Day.SetPaused(false);
            State.Use(bunk,me);
            yield return Until("he lies down",60,()=>State.Lies(Me));
            yield return Rest(.8f);
            yield return Screened("l15_bunk");
            yield return Rest(1.8f);
            yield return Screened("l16_bunk_asleep");
            Note("asleep "+State.Dozing+", the eyes at "+State.Home.transform.InverseTransformPoint(Eye.transform.position).ToString("0.00"));
            State.Use(bunk,me);
            yield return Until("he is up again",60,()=>!State.Lies(Me));
            Day.SetPaused(true);
        }

        // Everybody in a row on the road. They are only the models here, nobody plays them.
        IEnumerator LookAtPeople()
        {
            yield return Hour(false,.42f);
            var road=Longest();
            State.Ground(Along(road,40),out var spot);
            var ahead=Along(road,46)-Along(road,40);
            ahead.y=0;
            ahead.Normalize();
            var side=Vector3.Cross(Vector3.up,ahead);
            string[] all={"Debtor_1","Debtor_2","Debtor_3","Debtor_4","Collector"};
            var here=all.Where(CampaignKit.Has).ToArray();
            Note("models: "+string.Join(", ",here));
            var row=new List<GameObject>();
            for(int i=0;i<here.Length;i++)
            {
                var at=spot+ahead*4.6f+side*((i-(here.Length-1)/2f)*.95f);
                if(!State.Ground(at,out at)) continue;
                row.Add(Object.Instantiate(CampaignKit.Find(here[i]),at,Quaternion.LookRotation(-ahead)));
            }
            yield return Shoot("l20_people",spot+Vector3.up*1.55f,spot+ahead*4.6f+Vector3.up,52,1.2f);
            for(int i=0;i<row.Count;i++)
            {
                var at=row[i].transform.position;
                foreach(var other in row) other.SetActive(other==row[i]);
                yield return Shoot("l21_"+here[i],at-ahead*1.5f+side*.25f+Vector3.up*1.62f,at+Vector3.up*1.5f,38,.6f);
            }
            foreach(var one in row) Object.Destroy(one);
        }

        // Five looks at him, a second apart, in the light of the lamp. He does what he likes.
        IEnumerator LookAtWolf()
        {
            yield return Hour(true,.5f);
            Hunt.Night(3);                                              // the clock has just sent them home
            yield return Until("a wolf is out",30,()=>Wolf);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            guarded=true;
            yield return Clearing(8);
            Warp(here);
            Lamp(true);
            var wolf=Wolf;
            Need("he can stand there",Bring(wolf,there));
            for(int i=0;i<5;i++)
            {
                for(double end=Real+1.1;Real<end;) { Face(wolf.transform.position+Vector3.up*1.3f); Expose(); yield return null; }
                Expose();
                Develop(Path.Combine(Pictures,$"l3{i}_wolf.jpg"));
                Note(How(wolf));
            }
            Lamp(false);
        }

        IEnumerator LookByNight()
        {
            var home=State.Home.transform;
            yield return Hour(true,.45f);
            FenceOn();
            yield return Rest(2.5f);
            yield return Shoot("l13_yard_lights",Tripod(home.position+Vector3.up*1.6f,17,home.eulerAngles.y+200,1.8f,4),home.position+Vector3.up*1.6f,60,.8f);
            yield return Screened("l14_screen_night");
            yield return Portrait("l18_inside_night",home.TransformPoint(1.4f,.2f,-1.9f),home.TransformPoint(.7f,1.35f,2.1f),.8f);
        }
    }
}
