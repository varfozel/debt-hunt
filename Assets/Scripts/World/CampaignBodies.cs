using System;
using System.Collections.Generic;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.World
{
    // Bodies of everybody. They read only what every machine already knows: the transform, the crouch, the torch,
    // the thing in the hand, the cart, the hearts. Nothing is sent from here.
    // After the own hands, before PlayerFlashlight asks where the glass is.
    [DefaultExecutionOrder(205), DisallowMultipleComponent]
    internal sealed class CampaignBodies : MonoBehaviour
    {
        CampaignState state;
        PlayerHealth me;
        Camera eye;
        readonly List<Body> bodies=new();
        internal static bool Watched; // for tests without a picture: everybody counts as seen

        internal static void Attach(CampaignState state,PlayerController player)
        {
            if(!state || !player) return;
            if(!state.TryGetComponent<CampaignBodies>(out var all)) all=state.gameObject.AddComponent<CampaignBodies>();
            all.state=state;
            all.me=player.GetComponent<PlayerHealth>();
            var hands=player.GetComponentInChildren<PrototypeHands>(true);
            if(hands && player.TryGetComponent<NetworkPlayerSetup>(out var setup)) hands.Wear(setup.Person);
        }

        void LateUpdate()
        {
            if(!state || !me) return;
            for(int i=bodies.Count-1;i>=0;i--)
                if(!bodies[i].Alive) { bodies[i].Dispose(); bodies.RemoveAt(i); }
            var everyone=PlayerHealth.AllPlayers;
            for(int i=0;i<everyone.Count;i++)
                if(everyone[i] && !Known(everyone[i])) bodies.Add(new Body(this,everyone[i]));
            float dt=Time.deltaTime;
            if(dt<=0) return;
            if(!eye || !eye.isActiveAndEnabled) eye=Camera.main;
            for(int i=0;i<bodies.Count;i++) bodies[i].Move(dt);
        }

        bool Known(PlayerHealth who)
        {
            for(int i=0;i<bodies.Count;i++) if(ReferenceEquals(bodies[i].health,who)) return true;
            return false;
        }

        void OnDestroy()
        {
            foreach(var b in bodies) b.Dispose();
            bodies.Clear();
            Resting=false;
        }

        // The own body is seen only by the raven above it. That is the same camera, only somewhere else.
        bool Outside(Transform player) => eye && (eye.transform.position-player.position-Vector3.up*.6f).sqrMagnitude>1.6f;

        // --- the bunk ------------------------------------------------------------------------------------

        // Where they lie, seen from the bunk: two on it side by side, the others on the floor beside it.
        static readonly Vector3[] beds={new Vector3(.21f,.55f,0),new Vector3(-.21f,.55f,0),
            new Vector3(-.98f,0,-.5f),new Vector3(-1.62f,0,-.5f)};
        Transform bunk;
        float seek;

        // The own player lies there. For the hands in front of his eye.
        internal static bool Resting { get; private set; }

        bool Lies(PlayerHealth who,Vector3 at)
        {
            if(!bunk && Time.time>=seek && state.Grid)
            {
                seek=Time.time+10;
                bunk=CampaignState.Find(state.Home,"Bunk");
            }
            return bunk && (at-bunk.position).sqrMagnitude<16 && state.Lies(who);
        }

        // Where his eyes are then: they look past his feet into the room and up at the boards.
        Pose Pillow(int bed) => new(bunk.TransformPoint(beds[bed]+new Vector3(0,.23f,.76f)),Quaternion.LookRotation(Vector3.up*.7f-bunk.forward*.7f,bunk.forward));

        int Bed()
        {
            for(int i=0;i<beds.Length;i++)
            {
                bool free=true;
                for(int k=0;k<bodies.Count;k++) if(bodies[k].Bed==i) free=false;
                if(free) return i;
            }
            return beds.Length-1;
        }

        // --- shared small things ------------------------------------------------------------------------

        static readonly RaycastHit[] below=new RaycastHit[8];

        // Until all four are modelled, somebody else's model is better than none. The same choice everywhere.
        internal static string Kind(string what,int person)
        {
            for(int i=0;i<4;i++)
            {
                string name=what+((person+3+i)%4+1);
                if(CampaignKit.Has(name)) return name;
            }
            return null;
        }

        // The world under a point. Loot, backpacks, wolves and other people are not ground.
        internal static bool Floor(Vector3 from,float reach,out RaycastHit floor)
        {
            floor=default;
            int n=Physics.RaycastNonAlloc(from,Vector3.down,below,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=float.MaxValue;
            for(int i=0;i<n;i++)
            {
                if(below[i].distance>=best) continue;
                if(Loose(below[i].collider)) continue;
                best=below[i].distance;
                floor=below[i];
            }
            return best<float.MaxValue;
        }

        static bool Loose(Collider c)
        {
            if(c is TerrainCollider) return false;
            var owner=c.GetComponentInParent<NetworkIdentity>();
            return owner && !owner.GetComponent<CampaignState>();
        }

        // The first thing on his way that a hand can lean on. Felt from above, once per climb. A friend is seen a little later than
        // the news of his climb comes, so it is looked for further ahead than he could reach.
        internal static Vector3 Rail(Vector3 feet,Vector3 way)
        {
            var best=feet+way*.7f+Vector3.up*.9f;
            float high=.3f;
            for(int i=0;i<14;i++)
            {
                var from=feet+way*(.2f+.17f*i)+Vector3.up*1.75f;
                int n=Physics.SphereCastNonAlloc(from,.1f,Vector3.down,below,1.5f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float here=0;
                for(int k=0;k<n;k++)
                {
                    float y=below[k].point.y-feet.y;
                    if(y<=here || y>1.45f || below[k].distance<=0 || Loose(below[k].collider)) continue;
                    here=y;
                    if(y<=high || below[k].collider is TerrainCollider) continue;
                    high=y;
                    best=below[k].point;
                }
                // Behind it the ground is low again. What comes there is no business of his.
                if(high>.3f && here<high-.25f) break;
            }
            return best;
        }

        // Models come from different exporters. Whatever lies on its back or looks aside is turned to the front.
        // Takes the way up and the way to its right hand, gives the rotation that puts it straight in its parent.
        internal static Quaternion Upright(Transform figure,Vector3 up,Vector3 across)
        {
            var inside=Quaternion.Inverse(figure.rotation);
            up=Nearest(inside*up);
            var ahead=Nearest(Vector3.Cross(Vector3.ProjectOnPlane(inside*across,up),up));
            return Mathf.Abs(Vector3.Dot(up,ahead))>.1f ? Quaternion.identity : Quaternion.Inverse(Quaternion.LookRotation(ahead,up));
        }

        static Vector3 Nearest(Vector3 v)
        {
            float x=Mathf.Abs(v.x),y=Mathf.Abs(v.y),z=Mathf.Abs(v.z);
            return x>y && x>z ? new Vector3(Mathf.Sign(v.x),0,0) : y>z ? new Vector3(0,Mathf.Sign(v.y),0) : new Vector3(0,0,Mathf.Sign(v.z));
        }

        internal static Transform Bone(Dictionary<string,Transform> bones,string name) => bones.TryGetValue(name,out var t) ? t : null;

        internal static Dictionary<string,Transform> Bones(Transform figure)
        {
            var all=new Dictionary<string,Transform>();
            foreach(var t in figure.GetComponentsInChildren<Transform>(true)) if(!all.ContainsKey(t.name)) all[t.name]=t;
            return all;
        }

        // Smallest change that brings the end of two bones to a point. The joint stays on its side.
        static void Reach(Transform upper,Transform lower,Transform end,Vector3 target,Vector3 pole)
        {
            Vector3 a=upper.position,b=lower.position,c=end.position;
            float ab=(b-a).magnitude,bc=(c-b).magnitude;
            var way=target-a;
            float d=Mathf.Clamp(way.magnitude,Mathf.Abs(ab-bc)+.01f,(ab+bc)*.999f);
            way.Normalize();
            var side=Vector3.ProjectOnPlane(b-a,way)+Vector3.ProjectOnPlane(pole,way)*.01f;
            float along=(ab*ab+d*d-bc*bc)/(2*d);
            var joint=a+way*along+side.normalized*Mathf.Sqrt(Mathf.Max(0,ab*ab-along*along));
            upper.rotation=Quaternion.FromToRotation(b-a,joint-a)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(end.position-lower.position,a+way*d-lower.position)*lower.rotation;
        }

        // --- one person ----------------------------------------------------------------------------------

        // A body nobody sees is not animated, and its bones still hold what was written here last time.
        // Bending them again would wind them up, so the pose from the clip is remembered.
        internal sealed class Joint
        {
            internal readonly Transform at;
            Quaternion source,written;
            internal Joint(Transform at) { this.at=at; }
            internal void Fresh()
            {
                var now=at.localRotation;
                if(now.Equals(written)) at.localRotation=source;
                else source=now;
            }
            internal void Done() => written=at.localRotation;
        }

        sealed class Body
        {
            static readonly int SpeedId=Animator.StringToHash("Speed"),SideId=Animator.StringToHash("Side"),
                CrouchId=Animator.StringToHash("Crouch"),GroundedId=Animator.StringToHash("Grounded"),
                HoldingId=Animator.StringToHash("Holding"),LightId=Animator.StringToHash("Light"),
                CartId=Animator.StringToHash("Cart"),ClimbId=Animator.StringToHash("Climb"),DeadId=Animator.StringToHash("Dead"),
                SpearId=Animator.StringToHash("Spear"),CarryId=Animator.StringToHash("Carry"),UseId=Animator.StringToHash("Use"),ThrowId=Animator.StringToHash("Throw"),
                SwingId=Animator.StringToHash("Swing"),ThrustId=Animator.StringToHash("Thrust"),HitId=Animator.StringToHash("Hit"),
                VaultId=Animator.StringToHash("Vault"),VaultLightId=Animator.StringToHash("VaultLight"),
                MoveId=Animator.StringToHash("Move"),RiseId=Animator.StringToHash("GetUp"),OffId=Animator.StringToHash("Off");
            const float Aslant=62;  // so far he turns from the door his shoulder is on
            const float Rungs=1.4f; // He does 2.1 metres of ladder in a second. Played that fast it would be a scramble.

            internal readonly PlayerHealth health;
            readonly CampaignBodies all;
            readonly PlayerController motor;
            readonly PlayerFlashlight torch;
            readonly NetworkPlayerSetup setup;
            readonly Transform player,visual;
            readonly bool mine;

            // The modelled person. None while the kit has none, then the old figure stays.
            Transform figure,old;
            Quaternion upright=Quaternion.identity;
            Animator animator;
            readonly Dictionary<int,AnimatorControllerParameterType> knobs=new();
            Renderer[] skins=Array.Empty<Renderer>();
            readonly HashSet<Renderer> cheapest=new();
            LODGroup lods;
            readonly List<Joint> joints=new();
            Joint spine,chest,ribs,neck,head,jaw,armL,foreL,palmL,armR,foreR,palmR,thighL,shinL,footL,thighR,shinR,footR;
            Transform hips,fistL,fistR,lamp,pack,satchel;
            Vector3 hipsSource,hipsWritten;
            float sole;
            CampaignSteps steps; // what carries him. None for the old figure
            CampaignArms arms;   // what hangs on him
            CampaignEyes sight;
            readonly List<Keeper> keepers=new(); // head and arms never snap from one pose to another
            Transform sees;      // what his eyes hold on to, and so far above its foot
            float seesHigh,wonder;
            Vector3 mouth=Vector3.right,gaze=Vector3.forward; // the hinge of the jaw and the way the face looks, in their own axes
            int acts=-1; // the layer of the short movements
            MeshRenderer glass;

            // Motion, measured from the transform.
            Vector3 last,velocity,normal=Vector3.up,ground;
            float facing,twist,sunk=.08f,pitch;
            bool fresh=true,turning,grounded=true,pulls,thrown;
            float turned,turnedSpeed; // where the shoulders look: the head goes first, they come after it
            float gap;
            bool seen,near;           // drawn in the last frame, and close enough for somebody to look at his boots
            int skips;                // frames until the ground is asked for again

            // Hands.
            LootItem shown;
            Quaternion hang=Quaternion.identity;

            // A heavy thing in both arms, and work that takes both hands.
            float embrace,hoist,squat,toil,phase,stoop,strain;
            bool loads;
            Labor labor;              // stays what it was while the hands come back from it
            Vector3 laborAt,laborHand,loadAt,layAt;
            Quaternion loadTurn=Quaternion.identity,layTurn=Quaternion.identity;
            CampaignLabor.Prop prop;
            Fingers grasps;
            float lit,holding,both,kick,pull,talk;
            Vector3 jolt,jolting;     // a blow throws the chest this way, degrees
            int posed=-9;
            float easy,held;          // how much of the arms has nothing else to do, how much the steps have to say
            bool charged=true;
            int hearts;

            // The ladder of the tower: the climber himself is teleported in the dark, the others see him climb.
            float climb=-1,stray;
            bool climbsUp;
            float grips; // so much of him is on the ladder already
            Vector3 strayAt,began;
            Quaternion strayTurn=Quaternion.identity;

            // Over a rail: the root goes over it. He has a movement of his own for that, or he stays low, knees up, both hands on it.
            float hop,tuck,brace,low,rail,risen=1;
            bool leaps,due;
            int leap; // Which movement: the left hand carries him, or the right one while the left one holds the torch.
            Vector3 crest,over;

            // On the bunk: he stays where he stood, only what the others see of him goes to bed.
            float rest,ask,tall;
            bool rests;
            Quaternion bedded=Quaternion.identity;
            internal int Bed { get; private set; }=-1;
            PlayerCamera eyes;

            // Death.
            bool down,landed,gone,taken;
            float since,drop,dropping,lookFor,sink;
            int stock;
            DeathBackpack bag;
            bool bagSeen;

            // The old figure.
            Vector3 oldAt,oldSize;
            Quaternion oldTurn;
            float duck,tip;

            internal bool Alive => health && health.isActiveAndEnabled;

            internal Body(CampaignBodies all,PlayerHealth health)
            {
                this.all=all;
                this.health=health;
                mine=health==all.me;
                player=health.transform;
                visual=player.Find("Visual");
                motor=health.GetComponent<PlayerController>();
                torch=health.GetComponent<PlayerFlashlight>();
                setup=health.GetComponent<NetworkPlayerSetup>();
                last=ground=player.position;
                facing=player.eulerAngles.y;
                hearts=health.CurrentHearts;
                Dress();
                if(setup) setup.Gestured+=Gesture;
            }

            internal void Dispose()
            {
                if(mine) Resting=false;
                if(setup) setup.Gestured-=Gesture;
                if(torch && lamp && torch.Grip==lamp) torch.Grip=null;
                if(figure) Destroy(figure.gameObject);
                else if(glass) Destroy(glass.gameObject);
                figure=null;
            }

            void Gesture(byte kind)
            {
                if(down) return;
                if(kind==NetworkPlayerSetup.Use) Act(UseId,UseId,0);
                else if(kind==NetworkPlayerSetup.Throw) Act(ThrowId,ThrowId,.24f);
                else if(kind==NetworkPlayerSetup.Chop) Act(SwingId,UseId,.1f);
                else if(kind==NetworkPlayerSetup.Vault)
                {
                    over=new Vector3(velocity.x,0,velocity.z);
                    over=over.sqrMagnitude>1 ? over.normalized : Quaternion.Euler(0,player.eulerAngles.y,0)*Vector3.forward;
                    crest=Rail(player.position,over);
                    rail=player.position.y;
                    hop=1.1f;
                    leap=torch.IsOn && animator && animator.HasState(0,VaultLightId) ? VaultLightId : VaultId;
                    leaps=due=animator && animator.HasState(0,leap);
                }
            }

            // The news comes when the thing already flies, so the arm does not swing back first.
            void Act(int what,int instead,float from)
            {
                if(acts>=0 && animator.HasState(acts,what)) animator.CrossFadeInFixedTime(what,.06f,acts,from);
                else Set(knobs.ContainsKey(what) ? what : instead,true);
            }

            void Dress()
            {
                if(visual) old=visual.Find("Character_Model");
                string name=Kind("Debtor_",setup ? setup.Person : 1);
                if(name==null)
                {
                    if(old) { oldAt=old.localPosition; oldTurn=old.localRotation; oldSize=old.localScale; }
                    return;
                }
                figure=CampaignKit.Place(name,player,player.position,player.rotation);
                foreach(var c in figure.GetComponentsInChildren<Collider>(true)) Destroy(c);
                if(old) foreach(var r in old.GetComponentsInChildren<Renderer>(true)) r.enabled=false;
                skins=figure.GetComponentsInChildren<Renderer>(true);
                lods=figure.GetComponentInChildren<LODGroup>();
                if(lods)
                {
                    var levels=lods.GetLODs();
                    if(levels.Length>0) foreach(var r in levels[levels.Length-1].renderers) if(r) cheapest.Add(r);
                }
                if(cheapest.Count==0) foreach(var r in skins) cheapest.Add(r);

                animator=figure.GetComponentInChildren<Animator>();
                if(animator)
                {
                    animator.applyRootMotion=false;
                    animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
                    if(animator.runtimeAnimatorController)
                    {
                        foreach(var p in animator.parameters) knobs[p.nameHash]=p.type;
                        acts=animator.GetLayerIndex("Act");
                    }
                }

                var bones=Bones(figure);
                Joint Take(string bone)
                {
                    var t=Bone(bones,bone);
                    if(!t) return null;
                    var joint=new Joint(t);
                    joints.Add(joint);
                    return joint;
                }
                hips=Bone(bones,"Hips");
                fistL=Bone(bones,"Hand_L");
                fistR=Bone(bones,"Hand_R");
                pack=Bone(bones,"Pack");
                satchel=Bone(bones,"Bag");
                spine=Take("Spine"); chest=Take("Chest"); ribs=Take("UpperChest"); neck=Take("Neck"); head=Take("Head"); jaw=Take("Jaw");
                foreach(string part in new[]{"Neck","Head","LeftUpperArm","LeftLowerArm","LeftHand","RightUpperArm","RightLowerArm",
                    "RightHand"})
                    if(Bone(bones,part) is {} t) keepers.Add(new Keeper(t));
                armL=Take("LeftUpperArm"); foreL=Take("LeftLowerArm"); palmL=Take("LeftHand");
                armR=Take("RightUpperArm"); foreR=Take("RightLowerArm"); palmR=Take("RightHand");
                thighL=Take("LeftUpperLeg"); shinL=Take("LeftLowerLeg"); footL=Take("LeftFoot");
                thighR=Take("RightUpperLeg"); shinR=Take("RightLowerLeg"); footR=Take("RightFoot");
                Take("Hips"); Take("LeftToes"); Take("RightToes"); Take("LeftShoulder"); Take("RightShoulder");
                Take("SkirtFront_L"); Take("SkirtFront_R"); Take("SkirtBack_L"); Take("SkirtBack_R");
                if(hips && head!=null && armL!=null && armR!=null)
                    upright=Upright(figure,head.at.position-hips.position,armR.at.position-armL.at.position);
                figure.localRotation=upright;
                sole=footL!=null ? footL.at.position.y-player.position.y : .1f;
                low=hips ? Mathf.Clamp(hips.position.y-player.position.y-.27f,.3f,.7f) : .5f;
                tall=head!=null ? Mathf.Clamp(head.at.position.y-player.position.y+.2f,1.4f,2) : 1.75f;
                if(jaw!=null) mouth=Quaternion.Inverse(jaw.at.rotation)*(player.rotation*Vector3.right);
                if(head!=null) gaze=Quaternion.Inverse(head.at.rotation)*(player.rotation*Vector3.forward);
                sight=new CampaignEyes(head?.at,Bone(bones,"LeftEye"),Bone(bones,"RightEye"),player.rotation,figure,
                    setup ? setup.Person : 1);
                if(!sight.Whole) sight=null;
                steps=new CampaignSteps(figure,upright,bones,animator,setup ? setup.Person : 1,Floor);
                if(!steps.Whole) steps=null;
                arms=new CampaignArms(bones,setup ? setup.Person : 1);
                if(!arms.Whole || steps==null) arms=null;
                if(mine) { Shade(true); return; }
                if(fistR && setup) setup.Carry(fistR);
                grasps=new Fingers(bones);
                if(!fistL) return;
                lamp=Torch.Build(figure);
                lamp.gameObject.SetActive(false);
            }

            void Set(int id,float value)
            {
                if(!animator || !knobs.TryGetValue(id,out var kind)) return;
                switch(kind)
                {
                    case AnimatorControllerParameterType.Float: animator.SetFloat(id,value); break;
                    case AnimatorControllerParameterType.Int: animator.SetInteger(id,Mathf.RoundToInt(value)); break;
                    case AnimatorControllerParameterType.Bool: animator.SetBool(id,value>.5f); break;
                    default: if(value>.5f) animator.SetTrigger(id); break;
                }
            }
            void Set(int id,bool value) => Set(id,value ? 1f : 0f);

            // --- every frame -------------------------------------------------------------------------

            internal void Move(float dt)
            {
                var now=player.position;
                var step=now-last;
                float most=30*dt+.4f;
                if(step.sqrMagnitude>most*most)
                {
                    if(!fresh) Jumped(last,now);
                    step=velocity=Vector3.zero;
                    facing=player.eulerAngles.y;
                    thrown=true;
                }
                last=now;
                pulls=!health.IsDead && all.state.CartPuller==player;
                velocity=Vector3.Lerp(velocity,step/dt,1-Mathf.Exp(-12*dt));
                if(health.IsDead!=down)
                {
                    if(down) Stand();
                    else Fall();
                }
                int left=health.CurrentHearts;
                if(left<hearts && left>0) { Set(HitId,1); Struck(now); }
                hearts=left;
                seen=figure && Seen();
                near=seen && all.eye && (all.eye.transform.position-now).sqrMagnitude<45*45;

                Rest(now,dt);
                if(down) Lie(now,dt);
                else Walk(now,dt);
                if(!figure) Stiff(dt);
                else
                {
                    Knobs(dt);
                    // Who joins late finds him lying, not falling.
                    if(fresh && down && animator) for(int i=0;i<4;i++) animator.Update(2);
                    if(mine) Shade(!(down && all.Outside(player)));
                    if(seen) Pose(dt);
                    else
                    {
                        hang=Quaternion.LookRotation(Quaternion.Euler(0,facing,0)*Vector3.forward);
                        turned=player.eulerAngles.y;
                    }
                }
                Lamp(dt);
                fresh=false;
            }

            bool Seen()
            {
                if(Watched) return true;
                foreach(var r in skins) if(r && r.enabled && r.isVisible) return true;
                return false;
            }

            void Walk(Vector3 now,float dt)
            {
                // Out of sight and far away the ground is asked for only now and then.
                if(near || !figure || mine || fresh || thrown || skips<=0 || hop>0)
                {
                    skips=8;
                    gap=9;
                    if(Floor(now+Vector3.up*.6f,1.8f,out var hit))
                    {
                        gap=hit.distance-.6f;
                        ground=hit.point;
                        normal=Vector3.Slerp(normal,hit.normal,fresh ? 1 : 1-Mathf.Exp(-10*dt)).normalized;
                    }
                }
                else skips--;
                // Away from the ground, not upwards: running up a hill is no jump.
                Hop(now,gap,dt);
                bool stands=gap<.35f && Vector3.Dot(velocity,normal)<2.4f;
                grounded=hop>0 || stands;
                // The capsule hovers a skin's width over the ground and higher on a slope. Boots do not.
                float want=grounded && hop<=0 ? Mathf.Clamp(gap,-.06f,.34f) : .08f;
                sunk=fresh ? want : Mathf.Lerp(sunk,want,1-Mathf.Exp(-16*dt));
                float yaw=player.eulerAngles.y;
                Vector3 at;
                if(steps!=null)
                {
                    // What moves him in its own way takes the boots along: the rail, the ladder, the bunk, getting up.
                    bool own=hop>0 || tuck>0 || climb>=0 || stray>0 || rest>0 || risen<1;
                    // Who is brought back a little over the ground lies on it already.
                    float level=(stands || risen<1) && hop<=0 ? now.y-Mathf.Clamp(gap,-.06f,risen<1 ? 1.2f : .34f) : now.y-.08f;
                    steps.Near=near;
                    steps.Laden=loads;
                    float low=loads && !motor.IsCrouching ? embrace*Depth : 0;
                    float sinks=toil>0 && !motor.IsCrouching ? CampaignLabor.Sink(labor,laborAt.y-now.y)*toil : 0;
                    squat=Mathf.Lerp(squat,low*Mathf.Lerp(.46f,.2f,Mathf.Clamp01(layAt.y-Root.y-.2f))+sinks,1-Mathf.Exp(-13*dt));
                    steps.Squat=squat;
                    // The shoulder goes first: he turns away from the door and leans back against it.
                    if(labor==Labor.Door && toil>0 && !own) yaw=Mathf.Atan2(laborAt.x-now.x,laborAt.z-now.z)*Mathf.Rad2Deg-Aslant;
                    steps.Brace=labor is Labor.Door or Labor.Push ? toil : 0;
                    steps.Stem=labor==Labor.Door ? Quaternion.Euler(0,Aslant,0)*Vector3.back*.3f : Vector3.back*.3f;
                    steps.Follow(now,level,yaw,stands && hop<=0,own,motor.IsCrouching,pulls,dt,fresh || thrown);
                    facing=steps.Facing;
                    at=steps.At+Vector3.down*(low*tuck);
                }
                else
                {
                    // A look around does not turn the boots. They follow when he walks or turns far.
                    float far=Mathf.DeltaAngle(facing,yaw);
                    bool walks=velocity.x*velocity.x+velocity.z*velocity.z>.16f;
                    if(walks || Mathf.Abs(far)>46) turning=true;
                    if(turning)
                    {
                        facing=Mathf.MoveTowardsAngle(facing,yaw,dt*Mathf.Max(150,Mathf.Abs(far)*(walks ? 14 : 7)));
                        if(!walks && Mathf.Abs(Mathf.DeltaAngle(facing,yaw))<3) turning=false;
                    }
                    at=now+Vector3.down*(sunk+low*tuck);
                }
                thrown=false;
                float off=Mathf.DeltaAngle(facing,yaw);
                twist=off*(1-rest);
                pitch=Mathf.Lerp(pitch,setup && !rests ? setup.LookPitch : 0,fresh ? 1 : 1-Mathf.Exp(-13*dt));
                if(!figure) return;

                var turn=Quaternion.Euler(0,facing,0);
                Climb(dt);
                if(climb>=0)
                {
                    // He steps over to it, he is not there at once. Hands and boots take hold when he is there.
                    float w=Mathf.SmoothStep(0,1,grips*2);
                    at=Vector3.Lerp(began,strayAt,w);
                    turn=Quaternion.Slerp(turn,strayTurn,w);
                }
                else if(stray>0)
                {
                    stray=Mathf.MoveTowards(stray,0,dt*2.6f);
                    float w=stray*stray*(3-2*stray);
                    at=Vector3.Lerp(at,strayAt,w);
                    turn=Quaternion.Slerp(turn,strayTurn,w);
                }
                if(toil>0 && labor is (Labor.Door or Labor.Push))
                {
                    // Close enough that shoulder or palms are really on it.
                    var to=laborAt-now;
                    to.y=0;
                    float miss=to.magnitude-(labor==Labor.Door ? .36f : .62f);
                    at+=to.normalized*(Mathf.Clamp(miss,-.35f,.45f)*Mathf.SmoothStep(0,1,toil));
                }
                // Between the shafts he stands a little further back, where the short ones reach them too.
                if(pull>0) at-=turn*Vector3.forward*(.1f*pull);
                // The shadow of the own head must not fall on the hands in front of the eye.
                if(mine) at-=turn*Vector3.forward*.3f;
                if(rest>0)
                {
                    // He sits down on the edge, swings his legs up and lies on his back, the crown at the headboard, the hips as high
                    // over the mattress as they are thick. All of it is told by the way of the hips.
                    var bunk=all.bunk;
                    var place=beds[Bed];
                    var stood=Quaternion.Inverse(figure.rotation*Quaternion.Inverse(upright));
                    var seat=hips ? stood*(hips.position-figure.position) : Vector3.up;
                    var back=Quaternion.LookRotation(Vector3.up,bunk.forward);
                    var lies=bunk.TransformPoint(place)+bunk.forward*(.9f-tall)+Vector3.up*(.13f-seat.z)+back*seat;
                    var edge=place.y>.1f ? lies-bunk.right*(.4f+place.x)+Vector3.up*.03f : lies+Vector3.up*.06f;
                    float sits=Mathf.SmoothStep(0,1,rest*2),down01=Mathf.SmoothStep(0,1,(rest-.42f)/.58f);
                    var to=Vector3.Lerp(Vector3.Lerp(at+turn*seat,edge,sits),lies,down01);
                    turn=Quaternion.Slerp(Quaternion.Slerp(turn,Quaternion.LookRotation(-bunk.right),sits),back,down01);
                    at=to-turn*seat;
                    bedded=turn;
                }
                figure.SetPositionAndRotation(at,turn*upright);
            }

            // Asked now and then, and only beside the bunk: the answer costs a string.
            void Rest(Vector3 now,float dt)
            {
                ask-=dt;
                if(ask<=0)
                {
                    ask=.2f;
                    rests=!down && setup && all.Lies(health,now);
                    if(rests && Bed<0) Bed=all.Bed();
                    if(mine)
                    {
                        Resting=rests;
                        if(!eyes) eyes=player.GetComponentInChildren<PlayerCamera>(true);
                        if(eyes) eyes.Bed=rests ? all.Pillow(Bed) : null;
                    }
                }
                // Who walks away at once is up at once.
                float hurry=rests ? .68f : velocity.x*velocity.x+velocity.z*velocity.z>1 ? 3 : .95f;
                rest=down ? 0 : fresh && rests ? 1 : Mathf.MoveTowards(rest,rests ? 1 : 0,dt*hurry);
                if(rest<=0 && !rests) Bed=-1;
            }

            // Told by where he is, not by a clock: the news of the climb is faster than his smoothed way.
            void Hop(Vector3 now,float gap,float dt)
            {
                float bent=0,hold=0;
                if(hop>0)
                {
                    float past=Vector3.Dot(now-crest,over);
                    bent=Mathf.SmoothStep(0,1,1.25f-Mathf.Abs(past)/.75f);
                    hold=bent*Mathf.Clamp01((.4f-past)/.25f);
                    if(due && now.y>rail+.1f) Leap();
                    hop=past>1 || (past>.2f && gap<.15f && now.y<crest.y-.25f) ? 0 : hop-dt;
                    if(hop<=0) Lands();
                }
                tuck=Mathf.MoveTowards(tuck,leaps ? 0 : bent,dt*7);
                brace=Mathf.MoveTowards(brace,hold,dt*9);
            }

            // It lasts as long as PlayerController takes for this rail at this speed.
            void Leap()
            {
                due=false;
                float quick=new Vector2(velocity.x,velocity.z).magnitude;
                animator.speed=.5f/(Mathf.Lerp(.56f,.4f,(quick-4)/3)+.08f*Mathf.Clamp(crest.y-rail,0,1.3f));
                animator.CrossFadeInFixedTime(leap,.05f,0);
            }

            // He comes down on one foot, and there the walk takes over.
            void Lands()
            {
                hop=0;
                if(!leaps) return;
                leaps=due=false;
                animator.speed=1;
                if(down || animator.IsInTransition(0) || !animator.HasState(0,MoveId)) return;
                if(animator.GetCurrentAnimatorStateInfo(0).shortNameHash==leap) animator.CrossFade(MoveId,.2f,0,leap==VaultId ? .39f : .52f);
            }

            void Knobs(float dt)
            {
                bool climbing=climb>=0,free=!down && !climbing && !pulls && !leaps && !rests;
                loads=!down && !climbing && setup && setup.Model && setup.Pose.grip==Grip.Arms;
                var does=free && !loads && hop<=0 && setup ? setup.Labor : Labor.None;
                if(does!=Labor.None)
                {
                    if(does!=labor && toil<=0) { labor=does; phase=0; }
                    if(does==labor) { laborAt=setup.LaborAt; laborHand=setup.LaborHand; }
                    strain=Mathf.Lerp(strain,setup.LaborStrain,1-Mathf.Exp(-8*dt));
                }
                // One kind of work ends before the next one begins.
                toil=Mathf.MoveTowards(toil,does!=Labor.None && does==labor ? 1 : 0,dt*3.2f);
                if(toil<=0 && does==Labor.None) labor=Labor.None;
                phase+=dt*CampaignLabor.Pace(labor,strain);
                if(loads || does!=Labor.None) free=false;
                Set(CarryId,loads && !setup.Leaves);
                var spear=setup ? setup.Shown as HuntingWeaponItem : null;
                kick*=Mathf.Exp(-9*dt);
                if(spear && charged && !spear.Ready) { kick=1; Act(ThrustId,UseId,.1f); }
                charged=!spear || spear.Ready;
                var flat=Quaternion.Inverse(Quaternion.Euler(0,facing,0))*velocity;
                if(steps!=null)
                {
                    flat=new Vector3(0,0,steps.Speed);
                    float beat=down || climbing || rests || risen<1 ? 1 : steps.Beat;
                    if(!leaps && Mathf.Abs(animator.speed-beat)>.004f) animator.speed=beat;
                }
                if(rests || flat.x*flat.x+flat.z*flat.z<.006f) flat=Vector3.zero;
                Set(SpeedId,down ? 0 : climbing ? (climbsUp ? Rungs : -Rungs) : flat.z);
                Set(SideId,down || climbing ? 0 : flat.x);
                Set(CrouchId,motor.IsCrouching && !down && !rests);
                Set(GroundedId,grounded || climbing || down);
                Set(HoldingId,free && setup && setup.Model);
                Set(SpearId,free && spear && !torch.IsOn);
                Set(LightId,(free || leaps) && torch.IsOn);
                Set(CartId,pulls);
                Set(ClimbId,climbing);
                Set(DeadId,down);
            }

            // --- ladder ------------------------------------------------------------------------------

            void Jumped(Vector3 from,Vector3 to)
            {
                var s=all.state.Scenery;
                if(!figure || down || climb>=0 || !s || !s.LadderFoot || !s.LadderTop) return;
                float rise=to.y-from.y;
                var end=rise>0 ? s.LadderFoot.position : s.LadderTop.position;
                if(Mathf.Abs(rise)<1 || Mathf.Abs(from.y-end.y)>2.2f || Vector3.ProjectOnPlane(from-end,Vector3.up).sqrMagnitude>12) return;
                climb=grips=0;
                began=figure.position;
                climbsUp=rise>0;
            }

            void Climb(float dt)
            {
                if(climb<0) return;
                var foot=all.state.Scenery.LadderFoot;
                float length=Mathf.Max(1,Vector3.Dot(all.state.Scenery.LadderTop.position-foot.position,foot.up)-.9f);
                climb+=dt*Rungs/length;
                grips=Mathf.MoveTowards(grips,1,dt*3);
                strayAt=foot.position+foot.up*(length*Mathf.Clamp01(climbsUp ? climb : 1-climb))-foot.forward*.42f;
                strayTurn=foot.rotation;
                stray=1;
                if(climb<1) return;
                climb=-1;
                facing=player.eulerAngles.y;
            }

            // --- death -------------------------------------------------------------------------------

            void Fall()
            {
                down=true;
                landed=gone=taken=bagSeen=false;
                since=Time.time;
                drop=sunk;
                dropping=sink=0;
                lookFor=0;
                stock=0;
                bag=null;
                climb=-1;
                stray=tuck=brace=0;
                Lands();
            }

            void Stand()
            {
                down=false;
                facing=player.eulerAngles.y;
                sunk=.08f;
                normal=Vector3.up;
                if(gone) Hide(false);
                gone=false;
                Wear(true);
                risen=animator && animator.HasState(0,RiseId) ? 0 : 1;
            }

            // He lies where he fell until somebody takes the backpack. At dawn he wakes up somewhere else.
            void Lie(Vector3 now,float dt)
            {
                twist=pitch=0;
                float t=Time.time-since;
                if(!landed)
                {
                    // Killed in a jump or on the roof he still comes down.
                    if(!Floor(now+Vector3.up*.6f,60,out var hit)) landed=t>4;
                    else
                    {
                        ground=hit.point;
                        normal=hit.normal.y>.5f ? hit.normal : Vector3.up;
                        float gap=hit.distance-.6f;
                        dropping+=16*dt;
                        drop=Mathf.Min(gap,drop+dropping*dt);
                        if(fresh) drop=gap;
                        landed=drop>=gap-.001f;
                        if(landed) drop=gap;
                    }
                }
                Loot();
                if(taken && !gone)
                {
                    // Not in front of the friend who empties the bag.
                    bool looked=figure ? Seen() : all.eye && Vector3.Dot(all.eye.transform.forward,now-all.eye.transform.position)>0;
                    if(!looked || Time.time-lookFor>20) sink+=dt/(looked ? 1.6f : .01f);
                    if(sink>=1) { gone=true; Hide(true); }
                }
                if(!figure) return;
                // He ends along the slope and a hand's breadth away from the bag, which stands where he stood.
                float settle=fresh ? 1 : Mathf.SmoothStep(0,1,t/1.1f);
                var turn=Quaternion.Euler(0,facing,0);
                var tilt=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,normal),settle);
                var ahead=tilt*(turn*Vector3.forward)*(.12f*settle);
                figure.SetPositionAndRotation(now+Vector3.down*(drop+sink*.5f)+ahead,tilt*turn*upright);
            }

            void Loot()
            {
                if(taken) return;
                if(bagSeen)
                {
                    int count=bag ? bag.StoredItemCount : 0;
                    stock=Mathf.Max(stock,count);
                    if(!bag || (stock>0 && count==0)) { taken=true; lookFor=Time.time; }
                    return;
                }
                // Old bags of the same person may still lie elsewhere, so only one close to him counts.
                if(Time.time<lookFor || Time.time-since>25) return;
                lookFor=Time.time+(Time.time-since<1.5f ? .08f : 1);
                float best=7*7;
                foreach(var b in FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None))
                {
                    float d=(b.transform.position-(ground+Vector3.up*.2f)).sqrMagnitude;
                    if(d<best && b.OwnerHealth==health) { best=d; bag=b; bagSeen=true; }
                }
                if(bagSeen) Wear(false);
            }

            // The pack that stands beside him is the one he had on his back. It hangs on a bone of its own, and so does the satchel.
            void Wear(bool on)
            {
                var size=on ? Vector3.one : Vector3.one*.0001f;
                if(pack) pack.localScale=size;
                if(satchel) satchel.localScale=size;
            }

            void Hide(bool away)
            {
                if(figure) foreach(var r in skins) { if(r) r.forceRenderingOff=away; }
                else if(old) foreach(var r in old.GetComponentsInChildren<Renderer>(true)) r.enabled=!away;
            }

            // --- both hands full -----------------------------------------------------------------------

            // So far the back goes down: to the thing on the ground and up with it, or to what he works on.
            float Bow(float dt)
            {
                float want=0;
                if(embrace>0) want=52*Mathf.Clamp(1.2f-(layAt.y-Root.y),.1f,1)*Depth*(motor.IsCrouching ? .3f : 1)-6*hoist*(motor.IsCrouching ? 0 : 1);
                if(toil>0 && labor!=Labor.None)
                {
                    float bend=CampaignLabor.Stoop(labor,laborAt.y-Root.y);
                    if(motor.IsCrouching) bend*=.35f;
                    // The back works too: with the crank a little, with the starter a lot.
                    if(labor==Labor.Surge) bend-=20*CampaignLabor.Pull(phase);
                    else if(labor==Labor.Crank) bend+=3*Mathf.Cos(phase*2*Mathf.PI);
                    else if(labor==Labor.Door) bend+=1.5f*Mathf.Sin(Time.time*9)*strain;
                    want+=bend*Mathf.SmoothStep(0,1,toil);
                }
                stoop=Mathf.Lerp(stoop,want,1-Mathf.Exp(-14*dt));
                return stoop;
            }
            // He is down before the thing is, and comes up after it.
            float Depth => Mathf.SmoothStep(0,1,(1-hoist)*1.45f);
            Vector3 Root => steps!=null ? steps.At : last;

            // The chest as a place: between both shoulders, level, looking where they look.
            void Chest(out Vector3 middle,out Quaternion way)
            {
                Vector3 l=armL.at.position,r=armR.at.position;
                middle=(l+r)*.5f;
                way=Quaternion.LookRotation(Vector3.Cross(Vector3.ProjectOnPlane(r-l,Vector3.up),Vector3.up));
            }

            // The thing lies against the chest on both forearms. It comes up from the ground with him and goes down again the same way.
            void Embrace(float dt)
            {
                bool leaves=loads && setup.Leaves;
                var places=all.state ? all.state.Scenery : null;
                if(!leaves && passing!=null) { if(places) places.Arrive(passing); passing=null; }
                if(!loads || armL==null || armR==null)
                {
                    embrace=Mathf.MoveTowards(embrace,0,dt*4);
                    if(embrace<=0) hoist=0;
                    if(embrace>0) Hug(Mathf.SmoothStep(0,1,embrace));
                    return;
                }
                bool begins=shown!=setup.Shown && !leaves;
                embrace=Mathf.MoveTowards(embrace,1,dt*(hoist<.5f ? 3.6f : 5));
                Chest(out var middle,out var way);
                var pose=setup.Pose;
                var half=pose.Half;
                float size=tall/1.75f;
                var at=middle+way*pose.Rests(size,Waist);
                // It gives with every step, a little after him.
                if(steps!=null && steps.Walks) at.y+=.011f*Mathf.Cos(steps.Stride01*4*Mathf.PI-.9f);
                var turn=way*Quaternion.Euler(-7,0,0);
                if(begins || fresh && !leaves)
                {
                    hoist=fresh ? 1 : 0;
                    carried=setup.Shown ? CampaignState.Clean(setup.Shown) : "";
                    // On the other machines it still lies where he took it from.
                    if(!(places && places.Take(carried,Root,pose,out layAt,out layTurn)) && !pose.Lay(setup.Shown,Root,out layAt,out layTurn))
                    {
                        layAt=Root+way*new Vector3(0,half.y,.34f+half.z);
                        layTurn=way;
                    }
                }
                if(leaves)
                {
                    // Down to where the real one stands. When it went on the cart or the bench it just leaves his arms that way.
                    var real=setup.Shown;
                    layTurn=real && !real.IsInInventory ? real.transform.rotation*Quaternion.Inverse(pose.turn) : way;
                    layAt=real && !real.IsInInventory ? real.transform.position+layTurn*(pose.turn*pose.box.center)
                        : Root+way*new Vector3(0,.95f+half.y,.55f+half.z);
                    if((!real || real.IsInInventory) && places)
                    {
                        passing??=places.Claim(carried,Root);
                        if(places.Where(passing,pose,out var there,out var that)) (layAt,layTurn)=(there,that);
                    }
                    hoist=1-setup.SetDown;
                }
                else if(embrace>=1 || hoist>0) hoist=Mathf.MoveTowards(hoist,1,dt/.6f); // first the hands go to it
                float up=Mathf.SmoothStep(0,1,hoist);
                // Up along the legs, not through them.
                var between=Vector3.Lerp(layAt,at,up)+way*Vector3.forward*(.14f*Mathf.Sin(up*Mathf.PI));
                loadAt=between;
                loadTurn=Quaternion.Slerp(layTurn,turn,up);
                float holds=Mathf.SmoothStep(0,1,embrace);
                // What stands on the ground is let go before he comes up.
                if(leaves) { holds*=1-Mathf.SmoothStep(0,1,(setup.SetDown-.82f)/.18f); embrace=Mathf.Min(embrace,Mathf.Max(.01f,1-Mathf.Clamp01((setup.SetDown-.82f)/.18f))); }
                Hug(holds);
            }
            float Waist => (setup ? setup.Person : 1) switch { 1 => .24f, 3 => .19f, 4 => .17f, _ => .15f }; // from the shoulders to the coat before the belly

            string carried="";
            CampaignScenery.Passing passing;

            HeldPose hugged;
            void Hug(float weight)
            {
                if(loads) hugged=setup.Pose;
                if(weight<=0 || hugged.grip!=Grip.Arms) return;
                hugged.Palms(false,Mathf.SmoothStep(0,1,(.62f-hoist)/.4f),out var left,out var right);
                Lay(armL,foreL,palmL,fistL,Moved(left),-1,weight);
                Lay(armR,foreR,palmR,fistR,Moved(right),1,weight);
                grasps?.Close(true,left.curl,weight);
                grasps?.Close(false,right.curl,weight);

                CampaignLabor.Palm Moved(CampaignLabor.Palm p)
                {
                    p.at=loadAt+loadTurn*p.at;
                    p.thumb=loadTurn*p.thumb;
                    p.fingers=loadTurn*p.fingers;
                    return p;
                }
            }

            // The work of his hands.
            void Toil()
            {
                bool works=toil>0 && labor!=Labor.None && armL!=null && armR!=null;
                if(!works)
                {
                    prop?.Draw(Labor.None,default,Vector3.up,default,false);
                    return;
                }
                Chest(out var middle,out _);
                CampaignLabor.Hands(labor,laborAt,laborHand,figure.position,middle,phase,strain,false,out var left,out var right);
                float w=Mathf.SmoothStep(0,1,toil);
                Lay(armL,foreL,palmL,fistL,left,-1,w);
                Lay(armR,foreR,palmR,fistR,right,1,w);
                grasps?.Close(true,left.curl,w);
                grasps?.Close(false,right.curl,w);
            }

            // After everything else, for it lies in the fist as that is now.
            void Tooled()
            {
                if(toil<=0 || labor==Labor.None || !fistR) return;
                prop??=new CampaignLabor.Prop(figure.parent,figure.gameObject.layer);
                var parent=figure.parent;
                CampaignLabor.Hands(labor,laborAt,laborHand,figure.position,last+Vector3.up*1.4f,phase,strain,false,out _,out var right);
                float turn=phase*2*Mathf.PI;
                var ahead=Vector3.ProjectOnPlane(laborAt-figure.position,Vector3.up).normalized;
                var hub=labor==Labor.Crank ? right.at-(ahead*Mathf.Cos(turn)+Vector3.up*Mathf.Sin(turn))*CampaignLabor.Crank :
                    laborHand!=Vector3.zero ? laborHand : laborAt;
                prop.Draw(labor,parent.InverseTransformPoint(fistR.position),parent.InverseTransformDirection(fistR.forward),
                    parent.InverseTransformPoint(hub),toil>.6f);
            }

            // Brings a hand to a place with a pose of its own. The forearm takes half of the turn, or the wrist would look wrung.
            void Lay(Joint arm,Joint fore,Joint palm,Transform fist,in CampaignLabor.Palm to,int side,float weight)
            {
                if(arm==null || fore==null || palm==null || !fist || weight<=0) return;
                var closed=to.Fist*Quaternion.Inverse(fist.rotation)*palm.at.rotation;
                var inside=Quaternion.Inverse(palm.at.rotation)*(fist.position-palm.at.position);
                var wrist=Vector3.Lerp(palm.at.position,to.at-closed*inside,weight);
                closed=Quaternion.Slerp(palm.at.rotation,closed,weight);
                // The elbow hangs, a little away from the ribs.
                var body=Quaternion.Euler(0,facing,0);
                Reach(arm.at,fore.at,palm.at,wrist,body*new Vector3(side*.55f,-1,-.45f)*(40*weight));
                var axis=(palm.at.position-fore.at.position).normalized;
                var twist=closed*Quaternion.Inverse(palm.at.rotation);
                float half=Mathf.Atan2(Vector3.Dot(new Vector3(twist.x,twist.y,twist.z),axis),twist.w)*Mathf.Rad2Deg;
                fore.at.rotation=Quaternion.AngleAxis(Mathf.DeltaAngle(0,2*half)*.6f,axis)*fore.at.rotation;
                // No wrist bends further than this, whatever it lies on.
                palm.at.rotation=closed;
            }

            // --- own body ----------------------------------------------------------------------------

            int shade=-1;

            // Alive he sees only his shadow, and none in his own torch, which starts in front of the chest.
            void Shade(bool only)
            {
                int want=!only ? 2 : torch && torch.IsOn ? 0 : 1;
                if(shade==want) return;
                shade=want;
                if(lods) lods.enabled=want==2;
                foreach(var r in skins)
                {
                    if(!r) continue;
                    r.enabled=want==2 || (want==1 && cheapest.Contains(r));
                    r.shadowCastingMode=want==2 ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                }
            }

            // --- bones -------------------------------------------------------------------------------

            static void Bend(Joint b,float turn,float nod,Vector3 right)
            {
                if(b!=null) b.at.rotation=Quaternion.AngleAxis(turn,Vector3.up)*Quaternion.AngleAxis(nod,right)*b.at.rotation;
            }

            static void Swing(Joint arm,Vector3 from,Vector3 to,float weight)
            {
                if(arm==null || weight<.001f) return;
                arm.at.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(from,to),weight)*arm.at.rotation;
            }

            void Pose(float dt)
            {
                for(int i=0;i<joints.Count;i++) joints[i].Fresh();
                if(hips)
                {
                    if(hips.localPosition.Equals(hipsWritten)) hips.localPosition=hipsSource;
                    else hipsSource=hips.localPosition;
                }
                bool busy=down || climb>=0;
                // What has a movement of its own takes over from the steps, it does not cut them off.
                held=busy ? held-dt*5 : Mathf.Min(1,Mathf.Max(0,held)+dt*5);
                if(steps!=null && held>0)
                {
                    if(busy) steps.Let();
                    steps.Pose(figure.position,dt);
                }
                bool full=loads || toil>0;
                lit=Mathf.MoveTowards(lit,torch.IsOn && !busy && !pulls && !rests && !full ? 1 : 0,dt*5);
                holding=Mathf.MoveTowards(holding,!busy && !pulls && !leaps && !rests && !full && setup && setup.Model ? 1 : 0,dt*5);
                pull=Mathf.MoveTowards(pull,pulls && !busy ? 1 : 0,dt*3);
                bool two=setup && setup.Shown is HuntingWeaponItem && !torch.IsOn && !busy && !pulls && !leaps && !rests && !full &&
                    knobs.ContainsKey(SpearId);
                both=Mathf.MoveTowards(both,two ? 1 : 0,dt*5);
                // Who gets up from the ground looks around only when he stands.
                risen=Mathf.MoveTowards(risen,1,dt/1.8f);
                bool idle=arms!=null && !busy && !pulls && !leaps && !rests && !two && !full && hop<=0 && tuck<=0 && risen>=1 && steps.Grounded &&
                    !motor.IsCrouching && !Acts();
                easy=Mathf.MoveTowards(easy,idle ? 1 : 0,dt*(idle ? 4 : 9));
                if(!busy)
                {
                    float awake=Mathf.SmoothStep(0,1,risen*2.5f-1.5f)*(1-Mathf.Min(1,rest*6)),yaw=facing+twist,nod=pitch*awake,lift=0;
                    var right=Quaternion.Euler(0,yaw,0)*Vector3.right;
                    if(pulls)
                    {
                        // The back works on the shafts, only the head looks around.
                        turned=yaw;
                        Bend(neck,twist*.4f,nod*.35f,right);
                        Bend(head,twist*.6f,nod*.5f,right);
                    }
                    else
                    {
                        // The head is there at once, the shoulders come after it, the hips after them.
                        turned=Mathf.SmoothDampAngle(turned,yaw,ref turnedSpeed,steps!=null && steps.Walks ? .06f : .12f,900,dt);
                        float late=Mathf.DeltaAngle(turned,yaw);
                        if(Mathf.Abs(late)>48) turned+=late-Mathf.Sign(late)*48;
                        float back=Mathf.Clamp(Mathf.DeltaAngle(facing,turned),-52,52)*(1-rest),nape=Mathf.Clamp(twist-back,-78,78);
                        if(arms!=null)
                        {
                            lift=arms.Breath(new Vector2(steps.Pace.x,steps.Pace.z).magnitude,dt);
                            Balance(dt);
                        }
                        // The clip for a jog is bent for a sprint.
                        float jog=steps!=null ? steps.Jogs : 0;
                        // Down to the ground for a heavy thing, over the work, against the cart.
                        float bow=Bow(dt),calm=1-.7f*Mathf.Max(embrace,toil);
                        Bend(spine,back*.3f,nod*.1f*calm+18*tuck-3*jog+bow*.4f,right);
                        Bend(chest,back*.35f,nod*.15f*calm+14*tuck-2.5f*jog+bow*.36f,right);
                        Bend(ribs,back*.35f,nod*.15f*calm-.6f*lift+bow*.24f,right);
                        Bend(neck,nape*.45f,nod*.2f+2.5f*jog-bow*.3f,right);
                        Bend(head,nape*.55f,nod*.4f,right);
                    }
                    Face(Quaternion.Euler(nod,yaw,0)*Vector3.forward,awake);
                    if(arms!=null)
                    {
                        arms.Pose(steps,easy,easy*(1-holding),lift*awake,dt);
                        arms.Light(steps,torch.LightDirection,lit*lit*(3-2*lit));
                        arms.Carry(steps,Acts() ? 0 : holding);
                    }
                    else if(fistL) Swing(armL,-fistL.up,torch.LightDirection,lit);
                    Weapon(Quaternion.Euler(nod,yaw,0)*Vector3.forward,right);
                    Embrace(dt);
                    Toil();
                    if(tuck>0) Tuck();
                    if(brace>0) Lean();
                    if(pull>0) Shafts();
                    if(rest>0) Doze();
                }
                if(climb>=0) Rung();
                // The steps have nothing to say on the ladder, but there the coat lies on the thighs, too.
                if(steps!=null && (held>0 || climb>=0)) steps.Cloth(climb>=0 ? 1 : held,dt);
                // Only a blow or a throw is faster than this.
                float loose=Acts() || down ? 2 : 1;
                for(int i=0;i<keepers.Count;i++)
                {
                    if(Time.frameCount>posed+1) keepers[i].Fresh();
                    keepers[i].Keep(dt,loose);
                }
                if(!busy && !(mine && CampaignToil.Close)) Tooled();
                else if(mine && CampaignToil.Close) prop?.Draw(Labor.None,default,Vector3.up,default,false);
                posed=Time.frameCount;
                Speak(dt);
                if(sight!=null && near && !down && (all.eye.transform.position-last).sqrMagnitude<12*12) sight.Look(Interest(dt),rest,dt);
                Thing(dt);
                for(int i=0;i<joints.Count;i++) joints[i].Done();
                if(hips) hipsWritten=hips.localPosition;
            }

            // A wolf before anything else, then whoever looks at him, then a friend. Asked now and then.
            Vector3? Interest(float dt)
            {
                if((wonder-=dt)<=0)
                {
                    wonder=.2f;
                    sees=null;
                    Vector3 from=sight.Middle,ahead=sight.Ahead;
                    float best=30*30;
                    foreach(var wolf in WerewolfAI.All)
                        if(wolf && wolf.isActiveAndEnabled) Ask(wolf.transform,1.6f,40);
                    if(!sees) { best=7*7; Ask(all.eye.transform,0,40); }
                    if(!sees)
                    {
                        best=6*6;
                        for(int i=0;i<all.bodies.Count;i++)
                        {
                            var friend=all.bodies[i];
                            if(friend==this || friend.mine || friend.down || !friend.figure || friend.head==null) continue;
                            Ask(friend.head.at,.1f,35);
                        }
                    }

                    void Ask(Transform what,float high,float wide)
                    {
                        var d=what.position+Vector3.up*high-from;
                        if(d.sqrMagnitude>=best || Vector3.Angle(ahead,d)>wide) return;
                        best=d.sqrMagnitude;
                        sees=what;
                        seesHigh=high;
                    }
                }
                return sees ? sees.position+Vector3.up*seesHigh : (Vector3?)null;
            }

            // A blow throws him away from the wolf that struck. A trap only takes him in the knees.
            void Struck(Vector3 now)
            {
                var away=Vector3.zero;
                float best=5*5;
                foreach(var wolf in WerewolfAI.All)
                {
                    if(!wolf || !wolf.isActiveAndEnabled) continue;
                    var d=now-wolf.transform.position;
                    d.y=0;
                    if(d.sqrMagnitude>=best) continue;
                    best=d.sqrMagnitude;
                    away=d;
                }
                away=away.sqrMagnitude>.01f ? away.normalized : Vector3.zero;
                jolting+=away*400;
                steps?.Shove(away);
            }

            // Hips that lean and roll carry a back that makes up for the rest of it.
            void Balance(float dt)
            {
                if(spine==null || chest==null) return;
                if(jolt!=Vector3.zero || jolting!=Vector3.zero)
                {
                    dt=Mathf.Min(dt,.04f);
                    jolting+=(-11*11*jolt-2*.5f*11*jolting)*dt;
                    jolt=Vector3.ClampMagnitude(jolt+jolting*dt,26);
                    if(jolt.sqrMagnitude<.01f && jolting.sqrMagnitude<1) jolt=jolting=Vector3.zero;
                    float thrown0=jolt.magnitude;
                    var hinge=Vector3.Cross(Vector3.up,jolt);
                    spine.at.rotation=Quaternion.AngleAxis(thrown0*.35f,hinge)*spine.at.rotation;
                    chest.at.rotation=Quaternion.AngleAxis(thrown0*.65f,hinge)*chest.at.rotation;
                    // The head is heavy and stays where it was.
                    if(neck!=null) neck.at.rotation=Quaternion.AngleAxis(-thrown0*.7f,hinge)*neck.at.rotation;
                }
                var lean=steps.Lean;
                float far=lean.magnitude;
                var straight=Quaternion.AngleAxis(-.9f*steps.Roll,Quaternion.Euler(0,facing,0)*Vector3.forward);
                if(far<.05f) { spine.at.rotation=straight*spine.at.rotation; return; }
                var axis=Vector3.Cross(Vector3.up,lean);
                spine.at.rotation=Quaternion.AngleAxis(far*.2f,axis)*straight*spine.at.rotation;
                chest.at.rotation=Quaternion.AngleAxis(far*.25f,axis)*chest.at.rotation;
            }

            // A short movement of its own: a throw, a blow, a grasp.
            bool Acts() => acts>=0 && (animator.IsInTransition(acts) || animator.GetCurrentAnimatorStateInfo(acts).shortNameHash!=OffId);

            // The clips look around by themselves. His friends shall see where he really looks.
            void Face(Vector3 look,float weight)
            {
                if(head==null) return;
                Swing(neck,head.at.rotation*gaze,look,.35f*weight);
                Swing(head,head.at.rotation*gaze,look,.85f*weight);
            }

            // The back is straight, the head on the pillow if there is one, the hands on the belly.
            void Doze()
            {
                float w=Mathf.SmoothStep(0,1,rest*1.6f-.6f);
                Vector3 right=bedded*Vector3.right,front=bedded*Vector3.forward,up=bedded*Vector3.up;
                // While he sits the knees are bent, and they stay so until the legs are on the bunk.
                float fold=Mathf.SmoothStep(0,1,rest*2)*(1-Mathf.SmoothStep(0,1,(rest-.55f)/.45f));
                Bend(thighL,0,-86*fold,right);
                Bend(thighR,0,-80*fold,right);
                Bend(shinL,0,84*fold,right);
                Bend(shinR,0,75*fold,right);
                Bend(spine,0,8*fold-3*w,right);
                Bend(chest,0,8*fold-4*w,right);
                Bend(ribs,0,-4*w,right);
                Face(Quaternion.AngleAxis(Bed<2 ? 16 : 3,right)*front,w);
                if(!hips || !fistL || !fistR) return;
                var belly=hips.position+up*.17f+front*.13f;
                Grab(armL,foreL,palmL,fistL,belly-right*.05f,right,-1,w);
                Grab(armR,foreR,palmR,fistR,belly+right*.05f+up*.07f,right,1,w);
            }

            // The spear points where he looks and jumps when it fires. Short things are lifted into the light.
            void Weapon(Vector3 look,Vector3 right)
            {
                var item=setup ? setup.Shown : null;
                if(item is HuntingWeaponItem)
                {
                    if(!fistR) return;
                    // Where the left fist closes on the shaft is up to the clip. It goes with the shaft from there.
                    float grip=both>0 && fistL ? Mathf.Clamp(Vector3.Dot(fistL.position-fistR.position,fistR.forward),.15f,.7f) : 0;
                    Swing(armR,fistR.forward,Quaternion.AngleAxis(-14*kick,right)*look,holding);
                    if(armR!=null) armR.at.rotation=Quaternion.AngleAxis(-7*kick,right)*armR.at.rotation;
                    if(grip>0) Grab(armL,foreL,palmL,fistL,fistR.position+fistR.forward*grip,fistR.forward,-1,both);
                    return;
                }
                if(item && setup.Pose.raise>0 && foreR!=null)
                    foreR.at.rotation=Quaternion.AngleAxis(-setup.Pose.raise*holding,right)*foreR.at.rotation;
            }

            // On the ladder a hand and the boot of the other side hold their rungs until these two go on together, two rungs at a time.
            // The clip only knows about how he hangs there.
            void Rung()
            {
                var ladder=all.state.Scenery.LadderFoot;
                if(!ladder || !fistL || !fistR || footL==null || footR==null || footL.at.childCount==0 || footR.at.childCount==0) return;
                const float Gap=.31f,First=.32f; // from rung to rung, and the lowest, as in CampaignScenery.LadderMesh
                Vector3 up=ladder.up,right=ladder.right,ahead=ladder.forward,level=Vector3.ProjectOnPlane(ahead,Vector3.up).normalized;
                Vector3 On(float x,float y,float z) => ladder.position+right*x+up*y+ahead*z;
                float high=Vector3.Dot(strayAt-ladder.position,up),w=Mathf.SmoothStep(0,1,grips*2-1);
                if(w<=0) return;
                float reach=First+.025f+Gap*Mathf.Round((tall-.365f)/Gap);
                float last=First+Gap*Mathf.Floor((ladder.GetComponent<MeshFilter>().sharedMesh.bounds.max.y-.1f-First)/Gap);
                for(int i=0;i<2;i++)
                {
                    int side=i==0 ? -1 : 1;
                    // Half of the time they are on their way.
                    float through=Mathf.Repeat((high+.025f)/(2*Gap)+i*.5f,1),goes=Mathf.Clamp01((through-.5f)/.5f);
                    float from=high+2*Gap*(goes*goes*(3-2*goes)-through),loose=Mathf.Sin(goes*Mathf.PI);

                    Joint thigh=i==0 ? thighL : thighR,shin=i==0 ? shinL : shinR,foot=i==0 ? footL : footR;
                    if(thigh!=null && shin!=null)
                    {
                        // The ball of the foot stands on the rung, the heel a little lower. On his way he goes round the rung between.
                        var toes=foot.at.GetChild(0);
                        var sole01=toes.position-foot.at.position;
                        var way=Quaternion.AngleAxis(12+22*loose,right)*level;
                        var turn=Quaternion.Slerp(foot.at.rotation,Quaternion.FromToRotation(sole01,way)*foot.at.rotation,w);
                        var ball=On(side*.12f,Mathf.Max(.02f,from+First+.05f),-.035f-.13f*loose)+Vector3.up*.056f;
                        Reach(thigh.at,shin.at,foot.at,Vector3.Lerp(foot.at.position,ball-way*sole01.magnitude,w),(level*.7f+right*(side*.5f))*(150*w));
                        foot.at.rotation=turn;
                    }
                    // The other hand. At the top there is nothing left to hold, he is through the hatch.
                    float to=Mathf.Min(last,from+reach);
                    float holds=w*Mathf.Clamp01((to-high-.75f)/.25f);
                    if(holds<=0) continue;
                    Joint arm=i==0 ? armR : armL,fore=i==0 ? foreR : foreL,palm=i==0 ? palmR : palmL;
                    if(arm==null || fore==null || palm==null) continue;
                    var fist=i==0 ? fistR : fistL;
                    // Thumb inward, the back of the hand up.
                    var closed=Quaternion.LookRotation(right*side,-(ahead*.75f+up*.65f))*Quaternion.Inverse(fist.rotation)*palm.at.rotation;
                    var inside=Quaternion.Inverse(palm.at.rotation)*(fist.position-palm.at.position);
                    var wrist=On(-side*.15f,to,-.02f-.08f*loose)-closed*inside;
                    closed=Quaternion.Slerp(palm.at.rotation,closed,holds);
                    Reach(arm.at,fore.at,palm.at,Vector3.Lerp(palm.at.position,wrist,holds),(right*(-side*.5f)-up)*(150*holds));
                    // The forearm takes half of the turn, or the wrist would look wrung.
                    var axis=(palm.at.position-fore.at.position).normalized;
                    var twist=closed*Quaternion.Inverse(palm.at.rotation);
                    float half=Mathf.Atan2(Vector3.Dot(new Vector3(twist.x,twist.y,twist.z),axis),twist.w)*Mathf.Rad2Deg;
                    fore.at.rotation=Quaternion.AngleAxis(Mathf.DeltaAngle(0,2*half)*.5f,axis)*fore.at.rotation;
                    palm.at.rotation=closed;
                }
            }

            // The boots stay at the height of the root, which goes over the rail, while he himself is lower.
            void Tuck()
            {
                var forward=Quaternion.Euler(0,facing,0)*Vector3.forward;
                Lift(thighL,shinL,footL,.24f,forward);
                Lift(thighR,shinR,footR,.12f,forward);
            }

            // Both fists on the rail, but the torch and the thing stay up. In a movement of his own only the fist that carries him is
            // helped, wherever along the rail it lies. The other one makes room for the legs.
            void Lean()
            {
                var right=Vector3.Cross(Vector3.up,over);
                bool carriesL=!leaps || leap==VaultId,carriesR=!leaps || leap!=VaultId;
                Vector3 On(Transform fist,float side) =>
                    leaps ? crest+right*Vector3.Dot(fist.position-crest,right)+Vector3.down*.03f : crest+right*side+Vector3.up*.03f;
                if(fistL && carriesL) Grab(armL,foreL,palmL,fistL,On(fistL,-.21f),right,-1,brace*(1-lit));
                if(fistR && carriesR) Grab(armR,foreR,palmR,fistR,On(fistR,.21f),right,1,brace*(1-holding));
            }

            void Lift(Joint thigh,Joint shin,Joint foot,float ahead,Vector3 forward)
            {
                if(thigh==null || shin==null || foot==null) return;
                var turn=foot.at.rotation;
                var to=thigh.at.position+forward*ahead;
                to.y=figure.position.y+low*tuck+sole;
                // A long way for the foot. Without a firm hand the knee would stay behind him.
                Reach(thigh.at,shin.at,foot.at,Vector3.Lerp(foot.at.position,to,tuck),(forward+Vector3.up)*(150*tuck));
                foot.at.rotation=turn;
            }

            // Both fists close on the shafts of the cart wherever it stands behind him.
            void Shafts()
            {
                var cart=all.state.Scenery ? all.state.Scenery.Cart : null;
                if(!cart || !fistL || !fistR) return;
                float w=Mathf.SmoothStep(0,1,pull);
                // The cart is pushed backwards by its own measure: its front looks away from him, its right shaft is on his left.
                float x=Vector3.Dot(cart.right,player.right)<0 ? .327f : -.327f;
                Grab(armL,foreL,palmL,fistL,cart.TransformPoint(x,.385f,-1.26f),cart.forward,-1,w);
                Grab(armR,foreR,palmR,fistR,cart.TransformPoint(-x,.385f,-1.26f),cart.forward,1,w);
            }

            // Brings a fist to a shaft and closes it around it.
            void Grab(Joint arm,Joint fore,Joint palm,Transform fist,Vector3 shaft,Vector3 along,int side,float weight)
            {
                if(arm==null || fore==null || palm==null) return;
                if(Vector3.Dot(along,fist.forward)<0) along=-along;
                var turn=Quaternion.FromToRotation(fist.forward,along)*palm.at.rotation;
                var inside=Quaternion.Inverse(palm.at.rotation)*(fist.position-palm.at.position);
                var wrist=Vector3.Lerp(palm.at.position,shaft-turn*inside,weight);
                turn=Quaternion.Slerp(palm.at.rotation,turn,weight);
                Reach(arm.at,fore.at,palm.at,wrist,Quaternion.Euler(0,facing,0)*new Vector3(side*.5f,0,-1));
                palm.at.rotation=turn;
            }

            void Speak(float dt)
            {
                if(jaw==null) return;
                bool speaks=!down && setup && setup.netId!=0 && CampaignVoice.Talking(setup.netId);
                float open=speaks ? 2+9*Mathf.PerlinNoise(Time.time*9,facing) : 0;
                talk=Mathf.Lerp(talk,open,1-Mathf.Exp(-22*dt));
                if(talk>.05f) jaw.at.localRotation*=Quaternion.AngleAxis(talk,mouth);
            }

            // What hangs by its handle hangs down, however the fist is turned.
            void Thing(float dt)
            {
                var thing=setup ? setup.Model : null;
                if(!thing || !fistR) { shown=null; return; }
                bool visible=!pulls && climb<0 && !rests && toil<.5f;
                if(thing.gameObject.activeSelf!=visible) thing.gameObject.SetActive(visible);
                if(!visible) return;
                var pose=setup.Pose;
                if(pose.grip==Grip.Arms)
                {
                    shown=setup.Shown;
                    thing.rotation=loadTurn*pose.turn;
                    thing.position=loadAt-thing.rotation*pose.box.center;
                    return;
                }
                if(pose.grip==Grip.Handle)
                {
                    var ahead=Vector3.ProjectOnPlane(fistR.forward,Vector3.up);
                    var rest=Quaternion.LookRotation(ahead.sqrMagnitude>.02f ? ahead : Quaternion.Euler(0,facing,0)*Vector3.forward);
                    hang=shown==setup.Shown ? Quaternion.Slerp(hang,rest,1-Mathf.Exp(-9*dt)) : rest;
                    thing.rotation=hang*pose.turn;
                }
                else thing.localRotation=pose.turn;
                shown=setup.Shown;
                thing.position=fistR.position-thing.rotation*(pose.at*pose.scale);
            }

            // --- torch -------------------------------------------------------------------------------

            Color glow;

            // The light itself belongs to PlayerFlashlight. It only needs to know where the glass is.
            void Lamp(float dt)
            {
                if(mine) return;
                bool on=torch.IsOn && !down;
                var aim=torch.LightDirection;
                bool seen=figure && Seen();
                if(lamp)
                {
                    if(lamp.gameObject.activeSelf!=on) lamp.gameObject.SetActive(on);
                    if(on && glow!=torch.Colour) Torch.Glow(lamp,glow=torch.Colour);
                    // Out of sight the arm stands still, so the light starts at the shoulder as before.
                    var grip=seen && !down ? lamp : null;
                    if(torch.Grip!=grip) torch.Grip=grip;
                    if(grip)
                    {
                        if(!pulls && climb<0 && !rests && !loads && toil<=.3f) Torch.Put(lamp,fistL.position,fistL.forward,-fistL.up);
                        else
                        {
                            // Both hands are busy: the torch hangs on the strap of the backpack.
                            var strap=ribs!=null ? ribs.at.position : player.position+Vector3.up*1.35f;
                            lamp.SetPositionAndRotation(strap+figure.rotation*new Vector3(-.13f,.06f,.2f),Quaternion.LookRotation(aim));
                        }
                    }
                }
                var eye=all.eye;
                if(!glass && on)
                {
                    var card=CampaignFx.Spot(figure ? figure : player,torch.LightOrigin,new Color(.87f,.95f,1,.62f),.4f);
                    glass=card.GetComponent<MeshRenderer>();
                }
                if(!glass) return;
                bool lights=on && eye;
                if(lights)
                {
                    var at=lamp && seen ? lamp.position : torch.LightOrigin;
                    var to=eye.transform.position-at;
                    float d=Mathf.Max(.01f,to.magnitude);
                    // Nearly nothing from the side, blinding from the front.
                    float front=Mathf.Clamp01(Vector3.Dot(aim,to)/d);
                    front*=front;
                    front*=front;
                    lights=d>.7f && Vector3.Dot(aim,to)>-.2f*d;
                    glass.transform.SetPositionAndRotation(at+to*(.03f/d),eye.transform.rotation);
                    glass.transform.localScale=Vector3.one*((.09f+.4f*front)*Mathf.Clamp(d/28,1,4));
                }
                if(glass.enabled!=lights) glass.enabled=lights;
            }

            // --- old figure --------------------------------------------------------------------------

            // It cannot bend a knee. It ducks and it falls over.
            void Stiff(float dt)
            {
                if(!old) return;
                if(mine)
                {
                    bool seen=down && all.Outside(player);
                    if(visual.gameObject.activeSelf!=seen) visual.gameObject.SetActive(seen);
                    if(!seen) { tip=down ? 1 : 0; return; }
                }
                duck=Mathf.MoveTowards(duck,motor.IsCrouching && !down ? 1 : 0,dt*5);
                tip=fresh && down ? 1 : Mathf.MoveTowards(tip,down ? 1 : 0,dt*(down ? 1.5f : 4));
                var fall=Quaternion.Euler(-86*tip*tip,0,0);
                old.localScale=Vector3.Scale(oldSize,new Vector3(1,1-.26f*duck,1));
                old.localRotation=fall*oldTurn;
                old.localPosition=fall*oldAt+Vector3.up*(.15f*tip-(down ? drop+sink*.5f : 0));
            }
        }
    }

    // The fingers of a body. The clips close them, a flat palm needs them open.
    internal sealed class Fingers
    {
        static readonly string[] names={"Index","Middle","Ring","Little"},parts={"Proximal","Intermediate","Distal"};
        static readonly float[] fold={78,88,52};
        readonly Transform[] left=new Transform[12],right=new Transform[12];
        readonly Quaternion[] openL=new Quaternion[12],openR=new Quaternion[12];
        readonly Vector3 hingeL=Vector3.left,hingeR=Vector3.left;

        // Asked before the first clip has moved him: then they are open as they were modelled.
        internal Fingers(Dictionary<string,Transform> bones)
        {
            hingeL=Learn(bones,"Left","Hand_L",left,openL);
            hingeR=Learn(bones,"Right","Hand_R",right,openR);
        }

        static Vector3 Learn(Dictionary<string,Transform> bones,string side,string fist,Transform[] at,Quaternion[] open)
        {
            for(int i=0;i<12;i++)
            {
                at[i]=CampaignBodies.Bone(bones,side+names[i/3]+parts[i%3]);
                if(at[i]) open[i]=at[i].localRotation;
            }
            Transform knuckle=at[3],tip=at[5],middle=CampaignBodies.Bone(bones,fist);
            var best=Vector3.left;
            if(!knuckle || !tip || !middle) return best;
            // Which way a finger closes depends on the exporter. The right way brings its tip into the fist.
            float least=float.MaxValue;
            for(int k=0;k<6;k++)
            {
                var way=k switch { 0 => Vector3.left, 1 => Vector3.right, 2 => Vector3.back, 3 => Vector3.forward, 4 => Vector3.up, _ => Vector3.down };
                knuckle.localRotation=open[3]*Quaternion.AngleAxis(50,way);
                float far=(tip.position-middle.position).sqrMagnitude;
                if(far<least) { least=far; best=way; }
            }
            knuckle.localRotation=open[3];
            return best;
        }

        // The clip writes them anew every frame, so nothing has to be remembered.
        internal void Close(bool isLeft,float curl,float weight)
        {
            var at=isLeft ? left : right;
            var open=isLeft ? openL : openR;
            var hinge=isLeft ? hingeL : hingeR;
            for(int i=0;i<12;i++)
                if(at[i]) at[i].localRotation=Quaternion.Slerp(at[i].localRotation,open[i]*Quaternion.AngleAxis(fold[i%3]*curl,hinge),weight);
        }
    }

    // --- hands ------------------------------------------------------------------------------------------

    internal enum Grip { Shaft, Handle, Palm, Arms }

    // How a thing lies in a hand. A fist: +Z forward along the thing, +Y its top, the origin in the middle of the closed fingers.
    // Loot has its pivot in the middle, so every kind needs the point where it is held.
    internal struct HeldPose
    {
        internal Grip grip;
        internal Vector3 at;       // held here, metres of the mesh
        internal Quaternion turn;  // thing to fist, for a body
        internal float scale;      // size on a body
        internal float raise;      // degrees the forearm lifts it

        // The same thing in front of the own eye. Metres and directions of the eye.
        internal Vector3 fist;     // where the right fist is
        internal Vector3 axis;     // where its thumb side points
        internal Quaternion seen;  // thing to eye
        internal float near;       // size there
        internal float curl;       // fingers, 0 open, 1 closed
        internal float thumb;      // the same for the thumb over a handle: it lies along the bar, for under it is the lid
        internal Vector3 point;    // held here in front of the eye, metres of the mesh
        internal Vector3 behind;   // where the forearm goes on, for what points away from him. Nothing: the elbow hangs
        internal float reach;      // the second hand holds this much further along
        internal float round;      // radius of what the fingers close around
        internal Bounds box;       // of the mesh, for what lies on the palm
        internal float weight;     // 0 like nothing, 1 it pulls the arm down
        internal string kind;      // which heavy thing, for the places of the palms
        internal Vector3 hold;     // what is no box: half its width where the palms lie, how high above its middle, how far ahead. Nothing: a box

        // --- a heavy thing in both arms. Its own space: the middle of it, x to his right, z away from him ---
        internal Vector3 Half
        {
            get
            {
                var e=box.extents*scale;
                return Mathf.Abs((turn*Vector3.right).x)>.5f ? e : new Vector3(e.z,e.y,e.x);
            }
        }

        // Where the thing itself was when he took it. False: far away, out of a cart or out of nothing.
        internal bool Lay(LootItem item,Vector3 feet,out Vector3 middle,out Quaternion way)
        {
            middle=feet;
            way=Quaternion.identity;
            if(!item) return false;
            item.Lifted(out var at,out var facing);
            way=facing*Quaternion.Inverse(turn);
            middle=at+facing*box.center;
            var far=middle-feet;
            return far.x*far.x+far.z*far.z<2.6f*2.6f && far.y>-1 && far.y<2;
        }

        // From the middle between the shoulders. Low things lie as high as the elbows, tall ones hang lower: he has to see over them.
        internal Vector3 Rests(float size,float waist)
        {
            var h=Half;
            float low=-.44f*size,top=.02f*size;
            return new Vector3(0,Mathf.Min(low+h.y,top-h.y),waist*size+h.z);
        }

        // Where both hands hold it. Low things from below, near their edges, tall ones by the sides as far down as the arms go.
        // close: before the own eye, where they should be seen.
        // ground: it still stands there, nobody gets below it. Then he has it by its sides.
        internal void Palms(bool close,float ground,out CampaignLabor.Palm left,out CampaignLabor.Palm right)
        {
            var h=Half*(close ? near/scale : 1);
            var held=hold*(close ? near : scale);
            // Of what he holds low he would see no hand at all. Before his own eye they lie higher, where it is slimmer.
            if(close && hold.x>0 && hold.y<0) held=new Vector3(hold.x*.86f,.12f,hold.z)*near;
            // So far below its middle an arm still gets.
            float deep=close ? .11f-h.y : .54f+Mathf.Min(-.44f+h.y,.02f-h.y);
            bool below=h.y<=deep+.05f;
            float ahead=Mathf.Min(h.z*2-.05f,close ? .13f : below ? .27f : .22f)-h.z;
            if(CampaignGrips.Known(kind))
            {
                // Laid on its true surface. By its sides he has it on the ground as well.
                left=CampaignGrips.Palm(kind,-1,close,close ? near : scale);
                right=CampaignGrips.Palm(kind,1,close,close ? near : scale);
                if(close || ground<=0) return;
                left=Mixed(left,CampaignGrips.Palm(kind,-1,true,scale));
                right=Mixed(right,CampaignGrips.Palm(kind,1,true,scale));
                return;
            }
            left=One(-1);
            right=One(1);
            if(ground<=0) return;
            below=false;
            deep=-.3f*h.y;
            ahead=Mathf.Min(h.z*2-.05f,.22f)-h.z;
            left=Mixed(left,One(-1));
            right=Mixed(right,One(1));

            CampaignLabor.Palm Mixed(CampaignLabor.Palm a,CampaignLabor.Palm b)
            {
                a.at=Vector3.Lerp(a.at,b.at,ground);
                // Round the edge, not through it.
                a.at.x+=Mathf.Sign(a.at.x)*.05f*Mathf.Sin(ground*Mathf.PI);
                var turn=Quaternion.Slerp(a.Fist,b.Fist,ground);
                a.thumb=turn*Vector3.forward;
                a.fingers=turn*Vector3.down;
                return a;
            }

            CampaignLabor.Palm One(int side)
            {
                if(held.x>0)
                {
                    return CampaignLabor.Palm.Flat(new Vector3(side*held.x,held.y,held.z),new Vector3(-side,.12f,0),
                        new Vector3(0,-.28f,.95f),side,.1f);
                }
                if(below)
                {
                    float x=Mathf.Clamp(h.x-.05f,.07f,.24f);
                    // The hand comes from the outside and carries the edge, the fingers go on under it.
                    return CampaignLabor.Palm.Flat(new Vector3(side*x,-h.y,Mathf.Max(ahead,-h.z*.5f)),new Vector3(-side*.18f,1,0),
                        new Vector3(-side*.5f,.05f,.85f),side,.1f);
                }
                return CampaignLabor.Palm.Flat(new Vector3(side*h.x,-deep,ahead),new Vector3(-side,.12f,0),
                    new Vector3(0,-.28f,.95f),side,.1f);
            }
        }

        // Only what can be seen is copied. The loot keeps its network life where it is.
        internal static Transform Copy(LootItem item,Transform parent,List<MeshRenderer> sources,out HeldPose pose)
        {
            var root=item.transform;
            var visual=root.Find("Visual");
            var thing=new GameObject("Held geometry").transform;
            thing.SetParent(parent,false);
            HashSet<Renderer> coarse=null;
            var group=item.GetComponentInChildren<LODGroup>();
            if(group)
            {
                coarse=new HashSet<Renderer>();
                var levels=group.GetLODs();
                for(int i=1;i<levels.Length;i++) coarse.UnionWith(levels[i].renderers);
                if(levels.Length>0) coarse.ExceptWith(levels[0].renderers);
            }
            var box=new Bounds();
            bool first=true;
            Transform axe=null;
            foreach(var source in (visual ? visual : root).GetComponentsInChildren<MeshRenderer>())
            {
                if(!source.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                sources?.Add(source);
                if(coarse!=null && coarse.Contains(source)) continue;
                var part=new GameObject(source.name).transform;
                part.SetParent(thing,false);
                part.localPosition=root.InverseTransformPoint(source.transform.position);
                part.localRotation=Quaternion.Inverse(root.rotation)*source.transform.rotation;
                Vector3 own=source.transform.lossyScale,whole=root.lossyScale;
                part.localScale=new Vector3(own.x/whole.x,own.y/whole.y,own.z/whole.z);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                var copy=part.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials=source.sharedMaterials;
                copy.shadowCastingMode=ShadowCastingMode.Off;
                if(CampaignState.Is(item,CampaignState.Relics)) CampaignScenery.Shines(copy);
                if(!axe) axe=part;
                var mesh=filter.sharedMesh.bounds;
                for(int i=0;i<8;i++)
                {
                    var corner=new Vector3((i&1)==0 ? -1 : 1,(i&2)==0 ? -1 : 1,(i&4)==0 ? -1 : 1);
                    var point=mesh.center+Vector3.Scale(mesh.extents,corner);
                    point=part.localPosition+part.localRotation*Vector3.Scale(part.localScale,point);
                    if(first) box=new Bounds(point,Vector3.zero);
                    else box.Encapsulate(point);
                    first=false;
                }
            }
            pose=Of(item,box);
            pose.box=box;
            if(pose.point==Vector3.zero) pose.point=pose.at;
            if(axe && item is AxeItem)
            {
                // The table knows the axe as it was modelled. The prefab may have laid it down.
                pose.at=axe.localPosition+axe.localRotation*Vector3.Scale(axe.localScale,pose.at);
                pose.turn*=Quaternion.Inverse(axe.localRotation);
                pose.seen*=Quaternion.Inverse(axe.localRotation);
                pose.point=pose.at;
            }
            thing.localScale=Vector3.one*pose.scale;
            thing.localRotation=pose.turn;
            thing.localPosition=pose.turn*(pose.at*-pose.scale);
            if(pose.grip!=Grip.Arms) return thing;
            // At its true size, whatever it hangs on.
            thing.SetParent(parent,true);
            float real=root.lossyScale.x*pose.scale,here=parent.lossyScale.x;
            thing.localScale=Vector3.one*(real/Mathf.Max(.0001f,here));
            foreach(var r in thing.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode=sources==null ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return thing;
        }

        internal static readonly Vector3 Edge=new(-.35f,-.3f,1); // where the blade of the axe looks in front of the eye

        // Axis of the shaft and the direction of its front, seen from the eye.
        static Quaternion Along(Vector3 axis,Vector3 front) => Quaternion.LookRotation(Vector3.ProjectOnPlane(front,axis),axis);

        const float Skin=.019f; // from the middle of the fist down to the skin of the palm
        static readonly Vector3 Across=new Vector3(-.84f,-.03f,-.54f),Open=new Vector3(.84f,.05f,.54f);

        internal static bool Bulky(LootItem item) => item && CampaignRules.Heavy(CampaignState.Clean(item));

        internal static HeldPose Of(LootItem item,Bounds box)
        {
            // Carried by a handle in front of the body, the elbow out: knuckles and thumb are on top, the handle runs across the view.
            HeldPose Hung(Vector3 at,float turn,float scale,float near,float yaw,float weight) => new HeldPose {
                grip=Grip.Handle,at=at,turn=Quaternion.Euler(0,turn,0),scale=scale,near=near,curl=.86f,thumb=.1f,
                fist=new Vector3(.205f,-.165f,.44f),axis=Across,seen=Quaternion.Euler(0,yaw,0),round=.011f,weight=weight };
            // Lying on the open palm. In front of the eye: mesh to palm, whose +Y is up out of it and whose +Z are the fingers.
            HeldPose Laid(Vector3 at,Quaternion turn,float scale,float near,float yaw) => new HeldPose {
                grip=Grip.Palm,at=at,turn=turn,scale=scale,near=near,curl=.34f,
                fist=new Vector3(.18f,-.215f,.44f),axis=Open,seen=Quaternion.Euler(0,yaw,0),
                point=new Vector3(box.center.x,box.min.y+Skin/near,box.center.z-.02f/near) };
            HeldPose Shaft(Vector3 at,Quaternion turn,float scale,Vector3 fist,Vector3 axis,Quaternion seen,float raise) => new HeldPose {
                grip=Grip.Shaft,at=at,turn=turn,scale=scale,near=scale,curl=.88f,fist=fist,axis=axis.normalized,seen=seen,raise=raise };

            if(Bulky(item))
            {
                // Its long side across his chest, its front to him: so he sees what he carries.
                var load=new HeldPose { grip=Grip.Arms,turn=Quaternion.Euler(0,box.size.z>box.size.x*1.15f ? 90 : 0,0),scale=1,weight=1,curl=.1f };
                load.box=box;
                load.kind=CampaignState.Clean(item);
                // The head stands on a narrow neck, the drill on a thin post: he takes the one below its shoulders, the other by its long head.
                load.hold=CampaignState.Clean(item) switch
                {
                    "Loot_Bust" => new Vector3(.145f,-.13f,.02f),
                    "Loot_DrillPress" => new Vector3(.285f,.24f,0),
                    _ => default
                };
                // Before the own eye a little smaller, or he would see nothing else.
                load.near=Mathf.Clamp(.29f/Mathf.Max(.01f,load.Half.x),.72f,1);
                return load;
            }
            if(item is HuntingWeaponItem)
            {
                // One hand at the hip, below the picture, the other one far in front: so a spear has weight and reach.
                var way=new Vector3(-.14f,.189f,.972f);
                var spear=Shaft(new Vector3(0,0,-.115f),Quaternion.identity,1.2f,new Vector3(.24f,-.34f,.2f),way,Quaternion.LookRotation(way),0);
                spear.point=new Vector3(0,0,-.34f);
                spear.behind=new Vector3(-.05f,.25f,1).normalized;
                spear.reach=.42f;
                spear.round=.0165f;
                spear.weight=.6f;
                return spear;
            }
            if(item is FlareItem)
            {
                var way=new Vector3(-.16f,.86f,.48f).normalized;
                var flare=Shaft(new Vector3(0,-.165f,0),Quaternion.Euler(90,0,0),.56f,
                    new Vector3(.2f,-.225f,.42f),way,Along(way,Vector3.forward),42);
                flare.round=.0155f;
                return flare;
            }
            if(item is AxeItem)
            {
                // Mesh: the haft stands on +Y, the blade looks along +X.
                var way=new Vector3(.1f,.84f,.54f).normalized;
                var blade=Vector3.ProjectOnPlane(Edge,way).normalized;
                var axe=Shaft(new Vector3(-.045f,.2f,0),Quaternion.LookRotation(Vector3.left,Vector3.forward),1,
                    new Vector3(.235f,-.25f,.42f),way,Quaternion.LookRotation(Vector3.Cross(blade,way),way),36);
                axe.round=.0165f;
                axe.weight=.5f;
                return axe;
            }
            // Its bar sits close over the lid: it lies in the crook of the fingers, not in the palm, or they would go through the lid.
            if(item is MedkitItem) return Hung(new Vector3(0,.122f,0),90,1.1f,.8f,146,.45f);
            // Its handle sits on the edge of the lid, so the box swings away from the leg.
            if(item is DefibrillatorItem) return Hung(new Vector3(0,.095f,.075f),-90,.85f,.62f,144,.7f);
            // The bars over the lid sit beside the middle, away from the cap.
            if(item is CanisterItem) return Hung(new Vector3(box.center.x+.05f,box.max.y-.012f,box.center.z),90,.85f,.72f,138,1);
            if(CampaignState.Is(item,"Loot_MilitaryCase")) return Hung(new Vector3(0,.108f,-.008f),90,.72f,.56f,142,1);
            if(CampaignState.Is(item,"Loot_OldTools")) return Hung(new Vector3(0,.085f,0),90,.8f,.6f,144,.8f);
            if(CampaignState.Is(item,"Loot_ScrapMetal")) return Hung(new Vector3(0,.11f,0),90,.85f,.66f,140,.9f);
            // They have a bow on top to carry them by.
            if(CampaignState.Is(item,"Loot_Lamp") || CampaignState.Is(item,"Loot_Kettle"))
            {
                var hung=Hung(new Vector3(box.center.x,box.max.y-.01f,box.center.z),90,.85f,.66f,142,.5f);
                hung.fist.y=-.105f; // They hang low. What he carries is worth a look.
                return hung;
            }
            if(CampaignState.Is(item,"Loot_Boots"))
            {
                // The shafts lean together: fingers in the one, thumb in the other.
                var pair=Hung(new Vector3(0,.111f,.044f),0,.85f,.62f,52,.5f);
                pair.fist.y=-.12f;
                return pair;
            }
            if(CampaignState.Is(item,"Loot_Watch"))
            {
                // Flat as it is, the palm would swallow it.
                var watch=Laid(new Vector3(0,box.min.y+.012f,0),Quaternion.identity,1.15f,1.15f,24);
                watch.point=new Vector3(box.center.x,box.min.y+(Skin-.014f)/1.15f,box.center.z-.03f);
                return watch;
            }
            // Folded together: the shut jaws are an arch, and he carries it by the top of that.
            if(CampaignState.Is(item,"Trap")) return Hung(new Vector3(box.center.x,box.max.y-.01f,box.center.z),90,.9f,.62f,144,.8f);
            if(CampaignState.Is(item,"Loot_CopperCoil"))
            {
                // A ring of cable hangs over the fingers by its rim.
                var coil=Hung(new Vector3(.125f,0,0),0,.85f,.66f,0,.8f);
                coil.turn=Quaternion.Euler(0,0,90);
                coil.seen=Quaternion.Euler(0,-60,0)*Quaternion.LookRotation(new Vector3(-.88f,0,.47f),new Vector3(-.47f,0,-.88f));
                return coil;
            }
            if(CampaignState.Is(item,"Loot_GoldBar"))
            {
                var gold=Laid(new Vector3(0,box.min.y+.022f,0),Quaternion.Euler(0,90,0),.65f,.62f,8);
                gold.weight=.8f;
                return gold;
            }
            if(CampaignState.Is(item,CampaignState.Relics))
            {
                // A disc that lies on its back, the top of the head ahead. The palm is under its lower half, so the face looks at him.
                var disc=Laid(new Vector3(0,box.min.y+.02f,0),Quaternion.Euler(0,90,0),.8f,.62f,12);
                disc.point=new Vector3(0,box.min.y+Skin/.62f,-.045f);
                disc.weight=.35f;
                return disc;
            }
            if(CampaignState.Is(item,"Loot_Brandy"))
            {
                // By the neck, high enough to see what is in it. The label looks at him.
                var way=new Vector3(.24f,.93f,-.28f).normalized;
                var bottle=Shaft(new Vector3(0,box.max.y-.05f,0),Quaternion.Euler(90,0,0),.95f,new Vector3(.215f,-.085f,.45f),way,Along(way,new Vector3(.3f,0,1)),30);
                bottle.round=.0155f;
                return bottle;
            }
            if(CampaignState.Is(item,"Loot_Candlestick"))
            {
                var way=new Vector3(-.12f,.93f,.35f).normalized;
                var stick=Shaft(new Vector3(0,box.min.y+.078f,0),Quaternion.Euler(90,0,0),1,new Vector3(.2f,-.2f,.42f),way,Along(way,new Vector3(-.4f,0,1)),36);
                stick.round=.019f;
                stick.weight=.3f;
                return stick;
            }
            if(CampaignState.Is(item,"Loot_Violin"))
            {
                // It lies on its back, the scroll ahead. Carried by the neck it hangs down from the fist, the strings to the eye.
                var way=new Vector3(.3f,.84f,-.45f).normalized;
                var violin=Shaft(new Vector3(0,-.01f,.14f),Quaternion.identity,.9f,new Vector3(.2f,-.085f,.46f),way,
                    Quaternion.LookRotation(way,Vector3.ProjectOnPlane(new Vector3(-.35f,.1f,-1),way)),24);
                violin.near=.62f;
                violin.round=.011f;
                return violin;
            }
            if(CampaignState.Is(item,"Loot_Antlers"))
            {
                // By the right beam, the tips up. The skull and the other one are to the left of the fist.
                Vector3 beam=new Vector3(.48f,.03f,.876f).normalized,way=new Vector3(.26f,.93f,.26f).normalized;
                var up=Quaternion.Euler(-90,0,0);
                var antlers=Shaft(new Vector3(.121f,-.11f,-.026f),Quaternion.FromToRotation(beam,Vector3.forward),.8f,new Vector3(.225f,-.2f,.45f),way,
                    Quaternion.FromToRotation(up*beam,way)*up,34);
                antlers.near=.56f;
                antlers.round=.0105f;
                antlers.weight=.4f;
                return antlers;
            }
            // By its strap, the dial to the eye. The aerial is higher than the strap, so the box says nothing about it.
            if(CampaignState.Is(item,"Loot_Radio")) return Hung(new Vector3(-.014f,.035f,.0115f),-90,.9f,.74f,-36,.4f);
            if(CampaignState.Is(item,"BerryCluster"))
            {
                // Held by the bare end of the twig.
                var way=new Vector3(-.3f,.72f,.62f).normalized;
                return Shaft(new Vector3(-.115f,.012f,0),Quaternion.Euler(0,-90,0),.9f,new Vector3(.19f,-.21f,.42f),way,
                    Quaternion.LookRotation(Vector3.Cross(way,Vector3.ProjectOnPlane(new Vector3(-.4f,.3f,-1),way)),
                        Vector3.ProjectOnPlane(new Vector3(-.4f,.3f,-1),way)),30);
            }
            if(item && item.name.IndexOf("Mushroom",StringComparison.Ordinal)>=0)
                return Laid(new Vector3(0,box.min.y+.03f,0),Quaternion.identity,.55f,.46f,24);
            float size=Mathf.Max(.01f,box.size.x,box.size.y,box.size.z);
            // A watch does not grow because it is a small thing.
            return Laid(new Vector3(box.center.x,box.min.y+.02f*size/.16f,box.center.z),Quaternion.identity,Mathf.Min(1.2f,.24f/size),Mathf.Min(1.15f,.16f/size),24);
        }
    }

    // The torch itself, without its light: an old army lamp whose head looks out of the top of an upright tube. That is how a fist
    // can hold it with the elbow below, and how it hangs on a strap. The middle of the glass is the origin and looks along +Z.
    internal static class Torch
    {
        internal static readonly Vector3 Hold=new(0,-.095f,-.034f);     // here the fist is closed around the tube
        internal const float Radius=.0175f;
        const string Name="DH_TORCH_ANGLE";
        static Mesh turned;

        // The mirror shines as the light does: warm white, or red behind the filter. Whoever is lit into the face sees it.
        internal static void Glow(Transform lamp,Color light)
        {
            var glass=lamp ? lamp.Find("Glass") : null;
            if(!glass) return;
            bright??=new MaterialPropertyBlock();
            bright.SetColor("_EmissionColor",(light.g>light.r*.6f ? Color.white : light)*3.4f);
            foreach(var r in glass.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(bright);
        }
        static MaterialPropertyBlock bright;

        // The tube goes through the fist, as upright as the light lets it.
        internal static void Put(Transform lamp,Vector3 fist,Vector3 up,Vector3 beam)
        {
            var way=Quaternion.LookRotation(beam,up);
            lamp.SetPositionAndRotation(fist-way*Hold,way);
        }

        internal static Transform Build(Transform parent)
        {
            Transform torch;
            if(CampaignKit.Has(Name))
            {
                torch=CampaignKit.Place(Name,parent,parent.position,parent.rotation);
                foreach(var c in torch.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            }
            else
            {
                torch=new GameObject("Torch").transform;
                torch.SetParent(parent,false);
                // Without a material there is only the place where the light comes from, not a pink stick.
                if(!CampaignKit.Active.metal) return torch;
                if(!turned) turned=Lathe();
                torch.gameObject.AddComponent<MeshFilter>().sharedMesh=turned;
                torch.gameObject.AddComponent<MeshRenderer>().sharedMaterial=CampaignKit.Active.metal;
            }
            foreach(var r in torch.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode=ShadowCastingMode.Off;
            return torch;
        }

        // Turned on a lathe, for a project without the model: a ribbed tube and a round head with a rim around the sunken glass.
        static Mesh Lathe()
        {
            var tube=new List<Vector2> {new(0,-.168f),new(.013f,-.168f),new(.0165f,-.165f),new(.0175f,-.16f)};
            for(int i=0;i<7;i++)
            {
                float z=-.148f+i*.0135f;
                tube.Add(new Vector2(.0175f,z));
                tube.Add(new Vector2(.0175f,z+.007f));
                tube.Add(new Vector2(.016f,z+.009f));
                tube.Add(new Vector2(.016f,z+.0115f));
            }
            tube.AddRange(new Vector2[] {new(.0185f,-.05f),new(.0205f,-.044f),new(.0205f,-.034f),new(.0175f,-.03f),new(.0175f,-.01f)});
            var head=new List<Vector2> {new(0,-.056f),new(.012f,-.055f),new(.02f,-.05f),new(.0235f,-.042f),new(.0235f,-.014f),new(.025f,-.012f),
                new(.025f,0),new(.0225f,.001f),new(.021f,-.002f),new(.018f,-.01f),new(0,-.012f)};
            const int sides=20;
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var tri=new List<int>();
            // Every ring twice, so that edges stay sharp.
            foreach(var (profile,way,at) in new[]{(tube,Quaternion.Euler(-90,0,0),new Vector3(0,0,Hold.z)),(head,Quaternion.identity,Vector3.zero)})
                for(int k=1;k<profile.Count;k++)
                {
                    int start=v.Count;
                    for(int end=0;end<2;end++)
                        for(int i=0;i<=sides;i++)
                        {
                            float a=i*2*Mathf.PI/sides;
                            var p=profile[k-1+end];
                            v.Add(at+way*new Vector3(Mathf.Cos(a)*p.x,Mathf.Sin(a)*p.x,p.y));
                            uv.Add(new Vector2(i/(float)sides*.5f,p.y*4));
                        }
                    for(int i=0;i<sides;i++)
                    {
                        int p=start+i,q=p+sides+1;
                        tri.AddRange(new[]{p,p+1,q,p+1,q+1,q});
                    }
                }
            var mesh=new Mesh {name="Torch"};
            mesh.SetVertices(v);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(tri,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
