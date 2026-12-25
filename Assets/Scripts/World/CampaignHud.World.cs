using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // Everything that has a direction: the wolf at the rim of the screen, marks, friends, their backpacks and voices.
    internal sealed partial class CampaignHud
    {
        // --- rim of the screen --------------------------------------------------------------

        Block rim;
        Image dark,lurk,sense,flash,wound,slash;
        float beatIn=.3f,beatAt=-9,fear,senseShown,woundAt=-9;
        float lurkShown,lurkBeat,nextLit;
        bool lit;
        Vector2 senseSide=Vector2.up,lurkSide=Vector2.up;
        Vector3 woundFrom;
        bool woundKnown;

        void BuildRim()
        {
            rim=Make("Rim",root);
            dark=Picture(Whole(rim.rect,"Dark"),HudArt.Edge,Color.black);
            lurk=Picture(Box(rim.rect,"Lurk",middle,0,0,900,900),HudArt.Glow,Color.black);
            sense=Picture(Box(rim.rect,"Sense",middle,0,0,900,900),HudArt.Glow,Of(HudLook.Blood));
            wound=Picture(Whole(rim.rect,"Wound"),HudArt.Wound,Of(HudLook.Blood));
            flash=Picture(Whole(rim.rect,"Flash"),null,Of(HudLook.Blood));
            slash=Picture(Box(rim.rect,"Blow",middle,0,0,HudLook.BlowSize,HudLook.BlowSize),HudArt.Slash,Of(HudLook.Blow));
            foreach(var i in new[] {dark,lurk,sense,wound,flash,slash}) i.canvasRenderer.SetAlpha(0);
        }

        // Called for the local player only. On a host the same blow is told twice.
        void Wound()
        {
            if(Time.time-woundAt<.3f) return;
            woundAt=Time.time;
            hearts.Wake(HudLook.WakeLong);
            woundKnown=false;
            // Iron bites from below. Whoever is held can only be struck by a wolf that stands beside him.
            float near=state.HeldUntil>Time.timeAsDouble ? 5*5 : 30*30;
            foreach(var w in WerewolfAI.All)
            {
                if(!w || !w.IsActiveInWorld) continue;
                float d=(w.transform.position-player.transform.position).sqrMagnitude;
                if(d>=near) continue;
                near=d;
                woundKnown=true;
                woundFrom=w.transform.position;
            }
        }

        // Direction on the screen: right is right, up is ahead.
        Vector2 Bearing(Vector3 to)
        {
            var t=eye.transform;
            var ahead=Vector3.ProjectOnPlane(t.forward,Vector3.up);
            if(ahead.sqrMagnitude<.001f) ahead=Vector3.ProjectOnPlane(t.up,Vector3.up);
            ahead.Normalize();
            var way=to-t.position;
            var d=new Vector2(way.x*ahead.z-way.z*ahead.x,way.x*ahead.x+way.z*ahead.z);
            return d.sqrMagnitude>.0001f ? d.normalized : Vector2.up;
        }

        void Rim(bool dead,float dt)
        {
            float near=float.MaxValue,far=HudLook.StalkFar;
            var where=Vector3.zero;
            WerewolfAI stalker=null;
            if(eye && !dead)
                foreach(var w in WerewolfAI.All)
                {
                    if(!w || !w.IsActiveInWorld || w.IsAsleep) continue;
                    float d=Vector3.Distance(w.transform.position,eye.transform.position);
                    if(d<near) { near=d; where=w.transform.position; }
                    if(d<far && w.CurrentState==WerewolfState.Stalking) { far=d; stalker=w; }
                }

            // The same steps as CampaignSound.Dread takes, so that the dark comes with the sound of the heart.
            float close=Mathf.Clamp01(1-near/HudLook.DreadFar);
            if(close<=0) beatIn=.3f;
            else if((beatIn-=dt)<=0) { beatIn=Mathf.Lerp(1.25f,.52f,close); beatAt=Time.time; }
            fear=Mathf.MoveTowards(fear,close,dt*1.6f);
            float black=fear*(HudLook.DreadRest+HudLook.DreadBeat*Pulse(Time.time-beatAt));
            Dim(dark,black);
            Lurk(stalker,far,dt);

            float scent=!dead && bitten>0 && near<HudLook.SenseFar ? Mathf.Lerp(HudLook.SenseLow,HudLook.SenseHigh,Mathf.Pow(1-near/HudLook.SenseFar,1.4f)) : 0;
            senseShown=Mathf.MoveTowards(senseShown,scent,dt*.7f);
            if(senseShown>0)
            {
                if(scent>0) senseSide=Turn(senseSide,Bearing(where),1-Mathf.Exp(-7*dt));
                Lean(sense.rectTransform,senseSide,1);
                Dim(sense,senseShown*(.86f+.14f*Mathf.Sin(Time.time*2.1f)));
            }
            else Dim(sense,0);

            float hurt=Time.time-woundAt;
            float red=hurt<2 ? Mathf.Exp(-hurt*5.5f)*HudLook.FlashHigh : 0,rest=hurt<2 ? Ease(1-hurt/HudLook.WoundTime)*HudLook.WoundHigh : 0;
            Dim(flash,red);
            Dim(wound,rest);
            float blow=hurt<HudLook.BlowTime && woundKnown && eye && !dead ? Ease((HudLook.BlowTime-hurt)/.5f)*Mathf.Clamp01(hurt/.05f) : 0;
            if(blow>0)
            {
                var d=Bearing(woundFrom);
                slash.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            }
            Dim(slash,blow);
            rim.Set(black>0 || lurkShown>0 || senseShown>0 || red>0 || rest>0 || blow>0 ? 1 : 0);
        }

        // He keeps to the edge of the light and waits for a back. No arrow, no word: his side of the picture grows dark and breathes
        // with the heart until the player turns to him. A lamp on him, no matter whose, takes most of it away.
        void Lurk(WerewolfAI stalker,float far,float dt)
        {
            float goal=0;
            if(stalker)
            {
                if(Time.time>=nextLit)
                {
                    nextLit=Time.time+.2f;
                    lit=Lit(stalker);
                }
                var way=Bearing(stalker.transform.position);
                goal=Mathf.Lerp(HudLook.StalkHigh,HudLook.StalkLow,Mathf.InverseLerp(6,HudLook.StalkFar,far))*
                    Ease(Mathf.InverseLerp(HudLook.StalkAhead,HudLook.StalkAside,way.y))*(lit ? HudLook.StalkLit : 1);
                lurkSide=lurkShown<=0 ? way : Turn(lurkSide,way,1-Mathf.Exp(-7*dt));
            }
            lurkShown=Mathf.MoveTowards(lurkShown,goal,dt*.7f);
            // The beat, but slowly, as a chest rises.
            lurkBeat=Mathf.Lerp(lurkBeat,Pulse(Time.time-beatAt),1-Mathf.Exp(-4.5f*dt));
            if(lurkShown>0) Lean(lurk.rectTransform,lurkSide,HudLook.StalkWide);
            Dim(lurk,lurkShown*(1-HudLook.StalkBeat+HudLook.StalkBeat*Mathf.Clamp01(lurkBeat*2.4f)));
        }

        // Is anybody's lamp on him, with nothing in between? Every machine finds out for itself: it knows all lamps.
        static bool Lit(WerewolfAI w)
        {
            var chest=w.transform.position+Vector3.up*1.4f;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead || !p.TryGetComponent<PlayerFlashlight>(out var l) || !l.IsOn || !l.IsPointInLightCone(chest)) continue;
                var from=p.transform.position+Vector3.up*1.5f;
                if(!Physics.Linecast(from+(chest-from).normalized*.7f,chest,out var hit,~0,QueryTriggerInteraction.Ignore) ||
                    hit.collider.transform.IsChildOf(w.transform)) return true;
            }
            return false;
        }

        // A glow on the rim, on the side something is: tall at the left and the right, wide above and below.
        void Lean(RectTransform glow,Vector2 way,float big)
        {
            var half=size*.5f;
            var at=way*Mathf.Min(half.x/Mathf.Max(.001f,Mathf.Abs(way.x)),half.y/Mathf.Max(.001f,Mathf.Abs(way.y)));
            float side=Ease(Mathf.InverseLerp(.55f,1,Mathf.Abs(at.x)/half.x));
            glow.anchoredPosition=at;
            glow.localScale=new Vector3(Mathf.Lerp(1.7f,.8f,side)*big,Mathf.Lerp(.62f,1.35f,side)*big,1);
        }

        // Around the shorter side, also when the wolf jumps from one edge to the other.
        static Vector2 Turn(Vector2 from,Vector2 to,float t)
        {
            float a=Mathf.LerpAngle(Mathf.Atan2(from.y,from.x)*Mathf.Rad2Deg,Mathf.Atan2(to.y,to.x)*Mathf.Rad2Deg,t)*Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a),Mathf.Sin(a));
        }

        // --- signs in the world -----------------------------------------------------------------

        // Where a point of the world is, counted from the middle of the canvas. When it is out of sight the point lies on the rim,
        // at the binoculars on the edge of the two openings.
        bool Project(Vector3 at,float margin,out Vector2 p)
        {
            var v=eye.WorldToViewportPoint(at);
            p=new Vector2((v.x-.5f)*size.x,(v.y-.5f)*size.y);
            if(v.z<0) p=-p;
            if(!float.IsFinite(p.x) || !float.IsFinite(p.y)) p=Vector2.down;
            if(peers)
            {
                float far=p.magnitude;
                if(v.z>.05f && far<1) return true;
                var way=far<1 ? Vector2.down : p/far;
                float room=HudShapes.Opening(way.x,way.y,tubes.Radius-margin,tubes.Apart);
                if(v.z>.05f && far<=room) return true;
                p=way*room;
                return false;
            }
            var half=size*.5f-new Vector2(margin,margin);
            if(v.z>.05f && Mathf.Abs(p.x)<=half.x && Mathf.Abs(p.y)<=half.y) return true;
            if(p.sqrMagnitude<1) p=Vector2.down;
            p*=Mathf.Min(half.x/Mathf.Max(.001f,Mathf.Abs(p.x)),half.y/Mathf.Max(.001f,Mathf.Abs(p.y)));
            return false;
        }

        sealed class Sign
        {
            internal RectTransform rect,arrow;
            internal CanvasGroup group;
            internal Image icon,arrowIcon;
            internal TextMeshProUGUI name,away;
            internal Vector3 at;
            internal string who="";
            internal float born,until,alpha,told=-99,size=1;
            internal Vector3 to;                    // where a sign that moves is on its way to
            internal int metres=-1;
            internal DeathBackpack bag;
            internal bool mine;
        }

        Block signs;
        readonly List<Sign> marks=new(),packs=new();
        readonly List<Tag> tags=new();
        float nextPacks,packsUntil,nextPoint;

        void BuildSigns()
        {
            signs=Make("Signs",afar.transform);
            // Four players may point at once, and the binoculars find the wolf and something in the grass.
            for(int i=0;i<6;i++) marks.Add(NewSign(HudIcon.Mark,HudLook.Amber));
        }

        Sign NewSign(HudIcon icon,float[] tone)
        {
            var s=new Sign {rect=Box(signs.rect,icon.ToString(),middle,0,0,0,0)};
            s.group=s.rect.gameObject.AddComponent<CanvasGroup>();
            s.group.alpha=0;
            Picture(Box(s.rect,"Halo",middle,0,0,76,76),HudArt.Glow,Of(HudLook.Shadow,.7f));
            s.icon=Icon(s.rect,middle,0,0,HudLook.MarkIcon,icon,Of(tone));
            s.arrowIcon=Icon(s.rect,middle,0,0,HudLook.MarkArrow,HudIcon.Arrow,Of(tone));
            s.arrow=s.arrowIcon.rectTransform;
            float half=HudLook.MarkIcon*.5f;
            s.name=Text(Box(s.rect,"Name",middle,0,half+13,200,18),HudLook.MarkName,Of(HudLook.Light),TextAlignmentOptions.Capline,"",HudFace.Strong);
            s.away=Text(Box(s.rect,"Away",middle,0,-half-12,100,18),HudLook.MarkAway,Of(HudLook.Light,.92f),TextAlignmentOptions.Capline,"",HudFace.Strong);
            return s;
        }

        // What the game marks by itself comes under these names and has a sign of its own. Every other name is a friend.
        const string Beast="Wolf",Crate="Crate",Crows="Crows";

        void Pin(Vector3 at,string who)
        {
            who??="";
            bool beast=who==Beast;
            Sign s=null;
            if(beast)
            {
                // He is told again and again while he walks, and in some nights there are two of him: every one keeps the sign
                // that is nearest and has not been moved in the same breath.
                float near=60*60;
                foreach(var m in marks)
                {
                    if(m.until<=Time.time || m.who!=who || Time.time-m.told<1) continue;
                    float d=(m.to-at).sqrMagnitude;
                    if(d<near) { near=d; s=m; }
                }
            }
            // One mark a person. The oldest one goes when more people point than there are marks.
            else foreach(var m in marks) if(m.until>Time.time && m.who==who) { s=m; break; }
            bool walks=beast && s!=null;
            if(s==null)
            {
                s=marks[0];
                foreach(var m in marks) if(m.until<s.until) s=m;
            }
            s.to=at;
            s.told=Time.time;
            s.until=Time.time+HudLook.MarkTime;
            if(walks) return;
            s.at=at;
            s.born=Time.time;
            s.who=who;
            s.name.text=who;
            var (icon,tone,big)=who switch
            {
                Beast => (HudIcon.Wolf,HudLook.Rust,1.2f), Crate => (HudIcon.Crate,HudLook.Light,1), Crows => (HudIcon.Crow,HudLook.Light,1.15f),
                _ => (HudIcon.Mark,HudLook.Amber,1f)
            };
            s.size=big;
            s.icon.sprite=HudArt.Icon(icon);
            s.icon.color=s.arrowIcon.color=Of(tone);
        }

        void Point()
        {
            if(!Input.GetMouseButtonDown(2) || !eye || Cursor.lockState!=CursorLockMode.Locked || Time.time<nextPoint) return;
            nextPoint=Time.time+.35f;
            var from=eye.transform.position;
            var way=eye.transform.forward;
            // His own hands and what they hold are in the way.
            for(int i=0;i<4;i++)
            {
                if(!Physics.Raycast(from,way,out var hit,HudLook.PointFar,~0,QueryTriggerInteraction.Ignore)) return;
                if(!hit.collider.transform.IsChildOf(player.transform))
                {
                    state.Point(player.gameObject,hit.point);
                    return;
                }
                from=hit.point+way*.02f;
            }
        }

        // One sign at its place, or at the rim with an arrow. Returns true while something can be seen.
        bool Show(Sign s,Vector3 at,float goal,bool clamp,float dt)
        {
            if(goal<=0 && s.alpha<=0) return false;
            bool inside=Project(at,HudLook.MarkRim,out var p);
            if(!inside && !clamp) goal=0;
            s.alpha=Mathf.MoveTowards(s.alpha,goal,dt*(goal>s.alpha ? 7 : 2.5f));
            if(s.group.alpha!=s.alpha) s.group.alpha=s.alpha;
            if(s.alpha<=0) return false;
            s.rect.anchoredPosition=p;
            float pop=s.size*(1+.5f*Mathf.Exp(-(Time.time-s.born)*9));
            s.icon.rectTransform.localScale=new Vector3(pop,pop,1);
            if(s.arrowIcon.enabled==inside) s.arrowIcon.enabled=!inside;
            if(!inside)
            {
                var way=p.normalized;
                s.arrow.anchoredPosition=way*(HudLook.MarkIcon*.5f+HudLook.MarkArrow*.5f+4);
                s.arrow.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(way.y,way.x)*Mathf.Rad2Deg);
            }
            int metres=Mathf.RoundToInt(Vector3.Distance(at,player.transform.position));
            if(metres!=s.metres)
            {
                s.metres=metres;
                s.away.SetText(HudWords.Metres,metres);
            }
            return true;
        }

        void Signs(float dt)
        {
            bool any=false;
            if(eye)
            {
                foreach(var m in marks)
                {
                    float left=m.until-Time.time;
                    m.at=Vector3.Lerp(m.at,m.to,1-Mathf.Exp(-1.8f*dt));
                    any|=Show(m,m.at,left>0 ? Mathf.Clamp01(left/.7f) : 0,true,dt);
                }
                any|=Ways(dt);
                any|=Packs(dt);
                any|=Friends(dt);
            }
            signs.Set(any ? 1 : 0);
        }

        // --- backpacks ------------------------------------------------------------------------------

        // Clients have no list of backpacks. They are looked for once in a while, and only after somebody has died.
        bool Packs(float dt)
        {
            foreach(var p in PlayerHealth.AllPlayers) if(p && p.IsDead) { packsUntil=Time.time+10; break; }
            if(Time.time>=nextPacks && Time.time<packsUntil)
            {
                nextPacks=Time.time+1.5f;
                foreach(var bag in FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None))
                {
                    var owner=bag.OwnerHealth;
                    bool mine=owner==health;
                    // A friend who may still be raised, or the player's own things waiting in the forest.
                    if(mine ? health.IsDead || bag.StoredItemCount<=0 : !bag.CanFieldRevive) continue;
                    packsUntil=Time.time+10;
                    Sign s=null;
                    foreach(var known in packs) if(known.bag==bag) { s=known; break; }
                    if(s==null) foreach(var idle in packs) if(!idle.bag && idle.alpha<=0) { s=idle; break; }
                    if(s==null) packs.Add(s=NewSign(HudIcon.Pack,HudLook.Alarm));
                    if(s.bag!=bag)
                    {
                        s.bag=bag;
                        s.mine=mine;
                        s.born=Time.time;
                        s.name.text=mine ? HudWords.MyPack : state.NameOf(owner.gameObject);
                        s.icon.color=s.arrowIcon.color=Of(mine ? HudLook.Amber : HudLook.Alarm);
                    }
                    s.until=Time.time+2;
                }
            }
            bool any=false,saves=slot[Mathf.Max(0,selected)].prefab=="Defibrillator";
            foreach(var s in packs)
            {
                if(s.bag) s.at=s.bag.transform.position+Vector3.up*.55f;
                if(s.until<=Time.time) s.bag=null;
                // Far ones only whisper. With the cure in the hand the way is always shown.
                float far=Vector3.Distance(s.at,player.transform.position);
                float goal=s.bag ? Mathf.Lerp(1,.45f,Mathf.InverseLerp(30,160,far)) : 0;
                any|=Show(s,s.at,goal,saves && !s.mine,dt);
            }
            return any;
        }

        // --- friends ----------------------------------------------------------------------------------

        // A voice: a microphone and a name in the lower left corner, for those who cannot be seen.
        sealed class Voice
        {
            internal RectTransform rect;
            internal CanvasGroup group;
            internal TextMeshProUGUI name;
            internal float heard=-9,alpha,y=-1;
        }

        sealed class Tag
        {
            internal PlayerHealth who;
            internal PlayerController body;
            internal RectTransform rect;
            internal CanvasGroup group;
            internal TextMeshProUGUI name;
            internal Image mic;
            internal Voice voice;
            internal float alpha,micShown,nextName,nextLook;
            internal bool here,clear;
        }

        Voice mine;

        Voice NewVoice(string name)
        {
            var v=new Voice {rect=Box(talk.rect,"Voice",lowerLeft,HudLook.Side,HudLook.Bottom+HudLook.TalkRise,240,HudLook.TalkStep)};
            v.group=v.rect.gameObject.AddComponent<CanvasGroup>();
            v.group.alpha=0;
            Icon(v.rect,lowerLeft,2,(HudLook.TalkStep-HudLook.TalkIcon)*.5f,HudLook.TalkIcon,HudIcon.Mic,Of(HudLook.Light));
            v.name=Text(Box(v.rect,"Name",lowerLeft,HudLook.TalkIcon+11,0,200,HudLook.TalkStep),HudLook.NameSize,Of(HudLook.Light),
                TextAlignmentOptions.CaplineLeft,name,HudFace.Strong);
            return v;
        }

        Tag TagOf(PlayerHealth who)
        {
            Tag free=null;
            foreach(var t in tags)
            {
                if(ReferenceEquals(t.who,who)) return t;
                if(t.who is null && t.alpha<=0) free=t;
            }
            if(free==null)
            {
                free=new Tag {rect=Box(signs.rect,"Friend",middle,0,0,0,0)};
                free.group=free.rect.gameObject.AddComponent<CanvasGroup>();
                free.group.alpha=0;
                free.name=Text(Box(free.rect,"Name",middle,0,0,240,20),HudLook.NameSize,Of(HudLook.Light),TextAlignmentOptions.Capline,"",HudFace.Strong);
                free.mic=Icon(free.rect,middle,0,19,HudLook.TalkIcon,HudIcon.Mic,Of(HudLook.Amber));
                free.mic.canvasRenderer.SetAlpha(0);
                free.voice=NewVoice("");
                tags.Add(free);
            }
            free.who=who;
            free.body=who.GetComponent<PlayerController>();
            free.nextName=free.nextLook=0;
            free.clear=false;
            return free;
        }

        bool Friends(float dt)
        {
            foreach(var t in tags) t.here=false;
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && !ReferenceEquals(p,health)) TagOf(p).here=true;

            float rise=HudLook.Bottom+(bitten>0 ? HudLook.TalkRise : HudLook.BiteRise);
            bool any=false,voices=false;
            mine??=NewVoice(HudWords.You);
            voices|=Speak(mine,CampaignVoice.Talking(player.netId),dt,ref rise);
            foreach(var t in tags)
            {
                if(!t.here) t.who=null; // left the session
                float goal=0;
                bool speaks=false;
                if(t.who is not null)
                {
                    if(Time.time>=t.nextName)
                    {
                        // The name arrives after the body does. Asking for it builds a key, so not every frame.
                        t.nextName=Time.time+3;
                        string name=state.NameOf(t.who.gameObject);
                        t.name.text=name;
                        t.voice.name.text=name;
                    }
                    speaks=CampaignVoice.Talking(t.who.netId);
                    if(!t.who.IsDead) goal=Seen(t);
                }
                t.alpha=Mathf.MoveTowards(t.alpha,goal,dt*3.5f);
                if(t.group.alpha!=t.alpha) t.group.alpha=t.alpha;
                t.micShown=Mathf.MoveTowards(t.micShown,speaks ? 1 : 0,dt*6);
                Dim(t.mic,t.micShown);
                any|=t.alpha>0;
                voices|=Speak(t.voice,speaks && t.alpha<.3f,dt,ref rise);
            }
            talk.Set(voices ? 1 : 0);
            return any;
        }

        // How clearly a name is read over a head: near, in view, nothing in between.
        float Seen(Tag t)
        {
            var feet=t.who.transform.position;
            float far=Vector3.Distance(feet,eye.transform.position);
            if(far>HudLook.NameNear) return 0;
            var head=feet+Vector3.up*(t.body && t.body.IsCrouching ? HudLook.CrouchHeight : HudLook.HeadHeight);
            if(!Project(head,0,out var p)) return 0;
            t.rect.anchoredPosition=p+new Vector2(0,12);
            if(Time.time>=t.nextLook)
            {
                t.nextLook=Time.time+.2f;
                t.clear=!Physics.Linecast(eye.transform.position,head-Vector3.up*.4f,out var hit,~0,QueryTriggerInteraction.Ignore) ||
                    hit.collider.transform.IsChildOf(t.who.transform) || hit.collider.transform.IsChildOf(player.transform);
            }
            return t.clear ? Mathf.InverseLerp(HudLook.NameNear,HudLook.NameNear-8,far)*.92f : 0;
        }

        // Rows stand on one another in the order of the crew. A pause between two words is not the end.
        bool Speak(Voice v,bool talking,float dt,ref float rise)
        {
            if(talking) v.heard=Time.time;
            bool on=Time.time-v.heard<.45f;
            v.alpha=Mathf.MoveTowards(v.alpha,on ? .85f : 0,dt*(on ? 7 : 3));
            if(v.group.alpha!=v.alpha) v.group.alpha=v.alpha;
            if(v.alpha<=0) { v.y=-1; return false; }
            v.y=v.y<0 ? rise : Mathf.Lerp(v.y,rise,1-Mathf.Exp(-10*dt));
            Move(v.rect,HudLook.Side,v.y);
            if(on) rise+=HudLook.TalkStep;
            return true;
        }
    }
}
