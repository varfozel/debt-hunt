using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The screen of a player in the campaign. Built in code; reads the shared state every frame and writes a text only when its value
    // changed, because in a session the values arrive on their own time. One glance tells what to do next and where home is. Every other
    // part wakes up when it matters and goes out again. Runs after the camera has moved, otherwise the signs in the world would swim.
    [DefaultExecutionOrder(400), DisallowMultipleComponent]
    internal sealed partial class CampaignHud : MonoBehaviour
    {
        const int LogSize=30;
        static CampaignHud active;
        static readonly List<string> log=new();
        // Said before the screen was there. A saved game speaks while it is still being read.
        static readonly List<(string text,float seconds,float at,Func<bool> still)> early=new();

        // For the journal of the menu, newest last.
        internal static IReadOnlyList<string> Log => log;
        // What stands there now and has not begun to go.
        internal static IEnumerable<string> TestLines
        {
            get
            {
                if(!active) yield break;
                foreach(var l in active.lines) if(l.left>0) yield return l.said;
            }
        }

        CampaignState state;
        PlayerController player;
        PlayerHealth health;
        PlayerInventory inventory;
        PlayerFlashlight lamp;
        Camera own,eye;
        float nextEye,shown,life=1,glare=1;
        bool wasDead,wasCovered;
        RectTransform root;
        Canvas screen;
        CanvasGroup everything,living,afar;
        Vector2 size;

        // In slices, the loading screen still stands. It answers when all of it is there.
        internal static IEnumerable<object> Build(Transform owner,PlayerController player,CampaignState state)
        {
            if(!player || !state) yield break;
            if(active) Destroy(active.gameObject);
            log.Clear();
            var go=new GameObject("Campaign HUD");
            go.transform.SetParent(owner,false);
            var made=go.AddComponent<CampaignHud>();
            made.enabled=false;
            using var steps=made.Setup(player,state).GetEnumerator();
            for(;;)
            {
                try { if(!steps.MoveNext()) break; }
                catch(Exception e)
                {
                    // The menu is built right after this. The walk may go on without a screen, never without a way out.
                    Debug.LogException(e);
                    Destroy(go);
                    yield break;
                }
                yield return null;
                if(!made) yield break;
            }
        }

        // Another language: every part is measured for its words, so the screen is built once more.
        internal static void Again()
        {
            if(!active) return;
            var kept=log.ToArray();
            foreach(var _ in Build(active.transform.parent,active.player,active.state)) { }
            log.AddRange(kept);
        }

        // Still: as long as it says yes the sentence has a reason to stand there. The night is over, he has left the bench: it goes at once.
        internal static void Say(string text,float seconds=7,Func<bool> still=null)
        {
            if(string.IsNullOrWhiteSpace(text)) return;
            if(!active)
            {
                early.Add((text,seconds,Time.unscaledTime,still));
                if(early.Count>4) early.RemoveAt(0);
                return;
            }
            if(log.Count==0 || log[log.Count-1]!=text) log.Add(text);
            if(log.Count>LogSize) log.RemoveAt(0);
            active.Receive(text,seconds,still);
        }

        internal static void Hurt() { if(active) active.Wound(); }
        internal static void Mark(Vector3 at,string who) { if(active) active.Pin(at,who); }
        // For a guest. Most of what he does is loud on the machine of the host only.
        internal static void Noise(Vector3 at,float radius,string tag) { if(active) active.Heard(at,radius,tag); }
        // A sentence stands there, or somebody speaks. Whatever has time says nothing then.
        internal static bool Speaks => active && (active.lines.Count>0 || active.hush>0 || CampaignTalk.On);

        internal static void Fade(float to,float seconds)
        {
            if(!active) return;
            active.curtainTo=Mathf.Clamp01(to);
            active.curtainPace=1/Mathf.Max(.01f,seconds);
            active.curtainHeld=0;
        }

        IEnumerable<object> Setup(PlayerController me,CampaignState campaign)
        {
            player=me;
            state=campaign;
            health=me.GetComponent<PlayerHealth>();
            inventory=me.GetComponent<PlayerInventory>();
            lamp=me.GetComponent<PlayerFlashlight>();
            own=me.GetComponentInChildren<Camera>(true);
            HudArt.Load();
            yield return null;
            root=Surface(transform,"Screen",100);
            screen=root.GetComponent<Canvas>();
            everything=root.gameObject.AddComponent<CanvasGroup>();
            everything.interactable=everything.blocksRaycasts=false;
            everything.alpha=0;
            BuildRim();
            BuildGlass();
            BuildLids();
            yield return null;
            // What lies out there is seen through the binoculars, too. What he has on him is not.
            afar=Group("Afar");
            living=Group("Living");
            BuildThings();
            yield return null;
            BuildSigns();
            yield return null;
            BuildCorners();
            BuildHands();
            yield return null;
            BuildMiddle();
            BuildWolf();
            yield return null;
            BuildSay();
            BuildSpeech();
            BuildRaven();
            BuildCurtain();
            WakeAll(HudLook.WakeStart);
            active=this;
            enabled=true;
            NoiseSystem.OnNoiseEmitted+=Heard;
            state.LevelChanged+=Told;
            state.Reached+=Fulfilled;
            foreach(var e in early) if(Time.unscaledTime-e.at<30) Say(e.text,e.seconds,e.still);
            early.Clear();
        }

        void OnDestroy()
        {
            NoiseSystem.OnNoiseEmitted-=Heard;
            if(state is not null) { state.LevelChanged-=Told; state.Reached-=Fulfilled; }
            if(active!=this) return;
            active=null;
            log.Clear();
        }

        // The player's own camera, or whatever looks at the forest while he is a raven.
        Camera Eye()
        {
            if(own && own.isActiveAndEnabled) return own;
            if(eye && eye.isActiveAndEnabled) return eye;
            if(Time.unscaledTime<nextEye) return null;
            nextEye=Time.unscaledTime+.5f;
            return Camera.main ? Camera.main : FindFirstObjectByType<Camera>();
        }

        void LateUpdate()
        {
            float real=Time.unscaledDeltaTime,dt=Time.deltaTime;
            Curtain(real,dt);
            bool ready=state && player && health && inventory && state.Clock && state.Game;
            // The menu and the card at the end want the whole screen.
            bool covered=!ready || CampaignMenu.Open || state.Word("card").Length>0;
            shown=Mathf.MoveTowards(shown,covered ? 0 : 1,real*(covered ? 7 : 2.5f));
            if(everything.alpha!=shown) everything.alpha=shown;
            bool dead=ready && health.IsDead;
            life=Mathf.MoveTowards(life,dead ? 0 : 1,dt*1.4f);
            // A bright number costs the eyes their night.
            if(ready) glare=Mathf.MoveTowards(glare,state.Clock.IsNight ? HudLook.NightDim : 1,dt*.1f);
            float seen=life*glare*(1-HudLook.SpeechHush*Ease(hush)),near=seen*(1-glass.Shown),far=seen*(1-Mathf.Clamp01(shut));
            if(afar.alpha!=far) afar.alpha=far;
            if(living.alpha!=near) living.alpha=near;
            foreach(var b in blocks) b.Cover(shown<=0 || (b.living && (b.near ? near : far)<=0));
            if(!ready || shown<=0) return;

            size=root.rect.size;
            eye=Eye();
            if(wasDead && !dead) WakeAll(HudLook.WakeStart);
            // Whoever comes back from the menu has to find himself again.
            else if(wasCovered && !covered) WakeAll(HudLook.WakeShort);
            wasDead=dead;
            wasCovered=covered;
            Rim(dead,dt);
            Glass(dead,dt);
            Bunk(dead,dt);
            Speech(dead,dt);
            Messages(dt);
            Raven(dead,dt);
            // What the others do meanwhile he learns when he is back.
            if(life<=0) { reached.Clear(); return; }
            Corners(dt);
            Hands(dt);
            Middle(dead,dt);
            Wolf(dt);
            Signs(dt);
            if(!dead && !covered && !lies) Point();
        }

        // --- messages ---------------------------------------------------------------------

        // Subtitles of the walk: the newest line lies at the bottom, older ones move up and pale.
        sealed class Line
        {
            internal RectTransform rect;
            internal CanvasGroup group;
            internal TextMeshProUGUI text;
            internal string said;
            internal float left,read,alpha,x,y,tall;    // read: how long one still needs to read it
            internal Func<bool> still;
            internal float born,idle;                   // idle: how long its reason is gone
            internal bool benched;                      // said while he stood at the bench
        }

        Block say;
        bool saidNight;
        // Above the lower edge, or above the thing in his arms.
        float SayRise => Mathf.Lerp(HudLook.SayRise,size.y*.5f+HudLook.ArmsSay+overPrompt,Ease(arms));
        float overPrompt;
        readonly List<Line> free=new(),lines=new();

        void BuildSay()
        {
            say=Make("Say",root);
            for(int i=0;i<HudLook.SayAge.Length+1;i++)
            {
                var l=new Line {rect=Box(say.rect,"Line",lowerMiddle,0,0,HudLook.SayWide,40)};
                l.group=l.rect.gameObject.AddComponent<CanvasGroup>();
                l.group.alpha=0;
                Picture(Whole(l.rect,"Cloud"),HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,HudLook.CloudCorner);
                l.text=Text(Whole(l.rect,"Words"),HudLook.SaySize,Of(HudLook.Light),TextAlignmentOptions.Center);
                l.text.textWrappingMode=TextWrappingModes.Normal;
                var inner=l.text.rectTransform;
                inner.offsetMin=new Vector2(HudLook.SayPadX,HudLook.SayPadY);
                inner.offsetMax=-inner.offsetMin;
                free.Add(l);
            }
        }

        void Receive(string text,float seconds,Func<bool> still)
        {
            // The card of the morning names the sum. The journal has the sentence all the same.
            if(CardStands && OnCard(text)) return;
            // What the words under the crosshair say already is not said again. They show that they have heard him, and only the rest is told.
            if(promptOn)
            {
                string rest=Beyond(text,asked);
                if(rest.Length<text.Length) Nod();
                if(rest.Length==0) return;
                text=rest;
            }
            spoken=Time.time;
            // The corner under the clock already says what this night is like, and says it for just as long. A raven has no corners.
            if(state.Clock && !health.IsDead && state.Foretold && text==state.DuskText(state.Clock.CurrentDay)) return;
            // Nobody reads faster than about eighteen letters a second.
            float read=1.6f+text.Length/18f,wait=0;
            seconds=Mathf.Max(seconds,read);
            // The same answer again only stays longer.
            foreach(var old in lines)
                if(old.left>0 && old.said==text) { old.left=Mathf.Max(old.left,seconds); return; }
            // What has been read makes room, for it speaks of what was in front of him a moment ago. What has not stays until it is, and
            // only then the eyes come to the new one.
            foreach(var old in lines)
            {
                old.left=Mathf.Min(old.left,old.read);
                wait=Mathf.Max(0,old.left);
            }
            Line l;
            if(free.Count>0) { l=free[free.Count-1]; free.RemoveAt(free.Count-1); }
            else { l=lines[0]; lines.RemoveAt(0); }
            l.still=still;
            l.born=Time.time;
            l.idle=0;
            l.benched=still==null && state.AtBench;
            l.said=l.text.text=text;
            l.read=wait+read;
            l.left=Mathf.Max(seconds,l.read);
            l.alpha=0;
            l.y=-HudLook.SaySlide;
            // It keeps its place, even if he takes something or puts it away while he reads.
            bool beside=Holds && !loaded;
            l.x=beside ? -HudLook.HeldAside : 0;
            float wide=Even(l.text,beside ? HudLook.HeldWide : HudLook.SayWide,out l.tall);
            l.tall+=HudLook.SayPadY*2;
            l.rect.sizeDelta=new Vector2(wide+HudLook.SayPadX*2,l.tall);
            Move(l.rect,l.x,SayRise+l.y);
            lines.Add(l);
        }

        // What is left of a text without the sentences of the prompt. Numbers do not count, a clock runs on between the two.
        static string Beyond(string text,string prompt)
        {
            string rest="";
            for(int from=0,next;from<text.Length;from=next)
            {
                int end=text.IndexOf(". ",from,StringComparison.Ordinal);
                next=end<0 ? text.Length : end+2;
                string one=text.Substring(from,next-from);
                if(!Stands(Letters(one),prompt)) rest+=one;
            }
            return rest.TrimEnd();
        }

        static bool Stands(string words,string prompt)
        {
            foreach(string row in prompt.Split('\n'))
            {
                if(row.StartsWith("[",StringComparison.Ordinal)) continue;      // an offer, not an answer
                foreach(string one in row.Split(new[] {". "},StringSplitOptions.None))
                {
                    // "A brew takes 3 mushrooms" stands in "A brew takes 3 mushrooms, you have 1".
                    string said=Letters(one);
                    if(said==words || words.Length>=10 && said.StartsWith(words,StringComparison.Ordinal)) return true;
                }
            }
            return false;
        }

        static string Letters(string text)
        {
            var s=new StringBuilder(text.Length);
            foreach(char c in text) if(char.IsLetter(c)) s.Append(char.ToLowerInvariant(c));
            return s.ToString();
        }

        bool Holds => selected>=0 && slot[selected].prefab.Length>0 && !lies && !health.IsDead;

        // As wide as it has to be, at most so much. Lines of about the same length instead of long ones and a lonely word.
        static float Even(TextMeshProUGUI text,float most,out float tall)
        {
            float wide=Mathf.Min(most,Mathf.Ceil(text.preferredWidth)+1);
            tall=text.GetPreferredValues(wide,0).y;
            if(wide<most) return wide;
            for(float step=wide*.25f;step>4;step*=.5f)
                if(text.GetPreferredValues(wide-step,0).y<tall+1) wide-=step;
            return wide;
        }

        // Not called behind the menu: a line waits there until somebody can read it. It waits, too, while somebody speaks.
        void Messages(float dt)
        {
            if(hush>0) say.Set(Mathf.Min(say.Shown,1-Ease(hush)));
            if(hush>.5f) return;
            float up=Mathf.MoveTowards(arms,loaded ? 1 : 0,dt*3.5f);
            arms=up;
            overPrompt=Near(overPrompt,loaded && promptOn && askTop>0 ? Mathf.Max(0,askTop+4-HudLook.ArmsSay) : 0,dt);
            bool turned=state.Clock.IsNight!=saidNight;
            saidNight=state.Clock.IsNight;
            float y=0,room=arms>0 ? 150 : Mathf.Max(70,size.y*.5f-HudLook.SayRise-HudLook.PromptDrop-HudLook.KeySize);
            int age=0;
            for(int i=lines.Count-1;i>=0;i--)
            {
                var l=lines[i];
                l.left-=dt;
                l.read-=dt;
                // What was said in the night is over with the night. What came together with the dawn is about the dawn.
                if(turned && Time.time>l.born+2) l.left=Mathf.Min(l.left,0);
                bool reason=l.still!=null ? l.still() : !l.benched || l.read>0 || state.AtBench;
                l.idle=reason ? 0 : l.idle+dt;
                if(l.idle>.7f) l.left=Mathf.Min(l.left,0);
                if(age>=HudLook.SayAge.Length || (age>0 && y+l.tall>room)) l.left=Mathf.Min(l.left,0);
                // Three rows at the crosshair reach down to it. It waits until he has looked away and is read then.
                bool under=age>0 && promptOn && y+l.tall>size.y*.5f-HudLook.SayRise+askTop-askSize.y-HudLook.SayPadY;
                // Above a heavy piece there is room for one of them, and only for a short one, as long as the title of the day stands there.
                under|=arms>0 && title.Shown>0 && (age>0 || SayRise+l.tall-HudLook.SayPadY>size.y*.5f+HudLook.StampRise-HudLook.StampWordDrop-HudLook.StampWord);
                if(under) { l.left+=dt; l.read+=dt; }
                float goal=l.left>0 && !under ? HudLook.SayAge[Mathf.Min(age,HudLook.SayAge.Length-1)] : 0;
                l.alpha=Mathf.MoveTowards(l.alpha,goal,dt/(goal>l.alpha ? .3f : age>0 ? HudLook.SayPush : .8f));
                if(l.left<=0 && l.alpha<=0)
                {
                    l.group.alpha=0;
                    lines.RemoveAt(i);
                    free.Add(l);
                    continue;
                }
                l.y=Mathf.Lerp(l.y,y,1-Mathf.Exp(-9*dt));
                Move(l.rect,l.x,SayRise+l.y);
                l.group.alpha=Ease(l.alpha);
                y+=l.tall+HudLook.SayGap;
                age++;
            }
            say.Set(lines.Count>0 ? 1-Ease(hush) : 0);
        }

        // --- raven ------------------------------------------------------------------------

        Block raven;
        TextMeshProUGUI ravenText;
        int ravenKind=-1,ravenLeft=-1;
        float allFallen;

        void BuildRaven()
        {
            raven=Make("Raven",root);
            Picture(Box(raven.rect,"Cloud",lowerMiddle,0,HudLook.RavenRise-24,860,70),HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,HudLook.CloudCorner);
            ravenText=Text(Box(raven.rect,"Words",lowerMiddle,0,HudLook.RavenRise,900,24),HudLook.RavenSize,Of(HudLook.Light),TextAlignmentOptions.Capline);
        }

        void Raven(bool dead,float dt)
        {
            raven.Step(dead ? 1 : 0,dt,1.2f,.5f);
            if(!dead) { allFallen=0; return; }
            var clock=state.Clock;
            bool all=true;
            foreach(var p in PlayerHealth.AllPlayers) all&=!p || p.IsDead;
            allFallen=all ? allFallen+dt : 0;
            bool last=clock.IsPermanentNight || clock.CurrentDay>=CampaignRules.LastMorning;
            // Nobody is left to walk: the campaign skips to the dawn a few seconds later.
            float dawn=clock.IsNight ? clock.PhaseTimeRemaining : float.MaxValue;
            if(all) dawn=Mathf.Min(dawn,HudLook.AllFallenTime-allFallen);
            int kind=last ? 2 : dawn<float.MaxValue ? 1 : 0;
            int left=kind==1 ? Mathf.Max(0,Mathf.CeilToInt(dawn)) : 0;
            if(kind==ravenKind && left==ravenLeft) return;
            ravenKind=kind;
            ravenLeft=left;
            if(kind==1) ravenText.SetText(CampaignWords.T(HudWords.RavenNight),left/60,left%60);
            else ravenText.text=kind==2 ? HudWords.RavenLast : HudWords.RavenDay;
        }

        // --- curtain ----------------------------------------------------------------------

        Canvas curtain;
        Image curtainImage;
        float curtainNow,curtainTo,curtainPace=1,curtainHeld;

        // Above everything, also when the HUD itself is hidden.
        void BuildCurtain()
        {
            var top=Surface(transform,"Curtain",500);
            curtain=top.GetComponent<Canvas>();
            curtainImage=Picture(Whole(top,"Black"),null,Color.black);
            curtain.enabled=false;
        }

        void Curtain(float real,float dt)
        {
            if(curtainNow<=0 && curtainTo<=0) return;
            // Whoever drew it may be gone. Black for good is worse than a ladder without a curtain.
            if(curtainTo>=1 && (curtainHeld+=dt)>8) { curtainTo=0; curtainPace=1.6f; }
            curtainNow=Mathf.MoveTowards(curtainNow,curtainTo,real*curtainPace);
            // A pause on the ladder stops the time, and with it whoever would open the curtain. The menu must stay visible.
            curtain.enabled=curtainNow>0 && !CampaignMenu.Open;
            // Blending is linear, the eye is not.
            Dim(curtainImage,1-Mathf.Pow(1-curtainNow,2.2f));
        }
    }
}
