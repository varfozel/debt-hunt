using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Random=UnityEngine.Random;

namespace DebtHunt.World
{
    // The safe, the bell, the binoculars, traps, finds, and what the cabin has been given. Plain boxes stand in for a model the kit does not have.
    public sealed partial class CampaignScenery
    {
        internal Transform Safe { get; private set; }
        internal Transform Bell { get; private set; }
        internal Transform Binoculars { get; private set; }
        internal Transform LostCrate { get; private set; }
        internal Transform DeadPack { get; private set; }
        internal readonly Transform[] TrapBodies=new Transform[CampaignRules.Traps];
        internal int PackFlock { get; private set; }=-1;

        Transform safeDoor,clapper,planks;
        float settled;
        readonly List<Transform> cans=new(),floods=new();
        readonly List<Transform> panels=new();
        static readonly Vector3 nowhere=new(0,-900,0);

        void Things()
        {
            var home=state.Home.transform;
            Safe=Piece("DH_SAFE_V01",home.TransformPoint(-1.177f,.018f,2.165f),home.rotation,
                ("Body",new Vector3(0,.35f,.02f),new Vector3(.55f,.7f,.46f)),("Door",new Vector3(0,.35f,-.23f),new Vector3(.47f,.6f,.04f)));
            Solid(Safe);
            safeDoor=Part(Safe,"Door");
            settled=Time.time+6;

            var village=state.SiteOf(Kind.Settlement);
            if(village && Vacant(village,2,24,1.7f) is Vector3 square)
            {
                Bell=Piece("DH_BELL_V01",square,village.transform.rotation*Quaternion.Euler(0,20,0),
                    ("Post",new Vector3(0,1.3f,0),new Vector3(.14f,2.6f,.14f)),("Beam",new Vector3(.25f,2.5f,0),new Vector3(.6f,.1f,.1f)),
                    ("Bell",new Vector3(.45f,2.25f,0),new Vector3(.3f,.34f,.3f)));
                var post=Bell.gameObject.AddComponent<CapsuleCollider>();
                post.center=Vector3.up*1.3f;
                post.height=2.6f;
                post.radius=.13f;
                clapper=Part(Bell,"Bell");
            }

            var tower=state.SiteOf(Kind.Lookout);
            if(tower)
            {
                // At the front window of the hut on the tower, next to the lamp.
                Binoculars=Piece("DH_BINOCULARS_V01",tower.transform.TransformPoint(.3f,6.33f,.16f),tower.transform.rotation*Quaternion.Euler(0,180,0),
                    ("Post",new Vector3(0,.5f,0),new Vector3(.08f,1,.08f)),("Glass",new Vector3(0,1.08f,.05f),new Vector3(.22f,.12f,.3f)));
                Solid(Binoculars);
            }

            LostCrate=Piece("DH_CRATE_LOST_V01",nowhere,Quaternion.identity,
                ("Body",new Vector3(0,.28f,0),new Vector3(.9f,.56f,.6f)),("Lid",new Vector3(0,.58f,0),new Vector3(.94f,.04f,.64f)));
            var hull=Solid(LostCrate);
            // Straw, a torn board and a lost boot lie around them. One does not bump into those.
            if(CampaignKit.Has("DH_CRATE_LOST_V01")) { hull.center=new Vector3(0,.3f,-.03f); hull.size=new Vector3(.94f,.64f,.66f); }
            DeadPack=Piece("DH_PACK_DEAD_V01",nowhere,Quaternion.identity,
                ("Log",new Vector3(0,.13f,.2f),new Vector3(1.2f,.26f,.26f)),("Full",new Vector3(0,.27f,-.06f),new Vector3(.4f,.52f,.28f)));
            hull=Solid(DeadPack);
            if(CampaignKit.Has("DH_PACK_DEAD_V01")) { hull.center=new Vector3(0,.17f,.09f); hull.size=new Vector3(1.2f,.36f,.52f); }
            for(int i=0;i<TrapBodies.Length;i++)
            {
                TrapBodies[i]=Piece("DH_BEAR_TRAP_V01",nowhere,Quaternion.identity,
                    ("Open",new Vector3(0,.03f,0),new Vector3(.42f,.05f,.42f)),("Shut",new Vector3(0,.12f,0),new Vector3(.42f,.24f,.08f)));
                // A hand finds it, a foot does not stumble over it.
                var reach=TrapBodies[i].gameObject.AddComponent<BoxCollider>();
                reach.isTrigger=true;
                reach.center=Vector3.up*.14f;
                reach.size=new Vector3(.56f,.32f,.56f);
            }
            Birds();
            Fittings(home);
        }

        // A model of the kit, or boxes with the names that the model would have.
        Transform Piece(string name,Vector3 at,Quaternion turn,params (string part,Vector3 middle,Vector3 size)[] plain)
        {
            if(CampaignKit.Has(name)) return CampaignKit.Place(name,root,at,turn);
            var t=new GameObject(name).transform;
            t.SetParent(root,false);
            t.SetPositionAndRotation(at,turn);
            foreach(var (part,middle,size) in plain)
            {
                var box=GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(box.GetComponent<Collider>());
                box.name=part;
                box.transform.SetParent(t,false);
                box.transform.localPosition=middle;
                box.transform.localScale=size;
                if(CampaignKit.Active.metal) box.GetComponent<MeshRenderer>().sharedMaterial=CampaignKit.Active.metal;
            }
            return t;
        }

        static Transform Part(Transform whole,string name) => whole ? whole.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t!=whole && t.name==name) : null;

        static void Show(Transform whole,string part,bool on)
        {
            var t=Part(whole,part);
            if(t && t.gameObject.activeSelf!=on) t.gameObject.SetActive(on);
        }

        // The first free and level patch around the middle of a place. Every machine finds the same one, also a guest who joins late: nothing that moves counts.
        static readonly Collider[] near=new Collider[24];
        Vector3? Vacant(WorldPoi site,float from,float to,float room)
        {
            for(float r=from;r<=to;r+=1)
                for(int i=0;i<12;i++)
                {
                    var p=site.transform.position+site.transform.rotation*Quaternion.Euler(0,i*30+r*7,0)*Vector3.forward*r;
                    if(!state.Ground(p,out var floor)) continue;
                    bool good=true;
                    foreach(var side in new[]{Vector3.forward,Vector3.right,Vector3.back,Vector3.left})
                        good&=state.Ground(floor+side*room,out var edge) && Mathf.Abs(edge.y-floor.y)<room*.16f;
                    if(!good) continue;
                    int n=Physics.OverlapSphereNonAlloc(floor+Vector3.up*(room+.12f),room,near,~0,QueryTriggerInteraction.Ignore);
                    if(n==near.Length) continue;
                    for(int k=0;k<n;k++)
                        good&=near[k] is TerrainCollider || near[k].GetComponentInParent<Mirror.NetworkIdentity>();
                    if(good) return floor;
                }
            return null;
        }

        // --- what the cabin has been given ---------------------------------------------------------------

        void Fittings(Transform home)
        {
            // On the leaf itself, so they swing with it.
            var leaf=home.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="CabinDoor");
            if(leaf)
            {
                planks=Piece("DH_BRACES_V01",leaf.position,leaf.rotation,
                    ("Upper",new Vector3(0,1.5f,-.06f),new Vector3(1.02f,.14f,.04f)),("Lower",new Vector3(0,.55f,-.06f),new Vector3(1.02f,.14f,.04f)));
                planks.SetParent(leaf,true);
                Brace(leaf);
            }
            for(int i=0;i<panels.Count;i+=2)
            {
                var wire=Piece("DH_TINS_V01",panels[i].TransformPoint(0,.62f,-.16f),panels[i].rotation,
                    ("Wire",Vector3.zero,new Vector3(3,.01f,.01f)),("Can",new Vector3(-.7f,-.12f,0),new Vector3(.08f,.12f,.08f)),
                    ("Can",new Vector3(.2f,-.14f,0),new Vector3(.08f,.12f,.08f)),("Can",new Vector3(.9f,-.1f,0),new Vector3(.08f,.12f,.08f)));
                cans.Add(wire);
            }
            // Under both gables, a little downward, over the yard.
            foreach(float z in new[]{-1f,1f})
            {
                var from=home.TransformPoint(0,2.9f,z*12);
                var way=home.TransformDirection(0,0,-z);
                var at=home.TransformPoint(0,2.9f,z*3.2f);
                var turn=Quaternion.LookRotation(home.TransformDirection(0,-.52f,z));
                if(Physics.Raycast(from,way,out var wall,11,~0,QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<WorldPoi>()==state.Home) at=wall.point-way*.12f;
                var lamp=Piece("DH_YARD_LIGHT_V01",at,turn,("Glass",Vector3.zero,new Vector3(.34f,.24f,.1f)));
                var light=new GameObject("Flood").AddComponent<Light>();
                light.transform.SetParent(lamp,false);
                light.transform.localPosition=Vector3.forward*.12f;
                light.type=LightType.Spot;
                light.spotAngle=128;
                light.innerSpotAngle=70;
                light.range=34;
                light.intensity=0;
                light.color=new Color(1,.93f,.78f);
                light.shadows=LightShadows.None;
                light.enabled=false;
                Flare(light.transform,new Color(1,.93f,.78f,.7f),.95f,.5f).enabled=false;
                foreach(var r in Part(lamp,"Glass").GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial=floodGlass=floodGlass ? floodGlass : new Material(r.sharedMaterial);
                floods.Add(lamp);
            }
        }

        // The planks lie on the inner side of the leaf, whichever way the model of the door was built.
        void Brace(Transform leaf)
        {
            var body=leaf.GetComponentInChildren<MeshFilter>();
            if(!body) return;
            var wood=LocalBoundsWithout(leaf,planks);
            planks.localRotation=Quaternion.identity;
            planks.localPosition=new Vector3(wood.center.x,wood.min.y,wood.min.z);
        }

        static Bounds LocalBoundsWithout(Transform t,Transform other)
        {
            bool shown=other.gameObject.activeSelf;
            var parent=other.parent;
            other.SetParent(null,true);
            var b=LocalBounds(t);
            other.SetParent(parent,true);
            other.gameObject.SetActive(shown);
            return b;
        }

        // --- crows on the backpack ------------------------------------------------------------------------------

        void Birds()
        {
            PackFlock=Flocks.Count;
            Flocks.Add(nowhere);
            for(int i=0;i<4;i++) birds.Add(Crow(nowhere,Quaternion.Euler(0,i*97,0),PackFlock,i*1.4f+.3f));
        }

        void Settle(Vector3 at)
        {
            Flocks[PackFlock]=at;
            away.Remove(PackFlock);
            int i=0;
            foreach(var b in birds)
            {
                if(b.flock!=PackFlock) continue;
                float a=i*1.7f+at.x,r=i==0 ? .5f : .9f+i*.42f;
                b.home=at==nowhere ? nowhere : Floor(at+new Vector3(Mathf.Sin(a)*r,3,Mathf.Cos(a)*r));
                b.air=0;
                b.body.SetPositionAndRotation(b.home,Quaternion.Euler(0,b.body.eulerAngles.y,0));
                i++;
            }
        }

        // They sit there until somebody comes.
        internal bool Feeding => PackFlock>=0 && Flocks[PackFlock]!=nowhere && !away.ContainsKey(PackFlock);

        // --- levels ----------------------------------------------------------------------------------------------------

        // Everything that lies about for a while only. What is there comes back with the levels.
        internal void PutAway()
        {
            foreach(var t in TrapBodies.Append(LostCrate).Append(DeadPack)) t.gameObject.SetActive(false);
            foreach(var t in cans.Append(planks)) if(t) t.gameObject.SetActive(false);
            foreach(var t in floods) t.gameObject.SetActive(false);
        }

        WorldStreamingController meadow;
        void Trample(Vector3 at,float radius)
        {
            if(!meadow) meadow=state.Grid.GetComponent<WorldStreamingController>();
            if(meadow) meadow.Mow(at,radius);
        }

        bool ShowThing(string id,float value)
        {
            if(id.StartsWith(CampaignState.SpotKey,StringComparison.Ordinal))
            {
                if(int.TryParse(id.Substring(CampaignState.SpotKey.Length),out int spot)) ShowSpot(spot,value>.5f);
                return true;
            }
            int trap=Array.IndexOf(CampaignState.TrapIds,id);
            if(trap>=0)
            {
                var body=TrapBodies[trap];
                body.gameObject.SetActive(value>=1);
                if(value<1) return true;
                var pose=state.PoseOf(id);
                body.SetPositionAndRotation(pose.position,CampaignState.Slope(pose.position)*pose.rotation);
                Trample(pose.position,.5f);
                Show(body,"Open",(int)value==CampaignState.Armed);
                Show(body,"Shut",(int)value!=CampaignState.Armed);
                return true;
            }
            switch(id)
            {
                case CampaignState.Crate:
                case CampaignState.Pack:
                {
                    var body=id==CampaignState.Crate ? LostCrate : DeadPack;
                    body.gameObject.SetActive(value>=1);
                    if(value>=1)
                    {
                        var pose=state.PoseOf(id);
                        body.SetPositionAndRotation(pose.position,CampaignState.Slope(pose.position)*pose.rotation);
                        Trample(pose.position,.8f);
                        Show(body,id==CampaignState.Crate ? "Lid" : "Full",value<1.5f);
                    }
                    if(id==CampaignState.Pack && value<1.5f) Settle(value>=1 ? body.position : nowhere);
                    return true;
                }
                case CampaignRules.Braces: if(planks) planks.gameObject.SetActive(value>=1); return true;
                case CampaignRules.Tins: foreach(var t in cans) t.gameObject.SetActive(value>=1); return true;
                case CampaignRules.Flood: foreach(var t in floods) t.gameObject.SetActive(value>=1); return true;
            }
            return false;
        }

        // --- every frame ---------------------------------------------------------------------------------------------------

        float flood,rung=99,rattled=99;
        bool swinging;
        Material floodGlass;
        Transform rattling;

        // The wire that somebody has walked into, for everybody who can see it.
        internal void Rattle(Vector3 at)
        {
            if(rattling) rattling.localRotation=calm;
            rattling=cans.Where(t=>t && t.gameObject.activeSelf).OrderBy(t=>(t.position-at).sqrMagnitude).FirstOrDefault();
            if(!rattling) return;
            calm=rattling.localRotation;
            rattled=0;
        }
        Quaternion calm;

        void MoveThings(Vector3 view)
        {
            Letters(view);
            if(safeDoor)
            {
                var goal=Quaternion.Euler(0,state.SafeOpen ? 105 : 0,0);
                // One that was open when the campaign was saved is open and does not open again.
                if(safeDoor.localRotation!=goal)
                    safeDoor.localRotation=Time.time<settled ? goal : Quaternion.RotateTowards(safeDoor.localRotation,goal,Time.deltaTime*70);
            }
            if(clapper)
            {
                bool on=state.On(state.Key(Kind.Settlement,"bell"));
                if(on && !swinging) rung=0;
                swinging=on;
                rung+=Time.deltaTime;
                clapper.localRotation=rung<16 ? Quaternion.Euler(Mathf.Sin(rung*4.4f)*30*Mathf.Exp(-rung*.24f),0,0) : Quaternion.identity;
            }
            if(rattling)
            {
                rattled+=Time.deltaTime;
                rattling.localRotation=calm*Quaternion.Euler(Mathf.Sin(rattled*23)*13*Mathf.Exp(-rattled*1.9f),0,Mathf.Sin(rattled*31)*1.4f*Mathf.Exp(-rattled*2.6f));
                if(rattled>3) { rattling.localRotation=calm; rattling=null; }
            }
            if(floods.Count==0 || !floods[0].gameObject.activeSelf) return;
            flood=Mathf.MoveTowards(flood,state.Flooded && state.Clock.IsNight ? 1 : 0,Time.deltaTime*1.6f);
            foreach(var t in floods)
            {
                var light=t.GetComponentInChildren<Light>(true);
                float near=Mathf.Clamp01((95-Vector3.Distance(view,t.position))/20);
                light.enabled=flood*near>.01f;
                light.intensity=26*flood*near*(Mathf.PerlinNoise(Time.time*2.2f,t.position.x)>.13f ? 1 : .72f);
                var glare=light.GetComponentInChildren<MeshRenderer>(true);
                glare.enabled=flood>.01f;
                glare.transform.localScale=Scaled(light.transform,.95f*flood);
            }
            if(floodGlass) floodGlass.SetColor(Heat,Color.white*(flood*2));
        }
    }
}
