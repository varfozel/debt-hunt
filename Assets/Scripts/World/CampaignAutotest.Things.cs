using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Pictures of single things, for judging their models and places. tools/soft.py draws them without the graphics card.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Things()
        {
            Slow();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("a picture",60,Film(1280,720));
            yield return Do("the safe",120,SafeAlbum());
            yield return Do("bell and binoculars",120,PlaceAlbum());
            yield return Do("traps",90,TrapAlbum());
            yield return Do("fittings of the cabin",150,FittingAlbum());
            yield return Do("day 2: the crate",120,FindAlbum(CampaignState.Crate,"t10_crate"));
            yield return Do("day 3: the backpack",120,FindAlbum(CampaignState.Pack,"t12_pack"));
            yield return Do("yard light",150,NightThings());
        }

        // As somebody sees it who stands before it.
        IEnumerator Before(string name,string id,float view=50,float back=0)
        {
            var d=Device(id);
            if(!Check(name+": it is there",d) || !Check(name+": somebody can stand before it",Reach(d,out var spot)>0)) yield break;
            var eye=spot.foot+Vector3.up*1.62f;
            var away=Vector3.ProjectOnPlane(eye-spot.aim,Vector3.up).normalized;
            if(back>0 && !Physics.SphereCast(eye,.2f,away,out _,back+.2f,~0,QueryTriggerInteraction.Ignore)) eye+=away*back;
            yield return Shoot(name,eye,Shape(d.GetComponentInParent<IInteractable>()).center,view);
        }

        IEnumerator SafeAlbum()
        {
            yield return Hour(false,.38f);
            string safe=State.Home.Socket("safe");
            yield return Before("t01_safe_shut",safe,56,.7f);
            for(int k=0;k<4;k++) State.TestLevel("note/"+(int)State.DigitAt(k),1);
            Use(safe);
            yield return Wait(4);
            yield return Before("t02_safe_open",safe,56,.7f);
        }

        IEnumerator PlaceAlbum()
        {
            var bell=Device(State.Key(Kind.Settlement,"bell")).transform.position;
            yield return Shoot("t03_bell",Tripod(bell+Vector3.up*1.6f,5.5f,20,1.6f,1),bell+Vector3.up*1.5f,54);
            string glass=State.Key(Kind.Lookout,"glass");
            yield return Before("t04_binoculars",glass,60,.6f);
            if(Reach(Device(glass),out var spot)>0)
            {
                var way=Vector3.ProjectOnPlane(Device(glass).transform.position-spot.foot,Vector3.up).normalized;
                yield return Shoot("t05_over_the_rail",spot.foot+Vector3.up*1.66f,spot.foot+Vector3.up*1.2f+way*12,66);
            }
            var tower=State.SiteOf(Kind.Lookout).transform.position;
            yield return Shoot("t06_tower",Tripod(tower+Vector3.up*3,15,40,1.7f,2),tower+Vector3.up*5,58);
        }

        IEnumerator TrapAlbum()
        {
            string trap=Traps(CampaignState.Armed).FirstOrDefault();
            Need("a trap lies in the grass",trap!=null);
            var at=State.PoseOf(trap).position;
            var eye=Tripod(at+Vector3.up*.3f,2.4f,State.PoseOf(trap).rotation.eulerAngles.y+30,1.6f,.4f);
            yield return Shoot("t07_trap_open",eye,at+Vector3.up*.08f,46);
            // How a player meets it.
            yield return Shoot("t08_trap_from_afar",at+(eye-at).normalized*6+Vector3.up*1.1f,at,58);
            State.TestLevel(trap,CampaignState.Snapped);
            yield return Wait(.5f);
            yield return Shoot("t09_trap_shut",eye,at+Vector3.up*.08f,46);
        }

        IEnumerator FittingAlbum()
        {
            foreach(var f in CampaignRules.Fittings) State.TestLevel(f.id,1);
            Inside();
            yield return Wait(1);
            var door=Device(State.Home.Socket("door"));
            yield return Shoot("t20_door_braces",door.ClosedAt+door.Inward*2.3f+Vector3.up*1.55f,door.ClosedAt+Vector3.up*1.1f,62);
            var wires=State.Scenery.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("DH_TINS")).ToArray();
            if(Check("cans hang on the fence",wires.Length>0,wires.Length))
            {
                var wire=wires[wires.Length/2].position;
                var home=State.Home.transform.position;
                var outward=Vector3.ProjectOnPlane(wire-home,Vector3.up).normalized;
                foreach(var (name,way) in new[]{("t21_cans_outside",outward),("t22_cans_inside",-outward)})
                    yield return Shoot(name,wire+way*3.2f+Vector3.up*.9f,wire+Vector3.up*.1f,56);
            }
            Use(door.id);
            yield return Wait(.5f);
        }

        IEnumerator FindAlbum(string id,string name)
        {
            yield return Hour(true,.9f);
            yield return Hour(false,.38f);
            if(!Check(id+" lies there",(int)State.Level(id)==1,$"day {Day.CurrentDay}, level {State.Level(id)}")) yield break;
            var at=State.PoseOf(id).position;
            // From far away, so that no crow minds.
            yield return Shoot(name+"_from_afar",Tripod(at+Vector3.up*.4f,14,30,1.7f,.8f),at+Vector3.up*.4f,24);
            yield return Shoot(name+"_near",Tripod(at+Vector3.up*.4f,3,60,1.6f,.6f),at+Vector3.up*.3f,54);
            Use(id);
            yield return Wait(1);
            yield return Shoot(name+"_searched",Tripod(at+Vector3.up*.4f,3,60,1.6f,.6f),at+Vector3.up*.3f,54);
        }

        IEnumerator NightThings()
        {
            yield return Hour(true,.45f);
            FenceOn();
            yield return Wait(3);
            var home=State.Home.transform;
            var gate=State.Scenery.Gates[0];
            yield return Shoot("t30_yard_light",gate.position+gate.rotation*new Vector3(1.4f,1.7f,-1.5f),home.position+Vector3.up*2,64);
            yield return Shoot("t31_yard_light_outside",gate.position+gate.rotation*new Vector3(1.2f,1.7f,12),gate.position+Vector3.up*1.8f,58);
            State.TestLevel(CampaignRules.Flood,0);
            yield return Wait(2);
            yield return Shoot("t32_without_it",gate.position+gate.rotation*new Vector3(1.4f,1.7f,-1.5f),home.position+Vector3.up*2,64);
        }
    }
}
