using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace DebtHunt.World
{
    // The look of every menu. One unit is a 1080th of the window, so a page is laid out once for all screens.
    // Pages always speak in units of the whole window, also inside a scrolled list.
    internal static partial class CampaignSkin
    {
        internal static readonly Color Ink=new(.043f,.087f,.096f), Panel=new(.075f,.14f,.15f), Slate=new(.115f,.21f,.22f),
            Pale=new(.9f,.93f,.88f), Muted=new(.62f,.75f,.73f), Amber=new(1,.69f,.34f), Error=new(1,.58f,.45f);
        // Paper belongs to the story: notes, the map, debts of old campaigns. Glass belongs to the game.
        internal static readonly Color Paper=new(.76f,.69f,.55f), Pencil=new(.15f,.115f,.085f), Stamp=new(.56f,.15f,.1f),
            Lead=new(.2f,.265f,.39f), Ochre=new(.68f,.36f,.04f);

        // --- window -----------------------------------------------------------------------------

        internal static float Unit { get; private set; } = 1;
        internal static float W { get; private set; } = 1920;
        internal static float H { get; private set; } = 1080;
        internal static float Alpha=1;
        internal static Vector2 Shift;
        internal static Vector2 Mouse { get; private set; }
        static int width,height,shown;
        static Vector2 origin;
        static Rect clip;
        static float step;

        // At the start of every event. A new page number forgets where the keyboard stood on the old one.
        internal static bool Begin(int page)
        {
            if(Screen.width<64 || Screen.height<64) return false;
            if(Screen.width!=width || Screen.height!=height) Fit();
            if(!fontsReady) Fonts();
            var e=Event.current;
            Alpha=1;
            Shift=origin=Vector2.zero;
            clip=new Rect(0,0,W,H);
            var old=Mouse;
            Mouse=e.mousePosition/Unit;
            met.Clear();
            Enabled=true;
            if(page!=shown)
            {
                shown=page;
                focus=hot=0;
                keys=false;
                Array.Clear(glow,0,glow.Length);
                spots.Clear();
                if(typing!=null) GUIUtility.keyboardControl=0;
                typing=null;
            }
            if(e.type==EventType.MouseDown) keys=false;
            if(e.type==EventType.Repaint)
            {
                step=Mathf.Min(.05f,Time.unscaledDeltaTime);
                if((Mouse-old).sqrMagnitude>2) keys=false;
                if(hot!=0 && !Input.GetMouseButton(0)) hot=0;
            }
            return true;
        }

        internal static void End()
        {
            var e=Event.current;
            if(e.type==EventType.Repaint) { spots.Clear(); spots.AddRange(met); }
            else if(e.type==EventType.KeyDown) Walk(e);
            // Windows sends the letter of the Tab key once more by itself, and the engine would jump into the next text box with it.
            if(e.type==EventType.KeyDown && e.character is '\t' or (char)25) e.Use();
            GUI.color=Color.white;
        }

        static void Fit()
        {
            width=Screen.width;
            height=Screen.height;
            Unit=Mathf.Max(.2f,Mathf.Min(height/1080f,width/1680f));
            W=width/Unit;
            H=height/Unit;
            foreach(var s in shapes.Values) if(s.normal.background) UnityEngine.Object.Destroy(s.normal.background);
            foreach(var t in icons.Values) if(t) UnityEngine.Object.Destroy(t);
            shapes.Clear();
            icons.Clear();
            styles.Clear();
            cut.Clear();
            even.Clear();
        }

        // Whole pixels only: a line of one pixel stays a line of one pixel.
        static Rect Px(Rect r)
        {
            float x0=Mathf.Round((r.xMin+Shift.x)*Unit),y0=Mathf.Round((r.yMin+Shift.y)*Unit);
            float x1=Mathf.Round((r.xMax+Shift.x)*Unit),y1=Mathf.Round((r.yMax+Shift.y)*Unit);
            return new Rect(x0-origin.x,y0-origin.y,x1-x0,y1-y0);
        }

        static Color Tone(Color c) { c.a*=Alpha; return c; }
        internal static Color Fade(Color c,float a) { c.a*=a; return c; }
        internal static float Ease(float t) { t=Mathf.Clamp01(t); return t*t*(3-2*t); }

        // --- fonts ------------------------------------------------------------------------------

        // Title is the worn stamp: one or two on a screen, never small.
        // Hand writes the notes, Scrawl is somebody else with a pencil.
        internal enum Face { Text, Strong, Title, Hand, Scrawl }
        static readonly Font[] fonts=new Font[5];
        static bool fontsReady;

        // The three faces of the game are the ones of CampaignFonts, here as plain fonts because IMGUI knows no other kind.
        // Handwriting comes from Windows: nothing to license or to ship. A missing face leaves the font of the engine.
        static void Fonts()
        {
            fontsReady=true;
            string[] paths;
            try { paths=Font.GetPathsToOSFonts(); }
            catch(Exception) { paths=Array.Empty<string>(); }
            fonts[(int)Face.Text]=Own("DebtHunt-Text") ?? Find(paths,"segoeui.ttf","Segoe UI");
            fonts[(int)Face.Strong]=Own("DebtHunt-Strong") ?? Find(paths,"seguisb.ttf","Segoe UI Semibold");
            fonts[(int)Face.Title]=Own("DebtHunt-Stamp") ?? fonts[(int)Face.Strong];
            fonts[(int)Face.Hand]=Find(paths,"segoepr.ttf","Segoe Print") ?? fonts[(int)Face.Text];
            Scrawls(paths);
        }

        // The thin pencil knows no Cyrillic. Each language keeps its own, so changing it back and forth opens no file twice.
        static readonly Font[] scrawls=new Font[2];
        static void Scrawls(string[] paths=null)
        {
            ref var mine=ref scrawls[(int)CampaignWords.Now];
            if(!mine)
            {
                bool names=CampaignWords.Now==Tongue.Ukrainian;
                try { paths??=Font.GetPathsToOSFonts(); }
                catch(Exception) { paths=Array.Empty<string>(); }
                mine=Find(paths,"inkfree.ttf","Ink Free",names) ?? Find(paths,"segoesc.ttf","Segoe Script",names) ?? fonts[(int)Face.Hand];
            }
            fonts[(int)Face.Scrawl]=mine;
        }

        // Another language: the pencil may need another hand, and every width is measured anew.
        internal static void Forget()
        {
            if(fontsReady) Scrawls();
            styles.Clear();
            cut.Clear();
            even.Clear();
            field=null;
        }

        static Font Own(string name)
        {
            var font=Resources.Load<Font>("Fonts/"+name);
            return Opens(font) ? font : null;
        }

        // The file is the surest way to one weight of a family, the family name is the second.
        static Font Find(string[] paths,string file,string family,bool names=true)
        {
            Font Keep(Font font)
            {
                if(!font) return null;
                font.name=family;
                font.hideFlags=HideFlags.HideAndDontSave;
                if(Opens(font,names)) return font;
                UnityEngine.Object.Destroy(font);
                return null;
            }
            foreach(string path in paths)
                if(string.Equals(Path.GetFileName(path),file,StringComparison.OrdinalIgnoreCase) && Keep(new Font(path)) is Font found) return found;
            return Keep(Font.CreateDynamicFontFromOSFont(family,16));
        }

        // The engine draws nothing at all with a font it cannot open, so each one is opened here first.
        // Names of people may come in Cyrillic. A face that never writes a name does not need it.
        // Only the file is asked. A FontAsset made for the question and destroyed again leaves its picture in a list of the engine,
        // and from then on every new text of IMGUI fails.
        static bool Opens(Font font,bool names=true)
        {
            if(!font) return false;
            try
            {
                if(FontEngine.LoadFontFace(font,16)!=FontEngineError.Success) return false;
                return names ? Has('ї') && Has('Ґ') : Has('w');
            }
            catch(Exception e) { Debug.LogWarning($"Menu font {font.name}: {e.Message}"); return false; }
            static bool Has(char c) => FontEngine.TryGetGlyphIndex(c,out uint glyph) && glyph!=0;
        }

        static readonly Dictionary<int,GUIStyle> styles=new();
        static GUIStyle Style(Face face,float size,TextAnchor at,bool wrap)
        {
            // Below twelve pixels nobody reads, however small the window is.
            int px=Mathf.Clamp(Mathf.RoundToInt(size*Unit),12,500);
            int key=((px*16+(int)at)*8+(int)face)*2+(wrap ? 1 : 0);
            if(styles.TryGetValue(key,out var s)) return s;
            var font=fonts[(int)face];
            return styles[key]=new GUIStyle
            {
                font=font,fontSize=px,alignment=at,wordWrap=wrap,richText=false,clipping=TextClipping.Overflow,
                fontStyle=!font && face==Face.Strong ? FontStyle.Bold : FontStyle.Normal
            };
        }

        internal static void Write(Rect r,string text,Face face,float size,Color c,TextAnchor at=TextAnchor.UpperLeft,bool wrap=false)
        {
            if(Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(text) || r.yMax<clip.yMin || r.yMin>clip.yMax) return;
            text=CampaignWords.T(text);
            var s=Style(face,size,at,wrap);
            GUI.color=Color.white;
            s.normal.textColor=Tone(c);
            s.Draw(Px(r),text,false,false,false,false);
        }

        static readonly GUIContent probe=new();
        internal static float Wide(string text,Face face,float size)
        {
            probe.text=CampaignWords.T(text);
            return Style(face,size,TextAnchor.UpperLeft,false).CalcSize(probe).x/Unit;
        }

        internal static float Tall(string text,Face face,float size,float wide)
        {
            probe.text=CampaignWords.T(text);
            return Style(face,size,TextAnchor.UpperLeft,true).CalcHeight(probe,Mathf.Floor(wide*Unit)-1)/Unit;
        }

        // The longest of the short texts may be a little too long for one line on a narrow screen.
        internal static float Fits(string text,float size,float wide)
        {
            while(size>14 && Wide(text,Face.Text,size)>wide) size--;
            return size;
        }

        // Names come from people and from Windows and may be longer than any place for them.
        static readonly Dictionary<(string,int,int),string> cut=new();
        internal static string Short(string text,Face face,float size,float wide)
        {
            text=CampaignWords.T(text);
            var key=(text,(int)face*1000+Mathf.RoundToInt(size),Mathf.RoundToInt(wide));
            if(cut.TryGetValue(key,out var s)) return s;
            s=text;
            for(int n=text.Length-1;n>0 && Wide(s,face,size)>wide;n--) s=text.Substring(0,n).TrimEnd()+"…";
            if(cut.Count>200) cut.Clear();
            return cut[key]=s;
        }

        // The narrowest column that needs no more lines than the full one, so that no word is left alone on the last.
        static readonly Dictionary<(string,int,int),float> even=new();
        static float Even(string text,Face face,float size,float wide)
        {
            var key=(text,(int)face*1000+Mathf.RoundToInt(size),Mathf.RoundToInt(wide));
            if(even.TryGetValue(key,out float best)) return best;
            float tall=Tall(text,face,size,wide);
            best=wide;
            if(tall>size*1.9f) for(float w=wide-8;w>wide*.62f && Tall(text,face,size,w)<tall+1;w-=8) best=w;
            if(even.Count>200) even.Clear();
            return even[key]=best;
        }

        // A paragraph that says how much room it took.
        internal static float Para(float x,float y,float wide,string text,Face face,float size,Color c,bool balanced=false)
        {
            if(balanced) wide=Even(text,face,size,wide);
            float tall=Tall(text,face,size,wide);
            Write(new Rect(x,y,wide,tall),text,face,size,c,TextAnchor.UpperLeft,true);
            return tall;
        }

        // A remark in another hand. The line climbs a little: every word stands higher than the one before it.
        // Words and not a turned matrix, because the engine cuts turned things wrongly inside a scrolled list.
        static string remark;
        static string[] words;
        internal static float Scribble(float x,float y,float wide,string text,float size,Color c,bool draw=true)
        {
            const float climb=.055f;
            text=CampaignWords.T(text);
            if(text!=remark) { remark=text; words=text.Split(' '); }
            float row=size*1.42f,gap=size*.34f,at=0,all=-gap;
            foreach(string w in words) all+=Wide(w,Face.Scrawl,size)+gap;
            // Two lines of nearly the same length instead of a full one and a rest.
            if(all>wide) wide=Mathf.Min(wide,all/Mathf.Ceil(all/wide)+size*2.2f);
            float tall=row+wide*climb;
            for(int i=0;i<words.Length;i++)
            {
                float w=Wide(words[i],Face.Scrawl,size);
                if(at>0 && at+w>wide) { at=0; y+=row; tall+=row; }
                if(draw)
                {
                    // Written twice, because the script has only one weight and that one is thin.
                    var r=new Rect(x+at,y+(wide-at)*climb+(Hash(i,words.Length,5)-.5f)*size*.12f,w+4,row);
                    Write(r,words[i],Face.Scrawl,size,c);
                    r.x+=1;
                    Write(r,words[i],Face.Scrawl,size,Fade(c,.6f));
                }
                at+=w+gap;
            }
            return tall;
        }

        // Letters with air between them, for the name of the game.
        internal static float Spaced(float x,float y,string text,Face face,float size,float gap,Color c)
        {
            float from=x;
            for(int i=0;i<text.Length;i++)
            {
                string letter=Letter(text[i]);
                float wide=Wide(letter,face,size);
                Write(new Rect(x,y,wide+4,size*1.5f),letter,face,size,c);
                x+=wide+gap;
            }
            return x-gap-from;
        }
        static readonly Dictionary<char,string> letters=new();
        static string Letter(char c) => letters.TryGetValue(c,out var s) ? s : letters[c]=c.ToString();

        // --- shapes -----------------------------------------------------------------------------

        internal static void Fill(Rect r,Color c)
        {
            if(Event.current.type==EventType.Repaint)
                GUI.DrawTexture(Px(r),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Tone(c),0,0);
        }

        internal static void Image(Rect r,Texture t,Color c)
        {
            if(t && Event.current.type==EventType.Repaint)
                GUI.DrawTexture(Px(r),t,ScaleMode.StretchToFill,true,0,Tone(c),0,0);
        }

        internal static void Image(Rect r,Texture t,Rect part,Color c)
        {
            if(!t || Event.current.type!=EventType.Repaint) return;
            GUI.color=Tone(c);
            GUI.DrawTextureWithTexCoords(Px(r),t,part,true);
        }

        enum Kind { Solid, Ring, Shade, Sheen, Rim }
        static readonly Dictionary<int,GUIStyle> shapes=new();

        // Corners are made for the pixels of this window and never stretched, only the middle is.
        static GUIStyle Shape(Kind kind,int r,int s)
        {
            int key=((int)kind*1024+r)*1024+s;
            if(shapes.TryGetValue(key,out var style)) return style;
            // Two corners may touch: a circle is nothing but corners.
            int b=kind switch { Kind.Shade => s+Mathf.Max(r,s/2)+1, Kind.Ring => Mathf.Max(r,s), Kind.Rim => s+1, _ => r };
            int w=2*b+1,h=kind==Kind.Sheen ? 2*b+32 : w;
            var m=new Stencil(w,h);
            for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    float inset=kind==Kind.Shade ? s : 0;
                    // Signed distance to the rounded rectangle, positive outside.
                    float ex=Mathf.Abs(x+.5f-w*.5f)-(w*.5f-inset-r),ey=Mathf.Abs(y+.5f-h*.5f)-(h*.5f-inset-r);
                    float d=new Vector2(Mathf.Max(ex,0),Mathf.Max(ey,0)).magnitude+Mathf.Min(0,Mathf.Max(ex,ey))-r;
                    float a=Mathf.Clamp01(.5f-d);
                    if(kind==Kind.Ring) a-=Mathf.Clamp01(.5f-d-s);
                    if(kind==Kind.Shade) { a=1-Mathf.Clamp01((d+s*.45f)/(s*1.45f)); a*=a*(3-2*a)*a; }
                    if(kind==Kind.Rim) { float t=1-Mathf.Clamp01(-d/s); a*=t*t; }
                    if(kind==Kind.Sheen) { float t=1-Mathf.Clamp01((y-b*.5f)/(h-1.5f*b)); a*=t*t; }
                    m.a[y*w+x]=a;
                }
            style=new GUIStyle {border=new RectOffset(b,b,b,b)};
            style.normal.background=Bake(m);
            return shapes[key]=style;
        }

        static void Slice(Kind kind,Rect px,int r,int s,Color c)
        {
            r=Mathf.Clamp(r,1,(int)(Mathf.Min(px.width,px.height)*.5f));
            if(px.width<2 || px.height<2) return;
            GUI.color=Tone(c);
            Shape(kind,r,s).Draw(px,false,false,false,false);
        }

        internal static void Round(Rect r,float radius,Color c)
        {
            if(Event.current.type==EventType.Repaint) Slice(Kind.Solid,Px(r),Mathf.RoundToInt(radius*Unit),0,c);
        }

        internal static void Outline(Rect r,float radius,Color c,float thick=1)
        {
            if(Event.current.type==EventType.Repaint)
                Slice(Kind.Ring,Px(r),Mathf.RoundToInt(radius*Unit),Mathf.Max(1,Mathf.RoundToInt(thick*Unit)),c);
        }

        // For things larger than their blur. Small lights use Glow.
        internal static void Shadow(Rect r,float radius,float blur,Color c)
        {
            if(Event.current.type!=EventType.Repaint) return;
            int s=Mathf.Max(2,Mathf.RoundToInt(blur*Unit));
            var px=Px(r);
            int most=Mathf.Max(1,(int)(Mathf.Min(px.width,px.height)*.5f));
            GUI.color=Tone(c);
            Shape(Kind.Shade,Mathf.Clamp(Mathf.RoundToInt(radius*Unit),1,most),s)
                .Draw(new Rect(px.x-s,px.y-s,px.width+2*s,px.height+2*s),false,false,false,false);
        }

        internal static void Glow(float x,float y,float rx,float ry,Color c) => Image(new Rect(x-rx,y-ry,2*rx,2*ry),CampaignKit.Spot,c);

        internal static void Glass(Rect r,float radius=16,float solid=.9f)
        {
            Shadow(new Rect(r.x,r.y+10,r.width,r.height),radius,44,new Color(0,0,0,.5f));
            Round(r,radius,new Color(.05f,.098f,.106f,solid));
            if(Event.current.type==EventType.Repaint) Slice(Kind.Sheen,Px(r),Mathf.RoundToInt(radius*Unit),0,Fade(Pale,.045f));
            Outline(r,radius,Fade(Pale,.085f));
        }

        internal static void Rule(float x,float y,float wide,float strength=.12f) => Fill(new Rect(x,y,wide,Mathf.Max(1,1/Unit)),Fade(Pale,strength));

        // --- mouse and keyboard -----------------------------------------------------------------

        internal static bool Enabled=true;
        static int hot,focus;
        static bool keys;
        static readonly float[] glow=new float[600];
        // How far a control is lit already: things around it can answer to it.
        internal static float Lit(int id) => Ease(glow[id]);
        static readonly List<(int id,Rect at)> met=new(),spots=new();

        // Everything that can be pressed passes here. The light is eased, so nothing jumps under the pointer.
        internal static bool Press(int id,Rect r,out float lit,bool live=true)
        {
            live&=Enabled;
            var e=Event.current;
            bool over=live && !keys && (hot==0 || hot==id) && r.Contains(Mouse) && clip.Contains(Mouse),done=false;
            if(live) met.Add((id,r));
            if(e.type==EventType.Repaint) glow[id]=Mathf.MoveTowards(glow[id],over || (live && keys && focus==id) ? 1 : 0,step*7);
            else if(e.type==EventType.MouseDown && e.button==0 && over)
            {
                hot=focus=id;
                e.Use();
            }
            else if(e.type==EventType.MouseUp && hot==id)
            {
                hot=0;
                done=over;
                e.Use();
            }
            else if(e.type==EventType.KeyDown && live && keys && focus==id && Confirms(e.keyCode))
            {
                done=true;
                e.Use();
            }
            lit=Ease(glow[id]);
            return done;
        }

        static bool Confirms(KeyCode k) => k is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space;
        internal static bool Held(int id) => hot==id;
        internal static bool Reached(int id) => keys && focus==id;
        internal static void Reach(int id) => focus=id;

        // Arrows go to the nearest thing on that side, Tab goes through everything in reading order.
        static void Walk(Event e)
        {
            Vector2 way=e.keyCode switch
            {
                KeyCode.UpArrow => Vector2.down, KeyCode.DownArrow => Vector2.up, KeyCode.LeftArrow => Vector2.left,
                KeyCode.RightArrow => Vector2.right, _ => Vector2.zero
            };
            bool tab=TabWalks && e.keyCode==KeyCode.Tab;
            if((way==Vector2.zero && !tab) || spots.Count==0) return;
            e.Use();
            int now=spots.FindIndex(s=>s.id==focus);
            if(now<0 || !keys)
            {
                keys=true;
                if(now<0) focus=spots[0].id;
                return;
            }
            if(tab)
            {
                focus=spots[(now+(e.shift ? spots.Count-1 : 1))%spots.Count].id;
                return;
            }
            var (start,from)=spots[now];
            float best=float.MaxValue;
            foreach(var (id,at) in spots)
            {
                if(id==start) continue;
                var gap=new Vector2(Between(from.xMin,from.xMax,at.xMin,at.xMax),Between(from.yMin,from.yMax,at.yMin,at.yMax));
                // One lies on the other, like the bin on a saved game.
                if(gap==Vector2.zero) gap=at.center-from.center;
                float ahead=Vector2.Dot(gap,way),aside=Mathf.Abs(Vector2.Dot(gap,new Vector2(way.y,way.x)));
                if(ahead<=0) continue;
                float cost=ahead+aside*2.4f+(at.center-from.center).magnitude*.05f;
                if(cost<best) { best=cost; focus=id; }
            }
        }
        internal static bool TabWalks;

        // Distance between two intervals with its direction, zero where they overlap.
        static float Between(float a0,float a1,float b0,float b1) => b0>=a1-1 ? b0-a1+1 : b1<=a0+1 ? b1-a0-1 : 0;

        static void Halo(int id,Rect r,float radius)
        {
            if(Reached(id)) Outline(new Rect(r.x-5,r.y-5,r.width+10,r.height+10),radius+5,Amber,2);
        }

        // --- controls ---------------------------------------------------------------------------

        internal enum Look { Main, Plain, Quiet, Harm }

        internal static bool Button(int id,Rect r,string text,Look look=Look.Plain,Icon icon=Icon.None,bool live=true,float size=23)
        {
            bool done=Press(id,r,out float lit,live);
            if(Event.current.type==EventType.Repaint)
            {
                bool down=Held(id) && lit>0;
                if(down) r.y+=1.5f;
                Color ink=Pale;
                switch(look)
                {
                    case Look.Main:
                        ink=live ? Ink : Fade(Muted,.7f);
                        if(live) Shadow(r,12,26,Fade(Amber,.1f+.2f*lit));
                        Round(r,12,live ? Color.Lerp(Color.Lerp(Amber,Pale,.32f*lit),Ink,down ? .16f : 0) : Fade(Slate,.6f));
                        break;
                    case Look.Quiet:
                        ink=live ? Color.Lerp(Muted,Pale,lit) : Fade(Muted,.45f);
                        if(lit>0) Round(r,10,Fade(Pale,.07f*lit));
                        break;
                    default:
                        var tint=look==Look.Harm ? Error : Pale;
                        ink=live ? look==Look.Harm ? Error : Pale : Fade(Muted,.5f);
                        Round(r,12,live ? Color.Lerp(Fade(Slate,.85f),Fade(tint,.2f),lit) : Fade(Slate,.35f));
                        Outline(r,12,Fade(tint,live ? .1f+.22f*lit : .05f));
                        break;
                }
                if(icon==Icon.None) Write(r,text,Face.Strong,size,ink,TextAnchor.MiddleCenter);
                else if(string.IsNullOrEmpty(text)) Sign(icon,new Rect(r.center.x-size*.62f,r.center.y-size*.62f,size*1.24f,size*1.24f),ink);
                else
                {
                    float wide=Wide(text,Face.Strong,size),from=r.center.x-(wide+size*1.7f)*.5f;
                    Sign(icon,new Rect(from,r.center.y-size*.62f,size*1.24f,size*1.24f),ink);
                    Write(new Rect(from+size*1.7f,r.y,wide+6,r.height),text,Face.Strong,size,ink,TextAnchor.MiddleLeft);
                }
                Halo(id,r,12);
            }
            if(done) Cue("ui_click");
            return done;
        }

        // A line of a main menu. The chosen one stands in the light of a lamp instead of in a box.
        internal static bool Nav(int id,Rect r,string text,bool chosen=false,bool live=true)
        {
            bool done=Press(id,r,out float lit,live);
            if(Event.current.type==EventType.Repaint)
            {
                float on=chosen ? 1 : lit;
                if(on>0)
                {
                    Glow(r.x+6,r.center.y,120,40,Fade(Amber,.2f*on));
                    Round(new Rect(r.x-6,r.center.y-3-11*on,5,6+22*on),2.5f,Fade(Amber,on));
                }
                Write(new Rect(r.x+22+8*on,r.y,r.width-30,r.height),text,Face.Text,29,
                    live ? Color.Lerp(Fade(Pale,.74f),Pale,on) : Fade(Muted,.45f),TextAnchor.MiddleLeft);
            }
            if(done) Cue("ui_click");
            return done;
        }

        internal static float Slider(int id,Rect r,float value,float min,float max,float grain)
        {
            Press(id,r,out float lit);
            var e=Event.current;
            float old=value;
            if(Held(id) && e.type is EventType.MouseDrag or EventType.Used or EventType.Repaint)
                value=Mathf.Lerp(min,max,Mathf.InverseLerp(r.x+12,r.xMax-12,Mouse.x));
            if(e.type==EventType.KeyDown && Reached(id) && e.keyCode is KeyCode.LeftArrow or KeyCode.RightArrow)
            {
                value+=e.keyCode==KeyCode.LeftArrow ? -grain : grain;
                e.Use();
            }
            value=Mathf.Clamp(Mathf.Round(value/grain)*grain,min,max);
            if(Mathf.Abs(value-old)<grain*.01f) value=old;
            if(e.type!=EventType.Repaint) return value;
            float at=Mathf.Lerp(r.x+12,r.xMax-12,Mathf.InverseLerp(min,max,value)),y=r.center.y;
            Round(new Rect(r.x,y-2.5f,r.width,5),2.5f,Fade(Pale,.14f));
            Round(new Rect(r.x,y-2.5f,Mathf.Max(5,at-r.x),5),2.5f,Color.Lerp(Fade(Amber,.8f),Amber,lit));
            if(lit>0) Glow(at,y,30,30,Fade(Amber,.4f*lit));
            Round(new Rect(at-10-lit,y-10-lit,20+2*lit,20+2*lit),20,Color.Lerp(Pale,Color.white,lit));
            Halo(id,new Rect(r.x,y-12,r.width,24),10);
            return value;
        }

        internal static bool Toggle(int id,Rect r,bool on)
        {
            var body=new Rect(r.xMax-60,r.center.y-16,60,32);
            if(Press(id,r,out float lit)) { on=!on; Cue("ui_click"); }
            if(Event.current.type!=EventType.Repaint) return on;
            float t=glow[id+300]=Mathf.MoveTowards(glow[id+300],on ? 1 : 0,step*7);
            t=Ease(t);
            Round(body,16,Color.Lerp(Color.Lerp(Fade(Pale,.13f),Fade(Pale,.2f),lit),Color.Lerp(Fade(Amber,.86f),Amber,lit),t));
            Round(new Rect(body.x+4+28*t,body.y+4,24,24),12,Color.Lerp(Pale,Ink,t));
            Halo(id,body,16);
            return on;
        }

        // Steps through a short list. The arrow keys work as well as the two halves.
        internal static int Choice(int id,Rect r,string text,int index,int count)
        {
            bool press=Press(id,r,out float lit);
            var e=Event.current;
            int move=press ? keys || Mouse.x>r.center.x ? 1 : -1 : 0;
            if(e.type==EventType.KeyDown && Reached(id) && e.keyCode is KeyCode.LeftArrow or KeyCode.RightArrow)
            {
                move=e.keyCode==KeyCode.LeftArrow ? -1 : 1;
                e.Use();
            }
            if(e.type==EventType.Repaint)
            {
                Round(r,10,Color.Lerp(Fade(Slate,.62f),Slate,lit));
                Outline(r,10,Fade(Pale,.08f+.12f*lit));
                Color Side(bool right) => Color.Lerp(Fade(Muted,.8f),Amber,lit*(keys || Mouse.x>r.center.x==right ? 1 : 0));
                Sign(Icon.Left,new Rect(r.x+10,r.center.y-11,22,22),Side(false));
                Sign(Icon.Right,new Rect(r.xMax-32,r.center.y-11,22,22),Side(true));
                Write(new Rect(r.x+36,r.y,r.width-72,r.height),text,Face.Text,21,Pale,TextAnchor.MiddleCenter);
                Halo(id,r,10);
            }
            if(move==0 || count<2) return index;
            Cue("ui_click");
            return ((index+move)%count+count)%count;
        }

        static string typing;
        static GUIStyle field;
        static int fieldSize;

        // The text box of the engine under our own frame. Enter starts and ends the typing for the keyboard.
        internal static string Field(int id,Rect r,string text,int max,string empty,string name,bool wrong=false,float size=23)
        {
            var e=Event.current;
            bool writes=GUI.GetNameOfFocusedControl()==name;
            if(Enabled) met.Add((id,r));
            if(writes) typing=name;
            else if(typing==name) typing=null;
            if(e.type==EventType.KeyDown)
            {
                bool leave=e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape or KeyCode.UpArrow or KeyCode.DownArrow
                    or KeyCode.Tab;
                if(writes && leave)
                {
                    GUI.FocusControl(null);
                    GUIUtility.keyboardControl=0;
                    focus=id;
                    keys=true;
                    if(e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape) e.Use();
                }
                else if(!writes && Enabled && Reached(id) && e.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
                {
                    GUI.FocusControl(name);
                    e.Use();
                }
            }
            bool over=Enabled && !keys && r.Contains(Mouse);
            if(e.type==EventType.MouseDown && over) focus=id;
            // A click beside the box ends the typing, whoever took the click.
            if(writes && !over && e.type==EventType.Repaint && Input.GetMouseButtonDown(0)) GUIUtility.keyboardControl=0;
            if(e.type==EventType.Repaint)
            {
                glow[id]=Mathf.MoveTowards(glow[id],writes || over ? 1 : 0,step*7);
                float lit=Ease(glow[id]);
                Round(r,10,new Color(.022f,.05f,.056f,.82f));
                Outline(r,10,wrong ? Fade(Error,.8f) : writes ? Fade(Amber,.85f) : Fade(Pale,.13f+.16f*lit));
                if(string.IsNullOrEmpty(text) && !writes)
                    Write(new Rect(r.x+18,r.y,r.width-30,r.height),empty,Face.Text,size,Fade(Muted,.55f),TextAnchor.MiddleLeft);
                Halo(id,r,10);
            }
            int px=Mathf.RoundToInt(size*Unit);
            if(field==null || fieldSize!=px)
            {
                fieldSize=px;
                field=new GUIStyle {font=fonts[(int)Face.Text],fontSize=px,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,richText=false};
                foreach(var state in new[]{field.normal,field.hover,field.active,field.focused}) state.textColor=Pale;
            }
            // Colours of the caret live in the shared skin of the engine. Borrow them for this one box.
            var skin=GUI.skin.settings;
            Color caret=skin.cursorColor,marked=skin.selectionColor;
            skin.cursorColor=Amber;
            skin.selectionColor=Fade(Amber,.35f);
            GUI.color=new Color(1,1,1,Alpha);
            GUI.enabled=Enabled;
            GUI.SetNextControlName(name);
            string now=GUI.TextField(Px(new Rect(r.x+18,r.y+4,r.width-30,r.height-8)),text,max,field);
            GUI.enabled=true;
            skin.cursorColor=caret;
            skin.selectionColor=marked;
            return now;
        }

        // While somebody types, letters are letters and not commands.
        internal static bool Typing => typing!=null;

        // The same key caps as on the screen of the walk.
        internal static float Cap(float x,float y,string key,float size=19)
        {
            float wide=Mathf.Max(size*1.85f,Wide(key,Face.Strong,size)+size*1.05f),tall=size*1.85f;
            var r=new Rect(x,y-tall*.5f,wide,tall);
            Round(r,8,new Color(.008f,.016f,.018f,.72f));
            Outline(r,8,Fade(Pale,.7f),1.5f);
            Write(r,key,Face.Strong,size,Pale,TextAnchor.MiddleCenter);
            return wide;
        }

        // Which key does what, at the lower edge of a page. Returns where the next one starts.
        internal static float Hint(float x,float y,string key,string what)
        {
            x+=Cap(x,y,key,17)+12;
            float wide=Wide(what,Face.Text,19);
            Write(new Rect(x,y-16,wide+6,32),what,Face.Text,19,Fade(Muted,.9f),TextAnchor.MiddleLeft);
            return x+wide+34;
        }

        internal static void Bar(Rect r,float part,Color c)
        {
            Round(r,r.height*.5f,Fade(Pale,.12f));
            if(part>0) Round(new Rect(r.x,r.y,Mathf.Max(r.height,r.width*Mathf.Clamp01(part)),r.height),r.height*.5f,c);
        }

        // --- lists that are longer than their place ---------------------------------------------

        internal sealed class Reel
        {
            internal float at,to,tall;
            internal Rect view,before;
            internal Vector2 zero;
            internal int first;
        }

        // Returns the top of the content. Everything up to Shut is cut to the view and moves with it.
        internal static float Open(Reel reel,Rect view)
        {
            reel.view=view;
            reel.before=clip;
            reel.zero=origin;
            reel.first=met.Count;
            float most=Mathf.Max(0,reel.tall-view.height);
            var e=Event.current;
            if(e.type==EventType.ScrollWheel && Enabled && view.Contains(Mouse) && most>0)
            {
                reel.to+=e.delta.y*34;
                e.Use();
            }
            reel.to=Mathf.Clamp(reel.to,0,most);
            if(e.type==EventType.Repaint) reel.at=Mathf.Abs(reel.at-reel.to)<.5f ? reel.to : Mathf.Lerp(reel.at,reel.to,1-Mathf.Exp(-18*step));
            var px=Px(view);
            GUI.BeginClip(px);
            origin+=px.position;
            clip=Rect.MinMaxRect(Mathf.Max(clip.xMin,view.xMin),Mathf.Max(clip.yMin,view.yMin),
                Mathf.Min(clip.xMax,view.xMax),Mathf.Min(clip.yMax,view.yMax));
            return view.y-reel.at;
        }

        internal static void Shut(Reel reel,int bar,float tall)
        {
            GUI.EndClip();
            origin=reel.zero;
            clip=reel.before;
            reel.tall=tall;
            var v=reel.view;
            float most=tall-v.height;
            if(most<=0) return;
            if(keys && Event.current.type==EventType.Repaint)
                for(int i=reel.first;i<met.Count;i++)
                {
                    if(met[i].id!=focus) continue;
                    if(met[i].at.yMin<v.yMin+8) reel.to-=v.yMin+8-met[i].at.yMin;
                    else if(met[i].at.yMax>v.yMax-8) reel.to+=met[i].at.yMax-v.yMax+8;
                }
            float part=Mathf.Max(46,v.height*v.height/tall),run=v.height-part;
            var knob=new Rect(v.xMax+10,v.y+run*reel.at/most,6,part);
            var e=Event.current;
            bool over=Enabled && !keys && new Rect(v.xMax+2,v.y,22,v.height).Contains(Mouse);
            if(e.type==EventType.MouseDown && e.button==0 && over) { hot=bar; e.Use(); }
            if(hot==bar)
            {
                reel.to=Mathf.Clamp((Mouse.y-v.y-part*.5f)/run,0,1)*most;
                if(e.type==EventType.MouseUp) { hot=0; e.Use(); }
            }
            Round(new Rect(knob.x+1.5f,v.y,3,v.height),1.5f,Fade(Pale,.07f));
            Round(knob,3,Fade(Pale,over || hot==bar ? .5f : .24f));
        }

        // --- sound ------------------------------------------------------------------------------

        // The lobby and a stopped world have no working campaign sound, so the menus keep a voice of their own.
        internal static AudioSource Voice;

        internal static void Cue(string cue,float volume=.6f)
        {
            if(!Voice || !Voice.isActiveAndEnabled) { CampaignSound.Ui(cue,volume); return; }
            var clip=CampaignKit.Clip(cue);
            if(clip) Voice.PlayOneShot(clip,volume);
        }
    }
}
