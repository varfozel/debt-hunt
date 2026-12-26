using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Random=System.Random;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // How it feels to move, in numbers, and whether anybody can get stuck. Everything here goes through the keys of the game.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Move()
        {
            Quick(1/60f);
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the game listens to the keys of the test",60,Keyboard());
            foreach(int rate in new[]{60,30,144})
            {
                yield return Chapter(rate+" frames a second");
                yield return Do($"{rate}: pace",300,At(rate,Paces()));
                yield return Do($"{rate}: jumps",300,At(rate,Jumps()));
                yield return Do($"{rate}: falls",300,At(rate,Falls()));
                yield return Do($"{rate}: slopes",300,At(rate,Slopes()));
                yield return Do($"{rate}: steps",300,At(rate,Stairs()));
                yield return Do($"{rate}: walls",300,At(rate,Walls()));
                yield return Do($"{rate}: over and under",600,At(rate,Obstacles()));
            }
            yield return Chapter("what it adds up to");
            yield return Do("the same at every frame rate",10,SameAtAnyRate());
            yield return Do("breath",120,At(60,Breath()));
            yield return Do("back to the ground",60,Down());
            yield return Do("porch and cabin on foot",300,Porch());
            yield return Do("through every door",900,Thresholds());
            yield return Do("the ladder",300,Ladder());
            yield return Do("the cart on a slope",600,CartOnSlope());
            yield return Do("mud",120,Muddy());
            yield return Do("the keys of the pages",120,PageKeys());
            yield return Do("never over these",600,Never());
            yield return Do("summary",10,Summary());
        }

        // Every place, door, window and fence on foot, on one long day. The days, the roads and the hammering on the keys are in WalkDays.
        IEnumerable<Step> Walk()
        {
            Quick();
            frames=30;
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the game listens to the keys of the test",60,Keyboard());
            looks=true;
            // Nobody pays here, and a campaign that is lost holds everybody's feet: the clock stands. On the first morning the game winds it itself.
            yield return Must("day 2",300,Tomorrow());
            Day.SetPaused(true);
            int day=Day.CurrentDay;
            string only=Argument("-dhplace");                           // "-dhplace Radio": one kind of place and nothing else
            foreach(var site in session.Grid.locations.Where(l=>l && (only==null || l.kind.ToString()==only)).ToArray())
            {
                string name=CampaignState.PlaceName(site.kind);
                yield return Do($"{name}: once around",900,Round(site,name));
                yield return Do($"{name}: what he climbs over",900,Climbs(site,name));
                yield return Do($"{name}: how high he gets",900,Goat(site,name));
            }
            if(only!=null) yield break;
            yield return Do("through every door",900,Thresholds());
            yield return Do("through the windows",600,Windows());
            yield return Do("fences, logs and rocks in the forest",1200,ForestClimbs());
            yield return Do("the edge of the forest",600,Rim());
            yield return Do("summary",10,Summary());
            Check("the clock stood still all the time",Day.IsPaused && Day.CurrentDay==day,$"day {Day.CurrentDay}, it was {day}",false);
        }

        // Six days and nights on foot, each payment made at the cash box with the key, up to the card at the end. Every day has its share of the
        // places and of the roads, every night somebody who hammers on the keys: as the days change the world, so does what stands in his way.
        IEnumerable<Step> WalkDays()
        {
            Quick();
            frames=30;
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the game listens to the keys of the test",60,Keyboard());
            looks=true;
            State.TestStill=true;
            var sites=session.Grid.locations.Where(l=>l).ToArray();
            for(int day=1;day<=CampaignRules.Nights;day++)
            {
                int d=day;
                if(day>1) yield return Must($"day {day}",300,WalkDawn(day));
                if(CampaignRules.IsVisit(day)) yield return Must($"day {day}: he pays the collector",300,WalkPays(day));
                Day.SetPaused(true);
                for(int i=day-1;i<sites.Length;i+=CampaignRules.Nights)
                {
                    string name=CampaignState.PlaceName(sites[i].kind);
                    yield return Do($"day {day}: {name}, once around",900,Round(sites[i],name));
                }
                yield return Do($"day {day}: its roads, running",900,Roads(true,n=>n%CampaignRules.Nights==d-1));
                yield return Do($"day {day}: its roads, walking",900,Roads(false,n=>n%CampaignRules.Nights==d-1));
                yield return Must($"night {day}",60,WalkDusk(day));
                yield return Do($"night {day}: wild keys",900,Wild(240,(day-1)*8));
            }
            yield return Must("the last morning",300,WalkDawn(CampaignRules.LastMorning));
            yield return Must("the last morning: he pays the collector",300,WalkPays(CampaignRules.LastMorning));
            yield return Must("home",60,WalkHome());
            looks=false;                                                 // the end leaves the forest and comes back
            yield return Do("the card at the end",900,Ending(GameManager.RunState.Extracted));
        }

        IEnumerator WalkDusk(int day)
        {
            guarded=true;
            Inside();
            Day.ForceStartNight();
            yield return Frames(6);
            Need("it is night",Day.IsNight && Day.CurrentDay==day,$"day {Day.CurrentDay}");
            Day.SetPaused(true);
            State.TestQuiet();
            Hunt.Calm();
        }

        IEnumerator WalkDawn(int day)
        {
            guarded=true;
            Inside();
            Day.SetPaused(false);
            Day.ForceStartNextDay();
            yield return Frames(6);
            Need("it is morning",!Day.IsNight && Day.CurrentDay==day,$"day {Day.CurrentDay}");
            Need("the campaign goes on",State.Live,Bank.CurrentRunState);
            EmptyPockets();
            Unbitten();
        }

        // What is due lies in the cash box, and he hands it over himself: to the box, with the key E. Then the visit is waited for.
        IEnumerator WalkPays(int day)
        {
            int due=State.DueNow,paid=State.PaidIn;
            Need("something is due",due>0,due);
            Money(due);
            yield return Collector();
            Need("he has not left without his money",State.Collector==CampaignState.Call.Waiting,State.Collector);
            yield return PressE(Device(State.Home.Socket("pay")));
            yield return Until("the payment is made",5,()=>State.PaidIn==paid+due,()=>$"{State.PaidIn} of {paid+due} paid in, ${Bank.CurrentMoney} in the box, the prompt says {Ask(State.Home.Socket("pay"))}");
            if(day>=CampaignRules.LastMorning) yield break;
            yield return HeLeaves();
            Need("no strike, and it goes on",State.Strikes==0 && State.Live,$"{State.Strikes} strikes, {Bank.CurrentRunState}");
        }

        IEnumerator WalkHome()
        {
            yield return Until("the debt is paid, and he is asked",20,()=>Bank.CurrentRunState==GameManager.RunState.DebtPaidDecision,()=>Bank.CurrentRunState);
            State.Decide(false);
            yield return Frames(3);
        }

        // What he was looking at when something failed: the place, the way, what touches him.
        bool looks;
        string regard="";
        string SawLast()
        {
            if(!looks || !session || !session.Playing || !Me) return "";
            string beside=string.Join(", ",Touching());
            return $" [day {Day.CurrentDay}{(Day.IsNight ? " at night" : "")}, he stands at {Spot3(Feet)}{(beside.Length>0 ? " beside "+beside : "")}, last looked at: {(regard.Length>0 ? regard : "nothing yet")}]";
        }

        // Only the edge of the map. With --seed, because the world of the first screen is baked into the scene and shows changes of the generator late.
        IEnumerable<Step> Edge()
        {
            Quick();
            frames=30;
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the game listens to the keys of the test",60,Keyboard());
            if(Argument("-dhroom")!=null) yield return Do("where a person fits into the cabin",120,RoomMap());
            yield return Do("the ground is missing for a moment",120,GroundGone());
            yield return Do("where thrown things come down",300,ThrownAround());
            yield return Do("the edge of the forest",900,Rim());
        }

        // Thousands of throws around all places, only reckoned: nothing may end where nobody can pick it up again.
        IEnumerator ThrownAround()
        {
            var way=typeof(CampaignState).GetMethod("Way",BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance);
            Need("the flight of a thing can be reckoned",way!=null);
            var thing=State.TestPrefabs["Loot_GoldBar"];
            var dice=new System.Random(report.seed+5);
            int thrown=0,lost=0,high=0,told=0;
            Lamp(false);
            foreach(var site in State.Grid.locations.OrderBy(s=>s.name,StringComparer.Ordinal))
            {
                int stands=0;
                for(int k=0;k<240 && stands<40;k++)
                {
                    float a=(float)dice.NextDouble()*6.283f,r=Mathf.Sqrt((float)dice.NextDouble())*(site.radius+18);
                    var p=site.transform.position+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*r;
                    if(!State.Ground(p,out var floor) || !Footing(floor,out var foot)) continue;
                    stands++;
                    Warp(foot,dice.Next(360));
                    for(int i=0;i<24;i++)
                    {
                        var aim=Quaternion.Euler(dice.Next(-30,50),dice.Next(360),0)*Vector3.forward;
                        float power=i%2==0 ? 8 : 13;
                        var call=new object[]{Bag,thing,Eye.transform.position,aim,power,null,null};
                        var end=(Vector3)way.Invoke(way.IsStatic ? null : State,call);
                        thrown++;
                        bool under=State.Ground(end,out var soil) && end.y<soil.y-.4f;
                        if(under) lost++;
                        else if(end.y>soil.y+6) high++;
                        if(under && told++<6) Note($"{site.name}: from {Spot3(foot)} it ends {soil.y-end.y:0.0} m under the ground at {Spot3(end)}: {Flight(Eye.transform.position,aim,power)}");
                    }
                    if(stands%10==0) yield return null;
                }
            }
            Measure("throws",thrown,"");
            Measure("throws that end high up",high,"");
            Check("nothing that is thrown ends under the ground",lost==0,$"{lost} of {thrown}",false);
        }

        // The same way once more, with the names of what it touches.
        string Flight(Vector3 p,Vector3 aim,float power)
        {
            var told=new List<string>();
            var v=aim*power+Vector3.up*power*.25f;
            for(int i=1;i<=90 && told.Count<6;i++)
            {
                var step=v*.03f;
                if(Physics.Raycast(p,step.normalized,out var hit,step.magnitude+.12f,~0,QueryTriggerInteraction.Ignore) && !Mine(hit.collider))
                {
                    p=hit.point+hit.normal*.13f;
                    told.Add(FormattableString.Invariant($"{Whole(hit.collider)} at {hit.point:0.0} normal {hit.normal:0.0}"));
                    v=Vector3.Reflect(v,hit.normal)*.32f;
                }
                else p+=step;
                v+=Vector3.down*(16.5f*.03f);
            }
            return string.Join(", then ",told);
        }

        // For the report, only with "-dhroom": the floor of the cabin from above, the door side is down. A dot is a place where a body has room, a letter
        // is what keeps it out there.
        IEnumerator RoomMap()
        {
            var home=State.Home.transform;
            var door=Device(State.Home.Socket("door"));
            var bunk=Device(State.Home.Socket("bunk"));
            var hull=Hull;
            Note(FormattableString.Invariant($"cabin at {home.position:0.00}, {home.eulerAngles.y:0} degrees; door {home.InverseTransformPoint(door.ClosedAt):0.00}, inward {home.InverseTransformDirection(door.Inward):0.00}; ")+
                FormattableString.Invariant($"bunk {home.InverseTransformPoint(bunk.transform.position):0.00}; body {hull.radius:0.00} x {hull.height:0.00}, step {hull.stepOffset:0.00}, skin {hull.skinWidth:0.00}"));
            foreach(bool open in new[]{false,true})
            {
                if(door.opened!=open) Use(door.id);
                yield return Wait(1.5f);
                Physics.SyncTransforms();
                var names=new List<string>();
                Note(open ? "the door is open" : "the door is shut");
                for(float z=-3.4f;z<4.2f;z+=.1f)
                {
                    var row=new System.Text.StringBuilder();
                    for(float x=3.6f;x>-3.6f;x-=.1f)
                    {
                        var p=home.TransformPoint(x,0,z);
                        float y=float.NegativeInfinity;
                        int n=Physics.RaycastNonAlloc(new Vector3(p.x,home.position.y+1.1f,p.z),Vector3.down,floors,2.4f,~0,QueryTriggerInteraction.Ignore);
                        for(int i=0;i<n;i++) if(floors[i].normal.y>.65f && floors[i].point.y>y && floors[i].point.y<home.position.y+.55f && !Mine(floors[i].collider)) y=floors[i].point.y;
                        if(float.IsInfinity(y)) { row.Append('?'); continue; }
                        float r=hull.radius;
                        int m=Physics.OverlapCapsuleNonAlloc(new Vector3(p.x,y+r+hull.stepOffset,p.z),new Vector3(p.x,y+hull.height-r,p.z),r,around,~0,QueryTriggerInteraction.Ignore);
                        string what="";
                        for(int i=0;i<m && what=="";i++) if(!Mine(around[i])) what=around[i].name;
                        if(what=="") { row.Append('.'); continue; }
                        if(!names.Contains(what)) names.Add(what);
                        row.Append((char)('A'+names.IndexOf(what)%58));
                    }
                    Note(row.ToString());
                }
                Note(string.Join(", ",names.Select((n,i)=>(char)('A'+i%58)+" "+n)));
            }
        }

        // It has happened at a start on a busy PC: the forest stands, but for a while the physics knows nothing of its ground.
        IEnumerator GroundGone()
        {
            guarded=true;
            Hunt.Calm();
            Vector3 foot=default;
            bool bare=false;
            for(int k=0;k<24 && !bare;k++)
                bare=Footing(State.Home.transform.position+Quaternion.Euler(0,k*15,0)*Vector3.forward*36,out foot) && State.Ground(foot,out var g) && Mathf.Abs(foot.y-g.y)<.05f;
            Need("there is bare ground",bare);
            Warp(foot);
            yield return Wait(.6f);
            Need("he stands on it",Standing(out var why),why);
            var ground=FindObjectsByType<TerrainCollider>(FindObjectsSortMode.None).Where(c=>c.enabled).ToArray();
            float start=Feet.y,deepest=0;
            bool waits=false;
            foreach(var c in ground) c.enabled=false;
            for(int i=0;i<60;i++)
            {
                yield return null;
                deepest=Mathf.Max(deepest,start-Feet.y);
                waits|=!Me.IsMovementEnabled;
            }
            foreach(var c in ground) c.enabled=true;
            Check("he waits for the ground",waits,$"{ground.Length} pieces of ground were gone for 60 frames");
            Check("he does not fall",deepest<.6f,$"{deepest:0.00} m");
            yield return Soon("he is free again",10,()=>Me.IsMovementEnabled);
            yield return Wait(.6f);
            Check("he stands as before",Standing(out why) && Flat(Feet,foot)<1,why);
            var from=Feet;
            CampaignKeys.Stick=Vector2.up;
            yield return Wait(1);
            CampaignKeys.Rest();
            Check("and he walks on",Flat(from,Feet)>1.5f,$"{Flat(from,Feet):0.0} m");
        }

        // --- what the test needs from the player ----------------------------------------------------------------

        static FieldInfo Inner(string name) => typeof(PlayerController).GetField(name,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
        static readonly FieldInfo planarField=Inner("planar"),fallField=Inner("velocity"),groundField=Inner("isGrounded"),breathField=Inner("currentStamina"),
            spentField=Inner("exhaustedTimer"),staggerField=Inner("stagger"),sinceGroundField=Inner("sinceGround"),sinceJumpField=Inner("sinceJump"),walkField=Inner("walkSpeed"),runField=Inner("runSpeed"),crouchField=Inner("crouchSpeed");
        static readonly MethodInfo vaultMethod=typeof(PlayerController).GetMethod("TryVault",BindingFlags.NonPublic|BindingFlags.Instance);
        float WalkPace => (float)walkField.GetValue(Me);
        float RunPace => (float)runField.GetValue(Me);
        float CrouchPace => (float)crouchField.GetValue(Me);
        float Breathing { get => (float)breathField.GetValue(Me); set { breathField.SetValue(Me,value); spentField.SetValue(Me,0f); } }

        Transform course;
        // High above the forest nothing else is in the way.
        static readonly Vector3 Sky=new(0,420,0);
        int frames=60;
        readonly Dictionary<string,(string unit,float slack,Dictionary<int,float> at)> numbers=new();

        IEnumerator Keyboard()
        {
            Need("made with DHTEST, see tools/swap.sh",CampaignKeys.Listened);
            Need("the inner parts of the movement have their names",planarField!=null && fallField!=null && groundField!=null && breathField!=null &&
                spentField!=null && staggerField!=null && walkField!=null && runField!=null && crouchField!=null && vaultMethod!=null);
            CampaignKeys.Rest();
            CampaignKeys.On=true;
            Day.SetPaused(true);
            Hunt.Calm();
            yield return Wait(1);
            var from=Feet;
            CampaignKeys.Stick=Vector2.up;
            yield return Wait(.5f);
            CampaignKeys.Rest();
            yield return Wait(.5f);
            Need("W carries him forward",Flat(from,Feet)>.8f,Flat(from,Feet));
        }

        // A tap on Tab counts when the key comes up, because whoever holds it down wants the whole HUD and not the journal.
        IEnumerator PageKeys()
        {
            var hud=FindFirstObjectByType<CampaignHud>();
            var asks=typeof(CampaignHud).GetField("asking",BindingFlags.NonPublic|BindingFlags.Instance);
            Need("the HUD can be asked",hud && asks!=null);
            CampaignKeys.Rest();
            CampaignKeys.On=true;
            CampaignMenu.Close();
            yield return Frames(3);
            foreach(var (key,name) in new[]{(KeyCode.Tab,"Tab"),(KeyCode.Escape,"Esc")})
            {
                CampaignKeys.Strike(key);
                yield return Frames(4);
                Check($"a tap on {name} opens a page",CampaignMenu.Open);
                CampaignKeys.Strike(key);
                yield return Frames(4);
                Check($"the next tap on {name} closes it",!CampaignMenu.Open);
                Check($"{name}: time runs and he can walk",Time.timeScale>0 && Me.IsMovementEnabled,$"time {Time.timeScale}, may move {Me.IsMovementEnabled}");
                CampaignMenu.Close();
                yield return Frames(3);
            }
            CampaignKeys.Strike(KeyCode.Tab);
            CampaignKeys.Hold(KeyCode.Tab);
            for(float from=Time.unscaledTime;Time.unscaledTime<from+.5f;) yield return null;
            Check("Tab held down opens nothing",!CampaignMenu.Open);
            Check("the HUD shows all it has",(bool)asks.GetValue(hud));
            CampaignKeys.Hold(KeyCode.Tab,false);
            yield return Frames(4);
            Check("letting go opens nothing either",!CampaignMenu.Open);
            Check("and the HUD goes to rest again",!(bool)asks.GetValue(hud));
            CampaignKeys.Rest();
        }

        IEnumerator At(int rate,IEnumerator body)
        {
            frames=rate;
            Quick(1f/rate);
            // A step that was given up leaves its blocks behind.
            if(course) DestroyImmediate(course.gameObject);
            course=new GameObject("Course").transform;
            course.position=Sky;
            Block(new Vector3(0,-1,0),new Vector3(160,2,160));
            yield return null;
            while(body.MoveNext()) yield return body.Current;
        }

        // The step may end early, so every one cleans up what the one before has left.
        void Clear(bool floor=true)
        {
            CampaignKeys.Rest();
            for(int i=course.childCount-1;i>=(floor ? 1 : 0);i--) DestroyImmediate(course.GetChild(i).gameObject);
        }

        IEnumerator Down()
        {
            CampaignKeys.Rest();
            if(course) DestroyImmediate(course.gameObject);
            Quick(1/60f);
            Warp(Doorstep());
            yield return Wait(.5f);
            Check("back on the ground",Standing(out var why),why);
        }

        GameObject Block(Vector3 at,Vector3 size,Quaternion? turn=null,string name="Block")
        {
            var g=new GameObject(name);
            g.transform.SetParent(course,false);
            g.transform.localPosition=at;
            g.transform.localRotation=turn ?? Quaternion.identity;
            g.AddComponent<BoxCollider>().size=size;
            return g;
        }

        // Six sides and a round top would be too friendly. Logs of the forest are prisms, too.
        void Log(Vector3 at,float radius,float length)
        {
            for(int i=0;i<3;i++) Block(at,new Vector3(length,radius*1.1547f,radius*2),Quaternion.Euler(i*60,0,0),"Log");
        }

        IEnumerator Still(Vector3 local,float yaw=0)
        {
            CampaignKeys.Rest();
            Physics.SyncTransforms();
            Warp(Sky+local,yaw);
            Calmly();
            yield return Wait(.35f);
            Breathing=Me.MaxStamina;
        }
        void Calmly()
        {
            planarField.SetValue(Me,Vector3.zero);
            fallField.SetValue(Me,Vector3.zero);
            staggerField.SetValue(Me,0f);
            Breathing=Me.MaxStamina;
        }
        Vector3 Here => Feet-Sky;

        sealed class Trace
        {
            public readonly List<float> t=new(),v=new(),report=new();
            public readonly List<Vector3> at=new();
            public readonly List<bool> on=new();
            public float Last(float seconds)
            {
                float end=t[^1],sum=0;
                int n=0;
                for(int i=t.Count-1;i>=0 && t[i]>end-seconds;i--) { sum+=v[i]; n++; }
                return sum/Mathf.Max(1,n);
            }
            // Seconds from the first movement until it is that fast.
            public float Until(float speed)
            {
                int first=v.FindIndex(x=>x>.01f),i=first<0 ? -1 : v.FindIndex(first,x=>x>=speed);
                return i<0 ? float.PositiveInfinity : t[i]-(first>0 ? t[first-1] : 0);
            }
            public float Down(float speed) { int i=v.FindIndex(x=>x<=speed); return i<0 ? float.PositiveInfinity : t[i]; }
            public float OnGround => on.Count==0 ? 0 : on.Count(x=>x)/(float)on.Count;
        }

        IEnumerator Record(Trace r,float seconds,Func<bool> until=null)
        {
            var last=Feet;
            float time=0;
            while(time<seconds && !(until!=null && until()))
            {
                yield return null;
                time+=Time.deltaTime;
                r.t.Add(time);
                r.at.Add(Feet);
                r.v.Add(Flat(Feet,last)/Mathf.Max(.0001f,Time.deltaTime));
                r.report.Add(Me.CurrentHorizontalSpeed);
                r.on.Add(Me.IsGrounded);
                last=Feet;
            }
        }

        // The slack says how far two frame rates may lie apart.
        void Number(string name,float value,string unit,float slack)
        {
            if(!numbers.TryGetValue(name,out var n)) numbers[name]=n=(unit,slack,new Dictionary<int,float>());
            n.at[frames]=value;
            Measure($"{name} ({frames})",value,unit);
        }

        IEnumerator SameAtAnyRate()
        {
            foreach(var pair in numbers)
            {
                var n=pair.Value;
                if(n.at.Count<2) continue;
                float least=n.at.Values.Min(),most=n.at.Values.Max();
                Check("same at any frame rate: "+pair.Key,most-least<=n.slack,string.Join(", ",n.at.OrderBy(p=>p.Key).Select(p=>FormattableString.Invariant($"{p.Key}: {p.Value:0.###}")))+" "+n.unit,false);
            }
            yield break;
        }

        // --- pace -------------------------------------------------------------------------------------------------------

        IEnumerator Paces()
        {
            float walk=WalkPace,run=RunPace;
            var shift=new[]{KeyCode.LeftShift};
            var none=new KeyCode[0];
            var gaits=new (string name,Vector2 stick,KeyCode[] keys,float want,float rise,float stop)[]
            {
                ("walk",new(0,1),none,walk,.2f,.25f),
                ("run",new(0,1),shift,run,.75f,.42f),
                ("crouch",new(0,1),new[]{KeyCode.LeftControl},CrouchPace,.2f,.2f),
                ("backwards",new(0,-1),none,walk*.76f,.2f,.25f),
                ("sideways",new(1,0),none,walk*.92f,.2f,.25f),
                ("slanting",new(1,1),none,walk,.2f,.25f),
                ("running slanting",new(1,1),shift,run,.75f,.42f),
                ("backwards with Shift",new(0,-1),shift,walk*.76f,.2f,.25f),
                ("sideways with Shift",new(1,0),shift,walk*.92f,.2f,.25f)
            };
            foreach(var g in gaits)
            {
                yield return Still(new Vector3(0,0,-40));
                foreach(var key in g.keys) CampaignKeys.Hold(key);
                if(g.name=="crouch") yield return Wait(.5f);
                CampaignKeys.Stick=g.stick;
                var go=new Trace();
                yield return Record(go,1.7f);
                float top=go.Last(.4f),rise=go.Until(top*.95f);
                float reported=go.report[^1],height=Hull.height;
                var from=Feet;
                CampaignKeys.Stick=Vector2.zero;
                var halt=new Trace();
                yield return Record(halt,1.2f);
                float stop=halt.Down(.05f),glide=Flat(from,Feet);
                Number(g.name+", speed",top,"m/s",.08f);
                Number(g.name+", to full speed",rise,"s",.08f);
                Number(g.name+", to a stop",stop,"s",.08f);
                Number(g.name+", slides on for",glide,"m",.14f);
                Around(g.name+" is as fast as it says",top,g.want,g.want*.04f);
                Around(g.name+": the game knows its own speed",reported,top,.15f);
                Check(g.name+" starts without delay",rise<=g.rise+2f/frames,rise);
                Check(g.name+" stops when he wants",stop<=g.stop+2f/frames,stop);
                Check(g.name+" stays on the ground",go.OnGround>.99f,go.OnGround);
                if(g.name=="run")
                {
                    float at4=go.Until(walk*.97f),at7=go.Until(run*.95f);
                    Number("from a walk to a run",at7-at4,"s",.1f);
                }
                if(g.name=="crouch")
                {
                    Around("ducked he is low",height,1.2f,.03f);
                    CampaignKeys.Rest();
                    yield return Wait(.6f);
                    Around("and tall again",Hull.height,1.8f,.03f);
                }
            }
            CampaignKeys.Rest();
        }

        // How long he can run, and when he can again. The numbers belong to the rules: here it only counts whether he feels them.
        IEnumerator Breath()
        {
            const float drain=CampaignRules.StaminaDrain,gain=CampaignRules.StaminaGain;
            float full=CampaignRules.Stamina,want=full/drain;
            Around("full lungs, as the rules have them",Me.MaxStamina,full,.1);
            // More road than the usual floor has.
            float length=(want*1.4f+6)*RunPace;
            Block(new Vector3(0,-1,length*.5f+79),new Vector3(30,2,length));
            yield return Still(new Vector3(0,0,-70));
            CampaignKeys.Hold(KeyCode.LeftShift);
            CampaignKeys.Stick=Vector2.up;
            var r=new Trace();
            yield return Record(r,want*1.3f+4,()=>Me.IsExhausted);
            float ran=Flat(r.at[0],Feet);
            Check("he gets out of breath",Me.IsExhausted,$"{Me.CurrentStamina:0} left after {r.t[^1]:0.0} s");
            Measure("he runs for",r.t[^1],"s");
            Measure("he runs for",ran,"m");
            Around("as long as his breath should last",r.t[^1],want,want*.05+.3);
            // The user on the 26th: his breath was gone at once.
            Check("a run is worth something",r.t[^1]>12 && ran>80,FormattableString.Invariant($"{r.t[^1]:0.0} s, {ran:0} m"));
            // Out of breath he walks, whatever he holds, and then a new run starts by itself. That one must not be over after three steps.
            var again=new Trace();
            yield return Record(again,12,()=>Me.IsSprinting);
            Measure("he can run again after",again.t.Count>0 ? again.t[^1] : 0,"s");
            Check("holding the key he runs again by himself",Me.IsSprinting,Me.CurrentStamina);
            var second=new Trace();
            yield return Record(second,want,()=>!Me.IsSprinting);
            Measure("with the key still down he runs for another",second.t[^1],"s");
            Check("the second run is a run, too",second.t[^1]>=3 || Me.IsSprinting,FormattableString.Invariant($"{second.t[^1]:0.0} s"));
            CampaignKeys.Rest();
            float time=0,rest=full/gain+CampaignRules.StaminaPause+CampaignRules.StaminaSpent+1;
            while(Me.CurrentStamina<Me.MaxStamina-.5f && time<rest+5) { time+=Time.deltaTime; yield return null; }
            Measure("he is rested after",time,"s");
            Check("he recovers",time<rest,time);
        }

        // --- jumps --------------------------------------------------------------------------------------------------------

        sealed class Leap { public float height,length,air,cost; public bool left; }
        IEnumerator Hop(Leap jump,float runup)
        {
            yield return Wait(runup);
            float before=Me.CurrentStamina,floor=Feet.y;
            var from=Feet;
            CampaignKeys.Strike(KeyCode.Space);
            float time=0;
            while(time<.25f && Me.IsGrounded) { from=Feet; time+=Time.deltaTime; yield return null; }
            jump.left=!Me.IsGrounded;
            jump.cost=before-Me.CurrentStamina;
            while(!Me.IsGrounded && jump.air<4)
            {
                jump.height=Mathf.Max(jump.height,Feet.y-floor);
                jump.air+=Time.deltaTime;
                yield return null;
            }
            jump.length=Flat(from,Feet);
        }

        IEnumerator Jumps()
        {
            foreach(var (name,stick,key,want) in new (string,Vector2,KeyCode,float)[]
            {
                ("a jump on the spot",default,KeyCode.None,.87f),
                ("a jump from walking",Vector2.up,KeyCode.None,.87f),
                ("a jump from running",Vector2.up,KeyCode.LeftShift,.87f),
                ("a ducked jump",default,KeyCode.LeftControl,.46f)
            })
            {
                yield return Still(new Vector3(0,0,-40));
                if(key!=KeyCode.None) CampaignKeys.Hold(key);
                CampaignKeys.Stick=stick;
                var jump=new Leap();
                yield return Hop(jump,1);
                Check(name+" leaves the ground",jump.left);
                Number(name+", height",jump.height,"m",.06f);
                Number(name+", in the air",jump.air,"s",.07f);
                if(stick!=default) Number(name+", length",jump.length,"m",.3f);
                Around(name+" is high enough",jump.height,want,.07f);
            }
            yield return Still(new Vector3(0,0,-40));
            var one=new Leap();
            Breathing=60;
            yield return Hop(one,0);
            Around("a jump costs breath",one.cost,9,1.2f);
            yield return Still(new Vector3(0,0,-40));
            var tired=new Leap();
            Breathing=5;
            yield return Hop(tired,0);
            Number("a tired jump, height",tired.height,"m",.06f);
            Around("a tired jump is low",tired.height,.46f,.07f);

            // A moment of grace behind an edge, and a moment of memory before the landing.
            Block(new Vector3(0,1,0),new Vector3(6,2,20));
            foreach(var (after,want) in new[]{(.06f,true),(.2f,false)})
            {
                yield return Still(new Vector3(0,2,7));
                CampaignKeys.Stick=Vector2.up;
                float time=0;
                while(Me.IsGrounded && time<3) { time+=Time.deltaTime; yield return null; }
                for(float t=1f/frames;t<after-1f/frames;t+=Time.deltaTime) yield return null;
                float before=Here.y,edge=Here.z;
                CampaignKeys.Strike(KeyCode.Space);
                float top=before;
                string felt="";
                for(float t=0;t<.35f;t+=Time.deltaTime)
                {
                    yield return null;
                    top=Mathf.Max(top,Here.y);
                    if(felt=="") felt=FormattableString.Invariant($"{sinceGroundField.GetValue(Me):0.000} s off the ground, {sinceJumpField.GetValue(Me):0.00} s since the last jump, on the ground {Me.IsGrounded}");
                }
                Check(want ? "a jump a moment behind the edge still counts" : "but nobody jumps in the air",top>before+.2f==want,
                    FormattableString.Invariant($"{after*1000:0} ms behind it, {top-before:0.00} m higher, z {edge:0.00}, {felt}"));
            }
            foreach(var (ahead,want) in new[]{(.09f,true),(.26f,false)})
            {
                yield return Still(new Vector3(20,0,0));
                Warp(Sky+new Vector3(20,1.6f,0));
                Calmly();
                float fall=Mathf.Sqrt(2*1.6f/20);
                for(float t=0;t<fall-ahead;t+=Time.deltaTime) yield return null;
                CampaignKeys.Strike(KeyCode.Space);
                yield return Wait(ahead+.02f);
                float top=0;
                for(float t=0;t<.4f;t+=Time.deltaTime) { yield return null; top=Mathf.Max(top,Here.y); }
                Check(want ? "Space just before the landing is not forgotten" : "Space long before it is",top>.3f==want,FormattableString.Invariant($"{ahead*1000:0} ms before, {top:0.00} m"));
            }
            // Holding the key is one jump, not a pogo stick.
            yield return Still(new Vector3(20,0,0));
            CampaignKeys.Hold(KeyCode.Space);
            CampaignKeys.Strike(KeyCode.Space);
            int hops=0;
            bool on=true;
            for(float t=0;t<2.5f;t+=Time.deltaTime) { yield return null; if(on && !Me.IsGrounded) hops++; on=Me.IsGrounded; }
            Same("one key, one jump",hops,1);
            Clear();
        }

        // --- falls ----------------------------------------------------------------------------------------------------------

        IEnumerator Falls()
        {
            foreach(var (drop,hearts) in new[]{(.3f,0),(1f,0),(2f,0),(3f,0),(4f,0),(5f,0),(6.4f,1),(10f,1)})
            {
                yield return Still(new Vector3(0,0,0));
                if(Body.CurrentHearts<Body.MaxHearts) Body.Heal(Body.MaxHearts);
                yield return Until("nothing protects him from the last fall any more",6,()=>!Body.IsInvulnerable);
                int before=Body.CurrentHearts;
                Warp(Sky+Vector3.up*drop);
                Calmly();
                CampaignKeys.Stick=Vector2.up;
                float time=0;
                yield return Frames(2);                                   // the controller still remembers the ground he stood on
                while(!Me.IsGrounded && time<4) { time+=Time.deltaTime; yield return null; }
                var r=new Trace();
                yield return Record(r,2.4f);
                float back=r.Until(WalkPace*.95f);
                string name=FormattableString.Invariant($"a fall of {drop:0.#} m");
                Number(name+", walks again after",back,"s",.12f);
                Same(name+" costs",before-Body.CurrentHearts,hearts);
                if(drop<=2) Check(name+" is nothing",back<=.35f+2f/frames,back);
            }
            // The last heart is never lost that way.
            for(int i=0;i<Body.MaxHearts+1;i++)
            {
                yield return Still(new Vector3(0,0,0));
                yield return Until("he can be hurt again",6,()=>!Body.IsInvulnerable);
                Warp(Sky+Vector3.up*12);
                Calmly();
                yield return Wait(1.6f);
            }
            Check("a fall alone does not kill",!Body.IsDead && Body.CurrentHearts==1,$"{Body.CurrentHearts} hearts, dead {Body.IsDead}");
            Body.Heal(Body.MaxHearts);
            Clear();
        }

        // --- slopes -----------------------------------------------------------------------------------------------------------

        void Ramp(float x,float degrees,float length,float wide=5)
        {
            var way=Quaternion.Euler(-degrees,0,0)*Vector3.forward;
            var up=Quaternion.Euler(-degrees,0,0)*Vector3.up;
            Block(new Vector3(x,0,0)+way*(length*.5f-1)-up*.5f,new Vector3(wide,1,length+2),Quaternion.Euler(-degrees,0,0),"Ramp");
            var top=way*length;
            Block(new Vector3(x,top.y-.5f,top.z+3),new Vector3(wide,1,6.02f),null,"Ramp top");
        }

        IEnumerator Slopes()
        {
            var steep=new[]{10f,20,30,35,45,50,55,65};
            const float length=16;
            for(int i=0;i<steep.Length;i++) Ramp(i*8-28,steep[i],length);
            for(int i=0;i<steep.Length;i++)
            {
                float degrees=steep[i],x=i*8-28;
                float rise=Mathf.Sin(degrees*Mathf.Deg2Rad)*length;
                string name=FormattableString.Invariant($"slope of {degrees:0}");
                foreach(bool run in new[]{false,true})
                {
                    if(run && degrees is not (20 or 30 or 45)) continue;
                    string how=run ? ", running" : "";
                    yield return Still(new Vector3(x,0,-2.5f));
                    if(run) CampaignKeys.Hold(KeyCode.LeftShift);
                    CampaignKeys.Stick=Vector2.up;
                    yield return Wait(1.6f);                              // the foot of the ramp is behind him
                    var up=new Trace();
                    yield return Record(up,run ? .7f : 1.2f);
                    float highest=Here.y;
                    if(degrees<=45)
                    {
                        float along=up.Last(.5f)/Mathf.Cos(degrees*Mathf.Deg2Rad);
                        Number(name+how+", up",along,"m/s",.25f);
                        Check(name+how+": he gets up",along>(run ? RunPace : WalkPace)*.6f,along);
                        Check(name+how+": his feet stay on it",up.OnGround>.97f,up.OnGround);
                    }
                    else
                    {
                        // Legs, then jumps. Neither may carry him up a wall of earth.
                        for(float t=0;t<4;t+=Time.deltaTime) { if(Me.IsGrounded) CampaignKeys.Strike(KeyCode.Space); yield return null; highest=Mathf.Max(highest,Here.y); }
                        Number(name+", highest point with jumps",highest,"m",3);
                        if(degrees>=55) Check(name+": nobody climbs it",highest<Mathf.Min(rise-.5f,3.2f),highest);
                    }
                    if(degrees>45) continue;
                    // Down again, facing the valley.
                    yield return Still(new Vector3(x,rise,Mathf.Cos(degrees*Mathf.Deg2Rad)*length+2.5f),180);
                    if(run) CampaignKeys.Hold(KeyCode.LeftShift);
                    CampaignKeys.Stick=Vector2.up;
                    float wait=0;
                    while(Here.y>rise-.6f && wait<4) { wait+=Time.deltaTime; yield return null; }
                    var down=new Trace();
                    yield return Record(down,4,()=>Here.y<.5f);
                    float slip=down.v.Count>0 ? down.v.Average()/Mathf.Cos(degrees*Mathf.Deg2Rad) : 0;
                    Number(name+how+", down",slip,"m/s",.3f);
                    Check(name+how+": no hopping on the way down",down.OnGround>.97f,FormattableString.Invariant($"{down.OnGround*100:0} % of the time on the ground"));
                }
                // Standing on it.
                float half=length*.5f;
                var middle=new Vector3(x,Mathf.Sin(degrees*Mathf.Deg2Rad)*half,Mathf.Cos(degrees*Mathf.Deg2Rad)*half);
                // On something too steep to stand on he arrives from above.
                yield return Still(degrees>45 ? middle+Vector3.up*1.2f : middle);
                var stood=Feet;
                yield return Wait(3);
                float drift=degrees>45 ? Flat(Sky+middle,Feet) : Vector3.Distance(stood,Feet);
                Number(name+", standing for 3 s he drifts",drift,"m",degrees>45 ? 8 : .05f);
                if(degrees<=45) Check(name+": he stands",drift<.06f,drift);
                if(degrees>=55) Check(name+": nobody stands there",drift>1,$"{drift:0.0} m from where he fell on it, {Here}");
            }
            Clear();
        }

        // --- steps --------------------------------------------------------------------------------------------------------------

        IEnumerator Stairs()
        {
            var heights=new[]{.1f,.15f,.2f,.25f,.3f,.35f,.4f,.5f};
            for(int i=0;i<heights.Length;i++) Block(new Vector3(i*5-20,heights[i]*.5f,4),new Vector3(4,heights[i],8));
            foreach(bool run in new[]{false,true})
            {
                float best=0;
                for(int i=0;i<heights.Length;i++)
                {
                    yield return Still(new Vector3(i*5-20,0,-2.2f));
                    if(run) CampaignKeys.Hold(KeyCode.LeftShift);
                    CampaignKeys.Stick=Vector2.up;
                    yield return Wait(1.5f);
                    if(Here.z>1 && Here.y>heights[i]-.03f) best=heights[i];
                    else break;
                }
                Number(run ? "highest step while running" : "highest step while walking",best,"m",.051f);
                Check(run ? "a step does not stop a runner" : "a step does not stop him",best>=.25f,best);
            }
            Clear();
            // The porch of a house: 18 on 28 centimetres, ten of them.
            const float rise=.18f,run28=.28f;
            for(int i=0;i<10;i++) Block(new Vector3(0,(i+1)*rise*.5f,i*run28+2),new Vector3(3,(i+1)*rise,run28));
            Block(new Vector3(0,rise*5,10*run28+2-run28*.5f+4),new Vector3(3,rise*10,8));
            foreach(bool run in new[]{false,true})
            {
                string how=run ? " running" : " walking";
                yield return Still(new Vector3(0,0,run ? -1.5f : .8f));
                if(run) CampaignKeys.Hold(KeyCode.LeftShift);
                CampaignKeys.Stick=Vector2.up;
                var up=new Trace();
                yield return Record(up,5,()=>Here.z>5.4f);
                Check("up the stairs"+how,Here.y>rise*10-.1f,$"{Here:0.0} after {up.t[^1]:0.0} s");
                Number("stairs up"+how,up.t[^1],"s",.25f);
                yield return Still(new Vector3(0,rise*10,8),180);
                if(run) CampaignKeys.Hold(KeyCode.LeftShift);
                CampaignKeys.Stick=Vector2.up;
                var down=new Trace();
                yield return Record(down,5,()=>Here.z<.5f);
                Check("down the stairs"+how,Here.y<.1f,$"{Here:0.0} after {down.t[^1]:0.0} s");
                Number("stairs down"+how,down.t[^1],"s",.25f);
                Number("on the ground on the way down"+how,down.OnGround*100,"%",40);
            }
            Clear();
        }

        // --- walls ----------------------------------------------------------------------------------------------------------------

        IEnumerator Walls()
        {
            Block(new Vector3(1,1.5f,0),new Vector3(1,3,120));                                      // its face is at x=.5
            foreach(float angle in new[]{15f,30,45,60,75})
            {
                yield return Still(new Vector3(-.3f,0,-40),angle);                                 // 0 is along the wall, 90 straight at it
                CampaignKeys.Stick=Vector2.up;
                yield return Wait(.6f);
                var r=new Trace();
                yield return Record(r,1.2f);
                float along=r.Last(.8f),ideal=WalkPace*Mathf.Cos(angle*Mathf.Deg2Rad);
                Number(FormattableString.Invariant($"along a wall he meets at {angle:0} degrees"),along,"m/s",.25f);
                if(angle<=60) Check(FormattableString.Invariant($"a wall at {angle:0} degrees does not hold him"),along>ideal*.8f,FormattableString.Invariant($"{along:0.00} m/s, {ideal:0.00} would be free of friction"));
            }
            Clear();
            // A corner of a room, and out of it again.
            Block(new Vector3(3,1.5f,0),new Vector3(1,3,12));
            Block(new Vector3(0,1.5f,6),new Vector3(12,3,1));
            yield return Still(new Vector3(1,0,3),45);
            CampaignKeys.Stick=Vector2.up;
            yield return Wait(1.5f);
            var corner=Feet;
            Me.transform.rotation=Quaternion.Euler(0,225,0);
            var away=new Trace();
            yield return Record(away,2,()=>Flat(corner,Feet)>1);
            Number("out of a corner, one metre",away.t[^1],"s",.1f);
            Check("he turns and leaves the corner at once",away.t[^1]<.8f,away.t[^1]);
            Clear();
            // A trunk in the way, met a hand's breadth beside its middle.
            for(int i=0;i<3;i++) Block(new Vector3(0,2,2),new Vector3(.47f,4,.2714f),Quaternion.Euler(0,i*60,0),"Trunk");
            foreach(float off in new[]{.02f,.12f,.3f})
            {
                yield return Still(new Vector3(off,0,0));
                CampaignKeys.Stick=Vector2.up;
                var r=new Trace();
                yield return Record(r,4,()=>Here.z>3);
                Number(FormattableString.Invariant($"past a trunk, {off*100:0} cm beside its middle"),Here.z>3 ? r.t[^1] : 9,"s",9);
                if(off>=.12f) Check(FormattableString.Invariant($"a trunk {off*100:0} cm beside his way does not hold him"),Here.z>3,Here);
            }
            Clear();
            // The narrowest gap.
            float least=9;
            foreach(float wide in new[]{1.3f,1.2f,1.1f,1f,.95f,.9f,.85f,.8f})
            {
                Block(new Vector3(-2-wide*.5f,1.5f,2),new Vector3(4,3,.4f));
                Block(new Vector3(2+wide*.5f,1.5f,2),new Vector3(4,3,.4f));
                yield return Still(new Vector3(.07f,0,0));
                CampaignKeys.Stick=Vector2.up;
                yield return Wait(1.6f);
                bool through=Here.z>3;
                Clear();
                if(!through) break;
                least=wide;
            }
            Number("the narrowest gap",least,"m",.051f);
            Check("a door of one metre is wide enough",least<=1.001f,least);
        }

        // --- over and under -----------------------------------------------------------------------------------------------------------

        // Free way in front of him, in metres.
        float Gap()
        {
            float r=Hull.radius*.95f;
            float best=9;
            int n=Physics.CapsuleCastNonAlloc(Feet+Vector3.up*(r+.08f),Feet+Vector3.up*(Hull.height-r),r,Me.transform.forward,touches,9,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(!Mine(touches[i].collider) && touches[i].normal.y<.7f && touches[i].distance>0) best=Mathf.Min(best,touches[i].distance);
            return best;
        }

        sealed class Barrier { public string name; public float far; public bool over,low; public Action build; }

        IEnumerator Obstacles()
        {
            void Rail(float height) { Block(new Vector3(0,height-.05f,2),new Vector3(8,.1f,.1f)); for(int i=-2;i<=2;i++) Block(new Vector3(i*2,height*.5f,2),new Vector3(.1f,height,.1f)); }
            var barriers=new List<Barrier>
            {
                new() {name="a rail of .5 m",far=2.3f,over=true,low=true,build=()=>Rail(.5f)},
                new() {name="a rail of .9 m",far=2.3f,over=true,build=()=>Rail(.9f)},
                new() {name="a rail of 1.2 m",far=2.3f,over=true,build=()=>Rail(1.2f)},
                new() {name="a split rail fence",far=2.3f,over=true,build=()=>{ Rail(1.05f); Block(new Vector3(0,.55f,2),new Vector3(8,.1f,.1f)); }},
                new() {name="a log of 60 cm",far=2.5f,over=true,low=true,build=()=>Log(new Vector3(0,.28f,2),.3f,6)},
                new() {name="a rock",far=2.8f,over=true,low=true,build=()=>Block(new Vector3(0,.4f,2),new Vector3(1.6f,.8f,1),Quaternion.Euler(4,20,3))},
                new() {name="a table",far=2.6f,over=true,build=()=>{ Block(new Vector3(0,.76f,2),new Vector3(1.8f,.05f,.8f)); foreach(int s in new[]{-1,1}) foreach(int z in new[]{-1,1}) Block(new Vector3(s*.8f,.37f,2+z*.33f),new Vector3(.08f,.74f,.08f)); }},
                new() {name="a rail on a slope",far=2.3f,over=true,build=()=>{ Block(new Vector3(0,-.35f,2),new Vector3(8,1,8),Quaternion.Euler(-12,0,0)); Block(new Vector3(0,1.05f,2),new Vector3(8,.1f,.1f)); }},
                new() {name="a wall of 1.6 m",far=2.3f,over=false,build=()=>Block(new Vector3(0,.8f,2),new Vector3(8,1.6f,.3f))},
                new() {name="a window",far=2.3f,over=false,build=()=>{ Block(new Vector3(0,.45f,2),new Vector3(8,.9f,.2f)); Block(new Vector3(0,2.6f,2),new Vector3(8,1.2f,.2f)); }},
                new() {name="a block two metres deep",far=3.2f,over=false,build=()=>Block(new Vector3(0,.65f,3),new Vector3(8,1.3f,2))},
                new() {name="a rail with a wall behind it",far=2.3f,over=false,build=()=>{ Rail(.9f); Block(new Vector3(0,1.5f,2.7f),new Vector3(8,3,.3f)); }},
                new() {name="a rail under a low roof",far=2.3f,over=false,build=()=>{ Rail(.9f); Block(new Vector3(0,2.1f,2),new Vector3(8,.2f,6)); }}
            };
            // A rail with nothing behind it: the balcony of the lookout.
            Block(new Vector3(40,2.5f,-3),new Vector3(6,5,9.6f));
            Block(new Vector3(40,5.95f,1.6f),new Vector3(6,.1f,.1f));
            foreach(bool run in new[]{false,true})
            {
                yield return Still(new Vector3(40,5,-2.5f));
                bool climbed=false;
                yield return RunAt(run,1.2f,()=>climbed|=Me.IsVaulting);
                Check("he does not climb off a balcony"+(run ? ", running" : ""),!climbed,Here);
            }
            Clear();
            foreach(var b in barriers)
            {
                b.build();
                Physics.SyncTransforms();
                foreach(var (how,from) in new[]{("standing",0f),("walking",-.6f),("running",-4f)})
                {
                    yield return Still(new Vector3(.4f,0,from));
                    bool climbed=false;
                    float time=0,last=0;
                    float reach=how=="standing" ? .12f : how=="walking" ? .75f : .6f;
                    if(how=="running") CampaignKeys.Hold(KeyCode.LeftShift);
                    CampaignKeys.Stick=Vector2.up;
                    for(float t=0;t<3 && Gap()>reach;t+=Time.deltaTime) yield return null;
                    if(how=="standing") { CampaignKeys.Rest(); yield return Wait(.4f); CampaignKeys.Stick=Vector2.up; }
                    CampaignKeys.Strike(KeyCode.Space);
                    for(float t=0;t<1.5f;t+=Time.deltaTime)
                    {
                        yield return null;
                        if(Me.IsVaulting) { climbed=true; last+=Time.deltaTime; }
                        else if(climbed) break;
                        time+=Time.deltaTime;
                    }
                    CampaignKeys.Stick=Vector2.zero;
                    var landed=Here;
                    string wrong=InCourse();
                    yield return Wait(.5f);
                    string name=$"{b.name}, {how}";
                    if(b.over)
                    {
                        // Over something low he may as well jump.
                        Check(name+": he gets over it",(climbed || b.low && how!="standing") && Here.z>b.far-.35f,FormattableString.Invariant($"climbed {climbed}, now at {Here.x:0.0} {Here.y:0.00} {Here.z:0.0}, landed at {landed.z:0.0} after {last:0.00} s"));
                        if(climbed) { Number(name+", takes",last,"s",.13f); Check(name+": it takes about half a second",last is >.3f and <.75f,last); }
                    }
                    else Check(name+": he stays on this side",!climbed && Here.z<b.far,FormattableString.Invariant($"climbed {climbed}, now at {Here.x:0.0} {Here.y:0.00} {Here.z:0.0}"));
                    Check(name+": he ends up inside nothing",wrong=="" && InCourse()=="" && Here.y>-.1f,wrong+InCourse());
                }
                Clear();
            }

            // How high a jump carries him onto something. The controller lifts him over the last bit of the edge.
            float onto=0;
            var tops=new[]{.7f,.8f,.9f,1f,1.1f,1.2f,1.3f,1.4f};
            for(int i=0;i<tops.Length;i++) Block(new Vector3(i*6-21,tops[i]*.5f,5),new Vector3(5,tops[i],6));
            Physics.SyncTransforms();
            for(int i=0;i<tops.Length;i++)
                foreach(float reach in new[]{.15f,.5f,.9f})
                {
                    yield return Still(new Vector3(i*6-21,0,-3));
                    CampaignKeys.Hold(KeyCode.LeftShift);
                    CampaignKeys.Stick=Vector2.up;
                    for(float t=0;t<3 && Gap()>reach;t+=Time.deltaTime) yield return null;
                    CampaignKeys.Strike(KeyCode.Space);
                    yield return Wait(.9f);
                    if(Here.y>tops[i]-.1f) onto=Mathf.Max(onto,tops[i]);
                }
            Number("the highest block he jumps onto",onto,"m",.11f);
            Clear();

            // Under something low.
            Block(new Vector3(0,1.35f+.25f,4),new Vector3(3,.5f,4));                                // 1.35 m of room, three metres deep and more
            yield return Still(Vector3.zero);
            CampaignKeys.Stick=Vector2.up;
            yield return Wait(1.6f);
            Check("upright he does not fit under it",Here.z<2,Here);
            CampaignKeys.Hold(KeyCode.LeftControl);
            yield return Wait(1.9f);
            Check("ducked he does",Here.z>2.6f,Here);
            CampaignKeys.Hold(KeyCode.LeftControl,false);
            CampaignKeys.Stick=Vector2.zero;
            yield return Wait(.6f);
            Check("he cannot stand up there",Hull.height<1.3f && Me.IsCrouching,FormattableString.Invariant($"{Hull.height:0.00} m"));
            CampaignKeys.Strike(KeyCode.Space);
            float top=0;
            for(float t=0;t<.6f;t+=Time.deltaTime) { yield return null; top=Mathf.Max(top,Here.y+Hull.height); }
            Check("nor jump through it",top<1.4f && InCourse()=="",FormattableString.Invariant($"head at {top:0.00} m")+InCourse());
            CampaignKeys.Stick=Vector2.up;
            yield return Wait(3);
            Check("behind it he stands up by himself",Here.z>6.4f && Hull.height>1.75f,FormattableString.Invariant($"z {Here.z:0.0}, {Hull.height:0.00} m"));
            Clear();
        }

        IEnumerator RunAt(bool run,float seconds,Action each)
        {
            if(run) CampaignKeys.Hold(KeyCode.LeftShift);
            CampaignKeys.Stick=Vector2.up;
            for(float t=0;t<seconds;t+=Time.deltaTime)
            {
                if(t>.25f && Me.IsGrounded) CampaignKeys.Strike(KeyCode.Space);
                yield return null;
                each();
            }
            CampaignKeys.Rest();
        }

        string InCourse()
        {
            var hull=Hull;
            float r=hull.radius;
            int n=Physics.OverlapCapsuleNonAlloc(Feet+Vector3.up*(r+.06f),Feet+Vector3.up*(hull.height-r),r*.9f,around,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(!around[i].transform.IsChildOf(Me.transform)) return " inside "+Whole(around[i]);
            return "";
        }

        IEnumerator Summary()
        {
            foreach(var pair in numbers.Where(p=>p.Value.at.ContainsKey(60)))
                Note(FormattableString.Invariant($"{pair.Key,-46} {pair.Value.at[60],8:0.00} {pair.Value.unit}"));
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            yield break;
        }
    }
}
