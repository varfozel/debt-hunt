using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // What there is to find: the price of everything that lies on the ground, a question mark over a small place nobody has searched,
    // the names of the big places, and at night the relics.
    internal sealed partial class CampaignHud
    {
        // --- things on the ground -----------------------------------------------------------------

        // Picture, name and price above a thing, and a thread down to it when the words had to move up.
        sealed class Ware
        {
            internal RectTransform rect,cloud,thread;
            internal CanvasGroup group;
            internal Image icon;
            internal TextMeshProUGUI name,price;
            internal readonly Image[] pips=new Image[CampaignRules.Blows];
            internal LootItem item;
            internal int worth=-1,better=-1,stack=-1;
            internal float alpha,lift,far,half,nextLook;
            internal bool here,clear,meant;     // meant: the goal speaks of it, its icon is amber then
        }

        struct Patch { internal float left,bottom,right,top; }

        Block things;
        readonly Ware[] wares=new Ware[HudLook.WareMost+3];     // those that are shown and those that are just going out
        readonly Ware[] rows=new Ware[HudLook.WareMost+3];
        readonly List<LootItem> heap=new();
        readonly LootItem[] nearest=new LootItem[HudLook.WareMost*2];
        readonly float[] nearestFar=new float[HudLook.WareMost*2];
        readonly Patch[] laid=new Patch[HudLook.WareMost+3];
        LootItem aimed;
        float nextHeap,nextAimed;

        void BuildThings()
        {
            things=Make("Things",afar.transform);
            for(int i=0;i<wares.Length;i++)
            {
                var w=wares[i]=new Ware {rect=Box(things.rect,"Thing",middle,0,0,0,0),nextLook=i*.03f};
                w.group=w.rect.gameObject.AddComponent<CanvasGroup>();
                w.group.alpha=0;
                w.thread=Box(w.rect,"Thread",middle,0,-HudLook.WareTall*.5f,1.4f,10);
                w.thread.pivot=new Vector2(.5f,1);
                Picture(w.thread,null,Of(HudLook.Light,.42f));
                w.cloud=Box(w.rect,"Cloud",middle,0,0,100,HudLook.WareTall+HudLook.WarePad);
                Picture(w.cloud,HudArt.Soft,Of(HudLook.Shadow,HudLook.WarePlate),true,HudLook.CloudCorner*1.15f);
                w.icon=Icon(w.rect,middle,0,0,HudLook.WareIcon,HudIcon.Dot,Of(HudLook.Light));
                w.name=Text(Box(w.rect,"Name",middle,0,0,200,HudLook.WareTall),HudLook.WareSize,Of(HudLook.Light,.94f),TextAlignmentOptions.CaplineLeft);
                w.price=Text(Box(w.rect,"Price",middle,0,0,80,HudLook.WareTall),HudLook.WarePrice,Of(HudLook.Price),TextAlignmentOptions.CaplineLeft,"",
                    HudFace.Strong);
                for(int k=0;k<w.pips.Length;k++) w.pips[k]=Icon(w.rect,middle,0,0,HudLook.PipSize,HudIcon.Dot,Of(HudLook.Amber));
            }
        }

        // Called when all signs have found their places: a tag goes out of their way, not the other way round.
        bool Wares(float dt)
        {
            float range=night || last ? HudLook.WareNight : HudLook.WareFar;
            bool wanted=HudMarks.Level==HudMarks.All && !peers && !lies && !health.IsDead && bench.Shown<=0;
            if(wanted && Time.time>=nextHeap)
            {
                nextHeap=Time.time+.2f;
                Gather(range);
            }
            if(Time.time>=nextAimed)
            {
                nextAimed=Time.time+.1f;
                aimed=wanted ? Under() : null;
            }
            int count=0;
            var me=player.transform.position;
            foreach(var w in wares)
            {
                if(w.item is null) continue;
                bool gone=!w.item || w.item.IsInInventory;
                if(!gone) w.far=Vector3.Distance(w.item.transform.position,me);
                if((gone || !w.here || !wanted) && w.alpha<=0) { w.item=null; continue; }
                if(gone || !wanted) w.here=false;
                // The nearest one takes its place first.
                int at=count++;
                while(at>0 && rows[at-1].far>w.far) { rows[at]=rows[at-1]; at--; }
                rows[at]=w;
            }
            bool any=false;
            int placed=0;
            for(int i=0;i<count;i++) any|=Hang(rows[i],range,ref placed,dt);
            return any;
        }

        // The nearest things, at most as many as anybody wants to read at once.
        void Gather(float range)
        {
            var me=player.transform.position;
            state.Lying(me,range,heap);
            int count=0;
            foreach(var item in heap)
            {
                if(item is FlareItem {Burning: true}) continue;
                float far=Vector3.Distance(item.transform.position,me);
                // Mushrooms grow everywhere. They are told only to those who nearly step on them.
                if(CampaignState.Is(item,"ForestMushroom") && far>HudLook.WareSmall) continue;
                // What lies behind him or under his feet needs no tag and must not take the place of one that he could read.
                var v=eye.WorldToViewportPoint(item.transform.position+Vector3.up*.2f);
                if(v.z<.25f || v.x<-.08f || v.x>1.08f || v.y<-.1f || v.y>1.08f) continue;
                int at=count<nearest.Length ? count++ : nearest.Length;
                while(at>0 && nearestFar[at-1]>far)
                {
                    if(at<nearest.Length) { nearest[at]=nearest[at-1]; nearestFar[at]=nearestFar[at-1]; }
                    at--;
                }
                if(at>=nearest.Length) continue;
                nearest[at]=item;
                nearestFar[at]=far;
            }
            heap.Clear();
            foreach(var w in wares) w.here=false;
            int taken=0;
            for(int i=0;i<count;i++)
            {
                var item=nearest[i];
                nearest[i]=null;
                // Neither must what lies behind a wall, when there is more than anybody wants to read.
                if(taken>=HudLook.WareMost || (count>HudLook.WareMost && !Clear(item))) continue;
                taken++;
                Ware known=null,free=null;
                foreach(var w in wares)
                {
                    if(ReferenceEquals(w.item,item)) { known=w; break; }
                    if(free==null && w.item is null) free=w;
                }
                if(known==null && (known=free)!=null)
                {
                    known.item=item;
                    known.far=nearestFar[i];
                    known.lift=0;
                    known.nextLook=0;
                    known.clear=false;
                    known.worth=-1;
                }
                if(known==null) continue;
                known.here=true;
                Price(known);
            }
        }

        // The words are written again only when something about the thing has changed.
        void Price(Ware w)
        {
            int worth=state.Worth(w.item),better=state.Fixed(w.item),stack=w.item.StackCount;
            if(worth==w.worth && better==w.better && stack==w.stack) return;
            w.worth=worth;
            w.better=better;
            w.stack=stack;
            string prefab=w.item.name.Replace("(Clone)","");
            w.icon.sprite=HudArt.Icon(HudWords.Picture(prefab));
            w.name.text=stack>1 ? $"{HudWords.Short(prefab)} x{stack}" : HudWords.Short(prefab);
            w.price.enabled=worth>0;
            if(worth>0) w.price.SetText(HudWords.Money,worth);
            float name=w.name.preferredWidth,price=worth>0 ? w.price.preferredWidth+HudLook.WareGap*1.3f : 0,pips=better>0 ? better*HudLook.PipStep+3 : 0,
                wide=HudLook.WareIcon+HudLook.WareGap+name+price+pips,x=-wide*.5f;
            w.half=wide*.5f+4;
            Move(w.icon.rectTransform,x+HudLook.WareIcon*.5f,0);
            x+=HudLook.WareIcon+HudLook.WareGap;
            Move(w.name.rectTransform,x+100,0);
            x+=name+HudLook.WareGap*1.3f;
            Move(w.price.rectTransform,x+40,0);
            x+=price-HudLook.WareGap*1.3f+6;
            for(int k=0;k<w.pips.Length;k++)
            {
                w.pips[k].enabled=k<better;
                Move(w.pips[k].rectTransform,x+k*HudLook.PipStep+HudLook.PipSize*.5f,0);
            }
            w.cloud.sizeDelta=new Vector2(wide+HudLook.WarePad*2,HudLook.WareTall+HudLook.WarePad);
        }

        // The thing that the goal speaks of lies there where its mark points.
        bool Meant(LootItem item)
        {
            if(goes!=Goes.Here || !item || state.Aim.at is not Vector3 at) return false;
            var p=item.transform.position;
            return Mathf.Abs(p.x-at.x)<.35f && Mathf.Abs(p.z-at.z)<.35f && Mathf.Abs(p.y-at.y)<1;
        }

        // Its tag or its prompt can be read: then a mark on top of it only covers the words.
        bool Told()
        {
            if(Meant(aimed)) return true;
            foreach(var w in wares) if(w.here && w.alpha>.3f && Meant(w.item)) return true;
            return false;
        }

        bool Hang(Ware w,float range,ref int placed,float dt)
        {
            bool fresh=w.alpha<=0,shows=w.here && !ReferenceEquals(w.item,aimed);
            float goal=0,size=Mathf.Lerp(HudLook.WareLarge,HudLook.WareLittle,Mathf.InverseLerp(2.5f,range,w.far));
            if(w.item)
            {
                bool meant=Meant(w.item);
                var mark=meant ? goalSign.spot : null;
                if(meant!=w.meant)
                {
                    w.meant=meant;
                    w.icon.canvasRenderer.SetColor(meant ? warmth : Color.white);
                }
                var v=eye.WorldToViewportPoint(w.item.transform.position+Vector3.up*.2f);
                bool ahead=v.z>.25f && v.x>.01f && v.x<.99f && v.y>-.02f && v.y<.99f;
                if(!ahead) { w.alpha=0; shows=false; }
                else
                {
                    if(Time.time>=w.nextLook)
                    {
                        w.nextLook=Time.time+.25f;
                        w.clear=Clear(w.item);
                    }
                    if(shows && w.clear) goal=Mathf.InverseLerp(range,range*.8f,w.far);
                    float x=(v.x-.5f)*this.size.x,foot=(v.y-.5f)*this.size.y,y=foot+HudLook.WareLift*size,half=w.half*size,tall=HudLook.WareTall*.5f*size,from=y;
                    x=Mathf.Clamp(x,half-this.size.x*.5f+8,this.size.x*.5f-half-8);
                    if(goal>0 || w.alpha>0)
                    {
                        // Upwards, until it lies on nothing. The point has to stay free, too: he aims with it.
                        for(int tries=0;tries<10;tries++)
                        {
                            bool covered=crowd.Covers(x-half,y-tall,x+half,y+tall,out float over,mark);
                            if(Mathf.Abs(x)<half+HudLook.DotRoom*.5f && Mathf.Abs(y)<tall+HudLook.DotRoom*.5f)
                            {
                                covered=true;
                                over=Mathf.Max(over,HudLook.DotRoom*.5f);
                            }
                            for(int i=0;i<placed;i++)
                            {
                                var t=laid[i];
                                if(x+half<=t.left || x-half>=t.right || y+tall<=t.bottom || y-tall>=t.top) continue;
                                covered=true;
                                over=Mathf.Max(over,t.top);
                            }
                            if(!covered) break;
                            y=over+tall+2;
                        }
                        if(y-from>HudLook.WareMostLift || y+tall>this.size.y*.5f) goal=0;
                        else if(placed<laid.Length) laid[placed++]=new Patch {left=x-half,bottom=y-tall,right=x+half,top=y+tall};
                        w.lift=fresh ? y-from : Near(w.lift,y-from,dt);
                        w.rect.anchoredPosition=new Vector2(x,from+w.lift);
                        if(w.rect.localScale.x!=size) w.rect.localScale=new Vector3(size,size,1);
                        // The thread hangs down to the thing, or to the next words on the way.
                        float hangs=from+w.lift-tall,straight=(v.x-.5f)*this.size.x,ends=crowd.Roof(straight,hangs+1,foot,mark);
                        for(int i=0;i<placed-1;i++) if(straight>laid[i].left && straight<laid[i].right && laid[i].top<=hangs+1) ends=Mathf.Max(ends,laid[i].top);
                        float thread=Mathf.Max(0,(hangs-ends)/size-3),aside=(straight-x)/size;
                        if(Mathf.Abs(w.thread.sizeDelta.y-thread)>.4f) w.thread.sizeDelta=new Vector2(1.4f,thread);
                        if(Mathf.Abs(w.thread.anchoredPosition.x-aside)>.4f) w.thread.anchoredPosition=new Vector2(aside,-HudLook.WareTall*.5f);
                    }
                }
            }
            w.alpha=Mathf.MoveTowards(w.alpha,goal,dt*(goal>w.alpha ? 5 : 6));
            if(w.group.alpha!=w.alpha) w.group.alpha=w.alpha;
            return w.alpha>0;
        }

        // Nothing between his eyes and the thing. What it lies on may stand out a little.
        bool Clear(LootItem item)
        {
            var at=item.transform.position+Vector3.up*.12f;
            if(!Physics.Linecast(eye.transform.position,at,out var hit,~0,QueryTriggerInteraction.Ignore)) return true;
            var what=hit.collider.transform;
            return what.IsChildOf(item.transform) || what.IsChildOf(player.transform) || (hit.point-at).sqrMagnitude<.3f*.3f;
        }

        // The thing at the point has its words there already.
        LootItem Under()
        {
            if(!source.gameObject.activeSelf) return null;
            var from=eye.transform.position;
            var way=eye.transform.forward;
            float left=3.4f;
            for(int i=0;i<3 && left>0;i++)
            {
                if(!Physics.Raycast(from,way,out var hit,left)) return null;
                if(!hit.collider.transform.IsChildOf(player.transform)) return hit.collider.GetComponentInParent<LootItem>();
                left-=hit.distance+.02f;
                from=hit.point+way*.02f;
            }
            return null;
        }

        // --- small places -----------------------------------------------------------------------------

        readonly Sign[] asks=new Sign[8];
        float nextAsk;
        bool housed;                        // in the cabin: signs of the forest would stand on its walls

        bool Asks(float dt)
        {
            var me=player.transform.position;
            var inside=state.Home ? state.Home.transform.InverseTransformPoint(me) : Vector3.one*99;
            housed=Mathf.Abs(inside.x)<3.2f && Mathf.Abs(inside.z)<2.6f && inside.y is >-.5f and <3.6f;
            bool wanted=HudMarks.Level==HudMarks.All && !lies && !housed;
            if(Time.time>=nextAsk)
            {
                nextAsk=Time.time+.3f;
                Seek(wanted);
            }
            var aim=state.Aim.at;
            float reach=HudLook.AskFar*(peers ? HudLook.AskGlass : 1),tone=night || last ? HudLook.AskNight : HudLook.AskTone;
            bool any=false;
            foreach(var s in asks)
            {
                if(s.place<0) continue;
                float far=Flat(s.at,me),goal=0;
                bool told=s.done>0;
                if(told) goal=Time.time<s.done+HudLook.AskDone ? 1 : 0;
                else if(wanted && s.here && !(goes==Goes.Here && aim.HasValue && Flat(aim.Value,s.at)<HudLook.AskSame))
                    goal=tone*Mathf.InverseLerp(reach,reach*.85f,far)*Mathf.Lerp(1,Mathf.InverseLerp(HudLook.GoalPrompt*.5f,HudLook.GoalPrompt,far),prompt.Shown);
                bool named=!told && far<(s.named ? HudLook.AskName+3 : HudLook.AskName);
                if(named!=s.named) Label(s,named ? WorldSpots.Name(state.Spots[s.place].kind) : "");
                s.size=told ? 1.1f : Mathf.Lerp(HudLook.AskLarge,HudLook.AskSmall,Mathf.InverseLerp(12,HudLook.AskFar,far));
                any|=Show(s,s.at,goal,false,dt);
            }
            return any;
        }

        // Which of them are near. Whether one has been searched is asked here and not in every frame.
        void Seek(bool wanted)
        {
            var me=player.transform.position;
            var spots=state.Spots;
            float reach=HudLook.AskFar*(peers ? HudLook.AskGlass : 1);
            foreach(var s in asks) s.here=false;
            for(int i=0;wanted && i<spots.Count;i++)
            {
                var spot=spots[i];
                if(Flat(spot.at,me)>reach+4) continue;
                Sign known=null,free=null;
                foreach(var s in asks)
                {
                    if(s.place==i) { known=s; break; }
                    if(free==null && s.place<0) free=s;
                }
                bool searched=state.Searched(i);
                if(known==null)
                {
                    // What was empty when he came is not worth a word.
                    if(searched || free==null) continue;
                    known=free;
                    known.place=i;
                    Fresh(known,spot);
                }
                else if(searched && known.done<=0)
                {
                    known.done=known.born=Time.time;
                    known.icon.sprite=HudArt.Icon(HudIcon.Check);
                    known.icon.color=known.arrowIcon.color=Of(HudLook.Amber);
                }
                else if(!searched && known.done>0) Fresh(known,spot);
                known.here=true;
            }
            foreach(var s in asks) if(!s.here && s.alpha<=0) s.place=-1;
        }

        static void Fresh(Sign s,Spot spot)
        {
            s.done=0;
            s.born=Time.time;
            s.at=spot.at+Vector3.up*HudLook.AskTall;
            s.icon.sprite=HudArt.Icon(HudIcon.Question);
            s.icon.color=s.arrowIcon.color=Of(HudLook.Light);
            if(s.named) Label(s,"");
        }

        // --- big places -------------------------------------------------------------------------------

        sealed class Place
        {
            internal Sign sign;
            internal float radius,nextLook;
            internal bool open;             // no hill between him and it
        }
        Place[] places;

        void BuildPlaces()
        {
            for(int i=0;i<asks.Length;i++)
            {
                var s=asks[i]=NewSign(HudIcon.Question,HudLook.Light);
                // How far it is he sees by its size.
                s.counts=s.away.enabled=false;
                s.shy=true;
            }
            for(int i=0;i<relics.Length;i++) relics[i]=NewSign(HudIcon.Artifact,HudLook.Glimmer);
            var all=state.Grid.locations;
            int count=0;
            foreach(var l in all) if(l && l.kind!=WorldPoi.Kind.Base) count++;
            places=new Place[count];
            count=0;
            foreach(var l in all)
            {
                if(!l || l.kind==WorldPoi.Kind.Base) continue;
                var s=NewSign(HudIcon.Dot,HudLook.Light);
                s.plain=s.shy=true;
                s.icon.enabled=false;
                s.name.fontSize=HudLook.PlaceSize;
                s.away.fontSize=HudLook.PlaceSize-1.5f;
                s.name.color=Of(HudLook.Light,.95f);
                s.away.color=Of(HudLook.Light,.8f);     // in the fog, where these are read, the muted tone is the fog's own
                Move(s.name.rectTransform,0,8);
                Move(s.away.rectTransform,0,-8);
                Label(s,CampaignState.PlaceName(l.kind));
                s.at=l.transform.position+Vector3.up*HudLook.PlaceTall;
                places[count]=new Place {sign=s,radius=l.radius,nextLook=count*.07f};
                count++;
            }
        }

        bool Places(float dt)
        {
            bool wanted=HudMarks.Level==HudMarks.All && !lies && !housed,any=false;
            var me=player.transform.position;
            float reach=HudLook.PlaceFar*(peers ? HudLook.AskGlass : 1),tone=night || last ? HudLook.PlaceNight : HudLook.PlaceTone;
            foreach(var p in places)
            {
                var s=p.sign;
                float far=Flat(s.at,me),goal=0;
                if(wanted && far<reach)
                {
                    if(Time.time>=p.nextLook)
                    {
                        p.nextLook=Time.time+.6f;
                        p.open=!Hill(eye.transform.position,s.at);
                    }
                    // Whoever is there knows it.
                    if(p.open) goal=tone*Mathf.InverseLerp(reach,reach*.88f,far)*Mathf.InverseLerp(p.radius+6,p.radius+20,far);
                }
                any|=Show(s,s.at,goal,false,dt);
            }
            return any;
        }

        // Does the ground hide it? Trees do not count, between them one sees through at every step.
        bool Hill(Vector3 from,Vector3 to)
        {
            for(int i=1;i<16;i++)
            {
                var p=Vector3.Lerp(from,to,i/16f);
                var tile=state.Grid.At(p);
                if(tile && tile.surface.SampleHeight(p)>p.y+.4f) return true;
            }
            return false;
        }

        // --- relics ---------------------------------------------------------------------------------------

        readonly Sign[] relics=new Sign[6];
        float nextRelic;

        bool Relics(float dt)
        {
            bool wanted=HudMarks.Level==HudMarks.All && (night || last) && !lies && !housed;
            var me=player.transform.position;
            if(Time.time>=nextRelic)
            {
                nextRelic=Time.time+.5f;
                foreach(var s in relics) s.here=false;
                if(wanted)
                {
                    state.Lying(me,HudLook.RelicFar+3,heap);
                    foreach(var item in heap)
                    {
                        if(!CampaignState.Is(item,CampaignState.Relics)) continue;
                        Sign known=null,free=null;
                        foreach(var s in relics)
                        {
                            if(ReferenceEquals(s.thing,item)) { known=s; break; }
                            if(free==null && s.thing is null) free=s;
                        }
                        if(known==null && (known=free)!=null)
                        {
                            known.thing=item;
                            known.born=Time.time;
                            known.lift=HudLook.MarkLift*.5f;
                        }
                        if(known!=null) known.here=true;
                    }
                    heap.Clear();
                }
                foreach(var s in relics) if(!s.here && s.alpha<=0) s.thing=null;
            }
            bool any=false;
            var aim=state.Aim.at;
            foreach(var s in relics)
            {
                if(s.thing is null) continue;
                bool lying=s.thing && !s.thing.IsInInventory;
                if(lying) s.at=s.thing.transform.position+Vector3.up*.3f;
                float far=Vector3.Distance(s.at,me),goal=0;
                // Near by the tag with the price takes over. The one the goal leads to has a mark already.
                if(wanted && lying && s.here && !(goes==Goes.Here && aim.HasValue && Flat(aim.Value,s.at)<1.5f))
                    goal=Mathf.InverseLerp(HudLook.RelicFar,HudLook.RelicFar*.9f,far)*Mathf.InverseLerp(HudLook.WareNight-2,HudLook.WareNight,far);
                any|=Show(s,s.at,goal,false,dt);
            }
            return any;
        }
    }
}
