using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Light, fire, smoke and moving things. Every machine reads the same levels and draws them alone.
    public sealed partial class CampaignScenery
    {
        internal enum Glow { Always, Night, Gate, Tower, Beacon, Wreck }

        sealed class LampLight
        {
            public Transform at;
            public Light light;
            public MeshRenderer flare;
            public Glow kind;
            public float power,level,phase,size;
        }
        readonly List<LampLight> lamps=new();
        static readonly int Heat=Shader.PropertyToID("_EmissionColor");
        // Lamp glass and window panes are painted as if they always burned. These copies burn with the lamps:
        // 0 with the night, 1 with the generator, 2 with the lamp on the tower.
        readonly List<Material>[] glass={new(),new(),new()};
        readonly float[] lit={-1,-1,-1};
        Material amber;
        readonly Dictionary<string,GameObject> braces=new();
        readonly Dictionary<string,Blaze> fires=new();
        Mesh quad;
        ParticleSystem exhaust,dust,wreckSmoke;
        Transform saw,wreck,mastTop;
        Vector3 sawRest;
        NavMeshObstacle fireRing;
        string cartShown="";
        readonly List<GameObject> cargo=new();
        readonly List<string> cargoNames=new();

        Mesh Quad
        {
            get
            {
                if(quad) return quad;
                quad=new Mesh {name="Glow quad"};
                quad.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),new Vector3(-.5f,.5f),new Vector3(.5f,.5f)};
                quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
                quad.colors=new[]{Color.white,Color.white,Color.white,Color.white};
                quad.triangles=new[]{0,2,1,2,3,1};
                quad.RecalculateBounds();
                return quad;
            }
        }

        // haze 1 drowns in the fog like everything else, 0 is seen across the forest.
        MeshRenderer Flare(Transform parent,Color color,float size,float haze=1)
        {
            var go=new GameObject("Glow");
            go.transform.SetParent(parent,false);
            var s=parent.lossyScale;
            go.transform.localScale=new Vector3(size/s.x,size/s.y,size/s.z);
            go.AddComponent<MeshFilter>().sharedMesh=Quad;
            var r=go.AddComponent<MeshRenderer>();
            var m=CampaignKit.Tint(CampaignKit.Active.glow,color);
            if(m && haze<1) { m=new Material(m); m.SetFloat("_Haze",haze); }
            r.sharedMaterial=m;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            flares.Add(go.transform);
            return r;
        }
        readonly List<Transform> flares=new();

        LampLight Lamp(Transform prop,Glow kind,Color color,float range,float power,float up=.2f,float size=.55f,float haze=1)
        {
            var at=new GameObject("Lamp light").transform;
            at.SetParent(prop,false);
            at.position=prop.position+Vector3.up*up;
            var light=at.gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.color=color;
            light.range=range;
            light.intensity=0;
            light.shadows=LightShadows.None;
            light.enabled=false;
            var lamp=new LampLight {at=at,light=light,kind=kind,power=power,size=size,phase=prop.position.x*3.1f+prop.position.z,
                flare=Flare(at,new Color(color.r,color.g,color.b,.6f),size,haze)};
            lamps.Add(lamp);
            return lamp;
        }

        void Glass()
        {
            var own=new Dictionary<(Material,int),Material>();
            foreach(var place in state.Grid.locations.Select(l=>l.transform).Append(root))
            foreach(var r in place.GetComponentsInChildren<MeshRenderer>(true))
            {
                int set=place!=root ? 0 : TowerLamp && r.transform.IsChildOf(TowerLamp) ? 2 : 1;
                var list=r.sharedMaterials;
                bool any=false;
                for(int i=0;i<list.Length;i++)
                {
                    var m=list[i];
                    if(!m || !(m.name.StartsWith("GlazingAmber") || m.name.StartsWith("DH_STORM_LAMP") ||
                        m.name.StartsWith("DH_STREET_LAMP") || m.name.StartsWith("DH_BASE_GENERATOR"))) continue;
                    if(!own.TryGetValue((m,set),out var copy))
                    {
                        own[(m,set)]=copy=new Material(m);
                        if(m.name.StartsWith("GlazingAmber")) amber=copy;
                        glass[set].Add(copy);
                    }
                    list[i]=copy;
                    any=true;
                }
                if(any) r.sharedMaterials=list;
            }
        }

        void Effects()
        {
            var warm=new Color(1,.66f,.34f);
            var wick=new Color(1,.78f,.52f);
            var home=state.Home;
            foreach(var t in home.GetComponentsInChildren<Transform>())
                if(t.name=="Workbench light" || t.name=="Supper light")
                {
                    // No shadows: twelve more slices in the atlas would leave the flashlight a quarter of its shadow. The glow sits on the wick.
                    // The lamp on the table lights the table, the one that hangs above it lights the room.
                    bool table=t.name=="Supper light";
                    var lamp=Lamp(t,Glow.Night,wick,table ? 3.2f : 5,table ? .9f : 1.6f,table ? .25f : .18f,.34f);
                    lamp.flare.transform.position=CampaignState.FindAll(home,"StormLamp").OrderBy(s=>(s.position-t.position).sqrMagnitude).First().position+Vector3.up*.18f;
                }
                // A fainter glow has no white core. The bulb of a lamp would hang before the shut door of the stove.
                else if(t.name=="Firebox")
                {
                    var fire=Lamp(t,Glow.Always,new Color(1,.56f,.26f),3.8f,1.5f,0,.4f);
                    fire.flare.sharedMaterial=CampaignKit.Tint(CampaignKit.Active.glow,new Color(1,.56f,.26f,.35f));
                    // It looks out of the little door. As a ball of light it shone through the wall onto the grass outside.
                    fire.light.type=LightType.Spot;
                    fire.light.spotAngle=150;
                    fire.light.innerSpotAngle=60;
                    fire.at.rotation=Quaternion.LookRotation(home.transform.TransformDirection(new Vector3(.75f,-.25f,-.6f)));
                }
                else if(t.name=="StormLamp" && t.position.y>home.transform.position.y+1.2f)
                {
                    Hang(t);
                    Lamp(t,Glow.Night,warm,8,2.4f);
                }
            var room=Interior ? Interior.Find("Hanging lamp") : null;
            if(room)
            {
                Hang(room,true);
                Lamp(room,Glow.Night,wick,6.5f,1.9f,.16f,.34f);
            }
            var ring=CampaignState.Find(home,"FireRing");
            if(ring) fires["home"]=new Blaze(this,ring,.85f);
            // A street lamp from the old road, fed by the generator, over the front gate.
            var gate=Gates[0];
            var inside=gate.position-gate.rotation*Vector3.forward*2.4f+gate.rotation*Vector3.right*(gate.width*.5f+.5f);
            var post=CampaignKit.Place("DH_STREET_LAMP_POST_V01",root,Floor(inside+Vector3.up*3)+Vector3.down*.05f,
                Quaternion.LookRotation(gate.rotation*Vector3.back));
            var head=new GameObject("Head").transform;
            head.SetParent(post,false);
            head.localPosition=new Vector3(0,3.72f,-.47f);
            Lamp(head,Glow.Gate,new Color(1,.8f,.52f),15,7,0,.9f);
            Glass();

            foreach(var site in state.Grid.locations)
            {
                if(site.kind==Kind.Base) continue;
                foreach(var t in CampaignState.FindAll(site,"StormLamp"))
                {
                    Hang(t);
                    Lamp(t,Glow.Night,warm,8.5f,2.6f);
                }
                // Somebody still sits behind a few of the windows. Nobody opens.
                var rng=new System.Random(state.Grid.recipe.Stream(WorldRecipe.Domain.Props,900+(int)site.kind));
                if(site.kind is Kind.Settlement or Kind.Sawmill or Kind.Storage)
                    foreach(var t in CampaignState.FindAll(site,"KitWindow"))
                    {
                        if(rng.Next(100)>=(site.kind==Kind.Settlement ? 24 : 16)) continue;
                        var pane=new GameObject("Lit window").transform;
                        pane.SetParent(t,false);
                        pane.localPosition=new Vector3(0,1.75f,.55f);
                        // The glass of the villages is solid and dark: the pane itself has to burn, the light only falls on the ground outside.
                        Lamp(pane,Glow.Night,new Color(1,.6f,.28f),6.5f,2.4f,0,0);
                        if(amber) foreach(var r in t.GetComponentsInChildren<MeshRenderer>(true))
                            r.sharedMaterials=r.sharedMaterials.Select(m=>m && m.name.StartsWith("Glazing") ? amber : m).ToArray();
                    }
            }

            var mast=state.SiteOf(Kind.Radio);
            if(mast)
            {
                mastTop=new GameObject("Beacon").transform;
                mastTop.SetParent(root,false);
                var lattice=mast.GetComponentsInChildren<MeshRenderer>().OrderByDescending(r=>r.bounds.max.y).First().bounds;
                mastTop.position=new Vector3(lattice.center.x,lattice.max.y+.4f,lattice.center.z);
                Lamp(mastTop,Glow.Beacon,new Color(1,.13f,.07f),24,9,0,3.4f,.12f);
            }
            if(TowerLamp) CampaignBeam.Attach(Lamp(TowerLamp,Glow.Tower,new Color(1,.86f,.6f),30,14,.42f,4.2f,.1f).light,false);
            var camp=CampaignState.Find(state.SiteOf(Kind.Camp),"FireRing");
            if(camp)
            {
                fires["camp"]=new Blaze(this,camp,1.25f);
                if(state.Owner || !Mirror.NetworkClient.active || Mirror.NetworkServer.active)
                {
                    fireRing=new GameObject("Fire keeps him away").AddComponent<NavMeshObstacle>();
                    fireRing.transform.SetParent(root,false);
                    fireRing.transform.position=camp.position;
                    fireRing.shape=NavMeshObstacleShape.Capsule;
                    fireRing.radius=7.5f;
                    fireRing.height=8;
                    fireRing.carveOnlyStationary=false;
                    fireRing.carving=true;
                    fireRing.enabled=false;
                }
            }
            saw=CampaignState.Find(state.SiteOf(Kind.Sawmill),"KitMillSaw");
            if(saw)
            {
                sawRest=saw.localPosition;
                blade=Part(saw,"Blade");
                dust=Smoke(saw,saw.position+Vector3.up*1.1f,new Color(.72f,.6f,.42f,.32f),.4f,26,1.6f);
            }
            (generatorRest,generatorTurn)=(Generator.localPosition,Generator.localRotation);
            fan=Part(Generator,"Fan");
            carriage=Part(state.SiteOf(Kind.Sawmill)?.transform,"Carriage");
            if(carriage) carriageRest=carriage.localPosition;
            axles=new[]{"Axle1","Axle2"}.Select(n=>Part(carriage,n)).Where(t=>t).ToArray();
            shutter=Part(state.SiteOf(Kind.Lookout)?.transform,"DH_LOOKOUT_SHUTTER_0");
            if(shutter) (shutterRest,shutterTurn)=(shutter.localPosition,shutter.localRotation);
            exhaust=Smoke(Generator,Generator.TransformPoint(.62f,1.66f,.36f),new Color(.30f,.31f,.33f,.13f),.34f,17,2.1f);
            wreck=CampaignState.Find(state.SiteOf(Kind.Truck),"KitTruck");
            if(wreck)
            {
                wreckSmoke=Smoke(wreck,wreck.TransformPoint(2.3f,.4f,.7f),new Color(.4f,.4f,.42f,.3f),.35f,14,2.4f);
                foreach(float z in new[]{-.72f,.72f})
                {
                    var eye=new GameObject("Wreck light").transform;
                    eye.SetParent(wreck,false);
                    eye.localPosition=new Vector3(-2.55f,.92f,z);
                    Lamp(eye,Glow.Wreck,new Color(1,.9f,.7f),11,5,0,.8f);
                }
            }
            wispLight=new GameObject("Will-o'-the-wisp").AddComponent<Light>();
            wispLight.transform.SetParent(root,false);
            wispLight.type=LightType.Point;
            wispLight.range=13;
            wispLight.color=new Color(1,.95f,.82f);
            wispLight.intensity=0;
            wispLight.shadows=LightShadows.None;
            wispFlare=Flare(wispLight.transform,new Color(1,.96f,.86f,.9f),.8f,.45f);
            wispLight.gameObject.SetActive(false);
        }

        ParticleSystem Smoke(Transform parent,Vector3 at,Color color,float size,float rate,float life)
        {
            var go=new GameObject("Smoke");
            go.transform.SetParent(parent,true);
            go.transform.position=at;
            go.transform.rotation=Quaternion.LookRotation(Vector3.up);
            var p=go.AddComponent<ParticleSystem>();
            p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=p.main;
            main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(life*.7f,life*1.3f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.35f,.9f);
            main.startSize=new ParticleSystem.MinMaxCurve(size*.7f,size*1.4f);
            main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
            main.startColor=color;
            main.maxParticles=140;
            // Its first bounds lie at the middle of the map, and Unity would let it sleep until somebody looks there.
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=p.emission;
            emission.rateOverTime=rate;
            var shape=p.shape;
            shape.shapeType=ParticleSystemShapeType.Cone;
            shape.angle=12;
            shape.radius=.06f;
            var grow=p.sizeOverLifetime;
            grow.enabled=true;
            grow.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.45f,1,2.1f));
            var fade=p.colorOverLifetime;
            fade.enabled=true;
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(0,1)});
            fade.color=g;
            var wind=p.velocityOverLifetime;
            wind.enabled=true;
            wind.space=ParticleSystemSimulationSpace.World;
            wind.x=new ParticleSystem.MinMaxCurve(.12f,.5f);
            wind.y=new ParticleSystem.MinMaxCurve(.1f,.3f);
            wind.z=new ParticleSystem.MinMaxCurve(-.1f,.2f);
            var r=go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial=CampaignKit.Tint(CampaignKit.Active.smoke,Color.white);
            r.shadowCastingMode=ShadowCastingMode.Off;
            return p;
        }

        static void Run(ParticleSystem p,bool on)
        {
            if(!p || p.isEmitting==on) return;
            if(on) p.Play();
            else p.Stop(true,ParticleSystemStopBehavior.StopEmitting);
        }

        // --- fire ---------------------------------------------------------------------------------

        sealed class Blaze
        {
            readonly ParticleSystem flames,sparks,smoke;
            readonly Light light;
            readonly MeshRenderer flare;
            readonly float scale;
            internal readonly Vector3 at;
            readonly List<Material> embers=new();
            float level,heat=.02f;

            internal Blaze(CampaignScenery owner,Transform ring,float size)
            {
                scale=size;
                at=ring.position+Vector3.up*.18f;
                var go=new GameObject("Fire").transform;
                go.SetParent(owner.root,false);
                go.position=at;
                // Upright tongues that stand in the embers. Flame.shader draws and turns them, a particle only says where, how high and how old.
                flames=Make(go,CampaignLook.Active.flame,15,new Vector2(.55f,1.05f),new Vector2(.2f,.5f)*size,new Vector2(.7f,1.3f)*size,.2f*size,40);
                flames.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                    {ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV,ParticleSystemVertexStream.AgePercent,
                    ParticleSystemVertexStream.StableRandomX,ParticleSystemVertexStream.Center,ParticleSystemVertexStream.SizeX});
                sparks=Make(go,CampaignKit.Tint(CampaignKit.Active.glow,new Color(1,.62f,.25f,1)),9,new Vector2(1.1f,2.6f),
                    new Vector2(1,2.6f)*size,new Vector2(.02f,.05f),.3f*size,60);
                var noise=sparks.noise;
                noise.enabled=true;
                noise.strength=.8f;
                noise.frequency=.7f;
                smoke=owner.Smoke(go,at+Vector3.up*.9f*size,new Color(.22f,.22f,.23f,.085f),.55f*size,10,4.2f);
                light=new GameObject("Firelight").AddComponent<Light>();
                light.transform.SetParent(go,false);
                light.transform.localPosition=Vector3.up*.75f;
                light.type=LightType.Point;
                light.color=new Color(1,.62f,.33f);
                light.range=15*size;
                light.shadows=LightShadows.Soft;
                light.shadowStrength=.85f;
                light.enabled=false;
                // A wide weak haze round the flames. It belongs to them and not to the lamp, which hangs higher so that the logs throw no shadows.
                flare=owner.Flare(go,new Color(1,.42f,.15f,.16f),3.6f*size,.35f);
                flare.transform.localPosition=Vector3.up*(.5f*size);
                flare.enabled=false;
                foreach(var r in ring.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var own=r.sharedMaterials;
                    for(int i=0;i<own.Length;i++)
                        if(own[i] && own[i].IsKeywordEnabled("_EMISSION")) embers.Add(own[i]=new Material(own[i]));
                    r.sharedMaterials=own;
                }
            }

            internal void Forget()
            {
                foreach(var m in embers) Destroy(m);
            }

            static ParticleSystem Make(Transform parent,Material material,float rate,Vector2 life,Vector2 speed,Vector2 size,float radius,int max)
            {
                var go=new GameObject("Particles");
                go.transform.SetParent(parent,false);
                go.transform.localRotation=Quaternion.LookRotation(Vector3.up);
                var p=go.AddComponent<ParticleSystem>();
                p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=p.main;
                main.playOnAwake=false;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startLifetime=new ParticleSystem.MinMaxCurve(life.x,life.y);
                main.startSpeed=new ParticleSystem.MinMaxCurve(speed.x,speed.y);
                main.startSize=new ParticleSystem.MinMaxCurve(size.x,size.y);
                main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
                main.maxParticles=max;
                main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate; // as in Smoke
                var emission=p.emission;
                emission.rateOverTime=rate;
                var shape=p.shape;
                shape.shapeType=ParticleSystemShapeType.Cone;
                shape.angle=9;
                shape.radius=radius;
                var r=go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial=material;
                r.shadowCastingMode=ShadowCastingMode.Off;
                return p;
            }

            string loop; // Joined once, not every frame.
            internal void Update(CampaignScenery owner,string id,bool on,float distance)
            {
                level=Mathf.MoveTowards(level,on ? 1 : 0,Time.deltaTime*.8f);
                bool near=distance<120;
                Run(flames,on && near);
                Run(sparks,on && near);
                Run(smoke,on && near);
                float t=Time.time;
                float flick=.78f+.34f*Mathf.PerlinNoise(t*7.3f,scale*9)+.12f*Mathf.Sin(t*23);
                light.enabled=level>.01f && distance<90;
                light.intensity=8*scale*level*flick;
                // The flame leans, so the shadows around it are never still.
                light.transform.localPosition=new Vector3(Mathf.PerlinNoise(t*2.3f,3)-.5f,1.5f+.5f*Mathf.PerlinNoise(t*3.1f,8),Mathf.PerlinNoise(5,t*2.6f)-.5f)*.5f*scale;
                // Embers stay red for a minute after the flames.
                float was=heat;
                heat=level>heat ? level : Mathf.MoveTowards(heat,level,Time.deltaTime*.016f);
                if(heat>0 || was>0)
                    foreach(var m in embers) m.SetColor(Heat,Color.white*(heat*Mathf.Lerp(.8f,flick,level)));
                flare.enabled=level>.01f;
                flare.transform.localScale=Vector3.one*(3.6f*scale*(.9f+.14f*flick)*level);
                owner.Ears.Loop(loop??="fire "+id,"fire",at,.8f*level,30,on);
            }
        }

        // --- levels --------------------------------------------------------------------------------

        internal void Refresh()
        {
            foreach(var id in state.LevelIds.ToArray()) Changed(id,state.Level(id));
        }

        void Changed(string id,float value)
        {
            bool on=value>.5f;
            if(ShowHazard(id,value) || ShowSlip(id) || ShowThing(id,value) || ShowSiege(id,on) || ShowBench(id,value)) return;
            if(id.EndsWith("/broken")) { if(state.devices.TryGetValue(id.Substring(0,id.Length-7),out var door)) door.Fallen(on); }
            else if(id==CampaignState.Hostage) Generator.gameObject.SetActive(!on);
            else if(id.EndsWith("/taken") && state.devices.TryGetValue(id.Substring(0,id.Length-5)+"axe",out var axe)) axe.gameObject.SetActive(!on);
            else if(id==state.Key(Kind.Camp,"fire") && fireRing)
            {
                if(on) StartCoroutine(Circle());
                else { fireRing.enabled=false; state.PathsChanged(); }
            }
        }

        // A wolf whose ground is cut out under him has no way any more. He leaves the light first.
        System.Collections.IEnumerator Circle()
        {
            var middle=fireRing.transform.position;
            for(float t=0;t<12 && WerewolfAI.All.Any(w=>w && w.IsActiveInWorld && Vector3.Distance(w.transform.position,middle)<8.3f);t+=.2f)
                yield return new WaitForSeconds(.2f);
            if(!state.On(state.Key(Kind.Camp,"fire"))) yield break;
            fireRing.enabled=true;
            state.PathsChanged();
        }

        // --- every frame ----------------------------------------------------------------------------

        Camera eye;
        float slow;

        void LateUpdate()
        {
            if(!state || !state.Clock || !Generator) return;
            if(!eye || !eye.isActiveAndEnabled) eye=Camera.main ? Camera.main : FindFirstObjectByType<Camera>();
            var view=eye ? eye.transform.position : Vector3.zero;
            bool dark=state.Clock.IsNight || state.Clock.PhaseProgress>.86f || (state.Clock.CurrentDay>1 && state.Clock.PhaseProgress<.05f);
            bool power=state.On(CampaignState.Power);
            Swing(Time.deltaTime);
            for(int i=0;i<glass.Length;i++)
            {
                float goal=(i==0 ? dark : i==1 ? power : state.On(state.Key(Kind.Lookout,"lamp"))) ? 1 : 0;
                float burn=lit[i]<0 ? goal : Mathf.MoveTowards(lit[i],goal,Time.deltaTime*(i==0 ? .8f : 2.2f));
                if(burn==lit[i]) continue;
                lit[i]=burn;
                foreach(var pane in glass[i]) pane.SetColor(Heat,Color.white*burn);
            }
            float dim=Dim;
            foreach(var lamp in lamps)
            {
                if(!lamp.at) continue;
                bool want=lamp.kind switch
                {
                    Glow.Night => dark,
                    Glow.Gate => power,
                    Glow.Tower => state.On(state.Key(Kind.Lookout,"lamp")),
                    Glow.Beacon => Mathf.Repeat(Time.time,3.2f)<1.1f,
                    Glow.Wreck => state.On(state.Key(Kind.Truck,"truck/run")),
                    _ => true
                };
                lamp.level=Mathf.MoveTowards(lamp.level,want ? 1 : 0,Time.deltaTime*(lamp.kind==Glow.Beacon ? 4 : 2.2f));
                float d=Vector3.Distance(view,lamp.at.position);
                float flick=lamp.kind is Glow.Beacon or Glow.Wreck ? 1 : lamp.kind==Glow.Gate ?
                    (Mathf.PerlinNoise(Time.time*3+lamp.phase,1)>.17f ? 1 : .55f) : .86f+.2f*Mathf.PerlinNoise(Time.time*4.3f,lamp.phase);
                if(lamp.kind is Glow.Night or Glow.Gate or Glow.Tower && lamp.level>0) flick*=1-Fear(lamp.at.position)*(Mathf.PerlinNoise(Time.time*11,lamp.phase)>.52f ? .8f : .12f);
                if(power && lamp.kind is Glow.Night or Glow.Gate) flick*=dim;
                float reach=Mathf.Clamp01(lamp.kind==Glow.Tower ? (140-d)/25 : (62-d)/12);
                lamp.light.enabled=lamp.level*reach>.01f;
                lamp.light.intensity=lamp.power*lamp.level*flick*reach;
                lamp.flare.enabled=lamp.level>.01f && d<900;
                bool signal=lamp.kind is Glow.Beacon or Glow.Tower;
                // Nothing is drawn behind the far plane, 500 m. The two signals of the forest come nearer and shrink by as much.
                float pull=signal ? Mathf.Min(1,440/Mathf.Max(1,d)) : 1;
                if(signal) lamp.flare.transform.position=view+(lamp.at.position-view)*pull;
                lamp.flare.transform.localScale=Scaled(lamp.at,lamp.size*lamp.level*(.85f+.15f*flick)*(signal ? Mathf.Clamp(d/90,1,3.2f)*pull : 1));
            }
            // Nothing can burn in a downpour. The stove inside does.
            bool wet=state.World==WorldCondition.Downpour;
            foreach(var fire in fires)
                fire.Value.Update(this,fire.Key,fire.Key=="home" ? dark && !wet : state.On(state.Key(Kind.Camp,"fire")),Vector3.Distance(view,fire.Value.at));
            foreach(var f in flares) if(f && f.gameObject.activeInHierarchy) f.rotation=eye ? eye.transform.rotation : Quaternion.identity;

            Ears.Engine(GeneratorPosition,power);
            Ears.Loop("stove","hearth",state.Home.transform.TransformPoint(-1.93f,.6f,1.5f),.4f,8,true);
            Run(exhaust,power);
            Crackle(power);
            bool sawing=state.On(state.Key(Kind.Sawmill,"saw")) && !state.On(state.Jam);
            if(saw)
            {
                Ears.Loop("saw","saw",saw.position+Vector3.up,1,430,sawing);
                Run(dust,sawing);
                saw.localPosition=sawRest+(sawing ? new Vector3(Mathf.Sin(Time.time*61),Mathf.Sin(Time.time*83),0)*.004f : Vector3.zero);
            }
            if(wreck)
            {
                bool running=state.On(state.Key(Kind.Truck,"truck/run"));
                Ears.Loop("wreck","engine",wreck.position+Vector3.up,1,190,running);
                Run(wreckSmoke,running);
            }
            Sway(view,power,sawing);
            MoveTruck();
            MoveCart();
            MoveWisp();
            MoveRelics();
            MoveCrows(view);
            MoveStrays(view);
            Hares.Step(view,Time.deltaTime);
            MoveThings(view);
            MoveBench();
            MoveStore();
            ShowCargo();
            ShowStrap();
            MovePassing();
            if((slow-=Time.deltaTime)>0) return;
            slow=.4f;
        }

        // Light does not like him. Lamps and torches begin to stutter when he is near, seen or not.
        internal static float Fear(Vector3 p)
        {
            float fear=0,reach=CampaignState.LampFear;
            foreach(var w in WerewolfAI.All)
                if(w && w.IsActiveInWorld && !w.IsAsleep) fear=Mathf.Max(fear,Mathf.Clamp01((reach-Vector3.Distance(w.transform.position,p))/9));
            return fear;
        }

        static Vector3 Scaled(Transform parent,float size)
        {
            var s=parent.lossyScale;
            return new Vector3(size/s.x,size/s.y,size/s.z);
        }

        // --- fence ------------------------------------------------------------------------------------

        float spark;
        void Crackle(bool power)
        {
            if(!power || wire.Count==0 || (spark-=Time.deltaTime)>0) return;
            spark=Random.Range(.5f,2.4f);
            var at=wire[Random.Range(0,wire.Count)]+Random.insideUnitSphere*.5f;
            Sparks(at,Random.Range(3,9),.5f);
            if(Random.value<.5f) CampaignSound.At("crackle_short",at,.35f,16);
        }

        ParticleSystem sparks;
        internal void Sparks(Vector3 at,int count,float force) => Sparks(at,count,force,1);
        // The same a hand's breadth before the eye.
        internal void Glints(Vector3 at,int count,float force) => Sparks(at,count,force,.16f);
        void Sparks(Vector3 at,int count,float force,float size)
        {
            if(!sparks)
            {
                var go=new GameObject("Sparks");
                go.transform.SetParent(root,false);
                sparks=go.AddComponent<ParticleSystem>();
                sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=sparks.main;
                main.playOnAwake=false;
                main.loop=false;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.gravityModifier=.9f;
                main.maxParticles=260;
                main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                var emission=sparks.emission;
                emission.enabled=false;
                var r=go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial=CampaignKit.Tint(CampaignKit.Active.glow,new Color(.62f,.86f,1,1));
                r.renderMode=ParticleSystemRenderMode.Stretch;
                r.velocityScale=.035f;
                r.lengthScale=1.3f;
                r.shadowCastingMode=ShadowCastingMode.Off;
            }
            var emit=new ParticleSystem.EmitParams {position=at};
            for(int i=0;i<count;i++)
            {
                emit.velocity=Random.onUnitSphere*Random.Range(1.2f,4.2f)*(size<1 ? .32f*force : Mathf.Max(.6f,force));
                emit.startLifetime=Random.Range(.12f,.42f);
                emit.startSize=Random.Range(.018f,.045f)*size;
                sparks.Emit(emit,1);
            }
        }

        internal void Zap(Vector3 at)
        {
            var c=state.Home.transform.position;
            var side=Vector3.ProjectOnPlane(at-c,Vector3.up).normalized;
            var p=c+side*Ring;
            p.y=at.y+1;
            for(int i=0;i<4;i++) Sparks(p+Random.insideUnitSphere*.7f,16,1.3f);
            StartCoroutine(Flash(p));
            Dip(1.1f);
        }

        System.Collections.IEnumerator Flash(Vector3 at)
        {
            var light=new GameObject("Arc").AddComponent<Light>();
            light.transform.SetParent(root,false);
            light.transform.position=at;
            light.type=LightType.Point;
            light.color=new Color(.55f,.8f,1);
            light.range=17;
            for(float t=0;t<.55f;t+=Time.deltaTime)
            {
                light.intensity=Random.Range(2f,26f)*(1-t/.55f);
                yield return null;
            }
            Destroy(light.gameObject);
        }

        // --- the collector himself -----------------------------------------------------------------------

        Transform collector;
        Animator boss;
        CollectorBody boots;
        static readonly int TakeAct=Animator.StringToHash("Take"),NodAct=Animator.StringToHash("Nod");
        const float Pace=1.3f,Steps=1.75f,Halt=.45f; // How fast he walks, how long until he slows down, and how long that takes.
        Vector3 bowFrom,bowOver,bowTo;    // His way around the corner of the bumper.
        float turnLeft;
        bool comes,leaves,greeted,inside;
        int owed;

        // In front of the one who opens his eyes in the yard, see WorldExplorer.Spawn. Nothing stands there that he would stand in.
        Vector3 stand;
        bool stood;
        float firstWalk=12;
        internal Vector3 MeetingStand
        {
            get
            {
                if(stood) return stand;
                stood=true;
                var site=state.Home;
                var home=site.transform;
                var entry=home.TransformPoint(site.entrances[0]);
                var road=site.roadLinks.Length>0 ? home.TransformPoint(site.roadLinks[0]) : entry-home.forward*12;
                var axis=Vector3.ProjectOnPlane(road-entry,Vector3.up).normalized;
                float away=4.5f+(float)new System.Random(state.Grid.recipe.Stream(WorldRecipe.Domain.SoloSpawn,0)).NextDouble()*5+2.3f;
                stand=Floor(entry+axis*away+Vector3.up*2);
                for(int i=0;i<14;i++)
                {
                    var p=Floor(entry+axis*(away+(i%7)*.12f)+home.right*((i&1)==0 ? 1 : -1)*(.3f+i*.16f)+Vector3.up*2);
                    if(Physics.CheckCapsule(p+Vector3.up*.55f,p+Vector3.up*1.6f,.34f,~0,QueryTriggerInteraction.Ignore)) continue;
                    stand=p;
                    break;
                }
                float edge=Truck.InverseTransformPoint(Gates[0].position).z<0 ? -1 : 1;
                Vector3 a=stand,b=TruckAt(-2.35f,edge*1.75f),c=TruckAt(-.55f,edge*1.32f);
                firstWalk=1.9f+(Vector3.Distance(a,b)+Vector3.Distance(b,c))/Pace;
                return stand;
            }
        }
        // Where the truck stops, whether it stands there or not.
        Vector3 TruckAt(float x,float z)
        {
            Drive(0,out var p,out var r);
            return p+r*Vector3.Scale(new Vector3(x,0,z),Truck.localScale);
        }

        int spoke=-1;
        void ShowCollector(bool here)
        {
            bool first=state.Clock && state.Clock.CurrentDay==1;
            if(state.Collector!=CampaignState.Call.Leaving) inside=false;
            here&=!inside; // At the door he is gone, not walking on the spot until the truck starts.
            if(!collector && here && CampaignKit.Has("Collector"))
            {
                collector=CampaignKit.Place("Collector",root,Vector3.zero,Quaternion.identity);
                foreach(var c in collector.GetComponentsInChildren<Collider>()) Destroy(c);
                // Everybody walks up to the man, not to his truck. Both take the money.
                var box=collector.gameObject.AddComponent<BoxCollider>();
                box.isTrigger=true;
                box.center=Vector3.up*.95f;
                box.size=new Vector3(.7f,1.9f,.6f);
                var hand=collector.gameObject.AddComponent<WorldDevice>();
                hand.id=state.Home.Socket("collector");
                hand.action=WorldDevice.Action.Collector;
                hand.site=state.Home;
                hand.state=state;
                boss=collector.GetComponentInChildren<Animator>();
                boots=collector.gameObject.AddComponent<CollectorBody>();
            }
            if(!collector) return;
            if(collector.gameObject.activeSelf!=here)
            {
                if(!here && leaves) CampaignSound.At("cab_door",collector.position+Vector3.up*1.2f,.9f,45);
                collector.gameObject.SetActive(here);
            }
            if(!here)
            {
                comes=leaves=greeted=false;
                owed=0;
                return;
            }
            // He waits at the corner of the bumper that is next to the road, with one shoulder in the beam of the headlight.
            float side=Truck.InverseTransformPoint(Gates[0].position).z<0 ? -1 : 1,time=state.CallTime;
            // On the first morning he has come up to the cabin to say what he has to say.
            Vector3 at=first ? MeetingStand : Truck.TransformPoint(-2.95f,0,side*1.02f),corner=Truck.TransformPoint(-2.35f,0,side*1.75f),door=Truck.TransformPoint(-.55f,0,side*1.32f);
            if(state.Collector==CampaignState.Call.Leaving)
            {
                GoBack(at,corner,door,time);
                return;
            }
            if(time<Steps+Halt)
            {
                if(!comes)
                {
                    comes=true;
                    (bowFrom,bowOver,bowTo)=(door,corner,at);
                    if(time<.8f) CampaignSound.At("cab_door",door+Vector3.up*1.2f,.9f,45);
                }
                float slow=Mathf.Max(0,time-Steps),u=Along(Pace*(time-slow*slow/(2*Halt)));
                boots.Go(Floor(Bow(u)+Vector3.up*3),Way(u));
                return;
            }
            comes=false;
            var me=PlayerHealth.LocalPlayer;
            float far=me ? Vector3.Distance(me.transform.position,at) : 99;
            boots.Go(Floor(at+Vector3.up*3),far<14 ? me.transform.position-at : Gates[0].position-Truck.position);
            // He underlines what he says.
            if(first && CampaignTalk.On && CampaignTalk.Index!=spoke)
            {
                spoke=CampaignTalk.Index;
                if(spoke>0) Act(NodAct);
                greeted=true;
            }
            if(!greeted && !boots.Turns && far<4.2f && time>Steps+.6f)
            {
                greeted=true;
                Act(NodAct);
            }
            // Money changes hands: he weighs it, nods and puts it into his coat. Whoever pays at the cash box is too far away for that.
            int due=state.DueNow;
            if(due<owed && PlayerHealth.AllPlayers.Any(p=>p && !p.IsDead && (p.transform.position-at).sqrMagnitude<12)) Act(TakeAct);
            owed=due;
        }

        void Act(int what,float from=0,float blend=.2f)
        {
            if(boss) boss.CrossFadeInFixedTime(what,blend,0,from);
        }

        // A curt nod, he turns to his truck, around the bumper and into the cab.
        void GoBack(Vector3 at,Vector3 corner,Vector3 door,float time)
        {
            if(!leaves)
            {
                leaves=true;
                (bowFrom,bowOver,bowTo)=((boots.Place-at).sqrMagnitude<9 ? boots.Place : at,corner,door);
                turnLeft=Mathf.DeltaAngle(Quaternion.LookRotation(Way(0)).eulerAngles.y,boots.Looks);
                Act(NodAct,time);
            }
            float turned=Mathf.SmoothStep(0,1,(time-.4f)/1.2f),gone=Mathf.Max(0,time-1.35f);
            float u=Along(Pace*(gone<.5f ? gone*gone : gone-.25f));
            boots.Go(Floor(Bow(u)+Vector3.up*3),Quaternion.Euler(0,turnLeft*(1-turned),0)*Way(u));
            inside=u>=1;
        }

        Vector3 Bow(float u) => (1-u)*(1-u)*bowFrom+2*u*(1-u)*bowOver+u*u*bowTo;
        Vector3 Way(float u) => Vector3.ProjectOnPlane(2*(1-u)*(bowOver-bowFrom)+2*u*(bowTo-bowOver),Vector3.up);

        // How far around the corner so many metres take him.
        float Along(float metres)
        {
            float u=0;
            for(int i=0;i<400 && metres>0 && u<1;i++)
            {
                float step=Mathf.Min(metres,.08f);
                u=Mathf.Min(1,u+step/Mathf.Max(.2f,Way(u).magnitude));
                metres-=step;
            }
            return u;
        }

        // --- cart ------------------------------------------------------------------------------------------

        Vector3 axle;
        bool rolling,mud,smooth=true;
        int loaded=int.MaxValue;     // what lay on it when this machine looked last
        float handUntil;
        float nextGround;
        const float Shaft=1.71f,AxleZ=.39f;

        internal void CartAt(Vector4 pose)
        {
            if(!Cart || pose==Vector4.zero) return;
            Cart.SetPositionAndRotation(new Vector3(pose.x,pose.y,pose.z),Quaternion.Euler(0,pose.w,0));
            Cart.position=Floor(Cart.position+Vector3.up*2);
        }

        Transform wheelL,wheelR;
        Vector3 left0,right0;
        static void Roll(Transform wheel,float way)
        {
            if(wheel && Mathf.Abs(way)<.5f) wheel.localRotation*=Quaternion.Euler(way/.5f*Mathf.Rad2Deg,0,0);
        }

        // The puller holds the shafts, the axle follows. Everyone computes it from where he walks.
        void MoveCart()
        {
            var cart=Cart;
            if(!cart) return;
            var who=state.CartPuller;
            var me=PlayerHealth.LocalPlayer ? PlayerHealth.LocalPlayer.GetComponent<PlayerController>() : null;
            bool mine=who && me && who==me.transform;
            if(me)
            {
                // The weight does not care which pocket it is in.
                bool gold=false;
                for(int i=0;i<PlayerInventory.SlotCount && !gold;i++)
                    gold=PlayerInventory.LocalInventory && CampaignState.Is(PlayerInventory.LocalInventory.GetSlot(i),"Loot_GoldBar");
                me.Burdened=mine || gold;
                me.Pulling=mine;
                if(Time.time>=nextGround && me.IsGrounded)
                {
                    nextGround=Time.time+.3f;
                    mud=Ears.Mud(me.transform.position);
                    smooth=!mine || OnRoad(me.transform.position);
                }
                float pace=mine ? CampaignRules.CartPace(state.CargoBoards,smooth,state.CartPushed,state.On(CampaignRules.WheelsId))/me.WalkSpeed : gold ? .9f : 1;
                me.SetSpeedMultiplier(pace*(mud ? .8f : 1));
            }
            // Whoever loads it has the next thing in his hand at once, and E, E, E empties his pockets.
            int load=state.CargoCount;
            bool near=me && !who && (cart.position-me.transform.position).sqrMagnitude<16;
            if(load>loaded && near) handUntil=Time.time+.8f;
            loaded=load;
            if(near && Time.time<handUntil && state.NextToLoad()) handUntil=0;
            // R takes off what he looks at, else the last thing, while he pulls and while he only stands beside it.
            if(me && Input.GetKeyDown(KeyCode.R) && !CampaignMenu.Open && !state.AtBench && (cart.position-me.transform.position).sqrMagnitude<16)
                state.Unload(me.gameObject,Aimed());
            if(!who)
            {
                if(rolling)
                {
                    rolling=false;
                    CartAt(state.CartPose);
                    Ears.Loop("cart","cart",cart.position,0,1,false);
                }
                return;
            }
            if(!rolling)
            {
                rolling=true;
                axle=cart.position+cart.forward*AxleZ;
                left0=right0=axle;
                if(!wheelL) wheelL=Part(cart,"WheelL");
                if(!wheelR) wheelR=Part(cart,"WheelR");
            }
            var hand=who.position-who.forward*.42f;
            var way=Vector3.ProjectOnPlane(hand-axle,Vector3.up);
            if(way.sqrMagnitude<.01f) way=-cart.forward;
            var before=axle;
            Vector3 l=left0,r=right0;
            axle=hand-way.normalized*Shaft;
            axle.y=hand.y;
            axle=Floor(axle+Vector3.up*2);
            var forward=-way.normalized;
            var side=Vector3.Cross(Vector3.up,forward)*.65f;
            var left=Floor(axle-side+Vector3.up*2);
            var right=Floor(axle+side+Vector3.up*2);
            float roll=Mathf.Atan2(right.y-left.y,1.3f)*Mathf.Rad2Deg;
            float lift=Mathf.Asin(Mathf.Clamp((who.position.y+.86f-(axle.y+.5f)+.12f)/Shaft,-.5f,.6f))*Mathf.Rad2Deg;
            var rotation=Quaternion.LookRotation(forward)*Quaternion.Euler(lift,0,roll);
            // A wheel drops into a hole and is pulled out of it, the load does not jump with every pebble.
            float soft=1-Mathf.Exp(-14*Time.deltaTime);
            var place=(left+right)*.5f+Vector3.up*.5f-rotation*new Vector3(0,.5f,AxleZ);
            place.y=Mathf.Lerp(cart.position.y,place.y,soft);
            cart.SetPositionAndRotation(place,Quaternion.Slerp(cart.rotation,rotation,Mathf.Max(soft,.35f)));
            // Each wheel rolls its own way: in a curve the outer one turns faster.
            left0=left;
            right0=right;
            Roll(wheelL,Vector3.Dot(left-l,forward));
            Roll(wheelR,Vector3.Dot(right-r,forward));
            float speed=Vector3.Distance(before,axle)/Mathf.Max(.001f,Time.deltaTime);
            Ears.Loop("cart","cart",cart.position,Mathf.Clamp01(speed/2.4f)*.7f,28,speed>.25f);
        }

        internal bool OnRoad(Vector3 p)
        {
            foreach(var road in state.Grid.routes)
                for(int i=1;i<road.points.Length;i++)
                {
                    var a=road.points[i-1];
                    var leg=road.points[i]-a;
                    leg.y=0;
                    var to=p-a;
                    to.y=0;
                    float t=Mathf.Clamp01(Vector3.Dot(to,leg)/Mathf.Max(.01f,leg.sqrMagnitude));
                    if((to-leg*t).sqrMagnitude<Mathf.Pow(road.width*.5f+.8f,2)) return true;
                }
            return false;
        }

        // Everything at its true size: side by side on the boards, then on top of each other, the wide side down as it stands anyway.
        void ShowCargo()
        {
            if(!Cart || cartShown==state.Word("cart")) return;
            bool fresh=cartShown==null;
            string before=cartShown;
            cartShown=state.Word("cart");
            // What stays is the same thing as before, only the new and the missing one pass through somebody's arms.
            var was=string.IsNullOrEmpty(before) ? System.Array.Empty<string>() : before.Split(';');
            var words=cartShown.Length==0 ? System.Array.Empty<string>() : cartShown.Split(';');
            var kept=new GameObject[words.Length];
            for(int pass=0;pass<2;pass++)
                for(int i=0;i<words.Length;i++)
                    for(int j=0;j<was.Length && j<cargo.Count && !kept[i];j++)
                        if(cargo[j] && (pass==0 ? was[j]==words[i] : cargoNames[j]==CampaignState.Loaded(words[i],out _)))
                        {
                            kept[i]=cargo[j];
                            cargo[j]=null;
                        }
            for(int j=0;j<cargo.Count;j++) if(cargo[j]) Goes(cargo[j].transform,cargoNames[j]);
            cargo.Clear();
            cargoNames.Clear();
            if(words.Length==0) return;
            Bare();
            var sizes=new List<Bounds>();
            var came=new List<int>();
            for(int n=0;n<words.Length;n++)
            {
                string word=words[n],named=CampaignState.Loaded(word,out int repair);
                cargoNames.Add(named);
                var source=state.Look(named);
                // An empty place in the list, so that the numbers stay those of the words.
                if(!source) { cargo.Add(null); sizes.Add(default); continue; }
                var thing=kept[n];
                if(!thing)
                {
                    thing=Instantiate(source,Cart);
                    thing.name="Cargo";
                    foreach(var c in thing.GetComponentsInChildren<Collider>()) Destroy(c);
                    foreach(var r in thing.GetComponentsInChildren<Renderer>(true)) { r.enabled=true; r.forceRenderingOff=false; }
                    came.Add(n);
                }
                ShowCondition(thing.transform,named,repair);
                thing.transform.localRotation=Quaternion.identity;
                thing.transform.localPosition=Vector3.zero;
                var b=LocalBounds(thing.transform);
                b.center=Vector3.Scale(b.center,thing.transform.localScale);
                b.size=Vector3.Scale(b.size,thing.transform.localScale);
                cargo.Add(thing);
                sizes.Add(b);
            }
            // The tallest first, to the end away from the shafts. A full load has to be stacked, and what is laid down first decides what stands on top:
            // of a few orders, the same ones on every machine, the one that leaves most of the road to him who has the cart before him.
            var tallest=new int[words.Length];
            for(int i=0;i<tallest.Length;i++) tallest[i]=i;
            System.Array.Sort(tallest,(a,b)=>Mathf.Abs(sizes[a].size.y-sizes[b].size.y)>.01f ? sizes[b].size.y.CompareTo(sizes[a].size.y) : a.CompareTo(b));
            var rng=new System.Random(5);
            var order=(int[])tallest.Clone();
            var spots=new (Vector3 middle,bool across)[words.Length];
            var best=new (Vector3 middle,bool across)[words.Length];
            float least=float.MaxValue;
            for(int round=0;round<(words.Length>1 ? 10 : 1) && least>.02f;round++)
            {
                if(round>0) for(int i=order.Length-1;i>0;i--) { int k=rng.Next(i+1); (order[i],order[k])=(order[k],order[i]); }
                for(int pack=0;pack<2;pack++)
                {
                    Bare();
                    foreach(int i in order) if(cargo[i]) { spots[i].middle=Stow(sizes[i].size,pack==1,out bool across); spots[i].across=across; }
                    float hides=Hides(spots,sizes);
                    if(hides>=least-.001f) continue;
                    least=hides;
                    System.Array.Copy(spots,best,spots.Length);
                }
            }
            for(int i=0;i<words.Length;i++)
            {
                if(!cargo[i]) continue;
                var thing=cargo[i];
                var b=sizes[i];
                var middle=best[i].middle;
                var turn=Quaternion.Euler(0,best[i].across ? 90 : 0,0);
                // The shaft of the saw blade reaches over the side boards, the blade itself stands between them.
                if(words[i]==CampaignRules.BladeWord && middle.y-b.size.y*.5f<Boards+.01f) middle.y=BedFloor+b.size.y*.5f;
                thing.transform.localRotation=turn;
                thing.transform.localPosition=middle-turn*b.center;
            }
            if(!fresh && came.Count==1) Comes(cargo[came[0]].transform,cargoNames[came[0]]);
        }

        // The share of the middle of his picture that is covered, for an eye at the shafts that looks along the cart. Lower heaps win when it is the same.
        float Hides((Vector3 middle,bool across)[] spots,List<Bounds> sizes)
        {
            const int n=12;
            const float eyeY=1.75f,eyeZ=-.9f;
            int covered=0;
            float top=0;
            for(int i=0;i<spots.Length;i++) if(cargo[i]) top=Mathf.Max(top,spots[i].middle.y+sizes[i].size.y*.5f);
            for(int a=0;a<n;a++)
                for(int b=0;b<n;b++)
                {
                    float sx=(a+.5f)/n*1.03f-.515f,sy=(b+.5f)/n*.58f-.29f;
                    for(int i=0;i<spots.Length;i++)
                    {
                        if(!cargo[i]) continue;
                        var size=sizes[i].size;
                        var m=spots[i].middle;
                        float far=m.z-(spots[i].across ? size.x : size.z)*.5f-eyeZ;
                        if(Mathf.Abs(sx*far-m.x)<(spots[i].across ? size.z : size.x)*.5f && Mathf.Abs(eyeY+sy*far-m.y)<size.y*.5f) { covered++; break; }
                    }
                }
            return covered/(float)(n*n)+.01f*top;
        }

        // The bed from above in little squares, and how high the load stands in each. Above the side boards it may reach a hand beyond them.
        const int Wide=18,Deep=26;
        const float Square=.06f,BedFloor=.712f,Boards=1,BedX=-.54f,BedZ=-.27f;
        static readonly float[] heap=new float[Wide*Deep];
        static void Bare()
        {
            for(int z=0;z<Deep;z++)
                for(int x=0;x<Wide;x++)
                {
                    float mx=BedX+(x+.5f)*Square,mz=BedZ+(z+.5f)*Square;
                    heap[z*Wide+x]=Mathf.Abs(mx)<.43f && mz>-.17f && mz<1.163f ? BedFloor : Boards;
                }
        }

        // The lowest place where it stands firmly, near the axle or, near, close to the shafts; what is tall at the far end. Answers with the middle of the thing, in meters of the cart.
        static Vector3 Stow(Vector3 size,bool near,out bool across)
        {
            across=false;
            float best=float.MaxValue,floor=BedFloor;
            int bx=0,bz=0,bw=1,bd=1;
            for(int turn=0;turn<2;turn++)
            {
                int w=Mathf.Clamp(Mathf.CeilToInt(((turn==0 ? size.x : size.z)-.02f)/Square),1,Wide),
                    d=Mathf.Clamp(Mathf.CeilToInt(((turn==0 ? size.z : size.x)-.02f)/Square),1,Deep);
                for(int z=0;z+d<=Deep;z++)
                    for(int x=0;x+w<=Wide;x++)
                    {
                        float top=0;
                        for(int j=z;j<z+d;j++) for(int i=x;i<x+w;i++) top=Mathf.Max(top,heap[j*Wide+i]);
                        if(top>=best) continue;
                        int firm=0;
                        for(int j=z;j<z+d;j++) for(int i=x;i<x+w;i++) if(heap[j*Wide+i]>top-.05f) firm++;
                        float cost=top+.6f*(1-firm/(float)(w*d))+(size.y>.5f ? .08f*(1.3f-(BedZ+(z+d*.5f)*Square)) :
                            near ? .02f*(BedZ+(z+d*.5f)*Square+.3f)+.001f*d : .0005f*Mathf.Abs(BedZ+(z+d*.5f)*Square-.39f));
                        if(cost>=best) continue;
                        best=cost;
                        floor=top;
                        across=turn==1;
                        (bx,bz,bw,bd)=(x,z,w,d);
                    }
            }
            for(int j=bz;j<bz+bd;j++) for(int i=bx;i<bx+bw;i++) heap[j*Wide+i]=floor+size.y;
            return new Vector3(BedX+(bx+bw*.5f)*Square,floor+size.y*.5f+.003f,BedZ+(bz+bd*.5f)*Square);
        }

        // Which of the things on the cart he looks at. None: the last one, it was laid on top.
        internal int Aimed()
        {
            int last=Mathf.Max(0,cargo.Count-1);
            var eye=Camera.main;
            if(!eye || !Cart) return last;
            int best=-1;
            float narrow=16;
            for(int i=cargo.Count-1;i>=0;i--)
            {
                if(!cargo[i]) continue;
                var middle=Cart.TransformPoint(cargo[i].transform.localPosition);
                float off=Vector3.Angle(eye.transform.forward,middle-eye.transform.position);
                if(off<narrow) { narrow=off; best=i; }
            }
            return best<0 ? last : best;
        }

        // --- crows ------------------------------------------------------------------------------------------

        internal readonly List<Vector3> Flocks=new();
        sealed class Bird { public Transform body,left,right; public Vector3 home,velocity; public float phase,air; public int flock; public CampaignRaven raven; }
        readonly List<Bird> birds=new(),watchers=new();
        Vector3 den;
        readonly Dictionary<int,float> away=new();

        // They feed near the roads. A flock on the ground is a warning to walk.
        void Nests()
        {
            var rng=new System.Random(state.Grid.recipe.Stream(WorldRecipe.Domain.Hunt,3));
            for(int attempt=0;attempt<160 && Flocks.Count<9;attempt++)
            {
                var road=state.Grid.routes[rng.Next(state.Grid.routes.Length)];
                if(road.points.Length<8) continue;
                int j=rng.Next(3,road.points.Length-3);
                var side=Vector3.Cross(Vector3.up,road.points[j+1]-road.points[j-1]).normalized*(rng.Next(2)*2-1);
                var p=Floor(road.points[j]+side*(5+(float)rng.NextDouble()*5)+Vector3.up*3);
                if(Vector3.Distance(p,state.Home.transform.position)<70 || Flocks.Any(f=>Vector3.Distance(f,p)<110) ||
                    state.Grid.locations.Any(l=>Vector3.Distance(l.transform.position,p)<l.radius+14)) continue;
                int flock=Flocks.Count;
                Flocks.Add(p);
                int count=5+rng.Next(4);
                for(int i=0;i<count;i++)
                {
                    float a=(float)rng.NextDouble()*6.28f,r=.8f+(float)rng.NextDouble()*2.8f;
                    var at=Floor(p+new Vector3(Mathf.Sin(a)*r,3,Mathf.Cos(a)*r));
                    birds.Add(Crow(at,Quaternion.Euler(0,rng.Next(360),0),flock,(float)rng.NextDouble()*6));
                }
            }
            // By day three of them circle over the place where the wolf eats. One sees from far away where not to go.
            var lair=state.Grid.locations[(int)WorldGrid.Site.DeepForest];
            if(!lair || !CampaignKit.Has("Raven")) return;
            den=Floor(lair.transform.position+Vector3.up*3);
            for(int i=0;i<3;i++)
            {
                watchers.Add(Crow(nowhere,Quaternion.identity,-1,i*1.9f+.7f));
                watchers[i].raven.Sit(nowhere);
                watchers[i].air=Quiet; // At the first light they are already there.
            }
        }

        Bird Crow(Vector3 at,Quaternion facing,int flock,float phase)
        {
            var b=new Bird {home=at,flock=flock,phase=phase};
            if(CampaignKit.Has("Raven"))
            {
                b.body=CampaignKit.Place("Raven",root,at,facing);
                foreach(var c in b.body.GetComponentsInChildren<Collider>()) Destroy(c);
                var anim=b.body.GetComponentInChildren<Animator>();
                if(anim) anim.cullingMode=AnimatorCullingMode.CullCompletely;
                b.raven=new CampaignRaven(state,b.body,anim,phase/6);
                return b;
            }
            b.body=new GameObject("Crow").transform;
            b.body.SetParent(root,false);
            b.body.SetPositionAndRotation(at,facing);
            Transform Part(string name,Vector3[] v,int[] t)
            {
                var part=new GameObject(name).transform;
                part.SetParent(b.body,false);
                var m=new Mesh {vertices=v,triangles=t};
                m.RecalculateNormals();
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=CampaignKit.Active.ink;
                return part;
            }
            Part("Body",new[]{new Vector3(0,.1f,.2f),new Vector3(-.05f,.13f,0),new Vector3(.05f,.13f,0),new Vector3(0,.2f,.02f),new Vector3(0,.1f,-.24f),new Vector3(0,.06f,0)},
                new[]{0,3,1,0,2,3,4,1,3,4,3,2,0,1,5,0,5,2,4,5,1,4,2,5});
            b.left=Part("Left",new[]{new Vector3(-.03f,.15f,.09f),new Vector3(-.03f,.15f,-.09f),new Vector3(-.42f,.15f,-.02f)},new[]{0,1,2,0,2,1});
            b.right=Part("Right",new[]{new Vector3(.03f,.15f,.09f),new Vector3(.03f,.15f,-.09f),new Vector3(.42f,.15f,-.02f)},new[]{0,1,2,0,2,1});
            return b;
        }

        internal bool Flock(Vector3 p,float within,out int flock)
        {
            for(flock=0;flock<Flocks.Count;flock++)
                if(!away.ContainsKey(flock) && (Flocks[flock]-p).sqrMagnitude<within*within) return true;
            return false;
        }

        internal void TakeOff(int flock)
        {
            if(flock<0 || flock>=Flocks.Count) return;
            away[flock]=0;
            // Who sits next to him goes up first. They all take the same way out, and it does not lead over his head.
            var place=Flocks[flock];
            var him=PlayerHealth.AllPlayers.Where(p=>p && !p.IsDead).Select(p=>p.transform.position).DefaultIfEmpty(place+Vector3.forward)
                .OrderBy(p=>(p-place).sqrMagnitude).First();
            var ravens=birds.Where(b=>b.flock==flock && b.raven!=null).OrderBy(b=>(b.home-him).sqrMagnitude).ToArray();
            float bearing=ravens.Length>0 ? ravens[0].raven.Escape(place,him) : 0;
            for(int i=0;i<ravens.Length;i++) ravens[i].raven.Startle(.04f+i*.09f+Random.value*.12f,bearing,place,14+i*.8f);
            foreach(var b in birds)
            {
                if(b.flock!=flock || b.raven!=null) continue;
                b.air=.01f+Random.value*.5f;
                var a=Random.value*6.28f;
                b.velocity=new Vector3(Mathf.Sin(a)*3.4f,Random.Range(3.4f,5.4f),Mathf.Cos(a)*3.4f);
            }
        }

        void MoveCrows(Vector3 view)
        {
            foreach(int id in away.Keys.ToArray())
            {
                away[id]+=Time.deltaTime;
                // They come back when it has been quiet for a while and nobody looks.
                if(away[id]<80 || (Flocks[id]-view).sqrMagnitude<60*60) continue;
                var back=birds.Where(b=>b.flock==id).ToArray();
                // The last ones are still over the forest.
                if(back.Any(b=>b.raven is {Away:false})) { away[id]=79; continue; }
                away.Remove(id);
                foreach(var b in back)
                    if(b.raven!=null) b.raven.Return(view,back[0].raven.Escape(b.home,view,.1f));
                    else { b.air=0; b.body.position=b.home; b.body.rotation=Quaternion.Euler(0,b.body.eulerAngles.y,0); b.body.gameObject.SetActive(true); }
            }
            OverTheDen(view);
            bool dark=state.Clock.IsNight;
            foreach(var b in birds)
            {
                if(b.raven!=null)
                {
                    // Somewhere else, or the campaign has begun again while they were gone. Whoever is in the air does not vanish there.
                    if(!b.raven.Aloft && (b.raven.Home!=b.home || b.raven.Away && b.home!=nowhere && !away.ContainsKey(b.flock))) b.raven.Sit(b.home);
                    b.raven.Step(Time.deltaTime,view);
                    continue;
                }
                if(b.air<=0)
                {
                    bool seen=(b.home-view).sqrMagnitude<75*75;
                    if(b.body.gameObject.activeSelf!=seen) b.body.gameObject.SetActive(seen);
                    if(!seen) continue;
                    float t=Time.time*.9f+b.phase*7;
                    float peck=dark ? 0 : Mathf.Max(0,Mathf.Sin(t*2.3f))*Mathf.Max(0,Mathf.Sin(t*.31f));
                    b.body.localRotation=Quaternion.Euler(peck*42,b.body.localEulerAngles.y+(Mathf.PerlinNoise(t*.4f,b.phase)-.5f)*.6f,0);
                    b.left.localRotation=Quaternion.Euler(0,-58,76);
                    b.right.localRotation=Quaternion.Euler(0,58,-76);
                    continue;
                }
                if(!b.body.gameObject.activeSelf) continue;
                b.air+=Time.deltaTime;
                if(b.air<.6f && b.air*2<b.phase*.1f) continue;
                b.velocity+=new Vector3(Mathf.Sin(b.phase*3)*1.7f,-.35f,Mathf.Cos(b.phase*3)*1.7f)*Time.deltaTime;
                b.body.position+=b.velocity*Time.deltaTime*1.35f;
                b.body.rotation=Quaternion.LookRotation(b.velocity);
                float wing=Mathf.Sin(Time.time*21+b.phase*5)*52;
                b.left.localRotation=Quaternion.Euler(0,0,-wing);
                b.right.localRotation=Quaternion.Euler(0,0,wing);
                if(b.air>11) b.body.gameObject.SetActive(false);
            }
        }

        // They fly off when somebody comes near, as the others do, and home before it gets dark.
        const float Quiet=60;
        void OverTheDen(Vector3 view)
        {
            bool late=state.Clock.IsNight || state.Clock.PhaseTimeRemaining<30;
            // He sleeps somewhere else today. First they leave the old place, then they are up over the new one at once.
            var bed=WerewolfAI.BedPlace;
            if(bed!=Vector3.zero && (bed-den).sqrMagnitude>9)
            {
                bool gone=true;
                foreach(var b in watchers) gone&=b.raven.Away;
                if(gone)
                {
                    den=Floor(bed+Vector3.up*3);
                    foreach(var b in watchers) b.air=Quiet;
                }
                else late=true;
            }
            var him=view;
            float near=float.MaxValue,far=(den-view).sqrMagnitude;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                float gap=(p.transform.position-den).sqrMagnitude;
                if(gap<near) (near,him)=(gap,p.transform.position);
            }
            foreach(var b in watchers)
            {
                if(b.raven.Away)
                {
                    // Whoever has seen it go does not see it come again at once.
                    b.air+=Time.deltaTime;
                    if(b.air>Quiet && !late && near>60*60 && far<250*250) { b.air=0; b.raven.Watch(den,view); }
                    continue;
                }
                if(near<35*35) b.raven.Dismiss(him,true);
                else if(late) b.raven.Dismiss(view,false);
                b.raven.Step(Time.deltaTime,view);
                if(far>270*270) b.raven.Leave();
            }
        }

        // --- the false friend -----------------------------------------------------------------------------------

        Light wispLight;
        MeshRenderer wispFlare;
        float wispLevel;
        void MoveWisp()
        {
            var at=state.WispAt;
            bool on=at!=Vector3.zero;
            wispLevel=Mathf.MoveTowards(wispLevel,on ? 1 : 0,Time.deltaTime*(on ? .7f : 2.6f));
            if(wispLight.gameObject.activeSelf!=wispLevel>0)
            {
                wispLight.gameObject.SetActive(wispLevel>0);
                if(on) wispLight.transform.position=at;
            }
            if(wispLevel<=0) return;
            if(on) wispLight.transform.position=Vector3.Lerp(wispLight.transform.position,at,1-Mathf.Exp(-5*Time.deltaTime));
            float breathe=.85f+.15f*Mathf.Sin(Time.time*2.1f)+.1f*Mathf.PerlinNoise(Time.time*6,3);
            wispLight.intensity=3.6f*wispLevel*breathe;
            wispFlare.transform.localScale=Vector3.one*(.8f*wispLevel*breathe);
        }

        // --- marks ------------------------------------------------------------------------------------------------

        internal void Mark(Vector3 at,string who) => CampaignHud.Mark(at,who);
    }
}
