using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // What lies in the forest for a day only, and the radio that talks at night.
    public sealed partial class CampaignState
    {
        internal const string Crate="find/crate",Pack="find/pack";
        const int Closed=1,Emptied=2;
        const int OwnPackDay=3;
        static readonly string[] supplies={"Flare","Medkit","Canister","Trap","Flare","Axe"};

        // --- morning -----------------------------------------------------------------------------------

        // Something new on the days that have time for it. The last two are too short.
        void FindsAtDawn(int day)
        {
            SetLevel(Pack,0);
            SetLevel(Crate,0);
            if(day is <2 or >5 || game.CurrentRunState!=GameManager.RunState.Playing) return;
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Finds,day));
            // Day 2 the crate, day 3 the dead man, then one of each in an order that only this forest knows.
            bool crate=day==2 || day>3 && (day==4)==(data.recipe.Stream(WorldRecipe.Domain.Finds,99)%2==0);
            if(!Beside(rng,crate ? 2.6f : 26,crate ? 4 : 20,out var at,out string where)) return;
            string id=crate ? Crate : Pack;
            PutAt(id,at,rng.Next(360));
            SetLevel(id,Closed);
            Soon(CampaignRules.IsVisit(day) ? 34 : 27,crate ? $"Something fell off the collector's truck {where}. He will have it back by dusk." :
                $"Crows are calling in the forest {where}.",9);
        }

        void FindsAtDusk()
        {
            if((int)Level(Crate)==Closed) Soon(24,"The collector's man has fetched the crate.",5);
            SetLevel(Crate,0);
        }

        // A free place beside a road, and what the road connects.
        bool Beside(System.Random rng,float least,float spread,out Vector3 at,out string where)
        {
            at=default;
            where="";
            for(int attempt=0;attempt<120;attempt++)
            {
                var road=Grid.routes[rng.Next(Grid.routes.Length)];
                if(road.points.Length<10) continue;
                int j=rng.Next(4,road.points.Length-4);
                var side=Vector3.Cross(Vector3.up,road.points[j+1]-road.points[j-1]).normalized*(rng.Next(2)*2-1);
                var p=road.points[j]+side*(least+(float)rng.NextDouble()*spread);
                if(Vector3.Distance(p,Home.transform.position)<95 || !Ground(p,out at) || !Clear(at,.9f) || Steep(at) ||
                    Grid.locations.Any(l=>l && Vector3.Distance(l.transform.position,p)<l.radius+12) || TrapNear(at,4) ||
                    players.Values.Any(x=>x && Vector3.Distance(x.transform.position,p)<45)) continue;
                where=$"between {End(road.from)} and {End(road.to)}";
                return true;
            }
            return false;
        }

        string End(WorldGrid.Site site) => site==WorldGrid.Site.Junction ? "the crossroads" : "the "+PlaceName(Grid.locations[(int)site].kind);

        internal static bool Clear(Vector3 floor,float room)
        {
            int n=Physics.OverlapSphereNonAlloc(floor+Vector3.up*(room+.08f),room,solids,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(solids[i] is not TerrainCollider) return false;
            return true;
        }

        // --- opening them --------------------------------------------------------------------------------

        void UseFind(WorldDevice device,GameObject actor)
        {
            string id=device.id;
            if((int)Level(id)!=Closed) return;
            int day=clock.CurrentDay;
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Finds,day,1));
            var pose=PoseOf(id);
            var way=Vector3.ProjectOnPlane(actor.transform.position-pose.position,Vector3.up).normalized;
            if(way==Vector3.zero) way=Vector3.forward;
            var taken=new List<Vector3>();
            // Side by side before the one who opens it. What would lie in a trunk or a rock goes round to the next free place.
            Vector3 Spot(int i,int of)
            {
                var best=pose.position+way*.95f;
                for(int turn=0;turn<12;turn++)
                {
                    var there=Quaternion.Euler(0,(turn+1)/2*30*(turn%2==0 ? -1 : 1),0)*way;
                    if(!Ground(pose.position+there*.95f+Vector3.Cross(Vector3.up,there)*((i-(of-1)*.5f)*.6f),out var floor)) continue;
                    if(turn==0) best=floor;
                    if(!Free(floor) || taken.Any(t=>(t-floor).sqrMagnitude<.4f*.4f)) continue;
                    best=floor;
                    break;
                }
                taken.Add(best);
                return best;
            }
            string supply=supplies[rng.Next(supplies.Length)];
            if(!prefabs.ContainsKey(supply)) supply="Flare";
            // The one of day 3 is his own.
            bool own=id==Pack && day==OwnPackDay && OwnPack;
            if(own && PackThing is string thing) supply=thing;
            SetLevel(id,Emptied);
            if(id==Crate)
            {
                Sound("crate",pose.position+Vector3.up*.5f,1,45);
                NoiseSystem.EmitNoise(pose.position,24,"Crate");
                for(int i=0;i<2;i++) Place(Again($"{id}/contents/{i}",day),CampaignRules.Crated(rng.Next(100),rng.Next(6)),Spot(i,3));
                Place(Again(id+"/contents/2",day),supply,Spot(2,3));
                Tell(actor,"It has his name on it. Now it has yours.",6);
                return;
            }
            int cash=(4+rng.Next(9))*10;
            Sound("strap",pose.position+Vector3.up*.4f,.8f,14);
            Earn(cash);
            Track(actor,gold:cash);
            Place(Again(id+"/contents/0",day),supply,Spot(0,2));
            Place(Again(id+"/contents/1",day),rng.Next(2)==0 ? "Loot_CopperCoil" : "Loot_OldTools",Spot(1,2));
            if(own) { Say($"“{PackSlip}” ${cash} lay beside it.",12); return; }
            Tell(actor,$"A wet envelope with ${cash} in it, and a debt slip. Same lender, older date.",8);
        }

        string DescribeFind(string id)
        {
            bool full=(int)Level(id)==Closed;
            if(id==Pack && OwnPack && clock.CurrentDay==OwnPackDay) return full ? "[E] Search the backpack. You know this strap" : PackSlip.TrimEnd('.');
            return id==Crate ? full ? "[E] Break open the lender's crate" : "The crate is empty" :
                full ? "[E] Search the backpack" : "Nothing left in the backpack";
        }

        // --- while they lie there ----------------------------------------------------------------------------

        float cawing=9;
        void TickFinds(float dt)
        {
            if((int)Level(Pack)!=Closed || !scenery.Feeding) return;
            var at=PoseOf(Pack).position;
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || (p.transform.position-at).sqrMagnitude>8*8) continue;
                if(isServer) RpcCrows(scenery.PackFlock);
                else scenery.TakeOff(scenery.PackFlock);
                Sound("ravens_up",at+Vector3.up*2,1,110);
                NoiseSystem.EmitNoise(at,45,"Crows");
                return;
            }
            if((cawing-=dt)>0) return;
            cawing=Random.Range(8f,15f);
            Sound("caw",at+Vector3.up*1.5f,.9f,170);
        }

        // --- the radio talks ---------------------------------------------------------------------------------------

        float talk=float.PositiveInfinity;

        void TroubleAtDusk(int day)
        {
            float night=clock.CurrentPhaseDuration;
            talk=Voiced ? CampaignRules.VoicesTalk*.5f : day>=2 ? Random.Range(.25f,.8f)*night : float.PositiveInfinity;
        }

        void TickTrouble(float dt)
        {
            if((talk-=dt)>0) return;
            talk=12;
            var set=scenery.Radio ? scenery.Radio.position : Home.transform.position;
            var wolf=hunt.Out.FirstOrDefault();
            if(!wolf || !Voiced && Vector3.Distance(wolf.transform.position,set)<70) return;
            // It is gone and somebody sleeps: that is not worth waking him.
            if(!Voiced && lying.Count>0 && On(GoneTonight)) return;
            string text=null;
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || Vector3.Distance(p.transform.position,set)>7) continue;
                if(text==null)
                {
                    // It knows a lot. It does not always tell the truth.
                    var there=Nearest(wolf.transform.position);
                    if(Voiced || Random.value<.25f)
                    {
                        var others=Grid.locations.Where(l=>l && l!=there && l.kind!=Kind.Base).ToArray();
                        there=others[Random.Range(0,others.Length)];
                    }
                    text=$"The radio crackles. “…it is {At(there.kind)}… keep the door shut… it is {At(there.kind)}…”";
                    Sound("radio_voice",set,.9f,16);
                    Startle("The radio talks. Nobody sleeps now.");
                    talk=Voiced ? CampaignRules.VoicesTalk : float.PositiveInfinity;
                }
                Tell(p.gameObject,text,9);
            }
        }
    }
}
