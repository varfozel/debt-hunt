using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.World
{
    // The small places as they stand in the forest, and the light of the relics that lie there at night.
    public sealed partial class CampaignScenery
    {
        sealed class SpotBody
        {
            internal Transform whole,use,before,after;
            internal readonly Transform[] loot=new Transform[4];
            internal Collider reach;
        }
        readonly List<SpotBody> small=new();

        internal Transform SpotAt(int i) => small[i].whole;
        // Where the hands go.
        internal Vector3 SpotHand(int i) => small[i].use.position;

        // Where the next find comes to lie: on the ground or on a table, never in the thing it fell out of.
        internal Vector3 SpotFloor(int i,int k)
        {
            var b=small[i];
            var p=k<b.loot.Length && b.loot[k] ? b.loot[k].position : b.use.position+b.whole.rotation*new Vector3((k-1)*.6f,0,.9f);
            return Physics.Raycast(p+Vector3.up*.4f,Vector3.down,out var under,3,~0,QueryTriggerInteraction.Ignore) ? under.point : Floor(p);
        }

        IEnumerable<object> Spots()
        {
            var forest=new GameObject("Small places").transform;
            forest.SetParent(root,false);
            var all=state.Grid.Spots;
            var pressed=new List<Vector3>();
            for(int i=0;i<all.Length;i++)
            {
                var s=all[i];
                var turn=Quaternion.FromToRotation(Vector3.up,WorldSpots.Normal(state.Grid,s.at))*Quaternion.Euler(0,s.yaw,0);
                string name="Spot_"+s.kind;
                var whole=CampaignKit.Has(name) ? CampaignKit.Place(name,forest,s.at,turn) : Makeshift(s.kind,forest,s.at,turn);
                var b=new SpotBody {whole=whole,use=Part(whole,"Use"),before=Part(whole,"Before"),after=Part(whole,"After")};
                if(!b.use)
                {
                    b.use=new GameObject("Use").transform;
                    b.use.SetParent(whole,false);
                    b.use.localPosition=new Vector3(0,.45f,.55f);
                }
                for(int k=0;k<b.loot.Length;k++) b.loot[k]=Part(whole,"Loot_"+k);
                // The hand finds it a little beside the wood, too.
                var reach=b.use.gameObject.AddComponent<BoxCollider>();
                reach.isTrigger=true;
                var scale=b.use.lossyScale;
                reach.size=new Vector3(1.1f/Mathf.Max(.01f,scale.x),1/Mathf.Max(.01f,scale.y),1.1f/Mathf.Max(.01f,scale.z));
                b.reach=reach;
                if(b.after) b.after.gameObject.SetActive(false);
                small.Add(b);
                Press(whole,pressed);
                yield return null;
            }
            var meadows=state.Grid.GetComponent<WorldStreamingController>();
            if(meadows) meadows.Press(pressed);
        }

        // No blade grows through a blanket, a chest or cold ashes. Circles along the longer side of everything that lies on the ground;
        // what is larger than that stands on legs or wheels, and grass may grow beneath it.
        static void Press(Transform whole,List<Vector3> on)
        {
            int first=on.Count;
            foreach(var part in whole.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!part.sharedMesh) continue;
                var box=part.sharedMesh.bounds;
                var body=part.transform;
                Vector3 middle=body.TransformPoint(box.center),up=whole.up;
                float high=0;
                Vector2 wide=default,across=default;
                for(int axis=0;axis<3;axis++)
                {
                    var unit=Vector3.zero;
                    unit[axis]=box.extents[axis];
                    var half=body.TransformVector(unit);
                    high+=Mathf.Abs(Vector3.Dot(half,up));
                    var flat=new Vector2(half.x,half.z);
                    if(flat.sqrMagnitude>wide.sqrMagnitude) { across=wide; wide=flat; }
                    else if(flat.sqrMagnitude>across.sqrMagnitude) across=flat;
                }
                float r=across.magnitude*.95f,longer=wide.magnitude;
                if(r<.07f || r>.8f || Vector3.Dot(middle-whole.position,up)-high>.2f) continue;
                int steps=Mathf.Clamp(Mathf.CeilToInt((longer-r)/(r*.7f)),0,6);
                for(int k=0;k<=steps;k++)
                {
                    var at=new Vector2(middle.x,middle.z)+(steps>0 ? wide/longer*Mathf.Lerp(r-longer,longer-r,k/(float)steps) : Vector2.zero);
                    // The same thing hangs there three times, once for every distance.
                    bool known=false;
                    for(int j=first;j<on.Count && !known;j++) known=(on[j].x-at.x)*(on[j].x-at.x)+(on[j].y-at.y)*(on[j].y-at.y)<.0025f && on[j].z>r*.9f;
                    if(!known) on.Add(new Vector3(at.x,at.y,r));
                }
            }
        }

        // For a build whose kit does not have the model yet.
        Transform Makeshift(SpotKind kind,Transform parent,Vector3 at,Quaternion turn)
        {
            var whole=new GameObject("Spot_"+kind).transform;
            whole.SetParent(parent,false);
            whole.SetPositionAndRotation(at,turn);
            string name=kind switch
            {
                SpotKind.Cart or SpotKind.Trailer => "DH_HANDCART_V01",
                SpotKind.Shrine or SpotKind.Pole => "DH_WAYPOST_V01",
                SpotKind.Pack or SpotKind.Tent or SpotKind.Hide or SpotKind.Rock or SpotKind.Hollow => "DH_PACK_DEAD_V01",
                _ => "DH_CRATE_LOST_V01"
            };
            Solid(CampaignKit.Place(name,whole,at,turn));
            return whole;
        }

        void ShowSpot(int i,bool searched)
        {
            if(i<0 || i>=small.Count) return;
            var b=small[i];
            if(b.before) b.before.gameObject.SetActive(!searched);
            if(b.after) b.after.gameObject.SetActive(searched);
            b.reach.enabled=!searched;
        }

        // --- relics -----------------------------------------------------------------------------------------

        sealed class Ember { internal LootItem of; internal Light light; internal Transform flare,mist; internal Material haze; internal float level,mote; internal string loop; internal bool had; }
        readonly List<Ember> embers=new();
        float emberLook;
        const int MostEmbers=8;

        // By day a relic is a dull thing. In the dark it glows, and whoever is near hears it.
        void MoveRelics()
        {
            float dt=Time.deltaTime;
            bool night=state.Clock && state.Clock.IsNight;
            var eye=Camera.main ? Camera.main.transform.position : Vector3.zero;
            if((emberLook-=dt)<=0)
            {
                emberLook=.3f;
                if(night)
                    foreach(var item in LootItem.All)
                        if(item && CampaignState.Is(item,CampaignState.Relics) && !embers.Exists(e=>e.of==item)) Kindle(item);
            }
            foreach(var e in embers)
            {
                // It shines through the pocket, too. That is what the wolf comes after.
                bool on=night && e.of,carried=on && e.of.IsInInventory;
                if(carried && !e.had && e.level>.5f) CampaignSound.At("relic_take",e.light.transform.position,1,34);
                e.had=carried;
                e.level=Mathf.MoveTowards(e.level,carried ? .32f : on ? 1 : 0,dt*(on ? .8f : 3));
                if(e.light.gameObject.activeSelf!=e.level>0) e.light.gameObject.SetActive(e.level>0);
                // High enough to light the moss around it and not to burn the thing itself out.
                if(on) e.light.transform.position=e.of.transform.position+Vector3.up*(carried ? .25f : 1.05f);
                if(e.level<=0)
                {
                    if(!on) e.of=null;
                    Ears.Loop(e.loop,"relic_hum",e.light.transform.position,0,1,false);
                    continue;
                }
                float breathe=.8f+.14f*Mathf.Sin(Time.time*1.7f+e.loop.Length+embers.IndexOf(e)*2)+.12f*Mathf.PerlinNoise(Time.time*3,embers.IndexOf(e)*7);
                // Between four walls the same light would drown the room.
                e.light.intensity=(!carried ? 2.6f : state.Indoors(e.light.transform.position) ? 1.3f : 4.2f)*e.level*breathe;
                // Through the fog of the night a light on the ground would be a dot. The farther away he is, the wider and higher is the haze.
                // Close up it gives way: there the signs and the split of the thing itself shine.
                float far=Mathf.Clamp(Vector3.Distance(eye,e.light.transform.position),0,130);
                e.flare.localScale=Vector3.one*(carried ? 0 : Mathf.Lerp(.12f,.66f,Mathf.InverseLerp(2.5f,14,far))*e.level*breathe);
                e.flare.localPosition=Vector3.down*.95f;
                e.mist.localScale=Vector3.one*(carried ? 0 : (2.2f+far*.11f)*e.level*(.9f+.1f*breathe));
                e.mist.localPosition=Vector3.up*(far*.035f-.6f);
                e.haze.SetFloat(HotMiddle,6*Mathf.InverseLerp(5,24,far));
                e.haze.SetFloat(Halo,Mathf.Lerp(.35f,2,Mathf.InverseLerp(1.6f,14,far)));
                if(on && !carried && far<110 && (e.mote-=dt)<=0)
                {
                    e.mote=Random.Range(.09f,.26f);
                    Mote(e.light.transform.position+Vector3.ProjectOnPlane(Random.insideUnitSphere,Vector3.up)*.8f-Vector3.up*.95f,1);
                }
                Ears.Loop(e.loop,"relic_hum",e.light.transform.position,carried ? .16f : .55f*e.level,60,on);
            }
            Shine(night,dt);
            Whisper(night,eye,dt);
        }

        static readonly int HotMiddle=Shader.PropertyToID("_Core"),Halo=Shader.PropertyToID("_Gain");

        // Whoever is too far away to see the light hears from which side it calls. A well drips.
        float whisper=9,drip=3;
        void Whisper(bool night,Vector3 eye,float dt)
        {
            if(night && (whisper-=dt)<=0)
            {
                whisper=Random.Range(13f,24f);
                Ember next=null;
                float best=230;
                foreach(var e in embers)
                {
                    if(!e.of) continue;
                    if(e.had) { next=null; break; }
                    float d=Vector3.Distance(eye,e.of.transform.position);
                    if(d<best) { best=d; next=e; }
                }
                if(next!=null && best>32) CampaignSound.At("relic_far",eye+(next.of.transform.position-eye).normalized*Mathf.Min(best,30),Mathf.Lerp(.75f,.35f,best/230),70);
            }
            if((drip-=dt)>0) return;
            drip=Random.Range(2.2f,5.5f);
            for(int i=0;i<small.Count;i++)
                if(state.Grid.Spots[i].kind==SpotKind.Well && (small[i].whole.position-eye).sqrMagnitude<13*13)
                    CampaignSound.At("well_drip",small[i].whole.position,.7f,13);
        }

        // The split and the signs in it light up with the dark, on the ground and in the hand.
        static readonly List<Renderer> shining=new();
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock shine;
        float shineLevel=-1;
        internal static void Shines(Renderer r) { if(r && !shining.Contains(r)) shining.Add(r); }
        void Shine(bool night,float dt)
        {
            float before=shineLevel;
            shineLevel=before<0 ? night ? 1 : 0 : Mathf.MoveTowards(before,night ? 1 : 0,dt*.6f);
            if(shineLevel<=0 && before==0 || shining.Count==0) return;
            shine??=new MaterialPropertyBlock();
            for(int i=shining.Count-1;i>=0;i--)
            {
                var r=shining[i];
                if(!r) { shining.RemoveAt(i); continue; }
                float breathe=.82f+.12f*Mathf.Sin(Time.time*1.7f+i*1.3f)+.12f*Mathf.PerlinNoise(Time.time*2.6f,i*5.1f);
                r.GetPropertyBlock(shine);
                shine.SetColor(Emission,Color.white*(.004f+6*shineLevel*breathe));
                r.SetPropertyBlock(shine);
            }
        }

        void Kindle(LootItem item)
        {
            var e=embers.Find(x=>!x.of && x.level<=0);
            if(e==null)
            {
                if(embers.Count>=MostEmbers) return;
                e=new Ember {light=new GameObject("Relic light").AddComponent<Light>(),loop="relic/"+embers.Count};
                e.light.transform.SetParent(root,false);
                e.light.type=LightType.Point;
                e.light.range=11;
                e.light.color=new Color(.42f,1,.72f);
                e.light.shadows=LightShadows.None;
                e.flare=Flare(e.light.transform,new Color(.22f,1,.55f,.7f),.62f,.3f).transform;
                var haze=Flare(e.light.transform,new Color(.16f,.85f,.46f,.55f),2.4f,.06f);
                e.mist=haze.transform;
                e.haze=haze.sharedMaterial;
                embers.Add(e);
            }
            e.of=item;
            foreach(var r in item.GetComponentsInChildren<MeshRenderer>(true)) Shines(r);
        }

        // Small lights that climb out of the moss and go out.
        ParticleSystem motes;
        void Mote(Vector3 at,int count)
        {
            if(!motes)
            {
                var go=new GameObject("Motes");
                go.transform.SetParent(root,false);
                motes=go.AddComponent<ParticleSystem>();
                motes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=motes.main;
                main.playOnAwake=false;
                main.loop=false;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.gravityModifier=-.006f;
                main.maxParticles=300;
                main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                var emission=motes.emission;
                emission.enabled=false;
                var fade=motes.sizeOverLifetime;
                fade.enabled=true;
                fade.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,0),new Keyframe(.18f,1),new Keyframe(.6f,.8f),new Keyframe(1,0)));
                var sway=motes.noise;
                sway.enabled=true;
                sway.strength=.22f;
                sway.frequency=.5f;
                sway.scrollSpeed=.2f;
                var r=go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial=CampaignKit.Tint(CampaignKit.Active.glow,new Color(.16f,.95f,.5f,.8f));
                r.shadowCastingMode=ShadowCastingMode.Off;
            }
            var emit=new ParticleSystem.EmitParams();
            for(int i=0;i<count;i++)
            {
                emit.position=at+Random.insideUnitSphere*.12f;
                emit.velocity=Vector3.up*Random.Range(.18f,.55f)+Vector3.ProjectOnPlane(Random.insideUnitSphere,Vector3.up)*(count>1 ? .5f : .12f);
                emit.startLifetime=Random.Range(1.8f,4.2f);
                emit.startSize=Random.Range(.016f,.042f);
                motes.Emit(emit,1);
            }
        }

        // It falls to dust: its light goes up and out.
        internal void Dust(Vector3 at)
        {
            Mote(at+Vector3.up*.15f,46);
            CampaignSound.At("relic_dust",at,.8f,30);
        }
    }
}
