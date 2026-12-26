using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // Saved games, the way into a campaign, and a pair of hands that can only do what a player can.
    internal sealed partial class CampaignAutotest
    {
        const int Home=8651;
        CampaignState State => session ? session.State : null;
        PlayerController Me => session.player;
        PlayerInventory Bag => Me.GetComponent<PlayerInventory>();
        PlayerHealth Body => Me.GetComponent<PlayerHealth>();
        CampaignHunt Hunt => State.TestHunt;
        DayNightCycle Day => State.Clock;
        GameManager Bank => State.Game;
        static int Port => Argument("-dhport",7793);

        // --- saved games ------------------------------------------------------------------------

        // The test plays in real slots. A game somebody already has there waits aside and comes back, also after a crash.
        const string Kept=".before-autotest";
        static readonly string[] parts=new[]{"",".bak",".tmp"}.Concat(Enumerable.Range(1,WorldCampaign.DamagedKept).Select(i=>WorldCampaign.DamagedTail+i)).ToArray();
        readonly HashSet<int> slots=new();
        FileStream only;
        string Ledger => Path.Combine(WorldCampaign.Folder,"autotest.slots");

        void Reserve()
        {
            Directory.CreateDirectory(WorldCampaign.Folder);
            only=new FileStream(Path.Combine(WorldCampaign.Folder,"autotest.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            if(File.Exists(Ledger))
                foreach(var line in File.ReadAllLines(Ledger)) if(int.TryParse(line,out int seed)) slots.Add(seed);
            if(slots.Count>0) Write("an earlier test did not finish, putting its slots back: "+string.Join(" ",slots));
            Restore();
        }

        void Slot(int seed)
        {
            if(slots.Contains(seed)) return;
            string path=WorldCampaign.PathFor(seed);
            foreach(var part in parts)
                if(File.Exists(path+part) && !File.Exists(path+part+Kept)) File.Move(path+part,path+part+Kept);
            slots.Add(seed);
            File.WriteAllLines(Ledger,slots.Select(s=>s.ToString()));
        }

        void Wipe(int seed)
        {
            if(!slots.Contains(seed)) throw new InvalidOperationException("Not a slot of the test: "+seed);
            foreach(var part in parts) File.Delete(WorldCampaign.PathFor(seed)+part);
        }

        void Restore()
        {
            foreach(int seed in slots) Wipe(seed);
            slots.Clear();
            foreach(var kept in Directory.GetFiles(WorldCampaign.Folder,"*"+Kept))
            {
                string path=kept.Substring(0,kept.Length-Kept.Length);
                if(File.Exists(path)) File.Delete(path);
                File.Move(kept,path);
            }
            File.Delete(Ledger);
        }

        // Whoever has won before owes more. The test says how often, and at the end his own number is there again.
        // The menu counts one win on one code in ten minutes. A test plays several weeks on one code in that time.
        static readonly FieldInfo lastWin=typeof(CampaignMenu).GetField("wonAt",BindingFlags.NonPublic|BindingFlags.Static);
        int wins,ownWins=-1,ownPlayed;
        int played;                                                     // campaigns seen to their end: from the first one on there are slips
        string ownPast;
        bool keepsPast;                                                 // one campaign after the other, as a player lives through them
        void Winner(int times)
        {
            if(ownWins<0) { ownWins=CampaignProfile.Wins; ownPlayed=CampaignProfile.Played; ownPast=CampaignProfile.TestPast; }
            CampaignProfile.Wins=wins=times;
            if(!keepsPast) { CampaignProfile.Played=played; CampaignProfile.TestPast=""; CampaignProfile.Signed=Clause.None; }
            lastWin?.SetValue(null,-1e6f);
        }

        void PutBack()
        {
            if(theirs.Count>0) Theirs();
            if(ownWins>=0) { CampaignProfile.Wins=ownWins; CampaignProfile.Played=ownPlayed; CampaignProfile.TestPast=ownPast; }
            ownWins=-1;
            if(only==null) return;
            try { Restore(); }
            catch(Exception e) { Write("slots not restored: "+e.Message); }
            only.Dispose();
            only=null;
        }

        static WorldCampaign Read(int seed) => WorldCampaign.Load(File.ReadAllText(WorldCampaign.PathFor(seed)));

        // --- into the forest and out again ----------------------------------------------------------

        IEnumerator Enter(int seed,bool fresh=true,string mode="solo",string ip="127.0.0.1",float seconds=420,bool welcome=false)
        {
            Slot(seed);
            if(session.Playing || session.Failed) yield return Leave();
            if(fresh && mode!="join") { Wipe(seed); if(!keepsPast) Winner(wins); }
            Need("the menu is ready",session && !session.Playing && !session.Failed);
            bake="";
            double from=Real;
            if(mode!="solo") StandIns();
            session.Launch(mode,seed,ip,(ushort)Port);
            yield return Soon($"campaign {seed} starts ({mode})",seconds,()=>session.Failed || session.Playing,()=>session.Message);
            Need("no failure on the way in",!session.Failed,session.Message);
            Measure($"start of {seed} ({mode})",Real-from,"s");
            eyes=0;
            routes=null;
            // A test alone presses faster than any hand. Two people play by the clock, there the real pause counts.
            if(!Twosome) State.Patience=0;
            yield return Frames(4);
            if(!welcome) yield return Hushed();
        }

        // Every campaign begins with the collector in the yard and a clock that waits for the first sale. Whoever tests something
        // else lets him go at once: listening is the business of `newcomer`.
        IEnumerator Hushed()
        {
            // Only on the first morning: later the clock may stand still for other reasons.
            if(Day.CurrentDay==1 && !Day.IsNight) State.TestSkipMeeting();
            for(double from=Real;CampaignTalk.On && Real<from+30;) yield return null;
            Need("nobody talks any more",!CampaignTalk.On,CampaignTalk.Line);
            yield return Frames(3);
        }

        // How long it is light or dark on a day. The rules know, the tests only ask.
        static float Lasts(int day,bool night) => night ? CampaignRules.NightLength(day,CampaignState.Active ? CampaignState.Active.Signed : Clause.None) : CampaignRules.DayLength(day);
        static float WholeWeek => Enumerable.Range(1,CampaignRules.Nights).Sum(d=>Lasts(d,false)+Lasts(d,true))+CampaignRules.Wait(CampaignRules.LastMorning);

        IEnumerator Leave()
        {
            int before=menus;
            paused=guarded=friendGuarded=false;
            session.ReturnToMenu();
            yield return Soon("back in the menu",90,()=>menus>before && session && !session.Playing);
            yield return Frames(3);
        }

        // Somebody loses patience while the forest is still growing, and once more when it is nearly done. Both times the menu has to come back.
        IEnumerator TurnsBack(int seed,string mode="solo",string ip="127.0.0.1")
        {
            foreach(bool late in new[]{false,true})
            {
                Slot(seed);
                Need("the menu is ready",session && !session.Playing && !session.Failed);
                if(mode!="solo") StandIns();
                session.Launch(mode,seed,ip,(ushort)Port);
                if(late) yield return Soon("he is nearly in",420,()=>session.Failed || session.State,()=>session.Message);
                else yield return Rest(mode=="solo" ? 2.5f : .15f);     // a guest finds the first forest already standing
                Check(late ? "he turns back at the door" : "he turns back while the forest grows",!session.Failed && (late || !session.Playing),session.Message);
                yield return Leave();
                Check("nothing of it is left in the menu",!session.State && WerewolfAI.All.Count==0 && !NetworkServer.active && !NetworkClient.active,
                    $"{WerewolfAI.All.Count} wolves, server {NetworkServer.active}, client {NetworkClient.active}");
            }
        }

        // Everything the campaign writes, read back from the file it wrote.
        WorldCampaign Snapshot()
        {
            State.SaveNow();
            return WorldCampaign.Load(File.ReadAllText(session.SavePath));
        }

        // What must survive a night in the drawer. The clock runs on for a moment, everything else is exact.
        List<string> Differences(WorldCampaign a,WorldCampaign b)
        {
            var list=new List<string>();
            void Is(string what,object x,object y) { if(!Equals(x,y)) list.Add($"{what}: {x} became {y}"); }
            void Set(string what,IEnumerable<string> x,IEnumerable<string> y)
            {
                var gone=x.Except(y).Take(8).ToArray();
                var extra=y.Except(x).Take(8).ToArray();
                if(gone.Length>0) list.Add($"{what} lost: {string.Join(", ",gone)}");
                if(extra.Length>0) list.Add($"{what} new: {string.Join(", ",extra)}");
            }
            static string At(Vector3 p) => FormattableString.Invariant($"{p.x:0.0} {p.y:0.0} {p.z:0.0}");
            static string Thing(WorldCampaign.Item i) => i.id+" "+i.prefab+" x"+i.count+(i.mended==0 ? "" : " mended "+i.mended);
            Is("day",a.day,b.day); Is("night",a.night,b.night); Is("permanent",a.permanent,b.permanent);
            if(Mathf.Abs(a.progress-b.progress)>.03f) list.Add($"progress: {a.progress} became {b.progress}");
            Is("money",a.balance,b.balance); Is("debt",a.debt,b.debt); Is("paid in",a.paidIn,b.paidIn); Is("strikes",a.strikes,b.strikes);
            Is("paid",a.paid,b.paid); Is("state",a.state,b.state); Is("called",a.called,b.called); Is("crew",a.crew,b.crew);
            Is("extra",a.extra,b.extra); Is("earned",a.earned,b.earned); Is("deaths",a.deaths,b.deaths); Is("hits",a.hits,b.hits);
            Is("cured",a.cured,b.cured); Is("news",a.news,b.news); Is("made",a.made,b.made);
            if(Mathf.Abs(a.fuel-b.fuel)>1.5f) list.Add($"fuel: {a.fuel} became {b.fuel}");
            // Whoever leaves with the shafts in his hands finds it set down.
            if(Flat(a.cart,b.cart)>.2f || Mathf.Abs(a.cart.y-b.cart.y)>.7f) list.Add($"cart: {a.cart} became {b.cart}");
            // Fuel burns on, it is compared above.
            static IEnumerable<string> Marks(WorldCampaign c) => c.marks.Where(m=>m.id!=CampaignState.Fuel).Select(m=>m.id+"="+m.value);
            Set("levels",Marks(a),Marks(b));
            Set("running",a.running.Select(m=>m.id),b.running.Select(m=>m.id));
            foreach(var m in a.running)
                if(b.running.Find(o=>o.id==m.id) is WorldCampaign.Mark still && Mathf.Abs(still.value-m.value)>4) list.Add($"{m.id} still runs for {m.value} s, became {still.value} s");
            if(Mathf.Abs(a.waited-b.waited)>4) list.Add($"the collector has waited {a.waited} s, became {b.waited} s");
            Set("open",a.open,b.open);
            Set("on the cart",a.load.Select((i,n)=>n+" "+i.prefab+" "+i.mended),b.load.Select((i,n)=>n+" "+i.prefab+" "+i.mended));
            Set("on the ground",a.dropped.Select(i=>Thing(i)+" at "+At(i.position)),b.dropped.Select(i=>Thing(i)+" at "+At(i.position)));
            Set("collected",a.collected.Where(c=>!c.StartsWith("cart/")),b.collected.Where(c=>!c.StartsWith("cart/")));
            Set("players",a.survivors.Select(s=>$"{s.key} {s.hearts} hearts, bite {s.bite}, slot {s.selected}, light {s.light}"),
                b.survivors.Select(s=>$"{s.key} {s.hearts} hearts, bite {s.bite}, slot {s.selected}, light {s.light}"));
            foreach(var s in a.survivors)
                Set("pockets of "+s.key,s.items.Select(i=>i.slot+" "+Thing(i)),
                    b.survivors.Find(o=>o.key==s.key)?.items.Select(i=>i.slot+" "+Thing(i)) ?? Enumerable.Empty<string>());
            return list;
        }

        // --- the body -------------------------------------------------------------------------------------

        CharacterController Hull => Me.GetComponent<CharacterController>();
        Camera Eye => Me.GetComponentInChildren<Camera>();
        Vector3 Feet => Me.transform.position-Vector3.up*(Hull.height*.5f-Hull.center.y);
        static float Flat(Vector3 a,Vector3 b) => Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        float eyes;                                                     // height of the eye above the floor, measured standing
        float EyeHeight => eyes>0 ? eyes : eyes=Eye.transform.position.y-Feet.y;

        // Where walking is not the point.
        void Warp(Vector3 floor,float yaw=float.NaN)
        {
            var hull=Hull;
            hull.enabled=false;
            Me.transform.position=floor+Vector3.up*(.06f+hull.height*.5f-hull.center.y);
            if(!float.IsNaN(yaw)) Me.transform.rotation=Quaternion.Euler(0,yaw,0);
            hull.enabled=true;
            Physics.SyncTransforms();
        }

        static readonly FieldInfo pitchField=typeof(PlayerCamera).GetField("verticalRotation",BindingFlags.NonPublic|BindingFlags.Instance);
        void Look(Vector3 at)
        {
            var eye=Eye.transform;
            for(int i=0;i<2;i++)
            {
                var flat=Vector3.ProjectOnPlane(at-eye.position,Vector3.up);
                if(flat.sqrMagnitude>.0004f) Me.transform.rotation=Quaternion.LookRotation(flat);
                eye.rotation=Quaternion.LookRotation(at-eye.position);
            }
            // The camera remembers how far the mouse went up or down. Without that the view is level again in the next frame.
            if(eye.TryGetComponent<PlayerCamera>(out var neck)) pitchField?.SetValue(neck,Mathf.DeltaAngle(0,eye.localEulerAngles.x));
        }

        static readonly FieldInfo rangeField=typeof(PlayerInteraction).GetField("interactionRange",BindingFlags.NonPublic|BindingFlags.Instance);
        float Arm => rangeField!=null ? (float)rangeField.GetValue(Me.GetComponent<PlayerInteraction>()) : 2.5f;

        // The same ray as PlayerInteraction, triggers and all.
        static IInteractable Seen(Vector3 eye,Vector3 way,float arm) =>
            Physics.Raycast(new Ray(eye,way),out var hit,arm) ? hit.collider.GetComponentInParent<IInteractable>() : null;

        // What the game itself has under the crosshair now.
        static readonly MethodInfo glance=typeof(PlayerInteraction).GetMethod("CheckForInteractable",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly FieldInfo focus=typeof(PlayerInteraction).GetField("currentInteractable",BindingFlags.NonPublic|BindingFlags.Instance);
        IInteractable Focus()
        {
            if(glance==null || focus==null) return Seen(Eye.transform.position,Eye.transform.forward,Arm);
            var own=Me.GetComponent<PlayerInteraction>();
            glance.Invoke(own,null);
            return focus.GetValue(own) as IInteractable;
        }

        struct Stance { public Vector3 foot,aim; }

        static Bounds Shape(IInteractable thing)
        {
            var part=(Component)thing;
            Bounds? box=null;
            foreach(var c in part.GetComponentsInChildren<Collider>())
            {
                if(!c.enabled || c.GetComponentInParent<IInteractable>()!=thing) continue;
                if(box==null) box=c.bounds;
                else { var b=box.Value; b.Encapsulate(c.bounds); box=b; }
            }
            return box ?? new Bounds(part.transform.position,Vector3.one*.1f);
        }

        static readonly RaycastHit[] floors=new RaycastHit[32];
        static readonly Collider[] around=new Collider[32];

        // A free place on a floor beside the thing. The lowest one, nobody climbs a table for this.
        bool Stand(Vector3 p,Bounds box,out Vector3 foot)
        {
            foot=default;
            var hull=Hull;
            float top=box.max.y+1.2f;
            int n=Physics.RaycastNonAlloc(new Vector3(p.x,top,p.z),Vector3.down,floors,top-box.min.y+2.4f,~0,QueryTriggerInteraction.Ignore);
            float best=float.PositiveInfinity;
            for(int i=0;i<n;i++)
            {
                var hit=floors[i];
                if(hit.normal.y<.7f || hit.point.y>=best || hit.point.y>box.max.y+.2f || hit.collider.GetComponentInParent<LootItem>()) continue;
                float r=hull.radius;
                int m=Physics.OverlapCapsuleNonAlloc(hit.point+Vector3.up*(r+.12f),hit.point+Vector3.up*(hull.height-r),r*.96f,around,~0,QueryTriggerInteraction.Ignore);
                bool free=true;
                for(int k=0;k<m && free;k++)
                    free=around[k].transform.IsChildOf(Me.transform) || around[k].GetComponentInParent<LootItem>();
                if(!free) continue;
                best=hit.point.y;
                foot=hit.point;
            }
            return best<float.PositiveInfinity;
        }

        static readonly float[] rings={.42f,.7f,1,1.35f,1.7f,2.05f};
        static Vector3 Beside(Bounds box,int a,float ring)
        {
            var way=Quaternion.Euler(0,a*15,0)*Vector3.forward;
            float edge=1/Mathf.Max(Mathf.Abs(way.x)/Mathf.Max(box.extents.x,.01f),Mathf.Abs(way.z)/Mathf.Max(box.extents.z,.01f));
            return box.center+way*(edge+ring);
        }
        // The floor around it: a radio on a shelf hangs as high as the bunk next to it.
        float Lowest(Bounds box)
        {
            float low=box.min.y;
            foreach(float ring in rings)
                for(int a=0;a<24;a+=2)
                    if(Stand(Beside(box,a,ring),box,out var foot) && foot.y>box.min.y-2.2f) low=Mathf.Min(low,foot.y);
            return low;
        }

        // Places where somebody can stand, look and get the prompt. Zero means that the thing cannot be used by a player at all.
        int Reach(Component target,out Stance spot,int enough=1,List<Stance> all=null)
        {
            spot=default;
            var thing=target.GetComponentInParent<IInteractable>(true);
            if(thing==null || !target.gameObject.activeInHierarchy) return 0;
            var box=Shape(thing);
            var hull=Hull;
            float arm=Arm,height=EyeHeight;
            int found=0;
            bool on=hull.enabled;
            hull.enabled=false;                                         // the own capsule must not stand in the way
            Physics.SyncTransforms();
            try
            {
                float low=Lowest(box);
                // Nobody climbs on anything as long as there is a place beside it.
                for(int climb=0;climb<2;climb++)
                foreach(float ring in rings)
                    for(int a=0;a<24;a++)
                    {
                        if(!Stand(Beside(box,a,ring),box,out var foot) || foot.y>low+.35f!=(climb==1)) continue;
                        var eye=foot+Vector3.up*height;
                        for(int i=0;i<4;i++)
                        {
                            // The middle first, as anybody would. The nearest point can be an edge that the shelf under it hides from a head a hand higher.
                            var aim=i==3 ? box.ClosestPoint(eye) : box.center+Vector3.up*(box.extents.y*(i==0 ? 0 : i==1 ? .6f : -.6f));
                            var ray=aim-eye;
                            if(ray.sqrMagnitude<.0001f || Seen(eye,ray.normalized,arm)!=thing) continue;
                            if(found++==0) spot=new Stance {foot=foot,aim=aim};
                            all?.Add(new Stance {foot=foot,aim=aim});
                            break;
                        }
                        if(found>=enough) return found;
                    }
            }
            finally { hull.enabled=on; }
            return found;
        }

        // For the report: where the thing lies and what the ray meets instead of it.
        string Why(Component target)
        {
            if(!target) return missed+", it is gone";
            if(!target.gameObject.activeInHierarchy) return missed+", it is put away";
            var thing=target.GetComponentInParent<IInteractable>();
            var box=Shape(thing);
            var hull=Hull;
            float arm=Arm,height=EyeHeight;
            int stands=0,far=0;
            var met=new Dictionary<string,int>();
            var inside=new HashSet<string>();
            string first="";
            bool on=hull.enabled;
            hull.enabled=false;
            Physics.SyncTransforms();
            try
            {
                foreach(float ring in rings)
                    for(int a=0;a<24;a++)
                    {
                        var way=Quaternion.Euler(0,a*15,0)*Vector3.forward;
                        float edge=1/Mathf.Max(Mathf.Abs(way.x)/Mathf.Max(box.extents.x,.01f),Mathf.Abs(way.z)/Mathf.Max(box.extents.z,.01f));
                        if(!Stand(box.center+way*(edge+ring),box,out var foot)) continue;
                        stands++;
                        var eye=foot+Vector3.up*height;
                        string name="nothing";
                        if(Physics.Raycast(new Ray(eye,(box.center-eye).normalized),out var hit,arm)) name=Whole(hit.collider);
                        else if(Vector3.Distance(eye,box.center)>arm) { far++; continue; }
                        met.TryGetValue(name,out int n);
                        met[name]=n+1;
                        if(n==0 && hit.collider)
                        {
                            // In the frame of the thing it belongs to: easier to find in the prefab.
                            var frame=target.GetComponentInParent<WorldPoi>() is WorldPoi site && site ? site.transform : hit.collider.transform.root;
                            first+=FormattableString.Invariant($", from {frame.InverseTransformPoint(foot):0.00} it is met at {frame.InverseTransformPoint(hit.point):0.00}, the thing at {frame.InverseTransformPoint(box.center):0.00}");
                        }
                    }
                int m=Physics.OverlapBoxNonAlloc(box.center,box.extents,around,Quaternion.identity,~0,QueryTriggerInteraction.Collide);
                for(int i=0;i<m;i++) if(around[i].GetComponentInParent<IInteractable>()!=thing) inside.Add(Whole(around[i]));
            }
            finally { hull.enabled=on; }
            string ground=State.Ground(box.center,out var floor) ? FormattableString.Invariant($"{box.min.y-floor.y:0.00} to {box.max.y-floor.y:0.00} over the ground") : "no ground";
            return missed+", "+FormattableString.Invariant($"at {box.center.x:0.0} {box.center.y:0.0} {box.center.z:0.0}, {box.size.x:0.00} x {box.size.y:0.00} x {box.size.z:0.00} m, {ground}, arm {arm:0.0}, eyes {height:0.00}, ")+
                $"{stands} of {rings.Length*24} places to stand, {far} too far, the ray meets {string.Join(", ",met.OrderByDescending(p=>p.Value).Take(4).Select(p=>p.Key+" x"+p.Value))}; it touches {(inside.Count==0 ? "nothing" : string.Join(", ",inside.Take(5)))}{first}";
        }

        static string Whole(Collider c)
        {
            string name=c.name;
            var t=c.transform.parent;
            for(int i=0;i<3 && t;i++,t=t.parent) name=t.name+"/"+name;
            return name+(c.isTrigger ? " (trigger)" : "");
        }

        bool Grab(string what,Component target)
        {
            bool done=Press(target);
            return Check(what,done,done ? target ? target.transform.position.ToString("0.0") : "taken" : Why(target));
        }

        string missed="";
        // Walks up, looks at it, presses E. Everything a player does, in one moment.
        bool Press(Component target)
        {
            missed="no place to reach it from";
            if(!target || Reach(target,out var spot)==0) return false;
            var thing=target.GetComponentInParent<IInteractable>();
            Warp(spot.foot);
            Look(spot.aim);
            var eye=Eye.transform;
            if(Focus()!=thing)
            {
                // The head bobs by a centimetre or two.
                bool hit=false;
                for(int i=0;i<8 && !hit;i++)
                {
                    Look(spot.aim+Quaternion.Euler(0,0,i*45)*Vector3.right*.05f);
                    hit=Focus()==thing;
                }
                if(!hit)
                {
                    Look(spot.aim);
                    missed=Physics.Raycast(new Ray(eye.position,eye.forward),out var other,Arm) ?
                        FormattableString.Invariant($"standing there he looks at {Whole(other.collider)}, {other.distance:0.00} m away") : "standing there he looks at nothing";
                    missed+=FormattableString.Invariant($" (feet {Feet:0.00} for {spot.foot:0.00}, eye {eye.position:0.00}, looks along {eye.forward:0.00} to {spot.aim:0.00}, {Vector3.Distance(eye.position,spot.aim):0.00} m)");
                    return false;
                }
            }
            missed="E did nothing";
            thing.Interact(Me.gameObject);
            return true;
        }

        WorldDevice Device(string id) => State.devices.TryGetValue(id,out var d) ? d : null;

        void Use(string id)
        {
            var d=Device(id);
            Need("there is a "+id,d);
            bool done=Press(d);
            Need("E reaches "+id,done,done ? d.transform.position.ToString("0.0") : Why(d));
        }

        // The text under the crosshair. It is cached for a moment, so ask somebody else first.
        string Ask(string id) => Device(id) ? Ask(Device(id)) : "";
        string Ask(WorldDevice d)
        {
            State.Prompt(State.devices.Values.First(o=>o!=d));
            string text=d.GetInteractionPrompt() ?? "";
            English("prompt of "+d.id,text);
            return text;
        }

        // --- pockets ------------------------------------------------------------------------------------------

        static bool Named(LootItem item,string prefab) => item && item.name.StartsWith(prefab,StringComparison.Ordinal);
        int Count(string prefab) { int n=0; for(int i=0;i<PlayerInventory.SlotCount;i++) if(Named(Bag.GetSlot(i),prefab)) n+=Bag.GetSlot(i).StackCount; return n; }
        bool Pick(string prefab)
        {
            for(int i=0;i<PlayerInventory.SlotCount;i++)
                if(Named(Bag.GetSlot(i),prefab)) { Bag.SelectSlot(i); return true; }
            return false;
        }
        bool FreeHand()
        {
            if(Bag.Stowed && !Bag.Carried) return true;
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(!Bag.GetSlot(i)) { Bag.SelectSlot(i); return true; }
            return false;
        }
        void EmptyPockets() { for(int i=0;i<PlayerInventory.SlotCount;i++) Bag.ServerConsume(i); if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms); }

        // Made by the campaign like every parcel, picked up by the player like every parcel.
        LootItem Hold(string prefab,int count=1)
        {
            Need("the catalogue has "+prefab,State.TestPrefabs.ContainsKey(prefab));
            if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms);
            if(!FreeHand()) Bag.ServerConsume(Bag.SelectedSlotIndex);
            var item=State.TestGive(prefab,Feet+Me.transform.forward*.7f,count);
            item.Interact(Me.gameObject);
            // What is heavy lies in the arms and in no pocket.
            bool heavy=CampaignRules.Heavy(prefab);
            Need(prefab+" is in the hand",heavy ? Bag.Carried && Bag.Carried.Prefab==prefab : Pick(prefab));
            return heavy ? Bag.Carried : Bag.SelectedItem;
        }

        // --- walking --------------------------------------------------------------------------------------------

        HuntRoutes routes;
        // Points of the mesh near by, the nearest first. The nearest of all may lie behind the wall of the house, or beyond the wire.
        List<Vector3> Footholds(Vector3 of)
        {
            var list=new List<Vector3>();
            var up=Vector3.up*1.2f;
            bool any=NavMesh.SamplePosition(of,out var first,3,NavMesh.AllAreas);
            if(any && (Flat(first.position,of)<.35f || Free(first.position+up,of+up))) list.Add(first.position);
            var more=new List<Vector3>();
            for(int i=0;i<48;i++)
            {
                var p=of+Quaternion.Euler(0,i*22.5f,0)*Vector3.forward*(i<16 ? .7f : i<32 ? 1.2f : 1.9f);
                if(NavMesh.SamplePosition(p,out var hit,.5f,NavMesh.AllAreas) && Free(hit.position+up,of+up)) more.Add(hit.position);
            }
            foreach(var p in more.OrderBy(p=>Flat(p,of)))
                if(list.Count<8 && list.All(o=>Flat(o,p)>.45f)) list.Add(p);
            if(list.Count==0 && any) list.Add(first.position);
            return list;
        }

        // Over the mesh itself, piece by piece: one search only looks at so many triangles and then gives the nearest point it has found.
        bool Straight(Vector3 at,Vector3 to,List<Vector3> corners)
        {
            var path=new NavMeshPath();
            for(int i=0;i<24;i++)
            {
                if(!NavMesh.CalculatePath(at,to,NavMesh.AllAreas,path) || path.corners.Length<2) break;
                corners.AddRange(path.corners.Skip(1));
                if(path.status==NavMeshPathStatus.PathComplete) return true;
                var end=path.corners[^1];
                if(Flat(end,to)>Flat(at,to)-3) break;
                at=end;
            }
            corners.Clear();
            return false;
        }

        bool Route(Vector3 from,Vector3 to,List<Vector3> corners)
        {
            corners.Clear();
            routes??=new HuntRoutes(State.Grid);
            var legs=new List<Vector3>();
            List<Vector3> starts=Footholds(from),ends=Footholds(to);
            if(starts.Count==0 || ends.Count==0) return false;
            Vector3 at=default;
            // Beside a bench the nearest point of the mesh can be an island between the furniture. Then the next one.
            bool planned=false;
            foreach(var start in starts)
                foreach(var end in ends.Take(3))
                    if(!planned && routes.Plan(start,end,legs)) { planned=true; at=start; }
            // The planner is made for the wolf. Where he does not go a man may still get through.
            if(!planned) return Straight(starts[0],ends[0],corners);
            var path=new NavMeshPath();
            foreach(var leg in legs)
            {
                if(!NavMesh.CalculatePath(at,leg,NavMesh.AllAreas,path) || path.corners.Length==0) return false;
                corners.AddRange(path.corners.Skip(1));
                at=leg;
            }
            return true;
        }

        // On his own feet, against every collider on the way.
        IEnumerator Walk(string what,Vector3 goal,float within=1.2f,float pace=4,float seconds=300,Action each=null)
        {
            var corners=new List<Vector3>();
            Need(what+": there is a path",Route(Feet,goal,corners),$"{Feet:0.0} to {goal:0.0}");
            yield return Follow(what,corners,within,pace,seconds,each);
        }

        IEnumerator Follow(string what,List<Vector3> corners,float within,float pace,float seconds,Action each=null)
        {
            float time=0,check=0,length=0;
            int stuck=0,side=1;
            var last=Feet;
            for(int i=0;i<corners.Count;i++)
            {
                while(Flat(Feet,corners[i])>(i==corners.Count-1 ? within : .45f))
                {
                    var way=corners[i]-Feet;
                    way.y=0;
                    way.Normalize();
                    if(stuck>0) way=(way+Vector3.Cross(Vector3.up,way)*side*Mathf.Min(2,stuck*.8f)).normalized;
                    Me.transform.rotation=Quaternion.RotateTowards(Me.transform.rotation,Quaternion.LookRotation(way),540*Time.deltaTime);
                    if(Hull.enabled) Hull.Move((way*pace*Me.SpeedMultiplier+Vector3.down*3)*Time.deltaTime);
                    each?.Invoke();
                    time+=Time.deltaTime;
                    check+=Time.deltaTime;
                    if(check>=.8f)
                    {
                        float moved=Flat(last,Feet);
                        length+=moved;
                        if(moved<pace*check*.18f) { stuck++; side=-side; } else stuck=0;
                        last=Feet;
                        check=0;
                    }
                    if(stuck>9 || time>seconds)
                    {
                        Check(what,false,$"stuck at {Feet:0.0} on the way to {corners[i]:0.0}, {length:0} m walked in {time:0} s");
                        throw new Halt(what);
                    }
                    yield return null;
                }
                // A blocked corner that was passed by a metre is not worth going back.
                stuck=0;
            }
            Check(what,true,$"{length:0} m in {time:0} s");
        }

        bool Standing(out string why)
        {
            var p=Feet;
            float ground=State.Ground(p,out var floor) ? floor.y : float.NaN;
            why=FormattableString.Invariant($"feet {p.x:0.0} {p.y:0.00} {p.z:0.0}, ground {ground:0.00}, grounded {Me.IsGrounded}");
            return Me.IsGrounded && !(p.y<ground-.35f) && !(p.y>ground+14);
        }
    }
}
