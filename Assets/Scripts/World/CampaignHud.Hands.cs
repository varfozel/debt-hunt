using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // What the player holds, what he looks at, and the last enemy.
    internal sealed partial class CampaignHud
    {
        // --- four slots -------------------------------------------------------------------

        sealed class Slot
        {
            internal CanvasGroup group;
            internal Image icon,plate,line;
            internal TextMeshProUGUI name,worth,twice,count,key;
            internal LootItem item;
            internal string prefab="";
            internal int stack;
            internal float until,shown,chosen;
        }

        Block slots;
        readonly Slot[] slot=new Slot[PlayerInventory.SlotCount];
        int selected=-1,priceDay=-1;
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

            use=Make("Use",living.transform);
            useMouse=Icon(use.rect,lowerMiddle,0,HudLook.UseRise,HudLook.UseIcon,HudIcon.Mouse,Of(HudLook.Light));
            useButton=Icon(useMouse.transform,lowerLeft,0,0,HudLook.UseIcon,HudIcon.MouseLeft,Of(HudLook.Amber));
            useKey=Key(use.rect,lowerMiddle,HudLook.UseIcon,HudLook.SlotSmall+1);
            useText=Text(Box(use.rect,"Words",lowerMiddle,0,HudLook.UseRise,600,HudLook.UseIcon),HudLook.LineSize,Of(HudLook.Light),TextAlignmentOptions.Capline);
        }

        // Reads the slots every frame. The events of the inventory come before the things themselves on a slow line.
        void Hands(float dt)
        {
            int today=state.Clock.CurrentDay,now=Mathf.Clamp(inventory.SelectedSlotIndex,0,slot.Length-1);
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
                int stack=item ? item.StackCount : 0;
                if(priced || !ReferenceEquals(item,s.item) || stack!=s.stack)
                {
                    bool swapped=!ReferenceEquals(item,s.item),other=swapped || stack!=s.stack;
                    Fill(s,item,stack,false);
                    changed|=swapped && i==now;
                    if(other)
                    {
                        s.until=Time.time+HudLook.WakeShort;
                        slots.Wake(HudLook.WakeShort);
                    }
                }
                any|=item!=null;
                float goal=Time.time<s.until ? 1 : i==now ? Quiet(HudLook.RestHeld) : s.item ? Quiet(HudLook.RestSlot) : HudLook.RestEmpty;
                s.shown=Mathf.MoveTowards(s.shown,goal,dt/(goal>s.shown ? .2f : 1.1f));
                if(s.group.alpha!=s.shown) s.group.alpha=s.shown;
                s.chosen=Mathf.MoveTowards(s.chosen,i==now ? 1 : 0,dt*7);
                Dim(s.plate,s.chosen);
                Dim(s.line,s.chosen);
            }
            slotShade=Mathf.MoveTowards(slotShade,slots.Woken ? 1 : any ? HudLook.RestSlot : 0,dt);
            Dim(slotCloud,slotShade);
            // Four empty pockets are not worth looking at. Whoever lies on the bunk has nothing in his hands.
            if(lies) slots.Rest();
            slots.Step(lies ? 0 : any ? 1 : .5f,dt,.25f,lies ? HudLook.LidLie : 1.2f);
            Use(changed,dt);
        }

        void Fill(Slot s,LootItem item,int stack,bool fresh)
        {
            s.item=item;
            s.stack=stack;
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
        TextMeshProUGUI useText;
        string useOf="";
        bool useHealthy;
        float useWide;

        void Use(bool changed,float dt)
        {
            var held=slot[selected];
            bool healthy=health.CurrentHearts>=health.MaxHearts;
            if(held.prefab.Length>0 && (held.prefab!=useOf || healthy!=useHealthy))
            {
                bool mouse=HudWords.Use(held.prefab,healthy,CampaignRules.MushroomsPerBrew-(CampaignProfile.Chosen==Perk.Herbalist ? 1 : 0),out string text);
                useText.text=text;
                useMouse.gameObject.SetActive(mouse);
                useKey.gameObject.SetActive(!mouse);
                float wide=useText.preferredWidth,all=useWide=HudLook.UseIcon+HudLook.UseGap+wide;
                float left=-all*.5f+HudLook.UseIcon*.5f;
                Move(useMouse.rectTransform,left,HudLook.UseRise);
                Move(useKey,left,HudLook.UseRise);
                Move(useText.rectTransform,all*.5f-wide*.5f,HudLook.UseRise);
                changed=true;
            }
            useOf=held.prefab;
            useHealthy=healthy;
            if(useOf.Length==0 || lies) use.Rest();
            else if(changed) use.Wake(HudLook.UseTime);
            // A wound and the cure for it in the hand: this is the moment to be told.
            use.Step(useOf=="Medkit" && !healthy && !lies ? 1 : 0,dt,.25f,lies ? HudLook.LidLie : .9f);
        }

        // --- middle of the screen ---------------------------------------------------------------

        Block point,prompt;
        RectTransform dot,capBox;
        TextMeshProUGUI source,ask,capText;
        Image askMouse,askButton,askCloud;
        string asked="";
        bool usable,facesMap;
        float dotSize,snareWide;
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
            capBox=Key(prompt.rect,middle,HudLook.KeySize,HudLook.KeyText);
            capText=capBox.GetComponentInChildren<TextMeshProUGUI>();
            askMouse=Icon(prompt.rect,middle,0,-HudLook.PromptDrop,HudLook.KeySize,HudIcon.Mouse,Of(HudLook.Light));
            askButton=Icon(askMouse.transform,middle,0,0,HudLook.KeySize,HudIcon.MouseLeft,Of(HudLook.Amber));
            ask=Text(Box(prompt.rect,"Words",middle,0,-HudLook.PromptDrop,HudLook.PromptWide,60),HudLook.PromptSize,Of(HudLook.Light),TextAlignmentOptions.Left,"",HudFace.Strong);
            ask.textWrappingMode=TextWrappingModes.Normal;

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
            // Nobody opens a door with his boot in the iron.
            bool held=Held(dead,dt);
            string words=!dead && !held && !lies && source.gameObject.activeSelf ? source.text : "";
            bool has=!string.IsNullOrEmpty(words);
            if(has && words!=asked)
            {
                Ask(words);
                facesMap=Faces(WorldDevice.Action.Map);
            }
            mapped=has && facesMap;
            prompt.Step(has ? 1 : 0,dt,.1f,.16f);
            // Bigger over something that answers to a key, not over every closed box.
            dotSize=Mathf.MoveTowards(dotSize,has && usable ? 1 : 0,dt*9);
            float s=Mathf.Lerp(HudLook.DotSmall/HudLook.DotLarge,1,Ease(dotSize));
            if(dot.localScale.x!=s) dot.localScale=new Vector3(s,s,1);
            point.Step(lies ? 0 : Mathf.Lerp(HudLook.DotAlpha,1,dotSize),dt,.25f,lies ? HudLook.LidLie : 1.2f);
        }

        // "[E] Open", "[E / LMB] Bring back" or a plain hint without a key.
        void Ask(string words)
        {
            asked=words;
            string key="",rest=words;
            int end=words[0]=='[' ? words.IndexOf(']') : -1;
            if(end>0)
            {
                key=words.Substring(1,end-1);
                rest=words.Substring(end+1).Trim();
            }
            usable=end>0;
            bool mouse=key.Contains("LMB");
            if(mouse) key=key.Replace("LMB","");
            key=key.Trim(' ','/');
            ask.text=rest;
            ask.color=Of(usable ? HudLook.Light : HudLook.Muted);
            float wide=Mathf.Min(HudLook.PromptWide,Mathf.Ceil(ask.preferredWidth)+1);
            float tall=ask.GetPreferredValues(wide,0).y,cap=0;
            capBox.gameObject.SetActive(key.Length>0);
            if(key.Length>0)
            {
                capText.text=key;
                cap=Mathf.Max(HudLook.KeySize,Mathf.Ceil(capText.preferredWidth)+16);
                capBox.sizeDelta=new Vector2(cap,HudLook.KeySize);
            }
            askMouse.gameObject.SetActive(mouse);
            float all=wide+(cap>0 ? cap+HudLook.KeyGap : 0)+(mouse ? HudLook.KeySize+HudLook.KeyGap*.6f : 0),x=-all*.5f;
            if(cap>0) { Move(capBox,x+cap*.5f,-HudLook.PromptDrop); x+=cap+HudLook.KeyGap; }
            if(mouse) { Move(askMouse.rectTransform,x+HudLook.KeySize*.5f-3,-HudLook.PromptDrop); x+=HudLook.KeySize+HudLook.KeyGap*.6f; }
            ask.rectTransform.sizeDelta=new Vector2(wide,tall);
            Move(ask.rectTransform,x+wide*.5f,-HudLook.PromptDrop);
            askSize=new Vector2(all,Mathf.Max(tall,HudLook.KeySize));
            askCloud.rectTransform.sizeDelta=askSize+new Vector2(HudLook.SayPadX,HudLook.SayPadY)*2;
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
