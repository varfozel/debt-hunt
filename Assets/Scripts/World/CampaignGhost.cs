using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.World
{
    // Nobody who dies has to stare at the ground. Until dawn or until a friend raises him he flies over the forest as a raven.
    // The view of the living is only borrowed: the same camera with the same ears goes up and comes back untouched.
    [DefaultExecutionOrder(150), DisallowMultipleComponent]
    internal sealed class CampaignGhost : MonoBehaviour
    {
        const float Dark=2,Ascent=2.6f;                        // seconds
        const float Lowest=2,Highest=140,Edge=485,Rim=45;      // metres
        const float Slow=6,Cruise=9.5f,Fast=16;                // metres per second
        const float Rest=12;                                   // seconds between two caws
        const float WolfSight=150,TorchSight=220,Card=3.5f;
        const float Body=.35f,Skin=.06f;

        enum Phase { Alive, Falls, Flies, Returns }
        Phase phase;
        CampaignState state;
        PlayerHealth me;
        NetworkPlayerSetup setup;
        Camera view;
        PlayerCamera eyes;
        float since;

        // What is given back.
        Vector3 homeAt;
        Quaternion homeTurn;
        bool homeEyes;

        // Flight.
        Vector3 at,drift;
        float yaw,pitch,rate,bank,pace,beat,effort,floorSeen,crowns,nextCaw,nextSend;
        bool free,taught;

        internal static void Attach(CampaignState state,PlayerController player)
        {
            if(!state || !player) return;
            if(!state.TryGetComponent<CampaignGhost>(out var ghost)) ghost=state.gameObject.AddComponent<CampaignGhost>();
            ghost.state=state;
            ghost.me=player.GetComponent<PlayerHealth>();
            ghost.setup=player.GetComponent<NetworkPlayerSetup>();
            ghost.view=player.GetComponentInChildren<Camera>(true);
            ghost.eyes=player.GetComponentInChildren<PlayerCamera>(true);
        }

        void LateUpdate()
        {
            if(!state) return;
            float dt=Time.deltaTime;
            Ravens(dt);
            if(!me || !view) return;
            since+=dt;
            // Hearts can also be gone without a blow: a saved game wakes up with its dead. So the state is asked, not an event.
            bool dead=me.IsDead;
            switch(phase)
            {
                case Phase.Alive:
                    if(!dead) return;
                    phase=Phase.Falls;
                    since=0;
                    CampaignHud.Fade(1,.75f);
                    break;
                case Phase.Falls:
                    if(!dead) { phase=Phase.Alive; CampaignHud.Fade(0,.4f); return; }
                    if(since>=Dark) TakeOff();
                    break;
                case Phase.Flies:
                    if(dead) break;
                    // Black for a moment, so that nobody sees the jump into his own head.
                    phase=Phase.Returns;
                    since=0;
                    CampaignHud.Fade(1,.05f);
                    break;
                case Phase.Returns:
                    if(since<.1f) break;
                    GiveBack();
                    phase=Phase.Alive;
                    CampaignHud.Fade(0,.9f);
                    return;
            }
            if(phase==Phase.Falls) Collapse();
            else
            {
                if(dt>0) Fly(dt);
                Look(dt);
                See(dt);
            }
        }

        // The eyes go down with the body. PlayerCamera writes its pose anew every frame, so nothing has to be undone.
        void Collapse()
        {
            float t=Mathf.SmoothStep(0,1,since/.7f);
            var head=view.transform;
            var low=head.localPosition;
            head.localPosition=new Vector3(low.x-.3f*t,Mathf.Lerp(low.y,.34f,t),low.z+.12f*t);
            head.localRotation*=Quaternion.Euler(-14*t,0,72*t);
            // He may have looked through the binoculars, and PlayerCamera leaves the view of the dead alone.
            view.fieldOfView=Mathf.MoveTowards(view.fieldOfView,CampaignProfile.Fov,Time.deltaTime*90);
        }

        void TakeOff()
        {
            phase=Phase.Flies;
            since=0;
            var head=view.transform;
            homeAt=head.localPosition;
            homeTurn=head.localRotation;
            homeEyes=!eyes || eyes.enabled;
            if(eyes) eyes.enabled=false;

            yaw=me.transform.eulerAngles.y;
            pitch=6;
            rate=bank=beat=effort=0;
            pace=Slow;
            var forward=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            floorSeen=me.transform.position.y;
            crowns=Crowns();
            at=Above(me.transform.position);
            // A little behind the body, which is still seen for a moment.
            at=Move(at,-forward*2.4f);
            drift=forward*1.5f+Vector3.up*3;
            nextCaw=Time.time+1;
            Tint();
            CampaignHud.Fade(0,1.2f);
            if(taught || !Friends()) return;
            taught=true;
            CampaignHud.Say("Steer with the mouse. W and S change your speed, Space takes you up, Shift down.",9);
        }

        bool Friends()
        {
            foreach(var p in PlayerHealth.AllPlayers) if(p && p!=me && !p.IsDead) return true;
            return false;
        }

        void GiveBack()
        {
            if(volume) volume.weight=0;
            foreach(var s in sights) if(s.skin) s.skin.enabled=false;
            if(!view) return;
            view.transform.localPosition=homeAt;
            view.transform.localRotation=homeTurn;
            view.fieldOfView=CampaignProfile.Fov;
            if(eyes) eyes.enabled=homeEyes;
        }

        void OnDisable()
        {
            if(phase is Phase.Flies or Phase.Returns) GiveBack();
            phase=Phase.Alive;
        }

        void OnDestroy()
        {
            foreach(var s in sights) s.Dispose();
            foreach(var r in ravens) r.Dispose();
            if(volume) Destroy(volume.sharedProfile);
        }

        // --- flight ---------------------------------------------------------------------------------

        void Fly(float dt)
        {
            bool now=Cursor.lockState==CursorLockMode.Locked && !CampaignMenu.Open;
            float side=0,push=0,lift=0,wind=Wind();
            if(now)
            {
                side=Input.GetAxis("Horizontal");
                push=Input.GetAxis("Vertical");
                lift=(Input.GetKey(KeyCode.Space) ? 1 : 0)-(Input.GetKey(KeyCode.LeftShift) ? 1 : 0);
                float turn=Input.GetAxis("Mouse X")*2*PlayerController.LookScale;
                yaw+=turn;
                pitch=Mathf.Clamp(pitch-Input.GetAxis("Mouse Y")*2*PlayerController.LookScale,-80,80);
                rate=Mathf.Lerp(rate,Mathf.Clamp(turn/dt,-170,170)*.3f+side*52+wind,1-Mathf.Exp(-4.5f*dt));
                // The click that only catches the cursor again is not a caw.
                if(free && Input.GetMouseButtonDown(0) && Time.time>=nextCaw) Caw();
            }
            else rate=Mathf.Lerp(rate,wind,1-Mathf.Exp(-3*dt));
            free=now;
            yaw+=(side*52+wind)*dt;
            bank=Mathf.Lerp(bank,Mathf.Clamp(-rate*.55f,-34,34),1-Mathf.Exp(-5*dt));

            // He may look straight down without diving there.
            var aim=Quaternion.Euler(Mathf.Clamp(pitch,-34,42),yaw,0)*Vector3.forward;
            pace=Mathf.Lerp(pace,push>.1f ? Fast : push<-.1f ? Slow : Cruise-3*aim.y,1-Mathf.Exp(-1.3f*dt));
            var wish=Vector3.ClampMagnitude(aim*pace+Vector3.up*(lift*5.5f),Fast);
            float early=1-Mathf.SmoothStep(0,1,since/Ascent);
            wish=Vector3.Lerp(wish,Vector3.ProjectOnPlane(aim,Vector3.up).normalized*2.2f+Vector3.up*5.2f,early);
            drift=Vector3.Lerp(drift,wish,1-Mathf.Exp(-2.4f*dt));

            // Hills are seen before they are met.
            float ground=Height(at),ahead=Height(at+new Vector3(drift.x,0,drift.z)*.8f);
            float above=at.y-Mathf.Max(ground,ahead)-Lowest;
            if(above<2) drift.y=Mathf.Max(drift.y,(2-above)*2.2f-2.4f*Mathf.Clamp01(above));
            float room=ground+Highest-at.y;
            if(room<10) drift.y=Mathf.Min(drift.y,room*.6f);
            drift.x*=Inside(at.x,drift.x);
            drift.z*=Inside(at.z,drift.z);

            at=Move(at,drift*dt);
            at.x=Mathf.Clamp(at.x,-Edge,Edge);
            at.z=Mathf.Clamp(at.z,-Edge,Edge);
            ground=Height(at);
            at.y=Mathf.Clamp(at.y,ground+Lowest,ground+Highest);

            if(Time.time<nextSend || !setup) return;
            nextSend=Time.time+.2f;
            setup.Fly(at,yaw);
        }

        // Nobody flies off the map. Near the rim the way out gets shorter and shorter.
        static float Inside(float where,float way) => where*way<=0 ? 1 : Mathf.Clamp01((Edge-Mathf.Abs(where))/Rim);

        // And because he cannot stand in the air, the wind turns him along the rim.
        float Wind()
        {
            float near=Mathf.Clamp01((Mathf.Max(Mathf.Abs(at.x),Mathf.Abs(at.z))-Edge+Rim*1.8f)/Rim);
            if(near<=0) return 0;
            float home=Mathf.DeltaAngle(yaw,Mathf.Atan2(-at.x,-at.z)*Mathf.Rad2Deg);
            return Mathf.Clamp((Mathf.Abs(home)-75)/20,0,1)*Mathf.Sign(home)*near*110;
        }

        float Height(Vector3 p)
        {
            var tile=state.Grid.At(p);
            if(tile) floorSeen=tile.surface.SampleHeight(p)+tile.transform.position.y;
            return floorSeen;
        }

        static readonly RaycastHit[] met=new RaycastHit[16];

        // Slides along whatever is solid, and over it when it stands in the way.
        Vector3 Move(Vector3 from,Vector3 step)
        {
            for(int i=0;i<3 && step.sqrMagnitude>1e-8f;i++)
            {
                float length=step.magnitude;
                var way=step/length;
                if(!Solid(from,way,length+Skin,false,out var hit) && !Trunk(from,way,length+Skin,out hit)) return from+step;
                float clear=Mathf.Clamp(hit.distance-Skin,0,length);
                from+=way*clear;
                step=Vector3.ProjectOnPlane(way*(length-clear),hit.normal);
                if(Vector3.Dot(drift,hit.normal)<0) drift=Vector3.ProjectOnPlane(drift,hit.normal);
                if(hit.normal.y<.5f && Mathf.Abs(Vector3.Dot(way,hit.normal))>.6f) drift.y=Mathf.Max(drift.y,3.5f);
            }
            return from;
        }

        bool Solid(Vector3 from,Vector3 way,float length,bool trunks,out RaycastHit first)
        {
            first=default;
            int n=Physics.SphereCastNonAlloc(from,Body,way,met,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=float.MaxValue;
            for(int i=0;i<n;i++)
            {
                // Zero: it moved into him. He may leave it again.
                if(met[i].distance<=0 || met[i].distance>=best) continue;
                var c=met[i].collider;
                if(trunks) { if(c is not MeshCollider || !c.GetComponent<WorldChunk>()) continue; }
                else if(c is not TerrainCollider)
                {
                    // People, wolves and things are no obstacle for a ghost.
                    var owner=c.GetComponentInParent<NetworkIdentity>();
                    if(owner && owner.gameObject!=gameObject) continue;
                }
                best=met[i].distance;
                first=met[i];
            }
            return best<float.MaxValue;
        }

        // Trees are solid only as high as a man can reach. Higher up the same trunk is felt at its foot.
        bool Trunk(Vector3 from,Vector3 way,float length,out RaycastHit hit)
        {
            hit=default;
            float ground=Height(from),high=from.y-ground;
            if(high<3.2f || high>crowns) return false;
            var flat=new Vector3(way.x,0,way.z);
            float part=flat.magnitude;
            if(part*length<1e-4f || !Solid(new Vector3(from.x,ground+3,from.z),flat/part,length*part,true,out hit)) return false;
            hit.distance/=part;
            hit.normal=Vector3.ProjectOnPlane(hit.normal,Vector3.up).normalized;
            return hit.normal!=Vector3.zero;
        }

        // Three quarters of the lowest full grown tree. Above that nothing stands in the way.
        float Crowns()
        {
            if(!state.Grid.TryGetComponent<WorldStreamingController>(out var forest) || forest.models==null) return 0;
            float low=float.MaxValue;
            for(int i=0;i<forest.models.Length && i<WorldStreamingController.Trees;i++)
                if(forest.models[i].tiers is {Length:>0} tiers && tiers[0]) low=Mathf.Min(low,tiers[0].bounds.max.y);
            return low<float.MaxValue ? low*.75f : 0;
        }

        // Searched from the sky down: the body may lie under a roof, the raven must not start there.
        Vector3 Above(Vector3 body)
        {
            var sky=body+Vector3.up*60;
            return Solid(sky,Vector3.down,60,false,out var hit) ? sky+Vector3.down*(hit.distance-2.2f) : body+Vector3.up*2.2f;
        }

        // --- the view ---------------------------------------------------------------------------------

        void Look(float dt)
        {
            // Beats when he climbs or hurries, glides when he sinks.
            float asks=Mathf.Clamp01(.16f*drift.y+.09f*(pace-Cruise)+Mathf.Clamp01(Mathf.PerlinNoise(Time.time*.33f,4.2f)*2.6f-1.1f)*.7f);
            effort=Mathf.Lerp(effort,asks,1-Mathf.Exp(-3*dt));
            float before=beat;
            beat+=dt*Mathf.Lerp(2.1f,3.5f,effort);
            if(effort>.12f && Mathf.Floor(before)!=Mathf.Floor(beat)) Flap();
            bool still=eyes && !eyes.EnableHeadBob;
            float wave=still ? 0 : Mathf.Sin(beat*2*Mathf.PI)*effort;

            // The first look goes back to the body.
            float down=since<Ascent+1 ? 40*(1-Mathf.SmoothStep(0,1,since/(Ascent+1))) : 0;
            var turn=Quaternion.Euler(Mathf.Clamp(pitch+down+.7f*wave,-85,85),yaw,still ? bank*.3f : bank);
            view.transform.SetPositionAndRotation(at+Vector3.up*(.055f*wave),turn);

            // Wider than the eyes of a man, and wider still in a dive.
            view.fieldOfView=Mathf.Min(110,CampaignProfile.Fov+5+.7f*Mathf.Max(0,pace-Cruise));
            if(volume) volume.weight=Mathf.MoveTowards(volume.weight,1,dt);
        }

        AudioSource wing;

        void Flap()
        {
            if(!wing)
            {
                var go=new GameObject("Wings");
                go.transform.SetParent(transform,false);
                wing=go.AddComponent<AudioSource>();
                wing.playOnAwake=false;
                wing.spatialBlend=0;
                wing.clip=Whoosh();
            }
            wing.pitch=Random.Range(.9f,1.12f);
            wing.volume=.05f+.13f*effort;
            wing.Play();
        }

        // One stroke of a wing: soft air that swells and dies within a quarter of a second.
        static AudioClip Whoosh()
        {
            const int rate=22050,n=6000;
            var data=new float[n];
            var random=new System.Random(9);
            float low=0,soft=0,loud=.001f;
            for(int i=0;i<n;i++)
            {
                float swell=Mathf.Sin(Mathf.PI*Mathf.Pow(i/(float)n,.7f));
                low+=((float)random.NextDouble()*2-1-low)*(.05f+.13f*swell);
                soft+=(low-soft)*.3f;
                data[i]=soft*swell*swell;
                loud=Mathf.Max(loud,Mathf.Abs(data[i]));
            }
            for(int i=0;i<n;i++) data[i]*=.8f/loud;
            var clip=AudioClip.Create("Wing beat",n,1,rate,false);
            clip.SetData(data,0);
            return clip;
        }

        // The mark lies on the ground below him, where the living can walk to.
        void Caw()
        {
            nextCaw=Time.time+Rest;
            state.Caw(new Vector3(at.x,Height(at)+1.5f,at.z));
            if(setup) setup.Show(NetworkPlayerSetup.Caw);
        }

        // --- other eyes ---------------------------------------------------------------------------------

        Volume volume;

        // Colder and a little brighter than the eyes of a man. Measured from the picture of this moment, whoever made it.
        void Tint()
        {
            if(!volume)
            {
                var go=new GameObject("Raven eyes");
                go.transform.SetParent(transform,false);
                volume=go.AddComponent<Volume>();
                volume.isGlobal=true;
                volume.priority=100;
                volume.sharedProfile=ScriptableObject.CreateInstance<VolumeProfile>();
                volume.sharedProfile.Add<ColorAdjustments>();
            }
            volume.weight=0;
            if(!volume.sharedProfile.TryGet<ColorAdjustments>(out var look)) return;
            var seen=VolumeManager.instance.isInitialized ? VolumeManager.instance.stack.GetComponent<ColorAdjustments>() : null;
            look.postExposure.Override((seen ? seen.postExposure.value : 0)+.45f);
            look.saturation.Override(Mathf.Max(-100,(seen ? seen.saturation.value : 0)-34));
            look.colorFilter.Override((seen ? seen.colorFilter.value : Color.white)*new Color(.86f,.97f,1.12f));
        }

        // Warm things shine through fog and leaves, but not through a hill.
        sealed class Sight
        {
            internal Transform card;
            internal MeshRenderer skin;
            Material own;
            float level,next;
            bool clear;

            internal Sight(Transform eye,Color color)
            {
                card=CampaignFx.Spot(eye,eye.position,color,0);
                card.localRotation=Quaternion.identity;
                skin=card.GetComponent<MeshRenderer>();
                own=skin.sharedMaterial;
                skin.enabled=false;
            }

            internal void Dispose()
            {
                if(card) Destroy(card.gameObject);
                if(own) Destroy(own);
            }

            // The card hangs close to the eye in the right direction. So neither fog nor twigs can swallow it.
            internal void Show(CampaignGhost ghost,bool there,Vector3 goal,float reach,float size,float least,Color color,float dt)
            {
                var way=goal-ghost.at;
                float far=way.magnitude;
                there&=far<reach && far>1;
                if(there && Time.time>=next)
                {
                    next=Time.time+.15f;
                    clear=ghost.Clear(goal,way);
                }
                float want=there && clear ? 1-Mathf.SmoothStep(0,1,(far/reach-.6f)/.4f) : 0;
                level=Mathf.MoveTowards(level,want,dt*2);
                if(skin.enabled!=level>.01f) skin.enabled=level>.01f;
                if(level<=.01f) return;
                if(far>1) card.localPosition=ghost.view.transform.InverseTransformDirection(way/far)*Card;
                card.localScale=Vector3.one*(Card*Mathf.Clamp(size/Mathf.Max(1,far),least,.6f));
                color.a*=level;
                if(own) own.SetColor(Tone,color);
            }
        }

        static readonly int Tone=Shader.PropertyToID("_BaseColor");
        static readonly Color Warm=new(1,.36f,.12f,.36f),Cold=new(.75f,.9f,1,.4f);
        readonly List<Sight> sights=new();

        Sight Use(int i,Color color)
        {
            while(sights.Count<=i) sights.Add(new Sight(view.transform,color));
            return sights[i];
        }

        void See(float dt)
        {
            int used=0;
            float breath=.85f+.15f*Mathf.Sin(Time.time*1.7f);
            foreach(var wolf in WerewolfAI.All)
            {
                bool there=wolf && wolf.IsActiveInWorld && !wolf.IsDead;
                var warm=Warm;
                warm.a*=breath;
                Use(used++,Warm).Show(this,there,there ? wolf.transform.position+Vector3.up*1.1f : at,WolfSight,3.4f,.05f,warm,dt);
            }
            foreach(var lamp in PlayerFlashlight.AllFlashlights)
            {
                if(!lamp || lamp.gameObject==me.gameObject) continue;
                bool there=lamp.IsOn;
                Use(used++,Cold).Show(this,there,there ? lamp.LightOrigin : at,TorchSight,2.2f,.028f,Cold,dt);
            }
            for(;used<sights.Count;used++) sights[used].Show(this,false,at,1,1,1,Cold,dt);
        }

        // A dozen looks at the height map are cheaper than a ray and do not stop at a trunk.
        bool Clear(Vector3 goal,Vector3 way)
        {
            const int steps=14;
            for(int i=1;i<steps;i++)
            {
                var p=goal-way*(i/(float)steps);
                if(Height(p)>p.y+.6f) return false;
            }
            return true;
        }

        // --- the ravens of the others ----------------------------------------------------------------------

        sealed class Raven
        {
            internal NetworkPlayerSetup who;
            internal Transform body;
            internal Animator anim;
            internal Vector3 heard,speed,shown;
            internal float when,heading,bank;
            internal bool up;

            internal void Hear(byte kind)
            {
                if(kind==NetworkPlayerSetup.Caw && up && anim) anim.SetTrigger(Calling);
            }
            internal void Dispose()
            {
                if(who) who.Gestured-=Hear;
                if(body) Destroy(body.gameObject);
            }
        }
        readonly List<Raven> ravens=new();
        static readonly int Flying=Animator.StringToHash("Fly"),Beating=Animator.StringToHash("Flap"),
            Leaning=Animator.StringToHash("Bank"),Calling=Animator.StringToHash("Caw");

        // A few positions per second are enough for a bird that never stops.
        void Ravens(float dt)
        {
            if(dt<=0) return;
            for(int i=ravens.Count-1;i>=0;i--)
                if(!ravens[i].who) { ravens[i].Dispose(); ravens.RemoveAt(i); }
            var everyone=PlayerHealth.AllPlayers;
            for(int i=0;i<everyone.Count;i++)
            {
                if(!everyone[i] || everyone[i]==me || !everyone[i].TryGetComponent<NetworkPlayerSetup>(out var who)) continue;
                Raven raven=null;
                for(int k=0;k<ravens.Count;k++) if(ravens[k].who==who) raven=ravens[k];
                if(raven==null)
                {
                    if(who.Raven==Vector3.zero || !CampaignKit.Has("Raven")) continue;
                    ravens.Add(raven=new Raven {who=who,body=CampaignKit.Place("Raven",transform,who.Raven,Quaternion.identity)});
                    foreach(var c in raven.body.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    raven.anim=raven.body.GetComponentInChildren<Animator>();
                    if(raven.anim) { raven.anim.applyRootMotion=false; raven.anim.cullingMode=AnimatorCullingMode.CullCompletely; }
                    raven.body.gameObject.SetActive(false);
                    who.Gestured+=raven.Hear;
                }
                Draw(raven,who.Raven,dt);
            }
        }

        static void Draw(Raven raven,Vector3 now,float dt)
        {
            bool up=now!=Vector3.zero;
            if(raven.up!=up)
            {
                raven.up=up;
                raven.body.gameObject.SetActive(up);
                raven.heard=raven.shown=now;
                raven.speed=Vector3.zero;
                raven.when=Time.time;
                raven.heading=raven.who.RavenHeading;
                // He is in the air at once, without taking off from the ground.
                if(up && raven.anim) { raven.anim.SetBool(Flying,true); raven.anim.Play(Beating,0); }
            }
            if(!up) return;
            if(now!=raven.heard)
            {
                raven.speed=Vector3.ClampMagnitude((now-raven.heard)/Mathf.Clamp(Time.time-raven.when,.1f,1),18);
                raven.heard=now;
                raven.when=Time.time;
            }
            var expected=raven.heard+raven.speed*Mathf.Min(.5f,Time.time-raven.when);
            raven.shown+=raven.speed*dt;
            raven.shown=(expected-raven.shown).sqrMagnitude>900 ? expected : Vector3.Lerp(raven.shown,expected,1-Mathf.Exp(-4*dt));
            float off=Mathf.DeltaAngle(raven.heading,raven.who.RavenHeading);
            raven.heading+=off*(1-Mathf.Exp(-5*dt));
            raven.bank=Mathf.Lerp(raven.bank,Mathf.Clamp(-off*1.6f,-40,40),1-Mathf.Exp(-4*dt));
            float flat=Mathf.Max(3,new Vector2(raven.speed.x,raven.speed.z).magnitude);
            float climb=Mathf.Clamp(Mathf.Atan2(raven.speed.y,flat)*Mathf.Rad2Deg,-35,35);
            // Its own movement leans into the curve, with the outer wing stretched and the tail turned.
            if(raven.anim) raven.anim.SetFloat(Leaning,raven.bank/-40);
            raven.body.SetPositionAndRotation(raven.shown,Quaternion.Euler(-climb*.6f,raven.heading,raven.anim ? 0 : raven.bank));
        }
    }
}
