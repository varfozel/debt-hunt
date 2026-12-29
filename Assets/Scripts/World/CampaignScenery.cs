using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // What the campaign adds to the generated forest. Built the same way on every machine, never networked:
    // the fence, the generator, the collector's truck, the tower ladder, signposts, notes.
    public sealed partial class CampaignScenery : MonoBehaviour
    {
        internal struct Gate { public Vector3 position; public Quaternion rotation; public float width; }

        const int Sides=30;
        const float Panel=3;
        internal float Ring => Panel*.5f/Mathf.Sin(Mathf.PI/Sides);
        internal readonly List<Gate> Gates=new();
        internal readonly List<Transform> Books=new();
        internal Transform Generator { get; private set; }
        internal Transform Radio { get; private set; }
        internal Transform Interior { get; private set; }
        internal Transform Shell { get; private set; }
        internal Transform Truck { get; private set; }
        internal Transform LadderFoot { get; private set; }
        internal Transform LadderTop { get; private set; }
        internal Transform TowerLamp { get; private set; }
        internal Transform Cart => state.cart;
        internal Vector3 GeneratorPosition => Generator ? Generator.position+Vector3.up*.8f : state.Home.transform.position;
        internal Vector3 CratePosition { get; private set; }
        internal Vector3 TruckStop { get; private set; }
        internal float DriveTime => 11;
        // From the collector's last nod to the door of the cab. The truck waits for him.
        internal float WalkTime => state.Clock && state.Clock.CurrentDay==1 ? firstWalk : 4.2f;
        internal CampaignWeather Weather { get; private set; }
        internal CampaignSound Ears { get; private set; }

        CampaignState state;
        Transform root;
        readonly List<Vector3> lane=new();
        readonly List<Vector3> wire=new();

        internal static Bounds LocalBounds(Transform t)
        {
            var bounds=new Bounds();
            bool first=true;
            foreach(var filter in t.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh) continue;
                var box=filter.sharedMesh.bounds;
                var m=t.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++)
                {
                    var c=m.MultiplyPoint3x4(box.center+Vector3.Scale(box.extents,
                        new Vector3((i&1)==0 ? -1 : 1,(i&2)==0 ? -1 : 1,(i&4)==0 ? -1 : 1)));
                    if(first) bounds=new Bounds(c,Vector3.zero);
                    else bounds.Encapsulate(c);
                    first=false;
                }
            }
            return first ? new Bounds(Vector3.up*.3f,Vector3.one*.5f) : bounds;
        }

        static BoxCollider Solid(Transform t)
        {
            var b=LocalBounds(t);
            var box=t.gameObject.AddComponent<BoxCollider>();
            box.center=b.center;
            box.size=b.size;
            return box;
        }

        // In slices: after every yield the loading screen may get its picture.
        internal IEnumerable<object> Build(CampaignState campaign)
        {
            state=campaign;
            root=new GameObject("Campaign scenery").transform;
            root.SetParent(state.session.transform,false);
            var home=state.Home;
            var at=home.transform;
            var crate=at.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="WoodenCrate" && t.localPosition.magnitude>5);
            CratePosition=crate ? crate.position : at.TransformPoint(-7.4f,0,-1.8f);
            Fence(home);
            yield return null;
            Generator=CampaignKit.Place("DH_BASE_GENERATOR_V01",root,Floor(at.TransformPoint(5.9f,0,-5.6f)),at.rotation*Quaternion.Euler(0,24,0));
            Solid(Generator);
            yield return null;
            // The old one in the woodshed is only a prop. Two of them would puzzle everybody.
            var prop=CampaignState.Find(home,"FieldGenerator");
            if(prop) prop.gameObject.SetActive(false);
            Radio=CampaignKit.Place("DH_RADIO_RECEIVER_V01",root,at.TransformPoint(.72f,1.7235f,2.1f),at.rotation*Quaternion.Euler(0,8,0));
            // Everything that Stepan Huk left behind. Same origin as the cabin and a part of it, so its lamp counts for the light of the room.
            Interior=CampaignKit.Place("DH_CABIN_INTERIOR_V01",at,at.position,at.rotation);
            CabinDaylight.Attach(Interior);
            yield return null;
            // Weathered boards, windows and a foot of stones in front of the bare walls.
            yield return null;
            Shell=CampaignKit.Place("DH_CABIN_EXTERIOR_V01",at,at.position,at.rotation);
            yield return null;
            // Eight laths of the old front below the windows would stick out between the new boards.
            foreach(var lath in CampaignState.FindAll(home,"Timber"))
            {
                var p=at.InverseTransformPoint(lath.position);
                if(Mathf.Abs(p.z+2.76f)<.02f && Mathf.Abs(p.y-.8f)<.02f) lath.gameObject.SetActive(false);
            }
            // Four cups and a stove pipe of one flat colour each. The interior has better ones in the same places.
            foreach(var cup in CampaignState.FindAll(home,"Cup")) if(cup.name=="Cup") cup.gameObject.SetActive(false);
            var flue=CampaignState.Find(home,"Flue");
            if(flue) flue.gameObject.SetActive(false);
            Road(home);
            Tower();
            yield return null;
            // Where something of value lies on a table, the cup is out of the way.
            foreach(var site in state.Grid.locations)
                if(site && site.loot!=null)
                    foreach(var cup in site.GetComponentsInChildren<Collider>())
                        if(cup.name=="Cup" && site.loot.Any(l=>(site.transform.TransformPoint(l)-cup.bounds.center).sqrMagnitude<.16f)) cup.gameObject.SetActive(false);
            foreach(var _ in Notes()) yield return null;
            yield return null;
            foreach(var _ in Signs()) yield return null;
            yield return null;
            Doorposts();
            yield return null;
            Nests();
            yield return null;
            Waysides();
            yield return null;
            Hares=new CampaignHares(state,root);
            yield return null;
            Things();
            yield return null;
            Siege();
            yield return null;
            Benches();
            yield return null;
            MakeRoom();
            yield return null;
            foreach(var _ in Spots()) yield return null;
            yield return null;
            Slips();
            yield return null;
            Hazards();
            yield return null;
            Shut();
            yield return null;
            Effects();
            yield return null;
            Weather=gameObject.AddComponent<CampaignWeather>();
            Weather.enabled=false;
            Weather.Setup(state,this);
            yield return null;
            Ears=gameObject.AddComponent<CampaignSound>();
            Ears.enabled=false;
            Ears.Setup(state);
            state.LevelChanged+=Changed;
            Physics.SyncTransforms();
        }

        // While it is being built nothing of it moves.
        internal void Wake() => enabled=Weather.enabled=Ears.enabled=true;

        void OnDestroy()
        {
            ForgetWaysides();
            ForgetHazards();
            foreach(var set in glass) foreach(var pane in set) Destroy(pane);
            if(Interior) Destroy(Interior.gameObject);
            if(Shell) Destroy(Shell.gameObject);
            foreach(var fire in fires.Values) fire.Forget();
            if(root) Destroy(root.gameObject);
        }

        Vector3 Floor(Vector3 p) => state.Ground(p,out var floor) ? floor : p;

        // --- fence --------------------------------------------------------------------------

        void Fence(WorldPoi home)
        {
            var c=home.transform.position;
            var fence=new GameObject("Fence").transform;
            fence.SetParent(root,false);
            var bearings=home.roadLinks.Select(l=>
            {
                var p=home.transform.TransformPoint(l)-c;
                return Mathf.Atan2(p.x,p.z)*Mathf.Rad2Deg;
            }).ToList();
            if(bearings.Count==0) bearings.Add(home.transform.eulerAngles.y+180);
            float turn=bearings[0],step=360f/Sides;
            Vector3 Post(int i)
            {
                var p=c+Quaternion.Euler(0,turn+i*step,0)*Vector3.forward*Ring;
                p.y=c.y+3;
                return Floor(p)+Vector3.down*.05f;
            }
            // A road needs two panels. Roads that leave side by side share one wider gap.
            var open=new bool[Sides];
            foreach(float b in bearings)
            {
                int v=((Mathf.RoundToInt(Mathf.DeltaAngle(turn,b)/step)%Sides)+Sides)%Sides;
                open[v]=open[(v+Sides-1)%Sides]=true;
            }
            for(int i=0;i<Sides;i++)
            {
                var a=Post(i);
                var b=Post(i+1);
                if(!open[i])
                {
                    panels.Add(Stretch(fence,b,a));
                    wire.Add((a+b)*.5f+Vector3.up*1.35f);
                    continue;
                }
                if(open[(i+Sides-1)%Sides]) continue;
                int e=i;
                while(open[(e+1)%Sides]) e++;
                var end=Post(e+1);
                var middle=(a+end)*.5f;
                var outward=Vector3.ProjectOnPlane(middle-c,Vector3.up).normalized;
                Gates.Add(new Gate {position=Floor(middle),rotation=Quaternion.LookRotation(outward),width=Vector3.Distance(a,end)});
                // The leaves stand open. Current in the posts is enough, the brother of the forester swore.
                var across=(end-a).normalized;
                // Shut they meet in the middle, a hand's width apart.
                float half=Vector3.ProjectOnPlane(end-a,Vector3.up).magnitude*.5f-.06f;
                Leaf(fence,a,Quaternion.AngleAxis(-76,Vector3.up)*across,half,false);
                Leaf(fence,end,Quaternion.AngleAxis(76,Vector3.up)*-across,half,true);
            }
            // The gap of the first road begins before post 0 and is found last. Truck, collector and street lamp mean it by gate 0.
            Gates.Insert(0,Gates[^1]);
            Gates.RemoveAt(Gates.Count-1);
        }

        Transform Stretch(Transform parent,Vector3 a,Vector3 b)
        {
            var right=b-a;
            float length=right.magnitude;
            right/=length;
            var forward=Vector3.Cross(right,Vector3.up).normalized;
            var t=CampaignKit.Place("DH_KIT_FENCE_V01",parent,(a+b)*.5f,Quaternion.LookRotation(forward,Vector3.Cross(forward,right)));
            t.localScale=Vector3.Scale(t.localScale,new Vector3(length/Panel,1,1));
            var box=t.gameObject.AddComponent<BoxCollider>();
            box.center=new Vector3(0,1.45f,0);
            box.size=new Vector3(Panel,3,.22f);
            return t;
        }

        // Where the handcart waits: inside the fence, beside the way out, its shafts to the gate.
        internal (Vector3 at,Quaternion turn) CartStand()
        {
            var gate=Gates[0];
            Vector3 outward=gate.rotation*Vector3.forward,across=gate.rotation*Vector3.right;
            Vector3 At(float back,float aside) => Floor(gate.position-outward*back+across*aside+Vector3.up*2);
            foreach(float back in new[]{4.6f,5.6f,3.8f,6.6f})
                foreach(float aside in new[]{-3.3f,3.3f,-4.3f,4.3f})
                {
                    var p=At(back,aside);
                    if(CampaignState.Clear(p,.8f) && CampaignState.Clear(p+outward*1.3f,.7f) && CampaignState.Clear(p-outward*1.1f,.7f)) return (p,Quaternion.LookRotation(-outward));
                }
            return (At(4.6f,-3.3f),Quaternion.LookRotation(-outward));
        }

        readonly List<(Transform body,Vector3 hinge)> gateLeaves=new();
        void Leaf(Transform parent,Vector3 hinge,Vector3 along,float length,bool flip)
        {
            var tip=Floor(hinge+along*length+Vector3.up*2)+Vector3.down*.02f;
            gateLeaves.Add((flip ? Stretch(parent,tip,hinge) : Stretch(parent,hinge,tip),hinge));
            var lamp=CampaignKit.Place("DH_STORM_LAMP_V01",parent,hinge+Vector3.up*1.86f,Quaternion.LookRotation(-along),1.15f);
            Lamp(lamp,Glow.Gate,new Color(1,.74f,.42f),9,2.2f);
        }

        // --- the collector --------------------------------------------------------------------

        void Road(WorldPoi home)
        {
            var link=home.roadLinks.Length>0 ? home.transform.TransformPoint(home.roadLinks[0]) : home.transform.position-home.transform.forward*15;
            float best=float.PositiveInfinity;
            foreach(var road in state.Grid.routes)
                foreach(bool back in new[]{false,true})
                {
                    var first=back ? road.points[^1] : road.points[0];
                    float d=(first-link).sqrMagnitude;
                    if(d>=best) continue;
                    best=d;
                    lane.Clear();
                    lane.AddRange(back ? road.points.Reverse() : road.points);
                }
            if(lane.Count<2) lane.AddRange(new[]{link,link-home.transform.forward*80});
            Truck=CampaignKit.Place("DH_KIT_TRUCK_V01",root,link,Quaternion.identity);
            foreach(float z in new[]{-.72f,.72f})
            {
                var light=new GameObject("Headlight").AddComponent<Light>();
                light.transform.SetParent(Truck,false);
                light.transform.localPosition=new Vector3(-2.4f,.92f,z);
                light.transform.localRotation=Quaternion.LookRotation(new Vector3(-1,-.09f,z*.04f));
                light.type=LightType.Spot;
                light.spotAngle=62;
                light.innerSpotAngle=26;
                light.range=38;
                light.intensity=70;
                light.color=new Color(1,.9f,.7f);
                light.shadows=z<0 ? LightShadows.Soft : LightShadows.None;
                Flare(light.transform,new Color(1,.88f,.62f,.75f),.42f);
                CampaignBeam.Attach(light,false);
            }
            // On the truck itself and while it is still awake: the reach of a hand is measured from this box.
            truckBody=Solid(Truck);
            Drive(0,out var stop,out _);
            TruckStop=stop;
            Truck.gameObject.SetActive(false);
        }
        BoxCollider truckBody;

        Vector3 Lane(float s,out Vector3 way)
        {
            for(int i=1;i<lane.Count;i++)
            {
                var leg=lane[i]-lane[i-1];
                float n=leg.magnitude;
                if(s>n && i<lane.Count-1) { s-=n; continue; }
                way=Vector3.ProjectOnPlane(leg,Vector3.up).normalized;
                return lane[i-1]+leg*(n>0 ? s/n : 0);
            }
            way=Vector3.forward;
            return lane[^1];
        }

        // 0 stands before the gate, 1 is out of sight. The front of the model looks along -X.
        void Drive(float away,out Vector3 position,out Quaternion rotation)
        {
            float s=7.2f+away*74;
            var p=Lane(s,out var way);
            var side=Vector3.Cross(Vector3.up,way);
            p+=side*Mathf.Lerp(2.5f,.2f,Mathf.Clamp01(away*5));
            var front=Floor(p-way*1.6f+Vector3.up*3);
            var back=Floor(p+way*1.56f+Vector3.up*3);
            var right=(back-front).normalized;
            var forward=Vector3.Cross(right,Vector3.up).normalized;
            position=(front+back)*.5f;
            rotation=Quaternion.LookRotation(forward,Vector3.Cross(forward,right));
        }

        void MoveTruck()
        {
            var call=state.Collector;
            bool here=call!=CampaignState.Call.None;
            if(Truck.gameObject.activeSelf!=here) Truck.gameObject.SetActive(here);
            float gone=0;
            if(here)
            {
                float t=Mathf.Clamp01((state.CallTime-(call==CampaignState.Call.Leaving ? WalkTime : 0))/DriveTime);
                gone=call==CampaignState.Call.Arriving ? (1-t)*(1-t) : call==CampaignState.Call.Leaving ? t*t : 0;
                Drive(gone,out var p,out var r);
                p.y+=Mathf.Sin(Time.time*21)*.006f;
                Truck.SetPositionAndRotation(p,r*Quaternion.Euler(Mathf.Sin(Time.time*2.1f)*gone*1.2f,0,0));
                truckBody.enabled=gone<=0;
            }
            Ears.Loop("collector","engine",Truck.position+Vector3.up,call==CampaignState.Call.Waiting ? .45f : .9f,call==CampaignState.Call.Waiting ? 45 : 150,here);
            ShowCollector(call==CampaignState.Call.Waiting || (call==CampaignState.Call.Leaving && state.CallTime<WalkTime));
        }

        // --- tower ------------------------------------------------------------------------------

        void Tower()
        {
            var tower=state.SiteOf(Kind.Lookout);
            if(!tower) return;
            var t=tower.transform;
            var wood=t.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name=="KitTimber")?.GetComponentInChildren<MeshRenderer>();
            var ladder=new GameObject("Ladder").transform;
            ladder.SetParent(root,false);
            var foot=Floor(t.TransformPoint(0,1,3.75f));
            var top=t.TransformPoint(0,6.75f,2.72f);
            var up=(top-foot).normalized;
            ladder.SetPositionAndRotation(foot,Quaternion.LookRotation(Vector3.ProjectOnPlane(-t.forward,up),up));
            float length=Vector3.Distance(foot,top);
            var mesh=LadderMesh(length);
            ladder.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            ladder.gameObject.AddComponent<MeshRenderer>().sharedMaterial=wood ? wood.sharedMaterial : CampaignKit.Active.metal;
            LadderFoot=ladder;
            var reach=ladder.gameObject.AddComponent<BoxCollider>();
            reach.isTrigger=true;
            reach.center=new Vector3(0,1.2f,0);
            reach.size=new Vector3(.75f,2.4f,.34f);
            LadderTop=new GameObject("Hatch").transform;
            LadderTop.SetParent(root,false);
            LadderTop.SetPositionAndRotation(t.TransformPoint(0,7.1f,2.2f),t.rotation);
            var hatch=LadderTop.gameObject.AddComponent<BoxCollider>();
            hatch.isTrigger=true;
            hatch.size=new Vector3(1.1f,1.7f,.16f);
            towerTop=t.TransformPoint(0,6.36f,1.15f);
            towerFoot=foot-t.forward*-.95f;
            towerFacing=t.rotation*Quaternion.Euler(0,180,0);
            TowerLamp=CampaignKit.Place("DH_STORM_LAMP_V01",root,t.TransformPoint(-.95f,6.33f,.15f),t.rotation*Quaternion.Euler(0,30,0),1.9f);
            Solid(TowerLamp);
        }
        Vector3 towerTop,towerFoot;
        Quaternion towerFacing,ladderRest;
        bool climbing;
        float rattle;
        internal Vector3 TowerFoot => towerFoot;
        internal bool Climbing => climbing;
        internal bool OnTower(Vector3 p) => state.SiteOf(Kind.Lookout) is WorldPoi tower && p.y>tower.transform.position.y+5.6f &&
            Vector3.ProjectOnPlane(p-tower.transform.position,Vector3.up).sqrMagnitude<20;

        // The wolf has the ladder in his claws. Whoever is up there feels every blow, and the last one takes him over the edge.
        internal void ShakeTower(Vector3 at,bool gives)
        {
            if(!LadderFoot || (at-LadderFoot.position).sqrMagnitude>3*3) return;
            if(rattle<=0) ladderRest=LadderFoot.rotation;
            rattle=gives ? 1.5f : 1;
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead || climbing || !OnTower(me.transform.position)) return;
            var eyes=me.GetComponentInChildren<PlayerCamera>();
            if(eyes) eyes.TriggerCameraShake(gives ? .45f : .14f,gives ? .6f : .4f);
            if(!gives) return;
            var away=Vector3.ProjectOnPlane(towerFoot-LadderFoot.position,Vector3.up).normalized;
            var over=LadderFoot.position+away*.5f+LadderFoot.right*(Vector3.Dot(me.transform.position-LadderFoot.position,LadderFoot.right)<0 ? -1.5f : 1.5f);
            over.y=towerTop.y+.3f;
            StartCoroutine(Thrown(me.GetComponent<PlayerController>(),over));
        }

        // Dark for the moment in which he goes over the rail.
        IEnumerator Thrown(PlayerController who,Vector3 over)
        {
            CampaignHud.Fade(1,.16f);
            who.Throw(over);
            yield return new WaitForSeconds(PlayerController.OverRail);
            CampaignHud.Fade(0,.3f);
        }

        // Two thumbs' breadth at the foot, a hand at the top.
        void Rattle(float dt)
        {
            if(rattle<=0) return;
            rattle=Mathf.Max(0,rattle-dt*2.2f);
            float now=Time.time;
            LadderFoot.rotation=ladderRest*Quaternion.Euler(Mathf.Sin(now*41)*.5f*rattle,0,Mathf.Sin(now*53)*.9f*rattle);
        }

        static Mesh LadderMesh(float length)
        {
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var tri=new List<int>();
            void Box(Vector3 c,Vector3 s,float twist)
            {
                var q=Quaternion.Euler(0,twist,twist*.7f);
                foreach(var n in new[]{Vector3.up,Vector3.down,Vector3.left,Vector3.right,Vector3.forward,Vector3.back})
                {
                    var a=Mathf.Abs(n.y)>.5f ? Vector3.right : Vector3.up;
                    var b=Vector3.Cross(n,a);
                    int i=v.Count;
                    float w=Vector3.Dot(s,new Vector3(Mathf.Abs(b.x),Mathf.Abs(b.y),Mathf.Abs(b.z)));
                    float h=Vector3.Dot(s,new Vector3(Mathf.Abs(a.x),Mathf.Abs(a.y),Mathf.Abs(a.z)));
                    for(int k=0;k<4;k++)
                    {
                        float x=k is 1 or 2 ? .5f : -.5f,y=k>1 ? .5f : -.5f;
                        v.Add(c+q*Vector3.Scale(s,n*.5f+b*x+a*y));
                        uv.Add(new Vector2((x+.5f)*w+c.y*.13f,(y+.5f)*h)*.5f);
                    }
                    tri.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
                }
            }
            Box(new Vector3(-.24f,length*.5f,0),new Vector3(.065f,length,.09f),0);
            Box(new Vector3(.24f,length*.5f,0),new Vector3(.065f,length,.09f),0);
            var rng=new System.Random(7);
            for(float y=.32f;y<length-.1f;y+=.31f)
                Box(new Vector3(0,y,-.02f),new Vector3(.5f,.05f,.05f),(float)rng.NextDouble()*3-1.5f);
            var m=new Mesh {name="Ladder"};
            m.SetVertices(v);
            m.SetUVs(0,uv);
            m.SetTriangles(tri,0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            return m;
        }

        // The one on the ladder moves himself. Nobody else has to agree.
        internal void Climb(GameObject actor,bool up)
        {
            if(!climbing) StartCoroutine(Climbs(actor,up));
        }

        // Where the ladder ends. If the wolf stands there, then over its side, on the far one from him.
        Vector3 Below()
        {
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf || !wolf.IsActiveInWorld || (wolf.transform.position-towerFoot).sqrMagnitude>1.7f*1.7f) continue;
                var away=Vector3.ProjectOnPlane(towerFoot-LadderFoot.position,Vector3.up).normalized;
                float side=Vector3.Dot(wolf.transform.position-LadderFoot.position,LadderFoot.right)<0 ? 1.5f : -1.5f;
                return Floor(LadderFoot.position+away*.5f+LadderFoot.right*side+Vector3.up);
            }
            return towerFoot;
        }

        IEnumerator Climbs(GameObject actor,bool up)
        {
            climbing=true;
            var body=actor.GetComponent<PlayerController>();
            var capsule=actor.GetComponent<CharacterController>();
            body.SetMovementEnabled(false);
            CampaignHud.Fade(1,.3f);
            for(int i=0;i<4;i++)
            {
                CampaignSound.Ui("climb",.5f);
                if(i==1)
                {
                    capsule.enabled=false;
                    var foot=up ? towerTop : Below();
                    actor.transform.SetPositionAndRotation(foot+Vector3.up*(capsule.height*.5f-capsule.center.y+.06f),
                        up ? towerFacing : towerFacing*Quaternion.Euler(0,180,0));
                    capsule.enabled=true;
                }
                yield return new WaitForSeconds(.55f);
            }
            CampaignHud.Fade(0,.5f);
            var health=actor ? actor.GetComponent<PlayerHealth>() : null;
            if(health && !health.IsDead) body.SetMovementEnabled(true);
            climbing=false;
        }

        // --- notes and signposts ---------------------------------------------------------------------

        // One lies in every place, the last one in a second house of the settlement.
        IEnumerable<object> Notes()
        {
            var paper=PaperMesh();
            var sites=state.Grid.locations.OrderBy(l=>(int)l.kind).ToList();
            var village=state.SiteOf(Kind.Settlement);
            if(village) sites.Add(village);
            // The crate by the bunk has a book of its own, which nobody can read.
            var old=CampaignState.Find(state.Home,"Logbook");
            if(old) old.gameObject.SetActive(false);
            for(int i=0;i<sites.Count;i++)
            {
                var site=sites[i];
                var spot=Desk(site,i==sites.Count-1 && village==site && i>10);
                // Benches have a plain box for a collider: the boards lie 8 cm under its top.
                float sunk=site.kind is Kind.Radio or Kind.Sawmill ? .078f : 0;
                var book=new GameObject("Note "+i).transform;
                book.SetParent(root,false);
                book.SetPositionAndRotation(spot.position+Vector3.down*sunk,spot.rotation);
                CampaignKit.Place("DH_LOGBOOK_V01",book,book.TransformPoint(.13f,.002f,.03f),book.rotation*Quaternion.Euler(0,17,0));
                var sheet=new GameObject("Sheet").transform;
                sheet.SetParent(book,false);
                sheet.localPosition=new Vector3(-.09f,.012f,-.01f);
                sheet.localRotation=Quaternion.Euler(0,-9,0);
                sheet.gameObject.AddComponent<MeshFilter>().sharedMesh=paper;
                sheet.gameObject.AddComponent<MeshRenderer>().sharedMaterial=CampaignNotes.Sheet(i);
                var box=book.gameObject.AddComponent<BoxCollider>();
                box.isTrigger=true;
                // Out of the box below, and away from the loot beside it.
                box.center=new Vector3(.03f,.05f+sunk*.5f,0);
                box.size=new Vector3(.5f,.12f+sunk,.34f);
                Books.Add(book);
                yield return null;
            }
        }

        // The top of the furniture where the loot lies, a hand's breadth beside it.
        Pose Desk(WorldPoi site,bool second)
        {
            var t=site.transform;
            Vector3 anchor=site.kind switch
            {
                Kind.Base => new Vector3(1.7f,1.1f,1.95f), // the crate at the head of the bunk
                Kind.Lookout => new Vector3(.75f,7.4f,1.6f),
                Kind.Shelter => new Vector3(1.05f,1.6f,1),
                Kind.Danger => new Vector3(-2,1.6f,1),
                _ => site.loot.Length>0 ? site.loot[second ? site.loot.Length/2 : 0]+Vector3.up*.5f : Vector3.up*2
            };
            var rng=new System.Random(state.Grid.recipe.Stream(WorldRecipe.Domain.Notes,(int)site.kind,second ? 1 : 0));
            var facing=t.rotation*Quaternion.Euler(0,rng.Next(-30,30)+(site.kind==Kind.Lookout ? 180 : 0),0);
            float wanted=float.NaN;
            var best=new Pose(Floor(t.TransformPoint(anchor)),facing);
            bool exact=site.kind is Kind.Base or Kind.Lookout;
            for(int i=0;i<(exact ? 1 : 9);i++)
            {
                var from=t.TransformPoint(anchor)+(i==0 ? Vector3.zero : Quaternion.Euler(0,i*45,0)*Vector3.forward*.36f);
                if(!Under(from,out var hit) || hit.normal.y<.86f) continue;
                if(i==0)
                {
                    wanted=hit.point.y;
                    best=new Pose(hit.point,Quaternion.FromToRotation(Vector3.up,hit.normal)*facing);
                    continue;
                }
                if(!float.IsNaN(wanted) && Mathf.Abs(hit.point.y-wanted)>.12f) continue;
                return new Pose(hit.point,Quaternion.FromToRotation(Vector3.up,hit.normal)*facing);
            }
            return best;
        }

        // The owner builds before the loot lies there, a guest after it. Both have to find the same board.
        static bool Under(Vector3 from,out RaycastHit hit)
        {
            for(int i=0;i<6 && Physics.Raycast(from,Vector3.down,out hit,3,~0,QueryTriggerInteraction.Ignore);i++)
            {
                if(!hit.collider.GetComponentInParent<Mirror.NetworkIdentity>()) return true;
                from=hit.point+Vector3.down*.002f;
            }
            hit=default;
            return false;
        }

        static Mesh PaperMesh()
        {
            const int n=6;
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var tri=new List<int>();
            for(int y=0;y<=n;y++)
                for(int x=0;x<=n;x++)
                {
                    float a=x/(float)n-.5f,b=y/(float)n-.5f;
                    float curl=Mathf.Max(0,a+b-.55f);
                    v.Add(new Vector3(a*.21f,.004f+curl*curl*.35f+.0025f*Mathf.Sin(b*9),b*.297f));
                    uv.Add(new Vector2(a+.5f,b+.5f));
                    if(x==n || y==n) continue;
                    int i=y*(n+1)+x;
                    tri.AddRange(new[]{i,i+n+1,i+1,i+1,i+n+1,i+n+2});
                }
            var m=new Mesh {name="Paper"};
            m.SetVertices(v);
            m.SetUVs(0,uv);
            m.SetTriangles(tri,0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            return m;
        }

        // Where a road begins, a post says where it leads and how far that is.
        IEnumerable<object> Signs()
        {
            var routes=state.Grid.routes;
            float Length(WorldGrid.Route r)
            {
                float s=0;
                for(int i=1;i<r.points.Length;i++) s+=Vector3.Distance(r.points[i],r.points[i-1]);
                return s;
            }
            // Shortest way from one site to every other one that begins with the given road.
            Dictionary<int,float> Beyond(int start,int first)
            {
                var way=new Dictionary<int,float>();
                var r=routes[first];
                int next=(int)r.from==start ? (int)r.to : (int)r.from;
                way[next]=Length(r);
                var open=new List<int> {next};
                while(open.Count>0)
                {
                    int here=open.OrderBy(o=>way[o]).First();
                    open.Remove(here);
                    foreach(var other in routes)
                    {
                        int a=(int)other.from,b=(int)other.to;
                        if(a!=here && b!=here) continue;
                        int to=a==here ? b : a;
                        float d=way[here]+Length(other);
                        if(to==start || (way.TryGetValue(to,out float old) && old<=d)) continue;
                        way[to]=d;
                        if(!open.Contains(to)) open.Add(to);
                    }
                }
                return way;
            }
            for(int i=0;i<routes.Length;i++)
                foreach(bool back in new[]{false,true})
                {
                    int start=(int)(back ? routes[i].to : routes[i].from);
                    if(start is not ((int)WorldGrid.Site.Base or (int)WorldGrid.Site.Junction)) continue;
                    var points=back ? routes[i].points.Reverse().ToArray() : routes[i].points;
                    if(points.Length<3) continue;
                    var names=Beyond(start,i).Where(p=>p.Key!=(int)WorldGrid.Site.Junction && p.Key!=(int)WorldGrid.Site.Base || (p.Key==0 && start!=0))
                        .OrderBy(p=>p.Value).Take(2).ToArray();
                    if(names.Length==0) continue;
                    float s=start==0 ? 9 : 7;
                    int j=1;
                    while(j<points.Length-1 && (s-=Vector3.Distance(points[j],points[j-1]))>0) j++;
                    var way=Vector3.ProjectOnPlane(points[Mathf.Min(j+1,points.Length-1)]-points[j-1],Vector3.up).normalized;
                    var p=points[j]-Vector3.Cross(Vector3.up,way)*(routes[i].width*.5f+1.1f);
                    // The upper arrow is the +X end of the model: it points along the road, the face looks at whoever comes.
                    var post=CampaignKit.Place("DH_WAYPOST_V01",root,Floor(p+Vector3.up*3)+Vector3.down*.06f,
                        Quaternion.LookRotation(Vector3.Cross(way,Vector3.up))*Quaternion.Euler(0,35,0));
                    var pole=post.gameObject.AddComponent<CapsuleCollider>();
                    pole.center=Vector3.up*1.05f;
                    pole.height=2.1f;
                    pole.radius=.09f;
                    // The boards lie beside the pole, not across it, and hang a little. Up to two lines on the upper one, the lower one points back.
                    if(start==0) Letter(post,new Vector3(-.235f,1.55f,-.109f),-4,Title(0));
                    string Line(int k) => $"{Title(names[k].Key)}  {Mathf.RoundToInt(names[k].Value/10)*10} m";
                    if(names.Length==1) Letter(post,new Vector3(.225f,1.85f,-.109f),3,Line(0));
                    else
                    {
                        // One hand has painted both lines, so they are of one size.
                        var above=Letter(post,new Vector3(.225f,1.891f,-.109f),3,Line(0));
                        var below=Letter(post,new Vector3(.225f,1.813f,-.109f),3,Line(1));
                        above.fontSizeMax=below.fontSizeMax=Mathf.Min(Size(above),Size(below));
                    }
                    yield return null;
                }
        }

        string Title(int site) => CampaignState.PlaceName(state.Grid.locations[site].kind).ToUpper();

        static float Size(TextMeshPro t)
        {
            t.ForceMeshUpdate();
            return t.fontSize;
        }

        TextMeshPro Letter(Transform post,Vector3 at,float hangs,string text)
        {
            var t=new GameObject("Text").AddComponent<TextMeshPro>();
            t.transform.SetParent(post,false);
            t.transform.SetLocalPositionAndRotation(at,Quaternion.Euler(0,0,hangs));
            var font=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF Dynamic");
            if(font) t.font=font;
            t.rectTransform.sizeDelta=new Vector2(.36f,.085f);
            t.enableAutoSizing=true;
            t.fontSizeMin=.3f;
            t.fontSizeMax=1.05f;
            t.fontStyle=FontStyles.Bold;
            t.alignment=TextAlignmentOptions.Center;
            t.color=Paint;
            CampaignWords.Dress(t);
            t.text=text;
            letters.Add(t);
            return t;
        }

        static readonly Color Paint=new(.86f,.83f,.72f,.92f);
        readonly List<TextMeshPro> letters=new();
        float read;

        // Letters know neither light nor mist. So they get as much of both as the board they stand on, and far away there are none.
        void Letters(Vector3 view)
        {
            if((read-=Time.deltaTime)>0) return;
            read=.12f;
            float day=Mathf.Lerp(.1f,.86f,Mathf.InverseLerp(.2f,.56f,RenderSettings.ambientEquatorColor.grayscale));
            foreach(var t in letters)
            {
                if(!t) continue;
                var at=t.transform.position;
                float near=1-Mathf.InverseLerp(13,25,Vector3.Distance(at,view));
                if(t.enabled!=near>0) t.enabled=near>0;
                if(near<=0) continue;
                float light=day;
                foreach(var torch in PlayerFlashlight.AllFlashlights)
                {
                    if(!torch || !torch.IsOn) continue;
                    var way=at-torch.LightOrigin;
                    float far=way.magnitude;
                    light+=.95f*Mathf.InverseLerp(26,3,far)*Mathf.InverseLerp(.84f,.94f,Vector3.Dot(way/Mathf.Max(.01f,far),torch.LightDirection));
                }
                light=Mathf.Min(1,light);
                var paint=new Color(Paint.r*light,Paint.g*light,Paint.b*light,Paint.a*near);
                if(Mathf.Abs(paint.r-t.color.r)+Mathf.Abs(paint.a-t.color.a)>.015f) t.color=paint;
            }
        }

        // --- shelter ----------------------------------------------------------------------------------

        readonly RaycastHit[] roof=new RaycastHit[8];
        internal bool Sheltered(Vector3 p)
        {
            var home=state.Home.transform.InverseTransformPoint(p);
            if(Mathf.Abs(home.x)<3.2f && Mathf.Abs(home.z)<2.6f && home.y<3.6f && home.y>-.5f) return true;
            int n=Physics.RaycastNonAlloc(p+Vector3.up*.2f,Vector3.up,roof,9,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(roof[i].collider is not TerrainCollider && roof[i].collider.GetComponentInParent<WorldPoi>()) return true;
            return false;
        }
    }
}
