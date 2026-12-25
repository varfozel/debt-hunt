using System;
using System.Threading.Tasks;
using UnityEngine;

namespace DebtHunt.World
{
    // The forest behind the lobby and behind the last page. Four sheets of trees, two of fog and a lamp in a window.
    // The sheets are drawn once by a worker thread. After that a frame costs about thirty textured rectangles.
    // In the lobby a picture from the engine takes their place, as soon as there is one.
    internal static partial class CampaignSkin
    {
        internal struct Mood
        {
            internal Color top,low,rise,far,mid,near,mist;
            internal float fog,moon,lamp;
            internal bool eyes,cars,still;
        }

        internal static readonly Mood Night=new()
        {
            top=new(.02f,.045f,.054f),low=new(.12f,.222f,.228f),rise=new(.42f,.62f,.58f,.22f),far=new(.078f,.152f,.158f),
            mid=new(.036f,.077f,.083f),near=new(.012f,.028f,.032f),mist=new(.52f,.7f,.68f),fog=.22f,lamp=1,eyes=true,still=true
        };
        internal static readonly Mood Dawn=new()
        {
            top=new(.07f,.135f,.155f),low=new(.36f,.4f,.36f),rise=new(1,.72f,.42f,.42f),far=new(.17f,.24f,.235f),
            mid=new(.08f,.13f,.13f),near=new(.025f,.045f,.048f),mist=new(.82f,.78f,.66f),fog=.24f
        };
        internal static readonly Mood Moonlight=new()
        {
            top=new(.03f,.066f,.08f),low=new(.17f,.275f,.285f),rise=new(.7f,.86f,.82f,.22f),far=new(.105f,.182f,.19f),
            mid=new(.05f,.095f,.102f),near=new(.014f,.03f,.034f),mist=new(.62f,.78f,.76f),fog=.18f,moon=1,lamp=1
        };
        internal static readonly Mood Road=new()
        {
            top=new(.018f,.034f,.042f),low=new(.12f,.17f,.18f),rise=new(.55f,.6f,.55f,.16f),far=new(.07f,.112f,.12f),
            mid=new(.04f,.068f,.074f),near=new(.012f,.022f,.026f),mist=new(.6f,.68f,.68f),fog=.24f,cars=true
        };
        internal static readonly Mood Cold=new()
        {
            top=new(.028f,.026f,.03f),low=new(.17f,.13f,.125f),rise=new(.8f,.36f,.24f,.16f),far=new(.1f,.084f,.084f),
            mid=new(.054f,.046f,.048f),near=new(.018f,.016f,.018f),mist=new(.6f,.52f,.5f),fog=.2f
        };

        // Trees stand on a strip this wide around the middle of the window, so the picture is the same on every screen.
        const float Strip=2600;
        static Task<Stencil[]> drawing;
        static readonly Texture2D[] sheets=new Texture2D[5];
        static Texture2D fog,ramp,side,rim,grain;
        static float seen;
        static bool lost;

        internal static void Prepare()
        {
            if(!things) pictures??=Task.Run(Pictures);
            if(sheets[4] || drawing!=null) return;
            drawing=Task.Run(()=>new[]{Far(),Middle(),Close(),Cabin(false),Cabin(true)});
        }

        static bool Drawn()
        {
            if(sheets[4]) return true;
            Prepare();
            if(!drawing.IsCompleted) return false;
            if(drawing.IsFaulted)
            {
                if(!lost) Debug.LogException(drawing.Exception);
                lost=true;
                return false;
            }
            for(int i=0;i<sheets.Length;i++) sheets[i]=Bake(drawing.Result[i],false,true);
            drawing=null;
            seen=0;
            return true;
        }

        // --- the sheets -------------------------------------------------------------------------

        static float Pick(System.Random rng,float a,float b) => a+(float)rng.NextDouble()*(b-a);

        static void Ground(Stencil s,float foot,float swing,int seed)
        {
            for(int x=0;x<s.w;x++)
            {
                float top=foot-swing*(Noise(x*6f/s.w,.5f,seed)-.5f)-swing*.16f*(Noise(x*60f/s.w,.5f,seed+1)-.5f);
                for(int y=Mathf.Max(0,(int)top);y<s.h;y++) s.a[y*s.w+x]=Mathf.Max(s.a[y*s.w+x],Mathf.Clamp01(y+1-top));
            }
        }

        // A spruce from afar is a stack of ragged skirts.
        static void Spruce(Stencil s,float x,float foot,float tall,float wide,System.Random rng)
        {
            int tiers=Mathf.Clamp((int)(tall/Pick(rng,8,13)),5,24),seed=rng.Next();
            for(int y=(int)(foot-tall);y<=foot;y++)
            {
                float t=Mathf.Clamp01((y-foot+tall)/tall),q=Mathf.Pow(t,.86f)*tiers;
                int k=(int)q;
                float half=t>.95f ? wide*.06f : wide*(.03f+.97f*Mathf.Pow(t,.92f))*(.4f+.6f*(q-k));
                s.Span(y,x-half*(.66f+.5f*Hash(k,1,seed))*(.86f+.28f*Hash(y,2,seed)),x+half*(.66f+.5f*Hash(k,3,seed))*(.86f+.28f*Hash(y,4,seed)));
            }
        }

        // Close to the eye one sees the boughs and what hangs from them.
        static void Fir(Stencil s,float x,float foot,float tall,float wide,System.Random rng)
        {
            float k=s.w/Strip,lean=Pick(rng,-.02f,.02f)*tall;
            s.Stroke(x,foot,x+lean,foot-tall,wide*.055f+3*k,k,1);
            for(float t=.035f;t<.97f;t+=Pick(rng,.013f,.024f))
                for(int side=-1;side<=1;side+=2)
                {
                    float y=foot-tall*(1-t)+Pick(rng,-9,9)*k,from=x+lean*(1-t);
                    float len=wide*Mathf.Pow(t,.78f)*Pick(rng,.6f,1.12f),drop=len*Pick(rng,.2f,.44f);
                    var a=new Vector2(from,y);
                    for(int i=1;i<=9;i++)
                    {
                        float u=i/9f;
                        var b=new Vector2(from+side*len*u,y+drop*(u*1.5f-.62f*u*u*u));
                        s.Stroke(a.x,a.y,b.x,b.y,(2.6f*(1-u)+.9f)*k,(2.6f*(1-u)+.8f)*k);
                        for(int n=0;n<4;n++)
                        {
                            var p=Vector2.Lerp(a,b,(n+.5f)/4);
                            s.Stroke(p.x,p.y,p.x+side*Pick(rng,-3,9)*k,p.y+Pick(rng,9,30)*(1.15f-.6f*u)*k,1.5f*k,.45f*k);
                        }
                        a=b;
                    }
                }
        }

        static Stencil Far()
        {
            var s=new Stencil(1560,264);
            var rng=new System.Random(5);
            Ground(s,222,26,11);
            // Every tree stands deeper than the ground, or the sky shines through under its lowest boughs.
            for(float x=-10;x<s.w+10;x+=Pick(rng,5,15))
                Spruce(s,x,244,Pick(rng,40,104)*(.72f+.6f*Noise(x*.012f,3,21)),Pick(rng,10,19),rng);
            return s;
        }

        // The clearing with the cabin lies a little to the right of the middle, between the words and the receipt of the last page.
        const float Hut=130;
        static Stencil Middle()
        {
            var s=new Stencil(2080,520);
            float k=s.w/Strip,hut=(Strip*.5f+Hut)*k;
            var rng=new System.Random(8);
            Ground(s,424,20,31);
            for(float x=-20;x<s.w+20;x+=Pick(rng,13,40))
            {
                float clear=Mathf.Clamp01((Mathf.Abs(x-hut)-118*k)/(130*k));
                if(clear<=0) continue;
                Spruce(s,x,448,Pick(rng,130,300)*(.35f+.65f*clear)*(.75f+.5f*Noise(x*.006f,7,22)),Pick(rng,30,58)*(.55f+.45f*clear),rng);
            }
            return s;
        }

        // The cabin of the game as one sees it from the gate: gable, porch, the roof over the workbench, the fence that keeps
        // him out. The second sheet holds everything that shines when somebody is at home.
        const float Yard=680,Rise=200;
        static Stencil Cabin(bool lamps)
        {
            const float k=2;
            var s=new Stencil((int)(Yard*k),(int)(Rise*k));
            Vector2 P(float x,float y) => new((Yard*.5f+x)*k,(Rise-24+y)*k);
            void Box(float x0,float y0,float x1,float y1,float ink=1) => s.Shape(new[]{P(x0,y0),P(x1,y0),P(x1,y1),P(x0,y1)},ink);
            void Beam(float x0,float y0,float x1,float y1,float r)
            {
                Vector2 a=P(x0,y0),b=P(x1,y1);
                s.Stroke(a.x,a.y,b.x,b.y,r*k,r*k);
            }
            if(lamps)
            {
                foreach(float x in new[]{-68f,-51.5f}) { Box(x,-45,x+15,-33.5f); Box(x,-31.5f,x+15,-20); }
                Box(9,-46,15.5f,-34); Box(17,-46,23.5f,-34);
                Box(-6,-88,-.8f,-77,.62f); Box(.8f,-88,6,-77,.62f);
                Beam(-22,-39,-22,-36,2.4f);
                // What the light touches on its way out.
                Box(-80,-6,36,-4.6f,.5f); Box(-41,-44,-39.8f,-7,.45f); Box(36.4f,-44,37.6f,-7,.3f); Box(-2,2.4f,34,3.6f,.34f);
                return s;
            }
            Box(-82,-60,80,6);
            s.Shape(new[]{P(-118,-50),P(0,-120),P(118,-50),P(118,-43),P(-118,-43)});
            Box(44,-148,60,-80); Box(41,-152,63,-146);
            foreach(float x in new[]{-106f,-44,40,106}) Box(x-3,-46,x+3,4);
            Box(-114,-4,114,8); Box(-4,2,36,16);
            foreach(var (from,to) in new[]{(-106f,-44f),(40f,106f)})
            {
                Beam(from,-24,to,-24,1.3f);
                for(float x=from+9;x<to;x+=9) Beam(x,-24,x,-4,.75f);
            }
            s.Shape(new[]{P(112,-44),P(186,-36),P(186,-31),P(112,-38)});
            Box(178,-34,182,6); Box(138,-15,176,-11); Box(142,-12,145,6); Box(168,-12,171,6);
            var rng=new System.Random(44);
            foreach(var (from,to) in new[]{(-338f,-126f),(196f,338f)})
                for(float x=from;x<to;x+=31)
                {
                    float high=Pick(rng,24,28),next=Mathf.Min(x+31,to);
                    Beam(x,-high,x+Pick(rng,-1.5f,1.5f),8,1.7f);
                    Beam(x,-20+Pick(rng,-1,1),next,-20+Pick(rng,-1,1),1);
                    Beam(x,-9+Pick(rng,-1,1),next,-9+Pick(rng,-1,1),1);
                }
            return s;
        }

        static Stencil Close()
        {
            var s=new Stencil(1950,900);
            float k=s.w/Strip,mid=s.w*.5f;
            var rng=new System.Random(17);
            // Tall ones frame the window on both sides and leave the middle open.
            float[] at={-1240,-1120,-1010,-905,-800,1010,1130,1250},tall={1000,1130,900,1160,700,760,1100,960};
            for(int i=0;i<at.Length;i++) Fir(s,mid+at[i]*k,s.h+30*k,tall[i]*k,Pick(rng,150,205)*k,rng);
            for(int x=0;x<s.w;x++)
            {
                float off=Mathf.Abs(x-mid)/mid,top=s.h-(26+34*off*off+30*Noise(x*.012f,2,40)+10*Noise(x*.07f,5,41))*k;
                for(int y=Mathf.Max(0,(int)top);y<s.h;y++) s.a[y*s.w+x]=Mathf.Max(s.a[y*s.w+x],Mathf.Clamp01(y+1-top));
            }
            for(int i=0;i<1500;i++)
            {
                float x=Pick(rng,0,s.w),off=Mathf.Abs(x-mid)/mid,high=Pick(rng,24,74)*(.7f+.8f*off)*(.6f+.8f*Noise(x*.02f,9,42))*k;
                float foot=s.h-(20+30*off*off)*k,bend=Pick(rng,-.5f,.5f)*high;
                s.Stroke(x,foot,x+bend*.35f,foot-high*.6f,1.7f*k,1.2f*k);
                s.Stroke(x+bend*.35f,foot-high*.6f,x+bend,foot-high,1.2f*k,.4f*k);
            }
            return s;
        }

        static void Air()
        {
            var s=new Stencil(512,128);
            for(int y=0;y<s.h;y++)
                for(int x=0;x<s.w;x++)
                {
                    float n=.5f*Noise(x*4f/s.w,y*2f/s.h,51,4)+.28f*Noise(x*9f/s.w,y*5f/s.h,52,9)+.22f*Noise(x*20f/s.w,y*11f/s.h,53,20);
                    float edge=Mathf.Sin(Mathf.PI*(y+.5f)/s.h);
                    s.a[y*s.w+x]=Ease((n-.24f)*1.8f)*Mathf.Pow(edge,1.4f);
                }
            fog=Bake(s,true);
            s=new Stencil(2,128);
            for(int i=0;i<256;i++) s.a[i]=Ease(1-(i/2)/127f);
            ramp=Bake(s);
            s=new Stencil(128,2);
            for(int i=0;i<256;i++) s.a[i]=Ease(1-i%128/127f);
            side=Bake(s);
            s=new Stencil(192,108);
            for(int y=0;y<s.h;y++)
                for(int x=0;x<s.w;x++)
                    s.a[y*s.w+x]=Ease((new Vector2((x+.5f)/s.w*2-1,(y+.5f)/s.h*2-1).magnitude-.52f)*1.12f);
            rim=Bake(s);
            s=new Stencil(256,256);
            for(int i=0;i<s.a.Length;i++) s.a[i]=Hash(i%s.w,i/s.w,61);
            grain=Bake(s,true);
        }

        // --- the picture ------------------------------------------------------------------------

        static float lookX,lookY,nextEyes=11,eyesAt=-99;
        static int eyesWhere;
        static readonly Vector2[] hides={new(-250,-44),new(-420,-40),new(480,-42),new(660,-47),new(820,-40)};

        static float Clock => Time.realtimeSinceStartup;
        // Time for everything that drifts. It stands still for a person who has switched the sway of the camera off.
        static float flow;

        static void Trees(int i,float foot,float tall,float depth,Color c)
        {
            // Beyond the strip the last tree of a sheet simply goes on. Only very wide windows ever see it.
            float wide=Mathf.Max(Strip,W+90);
            Image(new Rect(W*.5f-wide*.5f+lookX*depth,foot-tall+lookY*depth*.3f,wide,tall),sheets[i],c);
        }

        static void Mist(float y,float tall,float stretch,float speed,Color c)
        {
            float at=Mathf.Repeat(flow*speed,1);
            Image(new Rect(0,y,W,tall),fog,new Rect(at,0,W/(1920*stretch),1),c);
        }

        internal static void Forest(in Mood m,float dim=0)
        {
            if(Event.current.type!=EventType.Repaint) return;
            if(!fog) Air();
            bool sway=CampaignProfile.HeadBob;
            if(sway) flow+=step;
            float x=sway ? (Mouse.x/W-.5f)*-2 : 0,y=sway ? (Mouse.y/H-.5f)*-2 : 0,ease=1-Mathf.Exp(-2.4f*step);
            lookX=Mathf.Lerp(lookX,Mathf.Clamp(x,-1,1),ease);
            lookY=Mathf.Lerp(lookY,Mathf.Clamp(y,-1,1),ease);
            var all=new Rect(0,0,W,H);
            Fill(all,m.low);
            Image(new Rect(0,0,W,H*.92f),ramp,m.top);
            float quiet=Mathf.Clamp01(1-dim*.6f);
            // While the picture is being read only the sky is there, otherwise the drawn forest would flash up before it.
            if(!m.still || !Photo()) Drawing(m,quiet);
            else if(photo) Still(m,quiet);
            if(dim>0) Fill(all,Fade(Ink,dim));
            // A picture from the engine is dark at its edges by itself.
            Image(all,rim,new Color(0,0,0,m.still && photo ? .34f : .54f));
            Image(all,grain,new Rect(0,0,W*Unit/256,H*Unit/256),new Color(1,1,1,.022f));
        }

        static void Drawing(in Mood m,float quiet)
        {
            float ground=H-250;
            Glow(W*.5f+Hut+40,ground-40,W*.62f,330,m.rise);
            if(m.moon>0)
            {
                // Beside the title of the ending in a wide window, above it in a narrow one.
                float right=Mathf.Max(W*.5f+130,1090),high=W<1900 ? 130 : 240;
                Glow(right,high,330,330,new Color(.8f,.93f,.9f,.24f));
                Round(new Rect(right-46,high-46,92,92),46,new Color(.86f,.92f,.87f,.92f));
            }
            Mist(40,H*.5f,1.7f,.0021f,Fade(m.mist,m.fog*.42f));
            if(!Drawn()) return;
            float whole=Alpha;
            Alpha*=Ease(seen=Mathf.MoveTowards(seen,1,step*1.4f));
            Trees(0,H-150,440,5,m.far);
            Fill(new Rect(0,H-152+lookY*1.5f,W,90),m.far);
            Mist(ground-150,250,1.25f,.0042f,Fade(m.mist,m.fog*.75f));
            Trees(1,H,650,12,m.mid);
            Lamp(m,ground);
            if(m.eyes && Watched(out float age)) Eyes(W*.5f+hides[eyesWhere].x+lookX*12,ground+130+hides[eyesWhere].y,age);
            Mist(ground-60,300,.95f,.0066f,Fade(m.mist,m.fog*.6f*quiet));
            Trees(2,H+24,1200,30,m.near);
            Mist(H-230,270,.8f,.0092f,Fade(m.mist,m.fog*.24f*quiet));
            Alpha=whole;
        }

        // --- the picture from the engine ----------------------------------------------------------

        // Assets/Campaign/Resources/Menu/Forest.png: night, 16:9, nobody in it. The lit window of the cabin stands at Home,
        // measured from the left and from the top. The left third is dark, there stands the menu.
        const string Picture="Menu/Forest";
        const float Aspect=16f/9; // Not taken from the texture: an import with the usual settings squeezes it to powers of two.
        static readonly Vector2 Home=new(.57f,.8f);
        static ResourceRequest asked;
        static Texture2D photo;
        static bool none;

        // Also true while nobody knows yet. The answer is kept, because the request looks the file up again each time it is asked.
        static bool Photo()
        {
            if(photo) return true;
            if(none) return false;
            asked??=Resources.LoadAsync<Texture2D>(Picture);
            if(asked.isDone) none=!(photo=asked.asset as Texture2D);
            return !none;
        }

        // It comes closer by two percent in a minute and goes back in the next. Around it moves what a picture can't have:
        // fog, the light of the lamp, and now and then somebody between the trees.
        static void Still(in Mood m,float quiet)
        {
            // The window keeps the cabin at its place in every shape and at every step. The part of the picture changes and not
            // the rectangle, because a rectangle could only go in whole pixels.
            float look=W/H,near=1.012f+.01f*(1-Mathf.Cos(flow*Mathf.PI/60));
            float w=Mathf.Min(1,look/Aspect)/near,h=Mathf.Min(1,Aspect/look)/near;
            var part=new Rect(Home.x*(1-w)-lookX*5/W*w,(1-Home.y)*(1-h)+lookY*1.5f/H*h,w,h);
            float whole=Alpha;
            Alpha*=Ease(seen=Mathf.MoveTowards(seen,1,step*1.4f));
            Image(new Rect(0,0,W,H),photo,part,Color.white);
            float wick=.6f*Noise(flow*2.3f,.5f,71)+.4f*Noise(flow*9,.5f,72);
            Glow(W*Home.x+lookX*5,H*Home.y+lookY*1.5f,300,190,Fade(Amber,.04f+.06f*wick));
            if(m.eyes && Watched(out float age))
            {
                // The same hides as in the drawn forest, which is 1920 wide and 1080 high in this shape.
                float u=.5f+hides[eyesWhere].x/1920,v=(120-hides[eyesWhere].y)/1080;
                Eyes((u-part.x)/w*W,(1-(v-part.y)/h)*H,age);
            }
            Mist(H-480,300,1.25f,.0042f,Fade(m.mist,m.fog*.36f));
            Mist(H-330,310,.95f,.0066f,Fade(m.mist,m.fog*.44f*quiet));
            Mist(H-230,270,.8f,.0092f,Fade(m.mist,m.fog*.32f*quiet));
            // Dark behind the words, whatever the picture does there.
            var dark=new Color(.008f,.02f,.024f);
            Image(new Rect(0,0,W*.6f,H),side,Fade(dark,.55f));
            Image(new Rect(0,0,W,H*.36f),ramp,Fade(dark,.3f));
            Image(new Rect(0,H*.74f,W,H*.26f),ramp,new Rect(0,1,1,-1),Fade(dark,.3f));
            Alpha=whole;
        }

        // --- what lives in both ---------------------------------------------------------------------

        // Somebody is at home. The light breathes like a wick, never enough to notice why.
        static void Lamp(in Mood m,float ground)
        {
            float x=W*.5f+Hut+lookX*12,foot=ground+134+lookY*3.6f,t=Clock;
            var yard=new Rect(x-Yard*.5f,foot-Rise+24,Yard,Rise);
            // Mist behind the roof parts it from the trees.
            Glow(x+10,foot-76,250,120,Fade(m.mist,.1f));
            float wick=m.lamp*(.9f+.1f*Noise(flow*2.3f,.5f,71)+.05f*Noise(flow*9,.5f,72));
            if(wick>0) Glow(x-24,foot-44,330,210,Fade(Amber,.13f*wick));
            Image(yard,sheets[3],Color.Lerp(m.mid,m.near,.5f));
            if(wick>0)
            {
                Glow(x-46,foot-30,104,66,Fade(Amber,.3f*wick));
                Glow(x-18,foot+12,150,22,Fade(Amber,.24f*wick));
                Image(yard,sheets[4],Fade(Color.Lerp(Amber,Pale,.16f),.96f*wick));
                Glow(x-51,foot-33,52,42,Fade(Amber,.34f*wick));
                Glow(x-22,foot-37,24,24,Fade(Amber,.5f*wick));
                for(int i=0;i<5;i++)
                {
                    float up=Mathf.Repeat(flow*.055f+i*.2f,1),puff=9+56*up;
                    Glow(x+52+34*up*up+9*Mathf.Sin(up*5+i),foot-154-200*up,puff,puff,Fade(m.mist,.15f*Mathf.Sin(Mathf.PI*Mathf.Sqrt(up))));
                }
            }
            // Two red lights that get smaller: nobody comes back for the money.
            if(!m.cars) return;
            float gone=Mathf.Clamp01((t-Opened)/26),near=Mathf.Lerp(1,.34f,gone),cx=W*.5f-250+lookX*12+110*gone,cy=foot-44-34*gone;
            // What the headlights leave of the forest, and before it the back of the truck.
            Glow(cx,cy-34*near,330*near,170*near,new Color(1,.86f,.62f,.17f));
            Round(new Rect(cx-46*near,cy-74*near,92*near,92*near),7*near,m.near);
            Fill(new Rect(cx-38*near,cy+10*near,76*near,18*near),m.near);
            for(int side=-1;side<=1;side+=2)
            {
                Glow(cx+side*35*near,cy,34*near,28*near,new Color(1,.25f,.16f,.6f));
                Round(new Rect(cx+side*35*near-6*near,cy-4*near,12*near,8*near),3*near,new Color(1,.42f,.3f,.95f));
            }
        }
        // When the picture came up. A page that wants a story to begin with it sets this.
        internal static float Opened;

        static bool Watched(out float age)
        {
            float t=Clock;
            if(t>nextEyes)
            {
                eyesAt=t;
                eyesWhere=UnityEngine.Random.Range(0,hides.Length);
                nextEyes=t+UnityEngine.Random.Range(26f,58f);
            }
            return (age=t-eyesAt)<=5.2f;
        }

        static void Eyes(float x,float y,float age)
        {
            float a=Ease(age/.9f)*Ease((5.2f-age)/.7f);
            // One blink, and at the end he looks away.
            float lid=Mathf.Clamp01(Mathf.Abs(age-2.6f)/.12f);
            x+=Mathf.Sin(flow*.7f)*3;
            for(int side=-1;side<=1;side+=2)
            {
                Glow(x+side*8,y,24,16,Fade(Amber,.32f*a*lid));
                Round(new Rect(x+side*8-3.5f,y-2.3f*lid,7,Mathf.Max(1.4f,4.6f*lid)),3,Fade(Amber,.9f*a));
            }
        }

        internal static void Vignette(float strength)
        {
            if(!rim) Air();
            Image(new Rect(0,0,W,H),rim,new Color(0,0,0,strength));
        }

        // --- paper ------------------------------------------------------------------------------

        static Texture2D fibre,tornWide,tornTall;

        static void Pulp()
        {
            var s=new Stencil(512,512);
            var rng=new System.Random(29);
            for(int y=0;y<s.h;y++)
                for(int x=0;x<s.w;x++)
                    s.a[y*s.w+x]=.62f*Ease(Noise(x*5f/s.w,y*5f/s.h,91,5,5)*1.7f-.6f)+.2f*Noise(x*40f/s.w,y*40f/s.h,92,40,40)+.1f*Hash(x,y,93);
            for(int i=0;i<520;i++)
            {
                float x=Pick(rng,0,s.w),y=Pick(rng,0,s.h),turn=Pick(rng,0,6.3f),len=Pick(rng,4,17);
                s.Stroke(x,y,x+Mathf.Cos(turn)*len,y+Mathf.Sin(turn)*len,.35f,.2f,Pick(rng,.3f,.75f));
            }
            fibre=Bake(s,true);
            Stencil wide=new(1024,16),tall=new(16,1024);
            for(int i=0;i<1024;i++)
            {
                float deep=3+7*Noise(i*.021f,1,94)+4*Noise(i*.13f,2,95)+1.6f*Hash(i,3,96);
                for(int k=0;k<16;k++)
                {
                    float c=Mathf.Clamp01(deep-k);
                    wide.a[k*1024+i]=c;
                    tall.a[i*16+k]=c;
                }
            }
            tornWide=Bake(wide);
            tornTall=Bake(tall);
        }

        // A sheet that lies on the screen. Light is the lamp above it: a chosen slip gets more of it than its neighbours.
        internal static void Sheet(Rect r,int seed,float light=1,float torn=6,float shade=1)
        {
            if(Event.current.type!=EventType.Repaint) return;
            if(!fibre) Pulp();
            Shadow(new Rect(r.x+2,r.y+9,r.width-4,r.height-4),5,24*shade+6,new Color(0,0,0,.5f));
            var c=new Color(Paper.r*light,Paper.g*light,Paper.b*light,1);
            // The ragged rim lies under the sheet and has the tone in which the sheet ends, otherwise it would look like a frame.
            var worn=new Color(c.r*.74f,c.g*.71f,c.b*.69f,1);
            if(torn>0)
            {
                float d=torn*.55f;
                for(int i=0;i<4;i++) Round(new Rect((i&1)==0 ? r.x-d : r.xMax-d,i<2 ? r.y-d : r.yMax-d,2*d,2*d),d,worn);
                float from=Hash(seed,1,5),part=Mathf.Min(1,r.width/1400),down=Mathf.Min(1,r.height/1400);
                Image(new Rect(r.x,r.yMax-1,r.width,torn),tornWide,new Rect(from,0,part,1),worn);
                Image(new Rect(r.x,r.y+1-torn,r.width,torn),tornWide,new Rect(from*.5f,1,part,-1),worn);
                Image(new Rect(r.xMax-1,r.y,torn,r.height),tornTall,new Rect(0,from,1,down),worn);
                Image(new Rect(r.x+1-torn,r.y,torn,r.height),tornTall,new Rect(1,from*.7f,-1,down),worn);
            }
            Fill(r,c);
            Image(r,fibre,new Rect(Hash(seed,2,5),Hash(seed,3,5),r.width/560,r.height/560),new Color(.24f,.17f,.1f,.24f));
            Slice(Kind.Rim,Px(r),1,Mathf.Max(2,Mathf.RoundToInt(Mathf.Min(46,r.height*.4f)*Unit)),new Color(.2f,.13f,.06f,.3f));
        }

        // A rubber stamp, a little crooked. Its right end has a place, the word decides how long it gets.
        internal static void Stamped(float right,float y,string text,float turn,float size,Color c)
        {
            if(Event.current.type!=EventType.Repaint) return;
            float wide=Wide(text,Face.Title,size)+size*1.5f;
            var r=new Rect(right-wide,y,wide,size*1.95f);
            var before=GUI.matrix;
            GUIUtility.RotateAroundPivot(turn,Px(new Rect(r.center.x,r.center.y,0,0)).position);
            Outline(r,6,Fade(c,.82f),2.6f);
            Outline(new Rect(r.x+5,r.y+5,r.width-10,r.height-10),3,Fade(c,.5f),1);
            Write(r,text,Face.Title,size,Fade(c,.9f),TextAnchor.MiddleCenter);
            GUI.matrix=before;
        }
    }
}
