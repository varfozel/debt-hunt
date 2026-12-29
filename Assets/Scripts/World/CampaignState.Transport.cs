using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // One strap for one thing on the cart, one stretch of deep ruts and one tree across a road. All of it is levels, so it is shared and saved.
    // The host finds the places once and tells them to everybody.
    public sealed partial class CampaignState
    {
        internal const string TiedId="haul/tied",RutsId="haul/ruts",RutsIn="haul/ruts/in",TreeId="haul/tree",TreeDone="haul/tree/work";
        const string Seen="/seen",Side="/side",Wide="/wide",Planned="/plan";
        internal const int InTheWay=1,Cleared=2,Nowhere=3;         // of the tree and of the ruts

        // --- the strap ---------------------------------------------------------------------------------------

        // The number of the thing under the strap, -1: it holds nothing.
        internal int Tied => (int)Level(TiedId)-1 is var i && i>=0 && i<CargoCount ? i : -1;
        internal bool BellTied => Tied is var i and >=0 && Word("cart").Split(';')[i]==Rules.BellWord;

        // Every way off the boards leads through here: the strap stays on its own thing and never slips onto the next one.
        void Unstow(int index)
        {
            if(index<0 || index>=cargo.Count) return;
            int tied=(int)Level(TiedId)-1;
            cargo.RemoveAt(index);
            if(tied==index) SetLevel(TiedId,0);
            else if(tied>index) SetLevel(TiedId,tied);
        }

        // The first thing on the cart that the next ruts would crack, or -1.
        internal int Loose(out string prefab)
        {
            prefab=null;
            string load=Word("cart");
            if(load.Length==0) return -1;
            var words=load.Split(';');
            int tied=Tied;
            for(int i=0;i<words.Length;i++)
            {
                prefab=Loaded(words[i],out int mended);
                if(Rules.Jolted(prefab,mended,i==tied)!=mended) return i;
            }
            prefab=null;
            return -1;
        }

        void TryStrap()
        {
            var me=PlayerHealth.LocalPlayer;
            var t=scenery.Cart;
            if(!me || me.IsDead || !Live || !t || CargoCount==0 || (t.position-me.transform.position).sqrMagnitude>16) return;
            byte index=(byte)scenery.Aimed(),tied=(byte)Level(TiedId);
            if(NetworkClient.active) CmdStrap(index,Word("cart"),tied);
            else Strap(me.gameObject,index,Word("cart"),tied);
        }

        [Command(requiresAuthority=false)]
        void CmdStrap(byte index,string seen,byte tied,NetworkConnectionToClient sender=null) { if(sender?.identity) Strap(sender.identity.gameObject,index,seen,tied); }

        // He says what he saw. Of two who move the strap at once the second one has seen something that is no longer true.
        void Strap(GameObject actor,int index,string seen,int tied)
        {
            var t=scenery.Cart;
            if(!ownsCampaign || !Live || !t || !actor || !actor.TryGetComponent<PlayerHealth>(out var health) || health.IsDead || Lies(actor.transform) ||
                Vector3.Distance(actor.transform.position,t.position)>4.5f) return;
            if(!On(Rules.StrapId)) { Tell(actor,"You have no cargo strap. The radio sells one."); return; }
            if(porter && porter.gameObject==actor) { Tell(actor,"Let go of the cart first. A friend can do it while you pull."); return; }
            if(actor.GetComponent<PlayerInventory>().Carried) { Tell(actor,"Your arms are full. G puts it down."); return; }
            if(seen!=Word("cart") || tied!=(int)Level(TiedId) || index<0 || index>=cargo.Count) { Tell(actor,"Somebody was quicker. Look again.",3); return; }
            string name=Named(Loaded(cargo[index],out _));
            bool off=tied==index+1;
            SetLevel(TiedId,off ? 0 : index+1);
            Sound(Cue("strap","crate"),t.position+Vector3.up*.6f,.8f,14);
            Tell(actor,off ? $"The strap is off {name}." : $"{Capital(name)} is strapped down.",3);
            dirty=true;
        }

        // The row about the strap below the prompt of the cart.
        string DescribeStrap()
        {
            if(CargoCount==0) return "";
            int aimed=scenery.Aimed();
            var words=Word("cart").Split(';');
            if(aimed>=words.Length) return "";
            string prefab=Loaded(words[aimed],out _),name=Named(prefab);
            if(!On(Rules.StrapId)) return Loose(out string breaks)>=0 ? $"\nLoose and fragile: {Name(breaks)}. The radio sells a cargo strap" : "";
            int tied=Tied;
            if(tied==aimed) return $"\n[X] Take the strap off {name}";
            string kind=Rules.Fragile(prefab) ? ". Fragile" : prefab==Rules.BellWord ? $". Then it is heard {Rules.BellTied:0} m away, not {Rules.BellReach:0}" : "";
            return tied<0 ? $"\n[X] Strap down {name}{kind}" : $"\n[X] Move the strap from {Named(Loaded(words[tied],out _))} to {name}{kind}";
        }
        // What the wheels tell the wolf, for the one who pulls.
        string DescribeNoise() => $"\nThe wolf hears it {Rules.CartHeard(On(Rules.AxleId)):0} m away"+
            (Word("cart").Contains(Rules.BellWord) ? $", the bell {(BellTied ? Rules.BellTied : Rules.BellReach):0} m" : "");

        // --- where they are --------------------------------------------------------------------------------------

        // The way around: the offset from the middle of the road, below zero to the left.
        internal Vector3 AroundIt(string id)
        {
            var pose=PoseOf(id);
            var at=pose.position+pose.rotation*Vector3.right*Level(id+Side);
            return Ground(at,out var floor) ? floor : at;
        }
        internal float WidthAt(string id) => Level(id+Wide);
        internal int TreeState => (int)Level(TreeId);

        // Once in a campaign, also in one that was begun before there were any. A place without a proven way around is never taken.
        void PlanHazards()
        {
            if(Level(RutsId)==0)
            {
                bool found=Place(RutsId,new[]{2,3,4},Rules.RutsLong*.5f+2,Rules.Shoulder+1,null);
                SetLevel(RutsId,found ? InTheWay : Nowhere);
            }
            if(Level(TreeId)==0 && !On(TreeId+Planned))
            {
                bool found=Place(TreeId,new[]{3,2,4,1},4,Rules.TrunkOver+1.2f,(int)Level(RutsId)==InTheWay ? PoseOf(RutsId).position : null);
                if(found) SetLevel(TreeId+Planned,1);
                else SetLevel(TreeId,Nowhere);
            }
        }

        bool Place(string id,int[] ranks,float flat,float beyond,Vector3? other)
        {
            Road(0);
            const float ramp=6;
            // On the first round not on the way of the first day.
            for(int round=0;round<2;round++)
                foreach(int rank in ranks)
                {
                    int site=SiteOfRank(rank);
                    if(site<1 || ways[site].Count<2) continue;
                    var way=ways[site];
                    float long_=0;
                    for(int i=1;i<way.Count;i++) long_+=Vector3.Distance(way[i-1],way[i]);
                    var places=new List<float>();
                    for(float d=90;d<long_-60;d+=4) places.Add(d);
                    var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Hazards,id==RutsId ? 0 : 1,rank));
                    for(int i=places.Count-1;i>0;i--) { int k=rng.Next(i+1); (places[i],places[k])=(places[k],places[i]); }
                    foreach(float d in places)
                    {
                        var c=Along(way,d);
                        var ahead=Along(way,d+3)-Along(way,d-3);
                        ahead.y=0;
                        ahead.Normalize();
                        if(round==0 && rank!=1 && Off(ways[SiteOfRank(1)],c,out _,out _)<14 || other is Vector3 o && Far(o,c)<70 || !Lonely(c,out float width)) continue;
                        var side=new Vector3(ahead.z,0,-ahead.x);
                        bool straight=true;
                        for(float z=-flat-ramp;z<=flat+ramp && straight;z+=2) straight=Mathf.Abs(Vector3.Dot(Along(way,d+z)-c,side))<.9f;
                        if(!straight || !Ground(c,out var floor)) continue;
                        foreach(float more in new[]{0f,.9f,1.8f})
                            foreach(int hand in rng.Next(2)==0 ? new[]{1,-1} : new[]{-1,1})
                            {
                                float off=hand*(width*.5f+beyond+more);
                                if(!Rolls(c,ahead,side,off,flat,ramp)) continue;
                                PutAt(id,floor,Quaternion.LookRotation(ahead).eulerAngles.y);
                                SetLevel(id+Side,off);
                                SetLevel(id+Wide,width);
                                return true;
                            }
                    }
                }
            Debug.LogWarning($"No place with a way around for {id} in forest {data.recipe.seed}");
            return false;
        }

        static Vector3 Along(List<Vector3> way,float metres)
        {
            if(metres<=0) return way[0];
            for(int i=1;i<way.Count;i++)
            {
                float leg=Vector3.Distance(way[i-1],way[i]);
                if(metres<=leg) return Vector3.Lerp(way[i-1],way[i],metres/Mathf.Max(.01f,leg));
                metres-=leg;
            }
            return way[way.Count-1];
        }

        // On one road only, and away from the places and what lies beside the road.
        bool Lonely(Vector3 at,out float width)
        {
            width=0;
            if(Far(at,Home.transform.position)<100) return false;
            foreach(var l in Grid.locations) if(l && Far(l.transform.position,at)<l.radius+22) return false;
            foreach(var s in Grid.Spots) if(Far(s.at,at)<11) return false;
            int near=0;
            foreach(var road in Grid.routes)
            {
                float least=float.MaxValue;
                for(int i=1;i<road.points.Length;i++) least=Mathf.Min(least,Off(at,road.points[i-1],road.points[i],out _));
                if(least>16) continue;
                near++;
                width=road.width;
            }
            return near==1;
        }

        // The cart is sent around it before anything lies there: off the road, past it and back, with a hand's breadth to spare on both sides.
        bool Rolls(Vector3 c,Vector3 ahead,Vector3 side,float off,float flat,float ramp)
        {
            float height=float.NaN;
            for(float z=-flat-ramp;z<=flat+ramp;z+=1)
            {
                var p=c+ahead*z+side*(off*Mathf.SmoothStep(0,1,(flat+ramp-Mathf.Abs(z))/ramp));
                if(!Ground(p,out var floor) || !float.IsNaN(height) && Mathf.Abs(floor.y-height)>.4f) return false;
                height=floor.y;
                if(!Tread(floor,.25f,out _) || !Passes(floor) || !Passes(floor+side*.4f) || !Passes(floor-side*.4f)) return false;
            }
            return true;
        }

        // --- on the way --------------------------------------------------------------------------------------------

        float haulLook;
        void TickTransport(float dt)
        {
            if((haulLook-=dt)>0) return;
            haulLook=.2f;
            Falls();
            Scouted(RutsId,"Ruts","Deep ruts ahead. What is fragile and loose on the cart will crack. Strap it down, or go around them.");
            Scouted(TreeId,"Tree","A tree lies across the road. Clear it, go around it with the cart, or leave the load and come back.");
            Jolts();
        }

        // It comes down when nobody is near enough to see it, on the third day or as soon after that as they are gone.
        void Falls()
        {
            if(TreeState!=0 || !On(TreeId+Planned) || clock.CurrentDay<Rules.TreeFrom) return;
            var at=PoseOf(TreeId).position;
            if(scenery.Cart && Far(scenery.Cart.position,at)<30) return;
            foreach(var p in players.Values) if(p && Far(p.transform.position,at)<60) return;
            SetLevel(TreeId,InTheWay);
        }

        void Scouted(string id,string mark,string says)
        {
            if((int)Level(id)!=InTheWay || On(id+Seen)) return;
            var at=PoseOf(id).position;
            foreach(var p in players.Values)
            {
                if(!p || Far(p.transform.position,at)>36 || p.GetComponent<PlayerHealth>().IsDead) continue;
                SetLevel(id+Seen,1);
                MarkAll(at+Vector3.up*1.2f,mark);
                Say(says,8);
                return;
            }
        }

        // One drive through is one jolt, however long it takes and whoever loads the game in the middle of it.
        void Jolts()
        {
            var t=scenery.Cart;
            if(!t || (int)Level(RutsId)!=InTheWay) return;
            var pose=PoseOf(RutsId);
            var at=Quaternion.Inverse(pose.rotation)*(t.position+t.forward*.39f-pose.position);
            float x=Mathf.Abs(at.x),z=Mathf.Abs(at.z),edge=WidthAt(RutsId)*.5f+Rules.Shoulder;
            if(On(RutsIn))
            {
                if(x>edge+2 || z>Rules.RutsLong*.5f+4) SetLevel(RutsIn,0);
                return;
            }
            if(!pulled || x>edge || z>Rules.RutsLong*.5f) return;
            SetLevel(RutsIn,1);
            var hurt=new List<string>();
            bool held=false;
            int tied=Tied;
            for(int i=0;i<cargo.Count;i++)
            {
                string prefab=Loaded(cargo[i],out int mended);
                int now=Rules.Jolted(prefab,mended,i==tied);
                held|=i==tied && Rules.Fragile(prefab);
                if(now==mended) continue;
                cargo[i]=Written(prefab,now);
                hurt.Add(Name(prefab));
            }
            if(cargo.Count>0) Sound(Cue("bench_hit","crate"),t.position+Vector3.up*.6f,1,40);
            NoiseSystem.EmitNoise(t.position,cargo.Count>0 ? 35 : 20,"Cart");
            if(hurt.Count>0)
            {
                PublishCargo();
                Say($"The ruts cracked the {string.Join(" and the ",hurt.Distinct())}. It sells for less now, and a second crack ruins it.",7);
            }
            else if(held && porter) Tell(porter.gameObject,"The strap held. Nothing broke.",4);
            dirty=true;
        }

        // --- the tree -------------------------------------------------------------------------------------------------

        void BindTransport()
        {
            var d=Offer(scenery.FallenTree.gameObject,Home,TreeId,UseType.Fallen);
            devices.Remove(d.id);
            devices[d.id=TreeId]=d;
        }

        string DescribeTree() => TreeState!=InTheWay ? "" : Level(TreeDone)>0 ? "[E] Hold to clear the road. Half of it is done" :
            $"[E] Hold to clear the road. It is heard {Rules.TreeNoise:0} m away, and two are faster";

        bool clearing;
        bool Clears(WorldDevice device,GameObject actor)
        {
            if(TreeState!=InTheWay) return true;
            ClearOn(device,actor,(int)Level(TreeDone));
            return true;
        }
        void ClearOn(WorldDevice device,GameObject actor,int done)
        {
            // At the end of the trunk where he stands, not in the middle of it.
            var at=device.GetComponent<Collider>().ClosestPoint(actor.transform.position+Vector3.up*.6f);
            CampaignToil.Begin("hands/tree"+done,"Clear the road","repair",at,Rules.TreeWork,()=>
            {
                clearing=false;
                if(NetworkClient.active) CmdClear();
                else ClearedHalf(actor);
                // Whoever keeps the key down goes on with the other half.
                if(done+1<Rules.TreeHalves && Input.GetKey(KeyCode.E)) ClearOn(device,actor,done+1);
            });
            clearing=CampaignToil.On;
        }
        // A friend has done the rest. Nobody goes on sawing the air.
        void MindTree()
        {
            if(!clearing) return;
            if(CampaignToil.On && TreeState!=InTheWay) CampaignToil.Forget();
            clearing=CampaignToil.On;
        }

        readonly Dictionary<uint,float> cleared=new();
        [Command(requiresAuthority=false)]
        void CmdClear(NetworkConnectionToClient sender=null) { if(sender?.identity) ClearedHalf(sender.identity.gameObject); }
        void ClearedHalf(GameObject actor)
        {
            if(!ownsCampaign || !Live || TreeState!=InTheWay || !actor || !actor.TryGetComponent<PlayerHealth>(out var health) || health.IsDead ||
                !devices.TryGetValue(TreeId,out var device) || !Near(actor,device,4.5f) || actor.GetComponent<PlayerInventory>().Carried) return;
            // Nobody is faster than his own hands.
            uint who=Number(health);
            if(cleared.TryGetValue(who,out float last) && Time.time-last<Rules.TreeWork*.8f) return;
            cleared[who]=Time.time;
            var at=actor.transform.position;
            NoiseSystem.EmitNoise(at,Rules.TreeNoise,"Repair");
            int done=(int)Level(TreeDone)+1;
            SetLevel(TreeDone,done);
            Sound(Cue("branch","crate"),at+Vector3.up*.5f,1,45);
            if(done>=Rules.TreeHalves)
            {
                SetLevel(TreeId,Cleared);
                Say("The road is clear again, and it stays clear.",5);
            }
            dirty=true;
        }

        // --- the goals ----------------------------------------------------------------------------------------------------

        // The next trouble on the way of the cart. The one who pulls hears of it in time to stop, his friend early enough to go ahead.
        Goal? Trouble(bool mine)
        {
            var t=scenery.Cart;
            if(!t || CartHome) return null;
            var ahead=-t.forward;
            bool Ahead(string id,float within)
            {
                var way=PoseOf(id).position-t.position;
                way.y=0;
                return (int)Level(id)==InTheWay && way.sqrMagnitude<within*within && Vector3.Dot(way,ahead)>-4;
            }
            if(!On(RutsIn) && On(RutsId+Seen) && Ahead(RutsId,45) && Loose(out string breaks)>=0)
            {
                int tied=Tied;
                bool free=tied<0 || !Rules.Fragile(Loaded(Word("cart").Split(';')[tied],out _)) && !BellTied;
                if(On(Rules.StrapId) && free && !Barred("strap"))
                    return new("strap",mine ? $"Stop and strap down {Named(breaks)}. X" : $"Strap down {Named(breaks)}. X",HudIcon.Pack,t.position+Vector3.up,"The ruts ahead crack what is loose");
                if(!Barred("detour"))
                    return new("detour","Take the cart around the ruts",HudIcon.Pack,AroundIt(RutsId)+Vector3.up*1.2f,$"Loose and fragile: {Name(breaks)}. A crack costs 30 % of the price");
            }
            if(On(TreeId+Seen) && Ahead(TreeId,mine ? 45 : 110) && !Barred("clear"))
                return new("clear","Clear the fallen tree. Hold E",HudIcon.Hammer,scenery.FallenTree.position+Vector3.up*.6f,"Or take the cart around it through the trees",(int)Level(TreeDone),Rules.TreeHalves);
            if(mine || Barred("scout")) return null;
            foreach(string id in new[]{RutsId,TreeId})
                if(!On(id+Seen) && Ahead(id,170)) return new("scout","Go ahead and check the road",HudIcon.Search,PoseOf(id).position+Vector3.up*1.2f,"Middle mouse button shows your friends a place");
            return null;
        }
        bool Troubled(string what) => what switch
        {
            "strap" => Tied>=0, "detour" => On(RutsIn) || Loose(out _)<0, "clear" => TreeState==Cleared, _ => On(RutsId+Seen) || On(TreeId+Seen)
        };
    }
}
