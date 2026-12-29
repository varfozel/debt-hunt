using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using End=GameManager.RunState;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Somebody starts the game for the first time. He can walk, look and press the key that stands on the screen, and he believes the line under
    // the clock: he goes to its mark, looks at what stands there and does what is written. What comes of it is a story, second by second.
    internal sealed partial class CampaignAutotest
    {
        // "-dhcodes 111,103" plays these forests, "-dhminutes 12" for so long, "-dhdays 7" whole campaigns, to the end or to the dawn of that day.
        IEnumerable<Step> Newcomer()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            float minutes=Argument("-dhminutes",12);
            var codes=Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : new[]{report.seed};
            int days=Argument("-dhdays",0);
            campaigns.Clear();
            foreach(int code in codes)
            {
                yield return Chapter(code.ToString());
                yield return Must($"{code}: start",900,Enter(code,welcome:true));
                if(!Blind) yield return Must($"{code}: a picture",60,Film(1920,1080));
                yield return Do($"{code}: he does what the screen says",days>0 ? 9000 : 2400,days>0 ? Obeys(99999,till:days) : Obeys(minutes*60));
                if(days>0) yield return Do($"{code}: the campaign",30,Booked(code));
                yield return Do($"{code}: the story",30,Story(code));
                yield return Do($"{code}: leave",120,LeaveIfInside());
            }
            yield return Do("what the beginnings have in common",10,Beginnings());
        }

        IEnumerator Booked(int code)
        {
            Campaigned(code);
            yield return Frames(3);
            if(Bank.CurrentRunState==End.DebtPaidDecision) { State.Decide(false); yield return Frames(5); }
        }

        // --- the story -----------------------------------------------------------------------------------------------------

        sealed class Page
        {
            public string id="",text="",more="",end="",pressed="",said="",clock="";
            public HudIcon icon;
            public int day,money,worth,have,need,tries;
            public bool night,hurry;
            public float at,far=-1,lasted,walked,home;
            public Vector3? mark;
            public bool read;
        }
        readonly List<Page> story=new();
        readonly List<string> beginnings=new();
        Page page;
        bool reading;
        string reached,obeying;                                          // the goal he works for. When another one comes he stops in his tracks
        float told,blank,longBlank,aimBeat;
        int jumps,saidUp;
        Vector3 tread;
        IEnumerator camera_;
        static readonly FieldInfo aimClock=typeof(CampaignState).GetField("aimAt",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly FieldInfo aimShown=typeof(CampaignState).GetField("shownAt",BindingFlags.NonPublic|BindingFlags.Instance);

        void Rejoices(string text) => reached=text;

        // In every frame, before he does anything.
        bool wasFull;
        void Reader()
        {
            if(!session || !session.Playing || !State || !Me) return;
            float dt=Time.deltaTime;
            told+=dt;
            // The goal is thought over four times in a real second and stays for 2.4 of them. Here a second is much shorter.
            if((aimBeat+=dt)>=.25f) { aimBeat=0; aimClock?.SetValue(State,-1f); }
            aimShown?.SetValue(State,page!=null && page.lasted>=2.4f ? -9f : Time.unscaledTime);
            var now=State.Aim;
            bool has=!string.IsNullOrEmpty(now.id) && !string.IsNullOrEmpty(now.text);
            bool wants=!Body.IsDead && !State.Dozing && !CampaignTalk.On && Bank.CurrentRunState is End.Playing or End.EndlessHunt;
            blank=has || !wants ? 0 : blank+dt;
            longBlank=Mathf.Max(longBlank,blank);
            if(blank>0 && (int)(blank/3)!=(int)((blank-dt)/3)) Write($"      no goal for {blank:0.0} s: real time {Time.unscaledTime:0.00}, next look at {aimClock?.GetValue(State)}, player {PlayerHealth.LocalPlayer}, live {State.Live}, playing {session.Playing}, meeting {State.Meeting}, frame {Time.frameCount}, delta {Time.unscaledDeltaTime:0.000}");
            if(page==null || (now.id??"")!=page.id) Turn(now);
            page.lasted+=dt;
            Keep_(dt);
            var at=Feet;
            if(Flat(tread,at)<1.2f) page.walked+=Flat(tread,at);
            tread=at;
            page.have=Mathf.Max(page.have,now.have);
            // On the way with the cart the mark runs along the road before him, and with a piece in his arms the same line means the cart:
            // he sees a jump only when the same words suddenly mean another place. The mark on a wolf goes where the wolf goes.
            if(now.via==null && now.at is Vector3 a && page.mark is Vector3 b && Vector3.Distance(a,b)>3)
            {
                bool full=Loaded_;
                if(now.text==page.text && full==wasFull && now.id is not ("wire" or "thief" or "last")) { jumps++; Write($"mark  of {page.id} is somewhere else now, {Vector3.Distance(a,b):0} m away"); }
                wasFull=full;
                page.mark=a;
            }
            if(now.text!=page.text && has) { page.text=now.text; Judge(now); }
            if(said.Count>saidUp) { page.said+=(page.said=="" ? "" : " | ")+string.Join(" | ",said.Skip(saidUp)); saidUp=said.Count; }
            if(camera_!=null && !camera_.MoveNext()) camera_=null;
            if(!self.cart) neverCart?.SetValue(State,-99);
            Hauled();
            if(self.relics>=0) Shadow();
        }

        void Turn(CampaignState.Goal now)
        {
            if(page!=null)
            {
                page.end=reached!=null ? "done" : page.id=="" ? "" : "replaced";
                reached=null;
            }
            page=new Page
            {
                id=now.id??"",text=now.text??"",more=now.more??"",icon=now.icon,mark=now.at,have=now.have,need=now.need,hurry=now.hurry,at=told,day=Day.CurrentDay,night=Day.IsNight,
                money=Bank.CurrentMoney,worth=Wares(),far=now.at is Vector3 m ? Flat(m,Feet) : -1,home=Flat(Feet,State.Home.transform.position),
                clock=Day.IsPaused ? "stands" : $"{(int)Day.PhaseTimeRemaining/60}:{(int)Day.PhaseTimeRemaining%60:00}"
            };
            story.Add(page);
            Write($"goal  {page.id}: {page.text}{(page.far>=0 ? $", {page.far:0} m" : "")}, ${page.money}");
            if(page.id=="") return;
            Judge(now);
            if(!Blind) camera_=Photo($"{story.Count:000}_{page.id.Replace('/','_')}");
        }

        static readonly Regex odd=new(@"[{}]|NaN|\$-|-\$|\s{2,}|\$0\b(?! of)|^\s|\s$");
        void Judge(CampaignState.Goal now)
        {
            English("a goal",now.text);
            English("below a goal",now.more);
            foreach(string text in new[]{now.text,now.more})
                if(!string.IsNullOrEmpty(text) && odd.IsMatch(text) && styled.Add(text)) Check("the goal is written properly",false,$"{now.id}: '{text}'",false);
            if(now.text.Length>62 && styled.Add(now.text)) Remark("a long goal","goal "+now.id,now.text);
        }

        // The screen as he has it when he has read the new line. The canvases hang before the lens for a moment.
        IEnumerator Photo(string name)
        {
            for(float t=0;t<1.1f;t+=Time.deltaTime) yield return null;
            for(int i=0;i<18;i++) { Expose(); yield return null; }
            var hung=FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
            foreach(var c in hung) { c.renderMode=RenderMode.ScreenSpaceCamera; c.worldCamera=Eye; c.planeDistance=Eye.nearClipPlane+.01f; }
            for(int i=0;i<2;i++) { Canvas.ForceUpdateCanvases(); Expose(); yield return null; }
            Canvas.ForceUpdateCanvases();
            Expose();
            Develop(Path.Combine(Pictures,name+".jpg"));
            foreach(var c in hung) if(c) { c.renderMode=RenderMode.ScreenSpaceOverlay; c.worldCamera=null; }
        }

        // --- what he does ------------------------------------------------------------------------------------------------------

        // For so many seconds, or to the dawn of that day.
        Func<bool> enough;
        IEnumerator Obeys(float seconds,string who="newcomer",int dawn=99,bool fresh=true,int till=99)
        {
            self=natures.First(n=>n.name==who);
            lender=dawn<99;
            trip=null;
            ponder=strode=0;
            Forget();
            guarded=paused=false;
            diary.Clear(); seen.Clear(); looked.Clear(); searched.Clear(); refused.Clear(); tried.Clear(); orders.Clear(); story.Clear();
            leaf=null;
            page=null;
            reached=null;
            if(fresh) mendedBy=soldBy=0;
            told=blank=longBlank=quietUntil=earAt=0;
            crept=false;
            hideAt=default;
            jumps=0;
            saidUp=said.Count;
            tread=trod=Feet;
            hadHearts=Body.CurrentHearts;
            hadThings=0;
            Unpacked();
            OpenLedger();
            living=reading=true;
            Cursor.lockState=CursorLockMode.Locked;
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            CampaignKeys.Witness=()=>Focus() is Component c && c ? c.name : "nothing";
            State.Reached+=Rejoices;
            try
            {
                yield return Frames(3);
                if(fresh)
                {
                    Check("the collector speaks first",CampaignTalk.On && State.Meeting,$"{State.Collector}, meeting {State.Meeting}");
                    Check("the clock waits for him",Day.IsPaused);
                }
                int idle=0;
                while(told<seconds && Day.CurrentDay<dawn && Day.CurrentDay<till && Bank.CurrentRunState==End.Playing && enough?.Invoke()!=true &&
                    !File.Exists(Path.Combine(folder,"stop")))    // a file of that name in the folder of the run ends it
                {
                    float clock=told;
                    yield return Obey();
                    CampaignKeys.Stick=Vector2.zero;
                    yield return null;
                    obeying=null;
                    // The rangers have brought him home, and the page that says so is still dark.
                    if(!Body.IsDead && !Me.IsMovementEnabled) { CampaignDark.Close(); yield return Wait(.5f); }
                    string bad=Wrong();
                    if(bad!=null) { Check("everything is in order",false,bad); break; }
                    idle=told-clock<.1f ? idle+1 : 0;
                    if(idle<30) continue;
                    idle=0;
                    yield return Wait(1);
                }
                Turn(State.Aim);
                CloseSheet();
                EndLeaf();
            }
            finally
            {
                living=reading=false;
                leaf=null;
                obeying=null;
                if(State) State.Reached-=Rejoices;
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                CampaignKeys.Witness=null;
                if(CampaignMenu.Open) CampaignMenu.Close();
            }
        }

        // Broken off by the wolf, by death, or because something else has become more important.
        string Heed() => Broken() is {Length: >0} why ? why : obeying!=null && State.Aim.id!=obeying ? "another goal" : enough?.Invoke()==true ? "enough" : "";

        // Every kind of goal once: he leaves in the middle of it and comes back. Everything is as it was, and the line says something sensible again.
        readonly HashSet<string> kinds=new();
        static string KindOf(string id) => id.StartsWith("search/",StringComparison.Ordinal) ? "search" : id;
        string Kind_ => CampaignTalk.On ? "(talk)" : page!=null ? KindOf(page.id) : "";
        IEnumerable<Step> Resumes()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("start",900,Enter(report.seed,welcome:true));
            kinds.Clear();
            int times=(int)Argument("-dhtimes",16);
            for(int n=1;n<=times;n++)
            {
                int now=n;
                enough=()=>CampaignTalk.On ? CampaignTalk.Index>=2 && !kinds.Contains("(talk)") : page!=null && page.id!="" && page.lasted>.8f && !kinds.Contains(KindOf(page.id));
                yield return Must($"{now}: until the line says something new",2400,Obeys(1500,"newcomer",99,now==1));
                yield return Do($"{now}: left and entered again",900,Resumed());
            }
            enough=null;
            yield return Do("leave",120,LeaveIfInside());
        }

        IEnumerator Resumed()
        {
            string kind=Kind_,line=State.Aim.text;
            if(!Check("a goal he has not left before",kind!="" && kinds.Add(kind),kind)) yield break;
            bool stood=Day.IsPaused,met=State.Meeting,dark=Day.IsNight;
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false,welcome:true);
            var changed=Differences(before,Snapshot());
            Check($"{kind}: everything is as it was",changed.Count==0,string.Join("; ",changed));
            Same($"{kind}: the clock",Day.IsPaused ? "stands" : "runs",stood ? "stands" : "runs");
            Same($"{kind}: day or night",Day.IsNight,dark);
            Same($"{kind}: the collector is still talking",State.Meeting,met);
            aimShown?.SetValue(State,-9f);
            yield return Until($"{kind}: he is told something again",12,()=>CampaignTalk.On || State.Aim.id!="");
            Note($"{kind}: '{line}' became '{(CampaignTalk.On ? CampaignTalk.Line : State.Aim.text)}'");
            // How often he came home with full pockets is not in the book, so the cart is only spoken of again after the next time.
            if(kind is not ("home" or "home/full" or "gather" or "carry" or "(talk)" or "search" or "cart" or "load")) Same($"{kind}: and the same as before",KindOf(State.Aim.id),kind);
        }

        IEnumerator Obey()
        {
            if(Body.IsDead) { yield return Wait(1); yield break; }
            if(CampaignMenu.Open) { yield return Reads(); yield break; }
            if(CampaignTalk.On)
            {
                doing="listens";
                if(State.Aim.at is Vector3 face) Look(face);
                yield return Wait(.25f);
                yield break;
            }
            if(!(State.Aim.id is "hide" or "quiet" && Indoors(Feet)) && Threat() is WerewolfAI wolf) { yield return Escape(wolf); yield return Wait(.25f); yield break; }
            var goal=State.Aim;
            if(string.IsNullOrEmpty(goal.id)) { yield return Wait(.3f); yield break; }
            if(!page.read) { page.read=true; yield return Wait(1.4f); yield break; }
            if(goal.id=="relic" && self.relics>=0 && (Fetched()>=self.relics || AtHome && Lurks()))
            {
                obeying=goal.id;
                yield return ByHead(new CampaignState.Goal("wait","",HudIcon.Moon));
                yield break;
            }
            if(self.all && goal.id is "sell" or "mend" && !State.CollectorHere)
            {
                obeying=null;
                // The last minute is for the generator and the door. What he has keeps until the evening.
                if(!Day.IsNight && Day.PhaseTimeRemaining<48) { yield return Keeps(); yield break; }
                if(ToMend(out int broken))
                {
                    ponder=page.pressed=="" ? self.counts : 0;
                    page.pressed+="R at the bench; ";
                    yield return Mend(broken);
                    yield return Wait(.4f);
                    yield break;
                }
            }
            if(false && Hauls(goal) is IEnumerator haul) { obeying=null; doing="the handcart"; yield return haul; yield return Wait(.3f); yield break; }
            // Four pockets full of tools. What he needs least stays where he stands, or there is no room for what the line sends him to.
            if(Full && goal.id is "room" or "can" or "relic" or "gather" or "take" && Cheapest(out _) is int least and >=0)
            {
                obeying=null;
                doing="makes room";
                Bag.SelectSlot(least);
                yield return Wait(.6f);
                if(Bag.SelectedItem) { page.pressed+=$"puts down the {Bag.SelectedItem.name.Replace("(Clone)","")}; "; refused.Add(Bag.SelectedItem); }
                CampaignKeys.Strike(KeyCode.G);
                yield return Wait(.5f);
                Check("G puts down what he holds",!Full,Bag.SelectedItem ? Bag.SelectedItem.name : "",false);
                if(Full) Bag.DropSelectedItem(true);
                yield return Wait(.3f);
                yield break;
            }
            // He has read that it lies by the crate outside, whatever the line says.
            if(goal.id=="dry" && self.relics>=0 && Parcel() is LootItem can) { obeying=null; page.pressed+="E at the can outside; "; yield return Fetch(can,"he has ordered it"); yield break; }
            // This one goes for the relic that lies farthest away.
            if(self.distant && goal.id=="relic" && State.TestItems.Values.Where(i=>i && !i.IsInInventory && Named(i,CampaignState.Relics)).OrderByDescending(i=>Flat(i.transform.position,State.Home.transform.position)).FirstOrDefault() is LootItem prize)
                goal=new CampaignState.Goal(goal.id,goal.text,goal.icon,prize.transform.position+Vector3.up*.4f);
            if(Cares() is IEnumerator cure) { obeying=null; page.pressed+="looks after his wound; "; yield return cure; yield return Wait(.3f); yield break; }
            if(page.tries<=4 && Heaves(goal) is IEnumerator heavy) { obeying=goal.id; yield return heavy; yield return Wait(.3f); yield break; }
            obeying=goal.id;
            doing="goal "+goal.id;
            if(page.tries>4)
            {
                if(page.tries++==5) Check($"doing what it says ends the goal {Kindly(goal.id)}",false,$"'{goal.text}' still stands after {page.lasted:0} s. He pressed: {page.pressed}. He stands at {Spot3(Feet)}, {(page.mark is Vector3 far ? Flat(far,Feet) : -1):0.0} m from the mark");
                yield return Wait(2);
                // Nobody stands before a line for days. After a while he tries once more.
                if(page.tries>16) page.tries=4;
                yield break;
            }
            if(goal.at is Vector3 mark) yield return AtMark(goal,mark);
            else yield return ByHead(goal);
        }
        static string Kindly(string id) => id.StartsWith("search/",StringComparison.Ordinal) ? "search" : id;

        // The thing nearest to the mark that has something to say.
        Component Marked(Vector3 mark,out string says)
        {
            says="";
            Component best=null;
            float near=2.7f;
            int n=Physics.OverlapSphereNonAlloc(mark,2.7f,crowd,~0,QueryTriggerInteraction.Collide);
            var had=new HashSet<IInteractable>();
            for(int i=0;i<n;i++)
            {
                var thing=crowd[i].GetComponentInParent<IInteractable>();
                if(thing==null || thing is LootItem {IsInInventory: true} || !had.Add(thing)) continue;
                if(thing is WorldDevice {action: WorldDevice.Action.Spot} place && State.On(place.id)) continue; // the text of a prompt is a moment old
                string text=thing.GetInteractionPrompt();
                if(string.IsNullOrEmpty(text) || !text.Contains("[E]")) continue;
                float d=Vector3.Distance(Shape(thing).ClosestPoint(mark),mark);
                if(d>=near) continue;
                near=d;
                best=(Component)thing;
                says=text;
            }
            return best;
        }

        IEnumerator AtMark(CampaignState.Goal goal,Vector3 mark)
        {
            // Nobody shuts himself out.
            if(goal.id=="door" && !Indoors(Feet))
            {
                yield return March(State.Home.transform.TransformPoint(0,.12f,-.6f),1.2f,Heed,60);
                if(halted!="") yield break;
            }
            // A mark on the way home is no thing to press: he goes until the line changes.
            bool homeward=goal.id is "home" or "carry" or "home/full" or "inside";
            var thing=homeward ? null : Marked(mark,out _);
            if(!thing)
            {
                yield return March(State.Ground(mark,out var floor) && floor.y>mark.y-3 ? floor : mark,homeward ? 1.2f : 1.6f,Heed,240);
                if(halted!="") { if(halted is "no way" or "too long") Stuck(goal,halted); yield break; }
                yield return Wait(1);
                if(Marked(mark,out _)) { if(homeward) page.tries++; yield break; }
                if(page.tries++==1) Write("      "+Barren(mark));
                page.pressed+="nothing there; ";
                yield break;
            }
            string before=State.Aim.text;
            int have=State.Aim.have,money=Bank.CurrentMoney,pockets=hadThings;
            var key=goal.id=="mend" ? KeyCode.R : goal.id=="strap" ? KeyCode.X : KeyCode.E;
            // The ring says that the key wants to be held.
            bool began=false;
            int empty=0;
            bool Over_()
            {
                if(CampaignToil.On && !CampaignToil.Bench) began=true;
                else if(began || ++empty>5) return true;
                return CampaignToil.On && CampaignToil.Bench;
            }
            ponder=goal.id switch
            {
                "take" or "gather" or "relic" => self.picks,
                "mend" or "pay" or "pay/now" or "sell" or "sell/first" or "sell/now" or "sell/relic" => page.pressed=="" ? self.counts : 0,
                _ => goal.id.StartsWith("search/",StringComparison.Ordinal) && page.pressed=="" ? self.looks : 0
            };
            string says="",name=thing.name.Replace("(Clone)","");
            yield return Touch(thing,goal.id is "cart" or "cart/back" or "load" ? ()=>RightHand(goal.id=="load") : goal.id is "sell" or "sell/first" or "sell/now" or "sell/relic" && State.Word(CampaignState.OnBench)!="" ? OfferUp : null,key,Over_);
            if(halted!="") { if(halted is not ("another goal" or "wolf" or "dead" or "over")) Stuck(goal,halted); yield break; }
            if(CampaignToil.On && CampaignToil.Bench) yield return Mends("mixed",120);
            if(!thing) says="gone";
            else if(thing.GetComponentInParent<LootItem>() is LootItem taken && taken)
                says=taken.IsInInventory ? "" : $"it still lies there, {Vector3.Distance(taken.transform.position,Eye.transform.position):0.0} m, before him {(Focus() is Component f ? f.name : "nothing")}, the hands {(Me.GetComponent<PlayerInteraction>().IsInteractionEnabled ? "free" : "busy")}, held {Me.Held}, prompt '{taken.GetInteractionPrompt()}'";
            else says=thing.GetComponentInParent<IInteractable>()?.GetInteractionPrompt() ?? "";
            page.pressed+=$"{key} at {name}{(says.Length>0 ? $" ({says.Split('\n')[0]})" : "")}; ";
            yield return Wait(.9f);
            if(CampaignMenu.Open) { yield return Reads(); yield break; }
            // Something must have come of it.
            if(State.Aim.id!=goal.id || State.Aim.text!=before || State.Aim.have!=have || Bank.CurrentMoney!=money || hadThings!=pockets) yield break;
            page.tries++;
            Write($"      nothing came of {key} at {name}: heard by {(CampaignKeys.By=="" ? "nobody" : CampaignKeys.By)}, now before him {(Focus() is Component f2 ? f2.name : "nothing")}, {Vector3.Distance(Eye.transform.position,Shape(thing.GetComponentInParent<IInteractable>()).ClosestPoint(Eye.transform.position)):0.00} m, stands at {Feet:0.00}, alive {State.Live}, toil {CampaignToil.On}, near {(thing is WorldDevice wd ? State.TestNear(Me.gameObject,wd.id).ToString() : "-")}");
            if(page.tries!=3) yield break;
            thing.GetComponentInParent<IInteractable>().Interact(Me.gameObject);
            yield return Wait(.6f);
            Write($"      without the key it {(State.Aim.id!=goal.id || Bank.CurrentMoney!=money || hadThings!=pockets ? "works" : "does not work either")}");
        }

        // The line points at something that has nothing to say. What is it?
        string Barren(Vector3 mark)
        {
            int n=Physics.OverlapSphereNonAlloc(mark,2.7f,crowd,~0,QueryTriggerInteraction.Collide);
            var says=Enumerable.Range(0,n).Select(i=>crowd[i].GetComponentInParent<IInteractable>()).Where(t=>t!=null).Distinct()
                .Select(t=>$"{((Component)t).name} '{t.GetInteractionPrompt()?.Split('\n')[0]}'");
            var lies=LootItem.All.Where(i=>i && Vector3.Distance(i.transform.position,mark)<3)
                .Select(i=>$"{i.name} at {Spot3(i.transform.position)}{(i.IsInInventory ? " in a pocket" : "")}{(i.isActiveAndEnabled ? "" : " switched off")}, {i.GetComponentsInChildren<Collider>().Count(c=>c.enabled)} colliders");
            return $"nothing to press at {Spot3(mark)}, {n} colliders. Things with a key: {string.Join("; ",says)}. What lies there: {string.Join("; ",lies)}";
        }

        void Stuck(CampaignState.Goal goal,string why)
        {
            page.tries++;
            page.pressed+=why+"; ";
            if(page.tries==2) Check($"the mark of the goal {Kindly(goal.id)} can be reached",false,$"'{goal.text}' at {(goal.at is Vector3 m ? Spot3(m) : "-")}, he stands at {Spot3(Feet)}: {why}");
        }

        // No mark: what the words say, as far as somebody can know it who has just come.
        IEnumerator ByHead(CampaignState.Goal goal)
        {
            CampaignKeys.Rest();
            switch(goal.id)
            {
                case "far":
                {
                    var map=State.devices.Values.FirstOrDefault(d=>d.action==WorldDevice.Action.Map);
                    if(map && !looked.Contains("map"))
                    {
                        looked.Add("map");
                        yield return Touch(map);
                        yield return Wait(.5f);
                        if(CampaignMenu.Open) yield return Reads();
                        yield break;
                    }
                    var site=outside.Select(k=>State.SiteOf(k)).Where(s=>s && s.kind!=Kind.Danger && !searched.Contains(s.Id)).OrderBy(s=>Flat(s.transform.position,Feet)).FirstOrDefault();
                    if(site) yield return Search(site);
                    else yield return Wait(2);
                    yield break;
                }
                case "sleep":
                case "wait":
                case "broken":
                case "evening":
                {
                    var door=Device(State.Home.Socket("door"));
                    var bunk=Device(State.Home.Socket("bunk"));
                    var inside=State.Home.transform.TransformPoint(0,.12f,-.6f);
                    if(Flat(Feet,State.Home.transform.position)>4)
                    {
                        yield return March(inside,1.4f,Heed,60);
                        yield break;
                    }
                    if(door && door.opened && !State.On(door.id+"/broken")) { yield return Touch(door); page.pressed+="E at the door; "; yield break; }
                    // Lying there he waits for the dawn, or for whatever gets him up.
                    if(goal.id=="sleep" && bunk && !State.Lies(Me)) { yield return Touch(bunk); page.pressed+="E at the bunk; "; yield break; }
                    yield return Wait(1);
                    yield break;
                }
                default: yield return Wait(1); yield break;
            }
        }

        // A page over the screen: he reads it. The radio he uses for what the goal wants.
        IEnumerator Reads()
        {
            CampaignKeys.Rest();
            yield return Wait(3);
            int ware=State.Aim.id switch { "dry" => 0, "wound/buy" => 1, _ => -1 };
            if(ware>=0 && Bank.CurrentMoney>=State.Price(ware))
            {
                int money=Bank.CurrentMoney;
                CampaignKeys.Strike(KeyCode.Alpha1+ware);
                yield return Wait(.8f);
                page.pressed+=$"{ware+1} on the radio, ${money-Bank.CurrentMoney} spent; ";
                if(leaf!=null && ware==0) leaf.fuel+=money-Bank.CurrentMoney;
                yield return Wait(1);
            }
            CampaignKeys.Strike(KeyCode.Escape);
            yield return Wait(.4f);
            if(!CampaignMenu.Open) yield break;
            Check("Escape closes the page",false,"it is still open");
            CampaignMenu.Close();
        }

        // --- what is to be learned from it -----------------------------------------------------------------------------------------

        static string Clocked(float seconds) => $"{(int)seconds/60}:{(int)seconds%60:00}";

        IEnumerator Story(int code)
        {
            yield return null;
            Tale(code.ToString(),true);
            Verdict(code);
            Taught();
        }

        void Tale(string name,bool loud)
        {
            var text=new StringBuilder();
            text.Append("time   day  left    lasted  goal                                                          mark   walked  cash  goods  what he did, how it ended\n");
            foreach(var p in story.Where(p=>p.lasted>0))
                text.Append(string.Format(CultureInfo.InvariantCulture,"{0,5}  {1}{2}  {3,6}  {4,5:0} s  {5,-60}  {6,4}  {7,5:0}  {8,5}  {9,5}  {10}{11}{12}\n",
                    Clocked(p.at),p.day,p.night ? "n" : " ",p.clock,p.lasted,p.id=="" ? "(no goal)" : p.text,p.far<0 ? "-" : $"{p.far:0} m",p.walked,"$"+p.money,"$"+p.worth,
                    p.end,p.pressed=="" ? "" : ". "+p.pressed.TrimEnd(' ',';'),p.more=="" ? "" : "\n                                 ("+p.more+")"));
            if(loud) foreach(var line in text.ToString().Split('\n')) if(line.Length>0) Note(line);
            File.WriteAllText(Path.Combine(folder,$"story_{name}.txt"),text.ToString());
            var csv=new StringBuilder("second;day;night;left;id;goal;more;mark;lasted;walked;money;goods;have;need;end;did;said\n");
            foreach(var p in story)
                csv.Append(string.Join(";",new object[]{Mathf.Round(p.at),p.day,p.night ? 1 : 0,p.clock,p.id,p.text,p.more,Mathf.Round(p.far),Mathf.Round(p.lasted),Mathf.Round(p.walked),p.money,p.worth,p.have,p.need,p.end,p.pressed,p.said}
                    .Select(o=>Convert.ToString(o,CultureInfo.InvariantCulture).Replace(';',',').Replace('\n',' ')))).Append('\n');
            File.WriteAllText(Path.Combine(folder,$"story_{name}.csv"),csv.ToString());
        }

        void Verdict(int code)
        {
            var real=story.Where(p=>p.id!="").ToList();
            Check("there is always a goal",longBlank<=1,$"none for {longBlank:0.0} s");
            // A, then B for a moment, then A again, and nobody did anything.
            var restless=new List<string>();
            for(int i=2;i<real.Count;i++)
                if(real[i].id==real[i-2].id && real[i].id is not ("sign" or "wire") && real[i-1].end=="replaced" && real[i-2].end=="replaced" && real[i-1].lasted<12) restless.Add($"{Clocked(real[i-1].at)} {real[i-2].id} > {real[i-1].id} ({real[i-1].lasted:0.0} s) > {real[i].id}");
            Check("no goal goes to and fro",restless.Count==0,string.Join("; ",restless.Take(8)));
            Check("the goals never went round in a circle",State.Loops==0,$"{State.Loops} times: {State.LoopNames}");
            // One with hurry may push it aside at once.
            var short_=real.Where((p,i)=>p.lasted<1.2f && p.end=="replaced" && i<real.Count-2 && !real[i+1].hurry).Select(p=>$"{Clocked(p.at)} {p.id} {p.lasted:0.0} s").ToArray();
            Check("every goal can be read before it goes",short_.Length==0,string.Join(", ",short_.Take(8)));
            Check("no mark jumps about",jumps<=2,jumps);
            var flash=real.Where((p,i)=>p.lasted<1 && p.end=="done" && p.pressed=="" && i<real.Count-2).Select(p=>$"{Clocked(p.at)} {p.id} {p.lasted:0.0} s").ToArray();
            Check("no goal only flashes up",flash.Length==0,string.Join(", ",flash.Take(8)));
            var longest=real.OrderByDescending(p=>p.lasted).First();
            Note($"the longest: '{longest.text}' for {longest.lasted:0} s");
            float First(Func<Page,bool> f) => story.FirstOrDefault(f)?.at ?? -1;
            float hears=First(p=>p.id!="" && p.id!="talk"),money=First(p=>p.money>0),finds=First(p=>p.id=="gather"),forest=First(p=>p.id.StartsWith("search/")),dusk=First(p=>p.night),relic=First(p=>p.id=="relic"),sold=First(p=>p.money>=200);
            int spots=story.Count(p=>p.id.StartsWith("search/") && p.end=="done"),deaths=diary.Sum(l=>l.deaths);
            Measure($"{code}: the collector speaks for",hears,"s");
            Measure($"{code}: his first money after",money,"s");
            Measure($"{code}: into the forest after",forest,"s");
            Measure($"{code}: the first find after",finds,"s");
            Measure($"{code}: night falls after",dusk,"s");
            Measure($"{code}: goals",real.Count);
            Measure($"{code}: of them done",real.Count(p=>p.end=="done"));
            Measure($"{code}: small places searched",spots);
            Measure($"{code}: earned",State.TestData.earned,"$");
            Measure($"{code}: deaths",deaths);
            beginnings.Add(FormattableString.Invariant($"{code,6}: talk {hears:0} s, first money {Clocked(money)}, forest {Clocked(forest)}, first find {Clocked(finds)}, over $200 {(sold<0 ? "never" : Clocked(sold))}, night {Clocked(dusk)}, relic goal {(relic<0 ? "none" : Clocked(relic))}, {spots} places searched, earned ${State.TestData.earned}, {diary.Sum(l=>l.hits)} hits, {deaths} deaths, day {Day.CurrentDay}{(Day.IsNight ? " night" : "")} at the end"));
            Check("he has his first money within fifteen minutes",money is >=0 and <900,Clocked(money));
            Check("he has found something in the forest within four",finds is >0 and <240,Clocked(finds));
        }

        IEnumerator Beginnings()
        {
            foreach(string line in beginnings) Note(line);
            foreach(string line in campaigns) Note(line);
            yield break;
        }
    }
}
