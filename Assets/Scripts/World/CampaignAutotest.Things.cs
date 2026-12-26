using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Pictures of the cabin from within and without, by day and at night, and of a few things as a player meets them.
    // The things one by one are in "look". tools/soft.py draws both without the graphics card.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Things()
        {
            Slow();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("a picture",60,Film(1280,720));
            yield return Do("the cabin by day",900,CabinAlbum(false));
            yield return Do("the cabin from outside",900,ShellAlbum());
            yield return Do("in the forest",900,ForestAlbum());
            yield return Do("the cabin at night",900,CabinAlbum(true));
            yield return Do("the yard at night",900,YardAlbum());
            yield return Do("leave",300,LeaveIfInside());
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

        // From one thing toward another, at the height of the eyes, with the door shut.
        IEnumerator CabinAlbum(bool night)
        {
            yield return Hour(night,night ? .55f : .38f);
            if(night) FenceOn();
            Inside();
            yield return Rest(2);
            string when=night ? "night" : "day";
            int n=night ? 30 : 1;
            foreach(var (from,to) in new[]{("door","bunk"),("stove","map"),("bunk","door"),("map","stove"),("safe","radio")})
            {
                string name=$"t{n++:00}_{when}_{from}_to_{to}";
                var target=Device(State.Home.Socket(to));
                if(!Check(name+": both are there",Device(State.Home.Socket(from)) && target)) continue;
                // At the door, but inside.
                var door=Device(State.Home.Socket("door"));
                Vector3 foot=door.ClosedAt+door.Inward*.9f;
                if(from!="door") { if(!Check(name+": somebody can stand there",Reach(Device(State.Home.Socket(from)),out var spot)>0)) continue; foot=spot.foot; }
                yield return Shoot(name,foot+Vector3.up*1.62f,Shape(target.GetComponentInParent<IInteractable>()).center+Vector3.up*.25f,70,.6f);
            }
            yield return Before($"t{n++:00}_{when}_the_bunk",State.Home.Socket("bunk"),58,.8f);
            // What he sees who lies there. The clock has to run for that.
            Day.SetPaused(false);
            Use(State.Home.Socket("bunk"));
            for(float t=0;t<1.6f && State.Lies(Me);t+=Time.deltaTime) yield return null;
            if(Check("he lies there",State.Lies(Me),said.Count>0 ? said[^1] : "")) yield return Screened($"t{n++:00}_{when}_on_the_pillow");
            if(State.Lies(Me)) State.Use(State.Home.Socket("bunk"),Me.gameObject);
            Day.SetPaused(true);
            yield return Frames(3);
        }

        IEnumerator ShellAlbum()
        {
            yield return Hour(false,.38f);
            var home=State.Home.transform;
            var middle=home.position+Vector3.up*1.9f;
            int n=10;
            foreach(var (side,turn) in new[]{("front",180f),("right",90f),("back",0f),("left",270f)})
                yield return Shoot($"t{n++}_{side}",Tripod(middle,11,home.eulerAngles.y+turn,1.7f,3),middle,62,.6f);
            // Close to the logs, where a seam or a stretched texture shows.
            var corner=home.TransformPoint(3.1f,1.5f,-3.1f);
            yield return Shoot($"t{n++}_corner",corner+(corner-middle).normalized*1.7f+Vector3.up*.3f,corner,52,.6f);
        }

        IEnumerator ForestAlbum()
        {
            var tower=State.SiteOf(Kind.Lookout).transform.position;
            yield return Shoot("t16_tower",Tripod(tower+Vector3.up*3,15,40,1.7f,2),tower+Vector3.up*5,58,.6f);
            string glass=State.Key(Kind.Lookout,"glass");
            if(Reach(Device(glass),out var spot)>0)
            {
                var way=Vector3.ProjectOnPlane(Device(glass).transform.position-spot.foot,Vector3.up).normalized;
                yield return Shoot("t17_over_the_rail",spot.foot+Vector3.up*1.66f,spot.foot+Vector3.up*1.2f+way*12,66,.6f);
            }
            // How a player meets a trap: from some steps away, in the grass.
            string trap=Traps(CampaignState.Armed).FirstOrDefault();
            if(Check("a trap lies in the grass",trap!=null))
            {
                var at=State.PoseOf(trap).position;
                yield return Shoot("t18_trap_from_afar",Tripod(at+Vector3.up*.3f,5.5f,State.PoseOf(trap).rotation.eulerAngles.y+30,1.62f,.4f),at,58,.6f);
            }
            yield return Before("t19_trader",State.Key(Kind.Shelter,"buyer"),58,.8f);
            yield return Before("t20_stove_in_the_village",State.Key(Kind.Settlement,"kitchen"),58,.8f);
        }

        IEnumerator YardAlbum()
        {
            var home=State.Home.transform;
            var gate=State.Scenery.Gates[0];
            State.TestLevel(CampaignRules.Flood,1);
            yield return Rest(2);
            yield return Shoot("t40_yard_light",gate.position+gate.rotation*new Vector3(1.4f,1.7f,-1.5f),home.position+Vector3.up*2,64,.6f);
            yield return Shoot("t41_yard_light_from_the_road",gate.position+gate.rotation*new Vector3(1.2f,1.7f,12),gate.position+Vector3.up*1.8f,58,.6f);
            State.TestLevel(CampaignRules.Flood,0);
            yield return Rest(2);
            yield return Shoot("t42_without_it",gate.position+gate.rotation*new Vector3(1.4f,1.7f,-1.5f),home.position+Vector3.up*2,64,.6f);
        }
    }
}
