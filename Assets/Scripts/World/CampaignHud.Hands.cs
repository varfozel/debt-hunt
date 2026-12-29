using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // What the player holds, what he looks at, and the last enemy.
    internal sealed partial class CampaignHud
    {
        // --- four slots, eight with the backpack -------------------------------------------------------------------

        sealed class Slot
        {
            internal CanvasGroup group;
            internal RectTransform box;
            internal Image icon,plate,line;
            internal TextMeshProUGUI name,worth,twice,count,key;
            internal LootItem item;
            internal string prefab="";
            internal int stack,better;
            internal float until,shown,chosen;
        }

        Block slots;
        readonly Slot[] slot=new Slot[PlayerInventory.SlotCount];
        int selected=-1,priceDay=-1,pockets;
        Image slotCloud;
        float slotShade;

        void BuildHands()
        {
            slots=Make("Slots",living.transform);
            float step=HudLook.SlotWide+HudLook.SlotGap,wide=step*slot.Length-HudLook.SlotGap;
            slotCloud=Picture(Box(slots.rect,"Cloud",lowerMiddle,0,HudLook.SlotRise-34,wide+190,HudLook.SlotTall+68),HudArt.Soft,
                Of(HudLook.Shadow,HudLook.SlotCloud),true,.62f);
            for(int i=0;i<slot.Length;i++)
            {
                var s=slot[i]=new Slot();
                var box=Box(slots.rect,"Slot "+(i+1),lowerMiddle,(i-(slot.Length-1)*.5f)*step,HudLook.SlotRise,HudLook.SlotWide,HudLook.SlotTall);
                s.box=box;
                s.group=box.gameObject.AddComponent<CanvasGroup>();
                s.plate=Picture(Whole(box,"Plate"),HudArt.Cap,Of(HudLook.Shadow,HudLook.SlotPlate),true,1.6f);
                float half=HudLook.SlotIcon*.5f;
                s.icon=Icon(box,upperMiddle,0,HudLook.SlotIconDrop-half,HudLook.SlotIcon,HudIcon.Dot,Of(HudLook.Light));
                s.name=Text(Box(box,"Name",upperMiddle,0,HudLook.SlotNameDrop,HudLook.SlotWide+HudLook.SlotGap,17),
                    HudLook.SlotName,Of(HudLook.Light),TextAlignmentOptions.Top);
                s.worth=Text(Box(box,"Worth",upperMiddle,0,HudLook.SlotWorthDrop,HudLook.SlotWide,16),
                    HudLook.SlotWorth,Of(HudLook.Muted),TextAlignmentOptions.Top,"",HudFace.Strong);
                // Beside the picture, not beside the price: the price is doubled already.
                s.twice=Text(Box(box,"Twice",upperMiddle,HudLook.SlotTwice,HudLook.SlotIconDrop-8,30,16),HudLook.SlotWorth,Of(HudLook.Amber),
                    TextAlignmentOptions.Capline,HudWords.Double,HudFace.Strong);
                s.key=Text(Box(box,"Key",upperLeft,8,4,20,14),HudLook.SlotSmall,Of(HudLook.Muted),TextAlignmentOptions.TopLeft);
                s.key.SetText("{0}",i+1);
                s.count=Text(Box(box,"Count",upperRight,HudLook.SlotCount,4,50,14),HudLook.SlotSmall,Of(HudLook.Light),TextAlignmentOptions.TopRight);
                s.line=Picture(Box(box,"Line",lowerMiddle,0,0,HudLook.SlotLineWide,HudLook.SlotLineTall),null,Of(HudLook.Amber));
                Fill(s,null,0,true);
            }

            Pockets(PlayerInventory.BaseSlots);

            use=Make("Use",living.transform);
            useMouse=Icon(use.rect,lowerMiddle,0,HudLook.UseRise,HudLook.UseIcon,HudIcon.Mouse,Of(HudLook.Light));
            useButton=Icon(useMouse.transform,lowerLeft,0,0,HudLook.UseIcon,HudIcon.MouseLeft,Of(HudLook.Amber));
            useKey=Key(use.rect,lowerMiddle,HudLook.UseIcon,HudLook.SlotSmall+1);
            downKey=useKey.GetComponentInChildren<TextMeshProUGUI>();
            useText=Text(Box(use.rect,"Words",lowerMiddle,0,HudLook.UseRise,600,HudLook.UseIcon),HudLook.LineSize,Of(HudLook.Light),TextAlignmentOptions.CaplineLeft);
            useText.textWrappingMode=TextWrappingModes.Normal;
        }

        // As many as he has, in the middle of the screen.
        void Pockets(int n)
        {
            if(pockets==n) return;
            pockets=n;
            float step=HudLook.SlotWide+HudLook.SlotGap;
            for(int i=0;i<slot.Length;i++)
            {
                slot[i].box.gameObject.SetActive(i<n);
                slot[i].box.anchoredPosition=new Vector2((i-(n-1)*.5f)*step,slot[i].box.anchoredPosition.y);
            }
            slotCloud.rectTransform.sizeDelta=new Vector2(step*n-HudLook.SlotGap+190,slotCloud.rectTransform.sizeDelta.y);
        }

        // Reads the slots every frame. The events of the inventory come before the things themselves on a slow line.
        void Hands(float dt)
        {
            loaded=inventory.Carried;
            if(pockets!=inventory.Room)
            {
                Pockets(inventory.Room);
                foreach(var s in slot) s.until=Time.time+HudLook.WakeShort;
                slots.Wake(HudLook.WakeShort);
            }
            int today=state.Clock.CurrentDay,now=inventory.Pocket;
            bool priced=today!=priceDay,first=selected<0;
            priceDay=today;
            bool changed=now!=selected;
            if(changed && !first)
            {
                slot[now].until=Time.time+HudLook.WakeShort;
                slots.Wake(HudLook.WakeShort);
            }
            selected=now;
            bool any=false;
            for(int i=0;i<slot.Length;i++)
            {
                var s=slot[i];
                var item=inventory.GetSlot(i);
                if(!item) item=null; // a thing that is gone still sits in the slot for a moment
                int stack=item ? item.StackCount : 0,better=item ? item.mended : 0;
                if(priced || !ReferenceEquals(item,s.item) || stack!=s.stack || better!=s.better)
                {
                    bool swapped=!ReferenceEquals(item,s.item),other=swapped || stack!=s.stack || better!=s.better;
                    Fill(s,item,stack,false);
                    changed|=swapped && i==now;
                    if(other)
                    {
                        s.until=Time.time+HudLook.WakeShort;
                        slots.Wake(HudLook.WakeShort);
                    }
                }
                any|=item!=null;
                float goal=Time.time<s.until ? 1 : i==now && !inventory.Stowed ? Quiet(HudLook.RestHeld) : s.item ? Quiet(HudLook.RestSlot) : HudLook.RestEmpty;
                s.shown=Mathf.MoveTowards(s.shown,goal,dt/(goal>s.shown ? .2f : 1.1f));
                if(s.group.alpha!=s.shown) s.group.alpha=s.shown;
                s.chosen=Mathf.MoveTowards(s.chosen,i==now && !inventory.Stowed ? 1 : 0,dt*7);
                Dim(s.plate,s.chosen);
                Dim(s.line,s.chosen);
            }
            slotShade=Mathf.MoveTowards(slotShade,any ? slots.Woken ? 1 : HudLook.RestSlot : 0,dt);
            Dim(slotCloud,slotShade);
            // Four empty pockets are not worth looking at. Whoever lies on the bunk has nothing in his hands.
            if(lies || loaded) slots.Rest();
            // Whoever speaks has the lower part of the screen for himself.
            if(hush>0) slots.Set(Mathf.Min(slots.Shown,1-Ease(hush)));
            else slots.Step(lies || loaded || !any && !slots.Woken && !asking ? 0 : 1,dt,.25f,lies ? HudLook.LidLie : loaded ? .2f : 1.2f);
            Use(changed,dt);
        }

        void Fill(Slot s,LootItem item,int stack,bool fresh)
        {
            s.item=item;
            s.stack=stack;
            s.better=item ? item.mended : 0;
            s.prefab=item ? item.name.Replace("(Clone)","") : "";
            bool has=s.prefab.Length>0;
            s.icon.enabled=has;
            s.name.text=has ? HudWords.Short(s.prefab) : "";
            if(has) s.icon.sprite=HudArt.Icon(HudWords.Picture(s.prefab));
            int worth=has && !fresh ? state.Worth(item) : 0;
            bool twice=has && worth>item.TotalValue;
            s.worth.enabled=worth>0;
            s.twice.enabled=twice;
            if(worth>0)
            {
                s.worth.SetText(HudWords.Money,worth);
                s.worth.color=Of(twice ? HudLook.Amber : HudLook.Muted);
            }
            s.count.enabled=has && stack>1;
            if(s.count.enabled) s.count.SetText(HudWords.Pieces,stack);
        }

        // --- what the hand can do ------------------------------------------------------------

        Block use;
        Image useMouse,useButton;
        RectTransform useKey;
        TextMeshProUGUI useText,downKey;
        string useOf="";
        bool useHealthy,loaded;             // loaded: both arms are full
        float arms,downLeft;                // how far words have gone up out of the way of it
        float useWide,useTall,useLeft;      // useLeft: how long the hint still has to be read

        void Use(bool changed,float dt)
        {
            if(loaded || useOf==Arms) { Burden(dt); return; }
            var held=slot[selected];
            bool healthy=health.CurrentHearts>=health.MaxHearts;
            if(held.prefab.Length>0 && (held.prefab!=useOf || healthy!=useHealthy))
            {
                bool mouse=HudWords.Use(held.prefab,healthy,CampaignRules.MushroomsPerBrew-(CampaignProfile.Chosen==Perk.Herbalist ? 1 : 0),out string text);
                useText.text=text;
                useMouse.gameObject.SetActive(mouse);
                useKey.gameObject.SetActive(!mouse);
                // The button, and beside it one line or two.
                float before=HudLook.UseIcon+HudLook.UseGap,wide=Even(useText,HudLook.HeldWide-before,out float tall);
                useWide=before+wide;
                useTall=Mathf.Max(HudLook.UseIcon,tall);
                useText.alignment=tall>HudLook.UseIcon ? TextAlignmentOptions.Left : TextAlignmentOptions.CaplineLeft;
                useText.rectTransform.sizeDelta=new Vector2(wide,useTall);
                float left=-HudLook.HeldAside-useWide*.5f,up=HudLook.UseRise+(useTall-HudLook.UseIcon)*.5f;
                Move(useMouse.rectTransform,left+HudLook.UseIcon*.5f,up);
                Move(useKey,left+HudLook.UseIcon*.5f,up);
                Move(useText.rectTransform,left+before+wide*.5f,HudLook.UseRise);
                changed=true;
            }
            useOf=held.prefab;
            useHealthy=healthy;
            if(useOf.Length==0) useLeft=0;
            else if(changed) useLeft=HudLook.UseTime;
            // It waits while something else has his attention: the workbench, somebody who speaks, a sentence that stands above it.
            bool other=bench.Shown>0 || hush>0,reads=lines.Count>0,now=useLeft>0 && !lies && !other && !reads;
            if(now) useLeft-=dt;
            else if(useLeft<HudLook.UseRest) useLeft=0;     // as good as read, it does not come back for a blink
            // A wound and the cure for it in the hand: this is the moment to be told.
            now|=useOf=="Medkit" && !healthy && !lies && !other;
            use.Step(now ? 1 : 0,dt,.25f,lies ? HudLook.LidLie : other || reads ? .25f : .9f);
        }

        const string Arms="*";

        // He has both arms full: the one key he needs now stands above the thing for a while.
        void Burden(float dt)
        {
            if(useOf!=Arms)
            {
                useOf=Arms;
                useLeft=0;
                downLeft=HudLook.UseTime;
                use.Set(0);
                useText.text=HudWords.Down;
                useMouse.gameObject.SetActive(false);
                useKey.gameObject.SetActive(true);
                downKey.text="G";
                float wide=Mathf.Ceil(useText.preferredWidth)+1,all=HudLook.UseIcon+HudLook.UseGap+wide,up=size.y*.5f+HudLook.ArmsUse;
                useTall=HudLook.UseIcon;
                useWide=all;
                useText.alignment=TextAlignmentOptions.CaplineLeft;
                useText.rectTransform.sizeDelta=new Vector2(wide,useTall);
                Move(useKey,-all*.5f+HudLook.UseIcon*.5f,up);
                Move(useText.rectTransform,all*.5f-wide*.5f,up);
            }
            if(!loaded)
            {
                use.Step(0,dt,.25f,.15f);
                if(use.Shown>0) return;
                downKey.text="E";
                useOf="";
                return;
            }
            bool now=downLeft>0 && !(promptOn && askTop>0) && !lies && hush<=0 && lines.Count==0;
            if(now) downLeft-=dt;
            use.Step(now ? 1 : 0,dt,.25f,.3f);
        }

        // --- middle of the screen ---------------------------------------------------------------

        // A key and what it does. A thing may answer to more than one.
        sealed class Offer
        {
            internal RectTransform cap;
            internal TextMeshProUGUI key,words;
            internal Image mouse;
            internal float left,wide,tall;      // the keys and their gap, the words
        }

        Block point,prompt;
        RectTransform dot;
        TextMeshProUGUI source;
        Image askCloud;
        readonly Offer[] offers=new Offer[3];
        string asked="";
        bool usable,facesMap,askedLoaded,promptOn;      // promptOn: the words "asked" stand under the crosshair now
        float dotSize,snareWide,askTop,keyAt=-9,nodAt=-9;
        Vector2 askSize;

        // A key as it looks on the keyboard. Its width follows the letters.
        static RectTransform Key(Transform parent,Vector2 corner,float edge,float points)
        {
            var box=Box(parent,"Key",corner,0,0,edge,edge);
            Picture(Whole(box,"Fill"),HudArt.Cap,Of(HudLook.Shadow,.72f),true,2.4f);
            Picture(Whole(box,"Line"),HudArt.CapLine,Of(HudLook.Light,.85f),true,2.4f);
            Text(Whole(box,"Letters"),points,Of(HudLook.Light),TextAlignmentOptions.Capline,"E",HudFace.Strong);
            return box;
        }

        void BuildMiddle()
        {
            point=Make("Point",living.transform);
            var halo=Box(point.rect,"Halo",middle,0,0,HudLook.DotLarge*2.2f,HudLook.DotLarge*2.2f);
            Picture(halo,HudArt.Glow,Of(HudLook.Shadow,.7f));
            dot=Box(point.rect,"Dot",middle,0,0,HudLook.DotLarge,HudLook.DotLarge);
            Picture(dot,HudArt.Icon(HudIcon.Dot),Of(HudLook.Light));

            prompt=Make("Prompt",living.transform);
            askCloud=Picture(Box(prompt.rect,"Cloud",middle,0,-HudLook.PromptDrop,200,60),HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,HudLook.CloudCorner);
            for(int i=0;i<offers.Length;i++)
            {
                var o=offers[i]=new Offer {cap=Key(prompt.rect,middle,HudLook.KeySize,HudLook.KeyText)};
                o.key=o.cap.GetComponentInChildren<TextMeshProUGUI>();
                o.mouse=Icon(prompt.rect,middle,0,0,HudLook.KeySize,HudIcon.Mouse,Of(HudLook.Light));
                Icon(o.mouse.transform,middle,0,0,HudLook.KeySize,HudIcon.MouseLeft,Of(HudLook.Amber));
                o.words=Text(Box(prompt.rect,"Words",middle,0,0,HudLook.PromptWide,60),HudLook.PromptSize,Of(HudLook.Light),TextAlignmentOptions.Left,"",HudFace.Strong);
                o.words.textWrappingMode=TextWrappingModes.Normal;
            }

            // The interaction code writes its answer into a label every frame. This one is never drawn, only read.
            var ui=new GameObject("Interaction",typeof(RectTransform)).AddComponent<InteractionUI>();
            ui.transform.SetParent(transform,false);
            source=new GameObject("Answer",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            source.transform.SetParent(ui.transform,false);
            source.enabled=false;
            ui.BindPrompt(source);
            if(player.TryGetComponent<PlayerInteraction>(out var hands)) hands.SetInteractionUI(ui);

            snare=Make("Snare",living.transform);
            Picture(Box(snare.rect,"Halo",middle,0,0,HudLook.SnareRing*1.9f,HudLook.SnareRing*1.9f),HudArt.Glow,Of(HudLook.Shadow,.6f));
            Picture(Box(snare.rect,"Ring",middle,0,0,HudLook.SnareRing,HudLook.SnareRing),HudArt.Ring,Of(HudLook.Light,HudLook.SnareBack));
            snareArc=Picture(Box(snare.rect,"Arc",middle,0,0,HudLook.SnareRing,HudLook.SnareRing),HudArt.Ring,Of(HudLook.Light));
            snareArc.type=Image.Type.Filled;
            snareArc.fillMethod=Image.FillMethod.Radial360;
            snareArc.fillOrigin=(int)Image.Origin360.Top;
            snareArc.fillClockwise=false;
            var cloud=Box(snare.rect,"Cloud",middle,0,-HudLook.PromptDrop,0,HudLook.KeySize+HudLook.SayPadY*2);
            Picture(cloud,HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,HudLook.CloudCorner);
            var words=Text(Box(snare.rect,"Words",middle,0,-HudLook.PromptDrop,HudLook.PromptWide,HudLook.KeySize),HudLook.PromptSize,Of(HudLook.Light),
                TextAlignmentOptions.Capline,HudWords.Snare,HudFace.Strong);
            snareWide=words.preferredWidth;
            cloud.sizeDelta=new Vector2(snareWide+HudLook.SayPadX*2,cloud.sizeDelta.y);
            BuildToil();
        }

        Block snare;
        Image snareArc;

        // Iron around the boot: a ring that empties until it lets go. Counted by the clock of this machine, as CampaignState.Stuck does.
        bool Held(bool dead,float dt)
        {
            float left=dead ? 0 : (float)(state.HeldUntil-Time.timeAsDouble);
            bool held=left>0;
            if(held || snare.Shown>0) snareArc.fillAmount=Mathf.Clamp01(left/CampaignRules.TrapPlayer);
            snare.Step(held ? 1 : 0,dt,.12f,.3f);
            return held;
        }

        void Middle(bool dead,float dt)
        {
            // Nobody opens a door with his boot in the iron, or with his hands in the earth.
            bool busy=Held(dead,dt)|Toils(dead,dt);
            // The ring that goes out stands where the words will be.
            busy|=prompt.Shown<=0 && (toil.Shown>.12f || bench.Shown>.12f);
            string words=!dead && !busy && !lies && source.gameObject.activeSelf ? source.text : "";
            // What he has just finished is offered for a moment longer, until the campaign has heard of it.
            if(toilPart>=1 && Time.time<toilDone+HudLook.ToilStale && words==asked) words="";
            bool has=promptOn=!string.IsNullOrEmpty(words);
            if(has && (words!=asked || loaded!=askedLoaded))
            {
                askedLoaded=loaded;
                Ask(words);
                facesMap=Faces(WorldDevice.Action.Map);
            }
            mapped=has && facesMap;
            prompt.Step(has ? 1 : 0,dt,.1f,.16f);
            if(Input.anyKeyDown) keyAt=Time.time;
            float t=(Time.time-nodAt)/HudLook.NodTime,aside=t<1 ? HudLook.NodFar*Mathf.Sin(t*2*Mathf.PI)*(1-t) : 0;
            if(prompt.rect.anchoredPosition.x!=aside) prompt.rect.anchoredPosition=new Vector2(aside,0);
            // Bigger over something that answers to a key, not over every closed box.
            dotSize=Mathf.MoveTowards(dotSize,has && usable ? 1 : 0,dt*9);
            float s=Mathf.Lerp(HudLook.DotSmall/HudLook.DotLarge,1,Ease(dotSize));
            if(dot.localScale.x!=s) dot.localScale=new Vector3(s,s,1);
            // The needle over the bench is all one looks at.
            point.Step(lies || bench.Shown>.3f ? 0 : Mathf.Lerp(HudLook.DotAlpha,1,dotSize),dt,.25f,lies ? HudLook.LidLie : bench.Shown>.3f ? .2f : 1.2f);
        }

        // Only for a key he has pressed. The answer of a host is a moment on its way.
        void Nod()
        {
            if((Input.anyKeyDown || Time.time<keyAt+HudLook.NodKey) && Time.time>=nodAt+HudLook.NodTime) nodAt=Time.time;
        }

        // "[E] Open", "[E / LMB] Bring back" or a plain hint without a key. Every line of it is a row with a key of its own.
        void Ask(string words)
        {
            // It takes over from a sentence that says the same.
            foreach(var l in lines) if(l.left>0 && Beyond(l.said,words).Length==0) l.left=0;
            asked=words;
            usable=false;
            int from=0,rows=0;
            float left=0,wide=0,tall=0;
            foreach(var o in offers)
            {
                string line="";
                while(from<words.Length && line.Length==0)
                {
                    int end=words.IndexOf('\n',from);
                    if(end<0) end=words.Length;
                    line=words.Substring(from,end-from).Trim();
                    from=end+1;
                }
                Fill(o,line);
                if(line.Length==0) continue;
                rows++;
                left=Mathf.Max(left,o.left);
                wide=Mathf.Max(wide,o.wide);
                tall+=o.tall;
            }
            if(rows>1) tall+=(rows-1)*HudLook.PromptStep;
            // The first row stands where it always stood. The keys stand below one another, and so do the words.
            askTop=!loaded ? -HudLook.PromptDrop+offers[0].tall*.5f : rows<2 && tall<=HudLook.KeySize*1.7f ? -HudLook.ArmsPrompt+offers[0].tall*.5f : HudLook.ArmsOver+tall;
            askSize=new Vector2(left+wide,tall);
            float x=-askSize.x*.5f,y=askTop;
            foreach(var o in offers)
            {
                if(o.tall<=0) continue;
                float mid=y-o.tall*.5f,at=x+left-o.left;
                if(o.cap.gameObject.activeSelf)
                {
                    Move(o.cap,at+o.cap.sizeDelta.x*.5f,mid);
                    at+=o.cap.sizeDelta.x+HudLook.KeyGap;
                }
                if(o.mouse.gameObject.activeSelf) Move(o.mouse.rectTransform,at+HudLook.KeySize*.5f-3,mid);
                Move(o.words.rectTransform,x+left+o.wide*.5f,mid);
                y-=o.tall+HudLook.PromptStep;
            }
            askCloud.rectTransform.sizeDelta=askSize+new Vector2(HudLook.SayPadX,HudLook.SayPadY)*2;
            Move(askCloud.rectTransform,0,askTop-tall*.5f);
        }

        void Fill(Offer o,string line)
        {
            bool any=line.Length>0;
            // The campaign says some of them as a sentence, too. Here they have no stop.
            if(any && line[line.Length-1]=='.') line=line.Substring(0,line.Length-1);
            string key="";
            int end=any && line[0]=='[' ? line.IndexOf(']') : -1;
            if(end>0)
            {
                key=line.Substring(1,end-1);
                line=line.Substring(end+1).Trim();
                usable=true;
            }
            bool mouse=key.Contains("LMB");
            if(mouse) key=key.Replace("LMB","");
            key=key.Trim(' ','/');
            o.cap.gameObject.SetActive(key.Length>0);
            o.mouse.gameObject.SetActive(mouse);
            o.words.gameObject.SetActive(any);
            o.left=o.wide=o.tall=0;
            if(!any) return;
            if(key.Length>0)
            {
                o.key.text=key;
                float cap=Mathf.Max(HudLook.KeySize,Mathf.Ceil(o.key.preferredWidth)+16);
                o.cap.sizeDelta=new Vector2(cap,HudLook.KeySize);
                o.left+=cap+HudLook.KeyGap;
            }
            if(mouse) o.left+=HudLook.KeySize+HudLook.KeyGap*.6f;
            o.words.text=line;
            o.words.color=Of(end>0 ? HudLook.Light : HudLook.Muted);
            o.wide=Mathf.Min(HudLook.PromptWide,Mathf.Ceil(o.words.preferredWidth)+1);
            float tall=o.words.GetPreferredValues(o.wide,0).y;
            o.words.rectTransform.sizeDelta=new Vector2(o.wide,tall);
            o.tall=Mathf.Max(tall,HudLook.KeySize);
        }

        // --- last hunt ----------------------------------------------------------------------------

        Block beast;
        WerewolfAI wolf;
        Image wolfFill;
        RectTransform wolfNow,wolfWas;
        TextMeshProUGUI wolfHint;
        float wolfHealth=1,wolfTrail=1,wolfHit;
        bool blinded;

        void BuildWolf()
        {
            beast=Make("Wolf",living.transform);
            float y=HudLook.WolfDrop;
            Picture(Box(beast.rect,"Cloud",upperMiddle,0,y-34,HudLook.WolfWide+220,110),HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,.8f);
            Text(Box(beast.rect,"Caps",upperMiddle,0,y-2,300,18),HudLook.Caps,Of(HudLook.Muted),TextAlignmentOptions.Top,HudWords.Wolf,HudFace.Strong).characterSpacing=HudLook.CapsSpacing*2.5f;
            var back=Box(beast.rect,"Back",upperMiddle,0,y+24,HudLook.WolfWide,HudLook.WolfTall);
            Picture(back,null,Of(HudLook.Light,.16f));
            wolfWas=Box(back,"Was",lowerLeft,0,0,HudLook.WolfWide,HudLook.WolfTall);
            Picture(wolfWas,null,Of(HudLook.Light,.75f));
            wolfNow=Box(back,"Now",lowerLeft,0,0,HudLook.WolfWide,HudLook.WolfTall);
            wolfFill=Picture(wolfNow,null,Of(HudLook.Alarm));
            wolfHint=Text(Box(beast.rect,"Hint",upperMiddle,0,y+HudLook.WolfHintDrop,500,22),HudLook.LineSize,Of(HudLook.Amber),TextAlignmentOptions.Top,HudWords.Exposed,HudFace.Strong);
            wolfHint.enabled=false;
        }

        void Wolf(float dt)
        {
            bool hunt=state.Game.CurrentRunState==GameManager.RunState.EndlessHunt;
            if(hunt && (!wolf || !wolf.IsActiveInWorld))
                foreach(var w in WerewolfAI.All)
                    if(w && w.IsActiveInWorld) { wolf=w; wolfHealth=wolfTrail=w.HealthNormalized; break; }
            if(!hunt) wolf=null;
            beast.Step(wolf ? 1 : 0,dt,.9f,1.6f);
            if(!wolf) return;
            float now=wolf.IsDead ? 0 : wolf.HealthNormalized;
            if(now<wolfHealth-.0005f) wolfHit=Time.time;
            wolfHealth=now;
            // What the last blow took stays visible for a moment.
            if(Time.time>wolfHit+.55f) wolfTrail=Mathf.MoveTowards(wolfTrail,now,dt*.45f);
            wolfTrail=Mathf.Max(wolfTrail,now);
            if(wolfNow.localScale.x!=now) wolfNow.localScale=new Vector3(now,1,1);
            if(wolfWas.localScale.x!=wolfTrail) wolfWas.localScale=new Vector3(wolfTrail,1,1);
            if(wolf.IsExposed==blinded) return;
            blinded=!blinded;
            wolfHint.enabled=blinded;
            wolfFill.color=Of(blinded ? HudLook.Amber : HudLook.Alarm);
        }
    }
}
