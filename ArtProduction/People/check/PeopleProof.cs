using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DebtHunt.EditorTools
{
    // Lab only: plays the state machines without a picture and says what they do.  -executeMethod DebtHunt.EditorTools.PeopleProof.Run
    public static class PeopleProof
    {
        static int failed;
        static readonly StringBuilder told=new();

        public static void Run() => All(true);

        // What the project already has, without importing it again.
        public static void Test() => All(false);

        // Which setting lets an empty state of an upper layer show the layer below? Six copies of the controller, the same movements.
        public static void Which()
        {
            int code=1; const string copy="Assets/Editor/Campaign/PeopleTry.controller";
            try
            {
                string[] what={"lowest on, others off (as it is)","all on","lowest and empty states on","lowest off, others on","as it is, empty clip in the empty states","all on, empty clip in the empty states"};
                for(int v=0;v<what.Length;v++)
                {
                    AssetDatabase.DeleteAsset(copy);
                    AssetDatabase.CopyAsset("Assets/Art/Production/People/Source/Debtor.controller",copy);
                    var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(copy);
                    AnimationClip empty=null;
                    if(v>=4) { empty=new AnimationClip {name="Empty"}; AssetDatabase.AddObjectToAsset(empty,c); }
                    var layers=c.layers;
                    for(int l=0;l<layers.Length;l++) foreach(var s in layers[l].stateMachine.states)
                    {
                        bool none=!s.state.motion;
                        s.state.writeDefaultValues=v switch {0 or 4 => l==0,2 => l==0 || none,3 => l>0,_ => true};
                        if(none && empty) s.state.motion=empty;
                        EditorUtility.SetDirty(s.state);
                    }
                    EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
                    told.AppendLine($"== {v} {what[v]}");
                    var b=new Body("Debtor_1",c);
                    void Idle(string when) { var now=b.a.GetCurrentAnimatorStateInfo(0); told.AppendLine("     "+when); b.Same("Idle",Mathf.Repeat(now.normalizedTime,1)*now.length); }
                    b.a.SetBool("Grounded",true); b.Play(.5f); Idle("fresh");
                    b.a.SetBool("Light",true); b.a.SetBool("Holding",true); b.Play(.6f);
                    b.Say($"torch up: {b.State("Light")}, left hand {b.Bone("Hand_L").position:F2}, right hand {b.Bone("Hand_R").position:F2}, head {b.Bone("Head").position:F2}");
                    foreach(string act in new[]{"Throw","Hit"}) { b.a.SetTrigger(act); b.Play(.27f); b.Say($"{act}: {b.State("Act")}, left hand {b.Bone("Hand_L").position:F2}, right hand {b.Bone("Hand_R").position:F2}, head {b.Bone("Head").position:F2}"); b.Play(2.2f); }
                    b.a.SetBool("Light",false); b.a.SetBool("Holding",false); b.Play(1.5f);
                    b.Say($"all off: Light {b.State("Light")}, Item {b.State("Item")}, Act {b.State("Act")}, Upper {b.State("Upper")}"); Idle("after the gestures");
                    b.a.SetBool("Dead",true); b.Play(2.5f); told.AppendLine("     dead after the gestures"); b.Same("LieDead",0); b.Say($"head at {b.Bone("Head").position:F2}");
                }
                code=0;
            }
            catch(Exception e) { Debug.LogError("[proof] "+e); }
            AssetDatabase.DeleteAsset(copy);
            foreach(string line in told.ToString().Split('\n')) if(line.Length>0) Debug.Log("[proof] "+line);
            EditorApplication.Exit(code);
        }

        static void All(bool make)
        {
            int code=1;
            try { if(make) PeopleImport.Make(); foreach(string who in new[]{"Debtor_1","Debtor_2","Debtor_3","Debtor_4"}) Debtor(who); Boss(); BossWay(); code=failed==0 ? 0 : 2; }
            catch(Exception e) { Debug.LogError("[proof] "+e); }
            foreach(string line in told.ToString().Split('\n')) if(line.Length>0) Debug.Log("[proof] "+line);
            EditorApplication.Exit(code);
        }

        sealed class Body
        {
            public readonly GameObject go; public readonly Animator a; readonly AnimatorController c; readonly string who;
            public Body(string who,AnimatorController other=null)
            {
                this.who=who;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Production/People/"+who+".prefab"));
                a=go.GetComponent<Animator>();
                a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                if(other) a.runtimeAnimatorController=other;
                a.Rebind();
                told.AppendLine($"     {who} animator: ready {a.isInitialized}, layers {a.layerCount}, parameters {a.parameterCount}, bound {a.hasBoundPlayables}, clips {a.runtimeAnimatorController.animationClips.Length}, 'Body' is layer {a.GetLayerIndex("Body")}, 'Light' is layer {a.GetLayerIndex("Light")}");
                c=a.runtimeAnimatorController as AnimatorController ?? (AnimatorController)((AnimatorOverrideController)a.runtimeAnimatorController).runtimeAnimatorController;
            }
            public Transform Bone(string n) => go.GetComponentsInChildren<Transform>().First(t=>t.name==n);
            public string State(string layer="Body")
            {
                int i=Array.FindIndex(c.layers,l=>l.name==layer);
                var now=a.GetCurrentAnimatorStateInfo(i);
                return c.layers[i].stateMachine.states.Select(s=>s.state.name).FirstOrDefault(n=>now.IsName(n)) ?? "?";
            }
            public void Play(float seconds,float step=1/60f) { for(float t=0;t<seconds;t+=step) a.Update(step); }
            public void Expect(string what,string got,params string[] want)
            {
                bool ok=want.Contains(got);
                if(!ok) failed++;
                told.AppendLine($"{(ok ? "ok  " : "FAIL")} {who} {what}: {got}{(ok ? "" : ", expected "+string.Join(" or ",want))}");
            }
            public void Say(string s) => told.AppendLine($"     {who} {s}");
            // Is this the pose of that clip, or is something of an earlier movement left in the bones?
            public void Same(string clip,float at)
            {
                var file=a.runtimeAnimatorController.animationClips.FirstOrDefault(k=>k.name==clip);
                if(!file) { Say("no clip "+clip); return; }
                var twin=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Production/People/"+who+".prefab"));
                file.SampleAnimation(twin,at);
                var mine=go.GetComponentsInChildren<Transform>().GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
                var off=twin.GetComponentsInChildren<Transform>().Where(t=>mine.ContainsKey(t.name)).Select(t=>(t.name,angle:Quaternion.Angle(t.localRotation,mine[t.name].localRotation))).Where(x=>x.angle>2).OrderByDescending(x=>x.angle).ToArray();
                bool ok=off.Length==0;
                if(!ok) failed++;
                told.AppendLine($"{(ok ? "ok  " : "FAIL")} {who} pose of {clip}: {(ok ? "exact" : string.Join(", ",off.Take(12).Select(x=>$"{x.name} {x.angle:F0}")))}; curves {AnimationUtility.GetCurveBindings(file).Select(k=>k.path).Distinct().Count()} bones");
                UnityEngine.Object.DestroyImmediate(twin);
            }
        }

        static void Debtor(string who)
        {
            if(!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Production/People/"+who+".prefab")) return;
            var b=new Body(who);
            b.a.SetBool("Grounded",true);
            b.Play(.5f); b.Expect("alone",b.State(),"Stand");
            foreach(float v in new[]{1.8f,4f,7f,-4f})
            {
                b.a.SetFloat("Speed",v); b.Play(1); b.Expect("speed "+v,b.State(),"Move"); Slip(b,new Vector3(0,0,v));
            }
            b.a.SetFloat("Speed",0); b.a.SetFloat("Side",4); b.Play(1); b.Expect("to the right",b.State(),"Move"); Slip(b,new Vector3(4,0,0));
            b.a.SetFloat("Side",0); b.Play(.6f); b.Expect("stops",b.State(),"Stand");
            b.a.SetBool("Crouch",true); b.Play(.5f); b.Expect("crouch",b.State(),"Crouch"); b.Say($"head at {b.Bone("Head").position.y:F2} m");
            b.a.SetFloat("Speed",2); b.Play(1); b.Expect("sneaks",b.State(),"Sneak"); Slip(b,new Vector3(0,0,2));
            b.a.SetBool("Crouch",false); b.a.SetFloat("Speed",0); b.Play(1); b.Expect("stands again",b.State(),"Stand"); b.Say($"head at {b.Bone("Head").position.y:F2} m");
            foreach(string layer in new[]{"Light","Item"})
            {
                b.a.SetBool(layer=="Light" ? "Light" : "Holding",true); b.Play(.5f);
                b.Expect(layer,b.State(layer),"HoldLight","HoldItem");
                var hand=b.Bone(layer=="Light" ? "Hand_L" : "Hand_R");
                b.Say($"{hand.name} at {hand.position:F2}, {Vector3.Angle(hand.forward,Vector3.forward):F0} degrees off the look");
            }
            foreach(string act in new[]{"Use","Throw","Hit"})
            {
                b.a.SetTrigger(act); b.Play(.12f); b.Expect(act,b.State("Act"),act,"Off");
                var hand=b.Bone("Hand_L"); b.Play(.15f); b.Say($"{act}: now {b.State("Act")}, torch {Vector3.Angle(hand.forward,Vector3.forward):F0} degrees off the look");
                b.Play(2.2f); b.Expect(act+" is over",b.State("Act"),"Off");
            }
            b.a.SetBool("Light",false); b.a.SetBool("Holding",false);
            b.Play(1.2f); b.Expect("after the acts",b.State(),"Stand");
            { var now=b.a.GetCurrentAnimatorStateInfo(0); b.Same("Idle",Mathf.Repeat(now.normalizedTime,1)*now.length); }
            b.a.SetBool("Climb",true); b.a.SetFloat("Speed",1.5f); b.Play(1); b.Expect("climbs",b.State(),"Climb");
            b.a.SetBool("Climb",false); b.a.SetFloat("Speed",0); b.Play(.5f); b.Expect("off the ladder",b.State(),"Stand");
            b.a.SetBool("Cart",true); b.a.SetFloat("Speed",2.6f); b.Play(1); b.Expect("pulls",b.State(),"Cart"); Slip(b,new Vector3(0,0,2.6f));
            b.a.SetBool("Cart",false); b.a.SetFloat("Speed",0); b.Play(.6f);
            b.a.SetBool("Grounded",false); b.Play(.2f); b.Expect("jumps",b.State(),"Jump"); b.Play(1); b.Expect("falls",b.State(),"Fall");
            b.a.SetBool("Grounded",true); b.Play(.12f); b.Expect("lands",b.State(),"Land"); b.Play(1); b.Expect("after landing",b.State(),"Stand");
            if(b.a.HasState(0,Animator.StringToHash("Vault")))
            {
                b.a.SetFloat("Speed",7); b.a.SetBool("Light",true); b.Play(1);
                b.a.CrossFadeInFixedTime("Vault",.05f,0); b.Play(.2f); b.Expect("vaults",b.State(),"Vault");
                b.Say($"hands at {b.Bone("Hand_L").position:F2} and {b.Bone("Hand_R").position:F2}, feet at {b.Bone("LeftFoot").position:F2} and {b.Bone("RightFoot").position:F2}");
                b.Play(.5f); b.Expect("runs on",b.State(),"Move"); b.a.SetFloat("Speed",0); b.a.SetBool("Light",false); b.Play(.6f); b.Expect("stops after the vault",b.State(),"Stand");
            }
            else b.Say("no Vault yet");
            b.a.SetBool("Dead",true); b.Play(.5f); b.Expect("dies",b.State(),"Death"); b.Play(2); b.Expect("lies",b.State(),"LieDead"); b.Same("LieDead",0); b.Say($"head at {b.Bone("Head").position:F2}, hips at {b.Bone("Hips").position:F2}");
            b.a.SetBool("Dead",false); b.Play(.5f); b.Expect("gets up",b.State(),"GetUp"); b.Play(2.4f); b.Expect("up",b.State(),"Stand");
            b=new Body(who); b.a.SetBool("Dead",true); for(int i=0;i<4;i++) b.a.Update(2); b.Expect("joined late, dead",b.State(),"LieDead"); b.Same("LieDead",0); b.Say($"head at {b.Bone("Head").position:F2}");
        }

        // How fast the lower foot moves over the ground while the body travels at v: 0 is perfect.
        static void Slip(Body b,Vector3 v)
        {
            var toes=new[]{b.Bone("LeftToes"),b.Bone("RightToes")};
            var last=toes.Select(t=>t.position).ToArray();
            var all=new List<float>();
            float low=9;
            for(int i=0;i<240;i++)
            {
                b.a.Update(1/60f);
                int k=toes[0].position.y<toes[1].position.y ? 0 : 1;
                var speed=(toes[k].position-last[k])*60+v;
                low=Mathf.Min(low,toes[k].position.y);
                all.Add(new Vector2(speed.x,speed.z).magnitude);
                last=toes.Select(t=>t.position).ToArray();
            }
            all.Sort();
            b.Say($"  feet over the ground at {v}: median {all[120]:F2} m/s, worst tenth {all[216]:F2} m/s, toe joint lowest {low:F3} m");
        }

        // Boots on the ground: three points under each sole. A foot that carries has to have one of them at rest.
        sealed class Soles
        {
            readonly (Transform bone,Vector3 at)[][] feet; Vector3[][] last;
            float sum,worst,worstAt,clock; int n; readonly List<float> all=new();
            public Soles(Body b)
            {
                feet=new[]{"Left","Right"}.Select(side=>
                {
                    Transform foot=b.Bone(side+"Foot"),toes=b.Bone(side+"Toes");
                    Vector3 Low(Vector3 p,float z) => new(p.x,0,p.z+z);
                    return new[]{(foot,foot.InverseTransformPoint(Low(foot.position,-.05f))),(toes,toes.InverseTransformPoint(Low(toes.position,0))),(toes,toes.InverseTransformPoint(Low(toes.position,.07f)))};
                }).ToArray();
            }
            Vector3[][] Now() => feet.Select(f=>f.Select(p=>p.bone.TransformPoint(p.at)).ToArray()).ToArray();
            public void Begin() { last=Now(); sum=worst=worstAt=clock=0; n=0; all.Clear(); }
            public void Step(float time,float dt)
            {
                var now=Now(); float slide=0;
                for(int f=0;f<2;f++)
                {
                    float rest=99;
                    for(int i=0;i<3;i++) if(now[f][i].y<.01f && last[f][i].y<.01f) rest=Mathf.Min(rest,Vector3.ProjectOnPlane(now[f][i]-last[f][i],Vector3.up).magnitude/dt);
                    if(rest<99) slide=Mathf.Max(slide,rest);
                }
                last=now; sum+=slide*dt; clock+=dt; all.Add(slide); n++;
                if(slide>worst) (worst,worstAt)=(slide,time);
            }
            public string Told()
            {
                var q=all.OrderBy(x=>x).ToArray();
                return $"slides {100*sum:F0} cm in {clock:F1} s, median {q[n/2]:F2} m/s, worst tenth {q[n*9/10]:F2} m/s, most {worst:F2} m/s at {worstAt:F2} s";
            }
        }

        // The same three moments with the proposal for CampaignScenery.Effects.cs.
        public static void Better()
        {
            int code=1;
            try { BossPhase(); code=0; } catch(Exception e) { Debug.LogError("[proof] "+e); }
            foreach(string line in told.ToString().Split('\n')) if(line.Length>0) Debug.Log("[proof] "+line);
            EditorApplication.Exit(code);
        }

        // At which moment of the walk do stopping and starting glide least?
        static void BossPhase()
        {
            const string who="Collector"; const float dt=1/60f,Pace=1.3f;
            foreach(float halt in new[]{.3f,.2f}) for(int k=0;k<12;k++)
            {
                float phase=k/12f*.5833f;
                var b=new Body(who); var soles=new Soles(b); var man=b.go.transform;
                // stop: he walks one second, the blend begins at this phase
                b.a.SetFloat("Speed",Pace); b.a.CrossFadeInFixedTime("Walk",0,0,Mathf.Repeat(phase-1,1.16667f)); b.a.Update(0);
                float z=0,time=0; for(;time<1-dt/2;time+=dt) { z+=Pace*dt; man.position=Vector3.forward*z; b.a.Update(dt); }
                soles.Begin(); b.a.CrossFadeInFixedTime("Idle",halt,0,0); b.a.SetFloat("Speed",0);
                for(float t=dt;t<halt+.3f;t+=dt) { float w=Mathf.Min(t,halt); man.position=Vector3.forward*(z+Pace*(w-w*w/(2*halt))); b.a.Update(dt); soles.Step(t,dt); }
                string stop=soles.Told();
                // start: he stands, the walk begins at this phase
                b=new Body(who); soles=new Soles(b); man=b.go.transform; b.Play(1); b.a.SetFloat("Speed",Pace); b.a.CrossFadeInFixedTime("Walk",halt,0,phase); soles.Begin();
                for(float t=dt;t<halt+.3f;t+=dt) { man.position=Vector3.forward*(t<halt ? Pace*t*t/(2*halt) : Pace*(t-halt/2)); b.a.Update(dt); soles.Step(t,dt); }
                b.Say($"blend {halt:F2} at {phase:F2} s of the walk: stop {stop} | start {soles.Told()}");
            }
        }

        static void BossBetter()
        {
            const string who="Collector"; const float dt=1/60f,Pace=1.3f,Steps=1.8f,Halt=.3f,Quarter=1.2f;
            Vector3 from=default,over=default,to=default;
            Vector3 Bow(float u) => (1-u)*(1-u)*from+2*u*(1-u)*over+u*u*to;
            Vector3 Way(float u) => Vector3.ProjectOnPlane(2*(1-u)*(over-from)+2*u*(to-over),Vector3.up);
            float Along(float metres)
            {
                float u=0;
                for(int i=0;i<60 && metres>0 && u<1;i++) { float step=Mathf.Min(metres,.08f); u=Mathf.Min(1,u+step/Mathf.Max(.2f,Way(u).magnitude)); metres-=step; }
                return u;
            }
            Vector3 at=new(-2.95f,0,-1.02f),corner=new(-2.35f,0,-1.75f),door=new(-.55f,0,-1.32f);
            // 1. where in the walk does he have to begin so that he stops with his feet together?
            for(int k=0;k<12;k++)
            {
                var b=new Body(who); var soles=new Soles(b); var man=b.go.transform; (from,over,to)=(door,corner,at);
                float begin=k/12f*b.a.runtimeAnimatorController.animationClips.First(c=>c.name=="CollectorWalk").length;
                man.SetPositionAndRotation(Bow(0),Quaternion.LookRotation(Way(0)));
                b.a.SetFloat("Speed",Pace); b.a.CrossFadeInFixedTime("Walk",0,0,begin); b.a.Update(0); soles.Begin();
                float time=0;
                for(;time<Steps+Halt;time+=dt)
                {
                    float slow=Mathf.Max(0,time-Steps); if(slow>0) b.a.SetFloat("Speed",0);
                    float u=Along(Pace*(time-slow*slow/(2*Halt)));
                    man.SetPositionAndRotation(Bow(u),Quaternion.LookRotation(Way(u))); b.a.Update(dt); soles.Step(time,dt);
                }
                string one=soles.Told()+$", ends {100*(Bow(Along(9))-man.position).magnitude:F0} cm before the place"; soles.Begin();
                for(;time<Steps+Halt+.5f;time+=dt) { b.a.Update(dt); soles.Step(time,dt); }
                b.Say($"comes, walk begun at {begin:F2} s: {one} | then stands: {soles.Told()}, state {b.State()}");
            }
            // 2. turning to somebody with his feet
            foreach(float off in new[]{-150f,-90f,-60f,-30f,30f,60f,90f,150f})
            {
                var b=new Body(who); var soles=new Soles(b); var man=b.go.transform; b.Play(1); soles.Begin();
                float turnAt=-9,turnBy=0; Quaternion turnFrom=man.rotation; var look=Quaternion.Euler(0,off,0)*Vector3.forward; int turns=0;
                for(float now=0;now<3.4f;now+=dt)
                {
                    float left=Vector3.SignedAngle(man.forward,look,Vector3.up);
                    if(now-turnAt>Quarter+.1f && Mathf.Abs(left)>25) { (turnAt,turnFrom,turnBy)=(now,man.rotation,Mathf.Clamp(left,-90,90)); b.a.CrossFadeInFixedTime(left<0 ? "Turn" : "TurnRight",.15f,0,0); turns++; }
                    if(now-turnAt<Quarter+.1f) man.rotation=turnFrom*Quaternion.Euler(0,turnBy*Mathf.SmoothStep(0,1,(now-turnAt)/Quarter),0);
                    b.a.Update(dt); soles.Step(now,dt);
                }
                b.Say($"turns by {off:F0} in {turns}: {soles.Told()}, left over {Vector3.SignedAngle(man.forward,look,Vector3.up):F0} degrees");
            }
            // 3. going away, whatever he looked at
            for(int k=0;k<12;k++)
            {
                var b=new Body(who); var soles=new Soles(b); var man=b.go.transform;
                man.SetPositionAndRotation(at,Quaternion.Euler(0,k*30,0)); b.Play(1);
                (from,over,to)=(man.position-man.right*.29f,corner,door);
                float turnLeft=Mathf.Repeat(man.eulerAngles.y-Quaternion.LookRotation(Way(0)).eulerAngles.y,360); bool about=turnLeft>140 && turnLeft<215; float turning=Quarter; bool walks=false;
                b.a.SetFloat("Speed",Pace);
                if(!about)
                {
                    from=man.position; turnLeft=Mathf.DeltaAngle(Quaternion.LookRotation(Way(0)).eulerAngles.y,man.eulerAngles.y); if(Mathf.Abs(turnLeft)<25) turning=.01f;
                }
                if(about || turning>.1f) b.a.CrossFadeInFixedTime(about ? "Leave" : turnLeft>0 ? "Turn" : "TurnRight",.15f,0,0);
                soles.Begin(); string one=""; float there=-1,time=0;
                for(;time<4.2f && there<0;time+=dt)
                {
                    float u,turned;
                    if(about)
                    {
                        turned=Mathf.SmoothStep(0,1,(time-.42f)/1.62f); float first=Mathf.Clamp01((time-1.573f)/.627f);
                        u=Along(.408f*(2*first*first*first-first*first*first*first)+Pace*Mathf.Max(0,time-2.2f));
                        if(time>=2.2f && !walks) { walks=true; b.a.CrossFadeInFixedTime("Walk",0,0,time-2.2f); }
                    }
                    else
                    {
                        turned=Mathf.SmoothStep(0,1,time/turning); float gone=time-turning;
                        if(gone>=0 && !walks) { walks=true; b.a.CrossFadeInFixedTime("Walk",Halt,0,0); }
                        u=Along(gone<=0 ? 0 : gone<Halt ? Pace*gone*gone/(2*Halt) : Pace*(gone-Halt/2));
                    }
                    if(u>=1) there=time;
                    var old=Quaternion.LookRotation(Way(0))*Quaternion.Euler(0,turnLeft,0);
                    man.SetPositionAndRotation(Bow(u)+(about ? old*Vector3.right*(.29f*(1-turned)) : Vector3.zero),Quaternion.LookRotation(Way(u))*Quaternion.Euler(0,turnLeft*(1-turned),0));
                    b.a.Update(dt); soles.Step(time,dt);
                    if(one=="" && time>=(about ? 2.2f : turning+Halt)) { one=soles.Told(); soles.Begin(); }
                }
                b.Say($"leaves, turn {turnLeft:F0} {(about ? "about" : "in steps")}: {one} | then to the door until {there:F2} s: {soles.Told()}, state {b.State()}");
            }
        }

        // The collector on the way the game gives him (CampaignScenery.Effects.cs, ShowCollector and GoBack), the truck at zero.
        static void BossWay()
        {
            const string who="Collector"; const float dt=1/60f,Pace=1.3f,Steps=2.2f;
            if(!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Production/People/"+who+".prefab")) return;
            Vector3 from=default,over=default,to=default;
            Vector3 Bow(float u) => (1-u)*(1-u)*from+2*u*(1-u)*over+u*u*to;
            Vector3 Way(float u) => Vector3.ProjectOnPlane(2*(1-u)*(over-from)+2*u*(to-over),Vector3.up);
            float Along(float metres)
            {
                float u=0;
                for(int i=0;i<60 && metres>0 && u<1;i++) { float step=Mathf.Min(metres,.08f); u=Mathf.Min(1,u+step/Mathf.Max(.2f,Way(u).magnitude)); metres-=step; }
                return u;
            }
            var b=new Body(who); var soles=new Soles(b); var man=b.go.transform;
            b.a.SetFloat("Speed",Pace); b.a.CrossFadeInFixedTime("Walk",0,0,0); b.a.Update(0);
            soles.Begin(); for(int i=0;i<240;i++) { man.position+=Vector3.forward*(Pace*dt); b.a.Update(dt); soles.Step(i*dt,dt); }
            b.Say("straight on at 1.3, for comparison: "+soles.Told());
            foreach(float side in new[]{-1f,1f})
            {
                Vector3 at=new(-2.95f,0,side*1.02f),corner=new(-2.35f,0,side*1.75f),door=new(-.55f,0,side*1.32f);
                b=new Body(who); soles=new Soles(b); man=b.go.transform; (from,over,to)=(door,corner,at);
                float length=0; for(int i=0;i<200;i++) length+=Vector3.Distance(Bow(i/200f),Bow((i+1)/200f));
                man.SetPositionAndRotation(Bow(0),Quaternion.LookRotation(Way(0)));
                b.a.SetFloat("Speed",Pace); b.a.CrossFadeInFixedTime("Walk",0,0,0); b.a.Update(0); soles.Begin();
                float time=0,arrived=-1;
                for(;time<Steps;time+=dt) { float u=Along(Pace*time); if(u>=1 && arrived<0) arrived=time; man.SetPositionAndRotation(Bow(u),Quaternion.LookRotation(Way(u))); b.a.Update(dt); soles.Step(time,dt); }
                b.Say($"comes, side {side}: way {length:F2} m, at its end after {(arrived<0 ? Steps : arrived):F2} s; "+soles.Told()); b.Expect("on the way",b.State(),"Walk");
                b.a.SetFloat("Speed",0); soles.Begin();
                for(;time<Steps+1.2f;time+=dt) { man.rotation=Quaternion.Slerp(man.rotation,Quaternion.LookRotation(Vector3.left),1-Mathf.Exp(-3*dt)); b.a.Update(dt); soles.Step(time,dt); }
                b.Say($"stops and turns to a player before the truck: "+soles.Told()+", state "+b.State());
                if(side>0) continue;
                for(int k=0;k<12;k++)
                {
                    b=new Body(who); soles=new Soles(b); man=b.go.transform; float yaw=k*30;
                    man.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0)); b.Play(1);
                    (from,over,to)=(man.position-man.right*.29f,corner,door);
                    float turnLeft=Mathf.Repeat(man.eulerAngles.y-Quaternion.LookRotation(Way(0)).eulerAngles.y,360); if(turnLeft>250) turnLeft-=360;
                    b.a.SetFloat("Speed",Pace); b.a.CrossFadeInFixedTime("Leave",.2f,0,0); soles.Begin(); string one="",two=""; float there=-1;
                    for(time=0;time<4.4f && there<0;time+=dt)
                    {
                        float turned=Mathf.SmoothStep(0,1,(time-.42f)/1.62f),first=Mathf.Clamp01((time-1.573f)/.627f);
                        float u=Along(.408f*(2*first*first*first-first*first*first*first)+Pace*Mathf.Max(0,time-2.2f)); if(u>=1) there=time;
                        var old=Quaternion.LookRotation(Way(0))*Quaternion.Euler(0,turnLeft,0);
                        man.SetPositionAndRotation(Bow(u)+old*Vector3.right*(.29f*(1-turned)),Quaternion.LookRotation(Way(u))*Quaternion.Euler(0,turnLeft*(1-turned),0));
                        b.a.Update(dt); soles.Step(time,dt);
                        if(one=="" && time>=2.2f) { one=soles.Told()+", state "+b.State(); soles.Begin(); }
                    }
                    two=soles.Told()+", state "+b.State();
                    b.Say($"leaves, turn {turnLeft:F0}: {one} | then to the door until {there:F2} s: {two}");
                }
            }
        }

        static void Boss()
        {
            const string who="Collector";
            if(!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Production/People/"+who+".prefab")) return;
            var b=new Body(who);
            if(!b.a.runtimeAnimatorController) return;
            var seen=new List<string>();
            for(int i=0;i<60;i++) { b.Play(1); if(seen.Count==0 || seen[^1]!=b.State()) seen.Add(b.State()); }
            b.Say("one minute alone: "+string.Join(", ",seen));
            foreach(string act in b.a.parameters.Where(p=>p.type==AnimatorControllerParameterType.Trigger).Select(p=>p.name).ToArray()) { b.a.SetTrigger(act); b.Play(.5f); b.Expect(act,b.State(),act); b.Play(5); }
        }
    }
}
