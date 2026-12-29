using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The typefaces of CampaignFonts: running text, prompts and numbers, big titles.
    internal enum HudFace { Text, Strong, Stamp }

    // Pictures and letters of the HUD. Painted once and kept for the next session.
    internal static class HudArt
    {
        static Sprite[] icons;
        static readonly TMP_FontAsset[] fonts=new TMP_FontAsset[3];
        static readonly Material[] letters=new Material[3];
        internal static Sprite Ring,Band,Cap,CapLine,Soft,Corner,Glow,Edge,Wound,Slash;

        internal static Sprite Icon(HudIcon icon) => icons[(int)icon];

        internal static void Load()
        {
            if(!Slash) foreach(var _ in Draw()) { }
            for(int i=0;i<fonts.Length;i++)
            {
                if(fonts[i] && letters[i]) continue;
                var font=fonts[i]=(HudFace)i switch {HudFace.Stamp => CampaignFonts.Stamp, HudFace.Strong => CampaignFonts.Strong, _ => CampaignFonts.Text};
                if(!font) { Debug.LogError("The HUD has no font."); continue; }
                // A letter is painted when it is needed for the first time. Names bring Latin ones, and not in the middle of a chase.
                letters[i]=Shadowed(font);
            }
        }

        // Every typeface has its own atlas, so the soft shadow under the letters needs a material for each.
        static Material Shadowed(TMP_FontAsset font)
        {
            var m=new Material(font.material) {name=font.name+" HUD"};
            // A player build keeps only the shader variants that some material asks for. "LiberationSans SDF - Drop Shadow"
            // in Resources asks for exactly these two keywords, so the outline is switched on and has no width.
            m.EnableKeyword("OUTLINE_ON");
            m.EnableKeyword("UNDERLAY_ON");
            m.SetFloat("_OutlineWidth",0);
            m.SetColor("_UnderlayColor",new Color(HudLook.Shadow[0],HudLook.Shadow[1],HudLook.Shadow[2],HudLook.LetterShade));
            m.SetFloat("_UnderlayOffsetX",0);
            m.SetFloat("_UnderlayOffsetY",-.12f);
            m.SetFloat("_UnderlayDilate",.45f);
            m.SetFloat("_UnderlaySoftness",.5f);
            return m;
        }

        internal static void Dress(TMP_Text t,HudFace face)
        {
            if(fonts[(int)face]) t.font=fonts[(int)face];
            if(letters[(int)face]) t.fontSharedMaterial=letters[(int)face];
        }

        static readonly Dictionary<string,System.Func<byte[]>> shapes=new()
        {
            {"HUD icons",HudShapes.Sheet}, {"HUD ring",()=>HudShapes.Ring(HudLook.RingShare)}, {"HUD band",()=>HudShapes.Ring(HudLook.BenchShare)},
            {"HUD cap",()=>HudShapes.Cap(false)}, {"HUD cap line",()=>HudShapes.Cap(true)}, {"HUD cloud",HudShapes.Soft}, {"HUD corner",HudShapes.Corner},
            {"HUD glow",HudShapes.Glow}, {"HUD edge",HudShapes.Edge}, {"HUD wound",HudShapes.Wound}, {"HUD slash",HudShapes.Slash}
        };
        internal static IEnumerable<string> Names => shapes.Keys;

        // Runs on any thread.
        internal static Color32[] Painted(string name)
        {
            var alpha=shapes[name]();
            var px=new Color32[alpha.Length];
            for(int i=0;i<px.Length;i++) px[i]=new Color32(255,255,255,alpha[i]);
            return px;
        }

        // One picture at a time, for the loading screen.
        internal static IEnumerable<object> Draw()
        {
            if(Slash) yield break;
            var sheet=Paint("HUD icons",HudShapes.SheetWidth,HudShapes.SheetHeight,true);
            icons=new Sprite[(int)HudIcon.Dot+1];
            for(int i=0;i<icons.Length;i++)
                icons[i]=Cut(sheet,((HudIcon)i).ToString(),new Rect(i%HudShapes.Columns*HudShapes.Cell,
                    (HudShapes.Rows-1-i/HudShapes.Columns)*HudShapes.Cell,HudShapes.Cell,HudShapes.Cell),0);
            yield return null;
            Ring=Whole("HUD ring",HudShapes.RingSize,HudShapes.RingSize,true);
            yield return null;
            Band=Whole("HUD band",HudShapes.RingSize,HudShapes.RingSize,true);
            yield return null;
            Cap=Whole("HUD cap",HudShapes.CapSize,HudShapes.CapSize,true,HudShapes.CapBorder);
            yield return null;
            CapLine=Whole("HUD cap line",HudShapes.CapSize,HudShapes.CapSize,true,HudShapes.CapBorder);
            yield return null;
            Soft=Whole("HUD cloud",HudShapes.SoftSize,HudShapes.SoftSize,false,HudShapes.SoftBorder);
            yield return null;
            Corner=Whole("HUD corner",HudShapes.SoftSize,HudShapes.SoftSize,false);
            yield return null;
            Glow=Whole("HUD glow",HudShapes.SoftSize,HudShapes.SoftSize,false);
            yield return null;
            Edge=Whole("HUD edge",HudShapes.EdgeWidth,HudShapes.EdgeHeight,false);
            yield return null;
            Wound=Whole("HUD wound",HudShapes.EdgeWidth,HudShapes.EdgeHeight,false);
            yield return null;
            Slash=Whole("HUD slash",HudShapes.SlashSize,HudShapes.SlashSize,true);
        }

        // Small pictures are shown at a third of their size, so they need mip levels. Clouds are stretched and do not.
        static Texture2D Paint(string name,int width,int height,bool small)
        {
            var t=new Texture2D(width,height,TextureFormat.RGBA32,small)
            {
                name=name,wrapMode=TextureWrapMode.Clamp,filterMode=small ? FilterMode.Trilinear : FilterMode.Bilinear,mipMapBias=small ? -.4f : 0
            };
            t.SetPixels32(CampaignDrafts.Take(name,()=>Painted(name)));
            t.Apply(small,true);
            return t;
        }

        static Sprite Whole(string name,int width,int height,bool small,float border=0) =>
            Cut(Paint(name,width,height,small),name,new Rect(0,0,width,height),border);

        static Sprite Cut(Texture2D from,string name,Rect rect,float border)
        {
            var s=Sprite.Create(from,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,Vector4.one*border);
            s.name=name;
            return s;
        }
    }

    // How the parts of the HUD are put together.
    internal sealed partial class CampaignHud
    {
        static readonly Vector2 upperLeft=new(0,1),upperMiddle=new(.5f,1),upperRight=new(1,1),middle=new(.5f,.5f),
            lowerLeft=new(0,0),lowerMiddle=new(.5f,0),lowerRight=new(1,0);

        internal static Color Of(float[] tone,float a=1) => new(tone[0],tone[1],tone[2],a);

        // Anchor and pivot are the same corner. X and y lead from it into the screen.
        static RectTransform Box(Transform parent,string name,Vector2 corner,float x,float y,float wide,float tall)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=corner;
            r.sizeDelta=new Vector2(wide,tall);
            Move(r,x,y);
            return r;
        }

        static void Move(RectTransform r,float x,float y) =>
            r.anchoredPosition=new Vector2(r.pivot.x>.5f ? -x : x,r.pivot.y>.5f ? -y : y);

        // The same place, but it grows and turns around its middle.
        static void Centre(RectTransform r)
        {
            var half=new Vector2(.5f,.5f);
            r.anchoredPosition+=Vector2.Scale(half-r.pivot,r.sizeDelta);
            r.pivot=half;
        }

        static RectTransform Whole(Transform parent,string name)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            return r;
        }

        static Image Picture(RectTransform box,Sprite sprite,Color color,bool stretched=false,float corner=1)
        {
            var i=box.gameObject.AddComponent<Image>();
            i.sprite=sprite;
            i.color=color;
            i.raycastTarget=false;
            if(!stretched) return i;
            i.type=Image.Type.Sliced;
            i.pixelsPerUnitMultiplier=corner;
            return i;
        }

        static Image Icon(Transform parent,Vector2 corner,float x,float y,float edge,HudIcon icon,Color color) =>
            Picture(Box(parent,icon.ToString(),corner,x,y,edge,edge),HudArt.Icon(icon),color);

        static TextMeshProUGUI Text(RectTransform box,float points,Color color,TextAlignmentOptions align,string words="",HudFace face=HudFace.Text)
        {
            var t=box.gameObject.AddComponent<TextMeshProUGUI>();
            HudArt.Dress(t,face);
            t.fontSize=points;
            t.color=color;
            t.alignment=align;
            t.raycastTarget=false;
            t.richText=false; // names and messages are shown as they were typed
            t.textWrappingMode=TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Overflow;
            CampaignWords.Dress(t);
            t.text=words;
            return t;
        }

        // Without touching the mesh.
        static void Dim(Graphic g,float a)
        {
            if(!Mathf.Approximately(g.canvasRenderer.GetAlpha(),a)) g.canvasRenderer.SetAlpha(a);
        }

        // A soft shade behind words that stand in front of the sky.
        static Image Backing(Transform parent,Vector2 corner,float x,float y)
        {
            var p=Picture(Box(parent,"Backing",corner,x,y,0,0),HudArt.Soft,Of(HudLook.Shadow),true,HudLook.PatchCorner);
            p.canvasRenderer.SetAlpha(0);
            return p;
        }

        // As wide as the words are now. It follows them without a jump.
        void Back(Image patch,float wide,float tall,float dt) =>
            Back(patch,wide,tall,dt,HudLook.PatchSide,HudLook.PatchOver,night ? Lamplit ? HudLook.PatchDay : HudLook.PatchNight : HudLook.PatchDay);

        void Back(Image patch,float wide,float tall,float dt,float side,float over,float dark)
        {
            var size=new Vector2(wide+side*2,tall+over*2);
            var had=patch.rectTransform.sizeDelta;
            if(had!=size) patch.rectTransform.sizeDelta=had.x<=0 || (had-size).sqrMagnitude<1 ? size : Vector2.Lerp(had,size,1-Mathf.Exp(-9*dt));
            Dim(patch,Mathf.MoveTowards(patch.canvasRenderer.GetAlpha(),dark,dt*.8f));
        }

        // Small words are lighter by day.
        void Bright(TextMeshProUGUI words)
        {
            var tone=Of(night && !Lamplit ? HudLook.Muted : HudLook.Clear);
            if(words.color!=tone) words.color=tone;
        }

        static float Ease(float t) { t=Mathf.Clamp01(t); return t*t*(3-2*t); }

        readonly List<Block> blocks=new();

        Block Make(string name,Transform parent)
        {
            bool near=living && parent==living.transform;
            var b=new Block(name,parent,near || (afar && parent==afar.transform),near);
            blocks.Add(b);
            return b;
        }

        CanvasGroup Group(string name)
        {
            var g=Whole(root,name).gameObject.AddComponent<CanvasGroup>();
            g.interactable=g.blocksRaycasts=false;
            return g;
        }

        // A part of the screen that wakes up when something happens, rests dimly and goes out.
        // It has a canvas of its own: a change inside does not rebuild the rest, and a dark block costs nothing.
        // The canvas above stays on, because a text without any canvas would forget to redraw itself.
        sealed class Block
        {
            internal readonly RectTransform rect;
            internal readonly bool living,near;     // goes out with his life; goes away while his eyes are at the binoculars
            readonly Canvas canvas;
            readonly CanvasGroup group;
            float until,shown;
            bool covered;

            internal Block(string name,Transform parent,bool ofLiving,bool onHim)
            {
                living=ofLiving;
                near=onHim;
                rect=Whole(parent,name);
                canvas=rect.gameObject.AddComponent<Canvas>();
                canvas.additionalShaderChannels=Channels;
                group=rect.gameObject.AddComponent<CanvasGroup>();
                group.interactable=group.blocksRaycasts=false;
                group.alpha=0;
                canvas.enabled=false;
            }

            internal float Shown => shown;
            internal bool Woken => Time.time<until;
            internal void Wake(float seconds) => until=Mathf.Max(until,Time.time+seconds);
            internal void Rest() => until=0;

            internal void Step(float rest,float dt,float rise=.25f,float fall=1.2f)
            {
                float goal=Time.time<until ? 1 : rest;
                Set(Mathf.MoveTowards(shown,goal,dt/(goal>shown ? rise : fall)));
            }

            internal void Set(float a)
            {
                if(a==shown) return;
                group.alpha=shown=a;
                Switch();
            }

            internal void Cover(bool on)
            {
                if(covered==on) return;
                covered=on;
                Switch();
            }

            void Switch()
            {
                bool on=shown>.003f && !covered;
                if(canvas.enabled!=on) canvas.enabled=on;
            }
        }

        const AdditionalCanvasShaderChannels Channels=AdditionalCanvasShaderChannels.TexCoord1|
            AdditionalCanvasShaderChannels.Normal|AdditionalCanvasShaderChannels.Tangent;

        static RectTransform Surface(Transform parent,string name,int order)
        {
            var go=new GameObject(name,typeof(Canvas),typeof(CanvasScaler));
            go.transform.SetParent(parent,false);
            var canvas=go.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=order;
            canvas.additionalShaderChannels=Channels;
            var scaler=go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(HudLook.Width,HudLook.Height);
            scaler.matchWidthOrHeight=HudLook.Match;
            return (RectTransform)go.transform;
        }

        // A ring with a picture inside, small capitals and a number beside it: time, money and fuel look alike.
        sealed class Gauge
        {
            internal readonly Block block;
            internal readonly Image arc,icon;
            internal readonly TextMeshProUGUI caps,number;
            float full=-1;

            internal Gauge(Block on,Vector2 corner,HudIcon picture,bool clockwise)
            {
                block=on;
                float lift=corner.y>.5f ? HudLook.Top : HudLook.Bottom,beside=HudLook.Side+HudLook.Ring+HudLook.RingGap;
                var shade=Box(block.rect,"Shade",corner,0,0,HudLook.ShadeWide,HudLook.ShadeTall);
                shade.pivot=Vector2.zero;
                shade.localScale=new Vector3(corner.x>.5f ? -1 : 1,corner.y>.5f ? -1 : 1,1);
                Picture(shade,HudArt.Corner,Of(HudLook.Shadow,HudLook.Shade));
                Picture(Box(block.rect,"Ring",corner,HudLook.Side,lift,HudLook.Ring,HudLook.Ring),HudArt.Ring,Of(HudLook.Light,HudLook.RingBack));
                arc=Picture(Box(block.rect,"Arc",corner,HudLook.Side,lift,HudLook.Ring,HudLook.Ring),HudArt.Ring,Of(HudLook.Amber));
                arc.type=Image.Type.Filled;
                arc.fillMethod=Image.FillMethod.Radial360;
                arc.fillOrigin=(int)Image.Origin360.Top;
                arc.fillClockwise=clockwise;
                float inset=(HudLook.Ring-HudLook.RingIcon)*.5f;
                icon=Icon(block.rect,corner,HudLook.Side+inset,lift+inset,HudLook.RingIcon,picture,Of(HudLook.Light));
                var align=corner.x>.5f ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
                caps=Text(Box(block.rect,"Caps",corner,beside,Row(corner,HudLook.CapsDrop,18),300,18),HudLook.Caps,Of(HudLook.Muted),align,"",HudFace.Strong);
                caps.characterSpacing=HudLook.CapsSpacing;
                number=Text(Box(block.rect,"Number",corner,beside,Row(corner,HudLook.NumberDrop,34),300,34),HudLook.Number,Of(HudLook.Light),align,"",HudFace.Strong);
            }

            // Rows are counted down from the top of the ring, also in the lower corners.
            internal static float Row(Vector2 corner,float drop,float tall) =>
                corner.y>.5f ? HudLook.Top+drop : HudLook.Bottom+HudLook.Ring-drop-tall;

            // Half a pixel of the arc is not worth a new mesh.
            internal void Fill(float v)
            {
                v=Mathf.Clamp01(v);
                if(v==full || (Mathf.Abs(v-full)<.0025f && v>0 && v<1)) return;
                arc.fillAmount=full=v;
            }
        }
    }
}
