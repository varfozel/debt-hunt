using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    // Order of the cells in the icon sheet.
    internal enum HudIcon
    {
        Heart, HeartLost, Sun, Moon, Coin, Can, LampOn, LampOff, Bite, Mouse,
        MouseLeft, Mark, Arrow, Pack, Mic, NoiseSource, Noise1, Noise2, Noise3, Noise4,
        Medkit, Flare, Spear, Defibrillator, Axe, Scrap, Tools, Coil, Artifact, Case,
        Gold, Mushroom, Trap, Check, Wolf, Crate, Crow, House, Search, Spade,
        Hammer, Question, Boots, Kettle, Brandy, Lamp, Antlers, Radio, Coins, Binoculars,
        Watch, Camera, Candlestick, Samovar, Violin, Cart, Dot
    }

    // The pictures of the HUD, painted from distances to simple shapes: smooth edges, nothing to import.
    // No engine types: a console check paints the same pixels.
    internal static class HudShapes
    {
        internal const int Cell=100,Columns=10,Rows=6,SheetWidth=Cell*Columns,SheetHeight=Cell*Rows;
        internal const int RingSize=160,CapSize=48,CapBorder=16,SoftSize=96,SoftBorder=40,EdgeWidth=384,EdgeHeight=216,SlashSize=256;
        const float Unit=45; // pixels from the middle of a cell to the edge of its picture

        // --- distances ------------------------------------------------------------------

        static float Length(float x,float y) => MathF.Sqrt(x*x+y*y);
        static float Disc(float x,float y,float r) => Length(x,y)-r;
        static float Line(float d,float half) => MathF.Abs(d)-half;
        static float Both(float a,float b) => MathF.Min(a,b);
        static float Cut(float a,float b) => MathF.Max(a,-b);

        static float Slab(float x,float y,float halfX,float halfY,float round)
        {
            float dx=MathF.Abs(x)-halfX+round,dy=MathF.Abs(y)-halfY+round;
            return MathF.Min(MathF.Max(dx,dy),0)+Length(MathF.Max(dx,0),MathF.Max(dy,0))-round;
        }

        static float Stick(float x,float y,float ax,float ay,float bx,float by,float half)
        {
            float px=x-ax,py=y-ay,dx=bx-ax,dy=by-ay;
            float t=Math.Clamp((px*dx+py*dy)/(dx*dx+dy*dy),0,1);
            return Length(px-dx*t,py-dy*t)-half;
        }

        // Part of a circle with round ends, degrees counter-clockwise from the right.
        static float Bow(float x,float y,float r,float from,float to,float half)
        {
            float middle=(from+to)*.5f*MathF.PI/180,open=(to-from)*.5f*MathF.PI/180;
            float c=MathF.Cos(middle),s=MathF.Sin(middle);
            float u=x*c+y*s,v=MathF.Abs(y*c-x*s);
            float ex=MathF.Cos(open),ey=MathF.Sin(open);
            return (u*ey<v*ex ? Length(u-ex*r,v-ey*r) : MathF.Abs(Length(u,v)-r))-half;
        }

        static float Polygon(float x,float y,float[] p)
        {
            int n=p.Length/2;
            float best=float.MaxValue,sign=1;
            for(int i=0,j=n-1;i<n;j=i++)
            {
                float ix=p[i*2],iy=p[i*2+1],jx=p[j*2],jy=p[j*2+1];
                float ex=jx-ix,ey=jy-iy,wx=x-ix,wy=y-iy;
                float t=Math.Clamp((wx*ex+wy*ey)/(ex*ex+ey*ey),0,1);
                float bx=wx-ex*t,by=wy-ey*t;
                best=MathF.Min(best,bx*bx+by*by);
                bool a=y>=iy,b=y<jy,c=ex*wy>ey*wx;
                if((a && b && c) || (!a && !b && !c)) sign=-sign;
            }
            return sign*MathF.Sqrt(best);
        }

        static float HeartShape(float x,float y)
        {
            x=MathF.Abs(x)*.6f;
            y=y*.6f+.56f;
            if(y+x>1) return (Length(x-.25f,y-.75f)-.35355f)/.6f;
            float m=MathF.Max(x+y,0)*.5f;
            float a=x*x+(y-1)*(y-1),b=(x-m)*(x-m)+(y-m)*(y-m);
            return MathF.Sqrt(MathF.Min(a,b))*(x>y ? 1 : -1)/.6f;
        }

        static float Rays(float x,float y,int count,float turn,float from,float to,float half)
        {
            float step=2*MathF.PI/count,a=MathF.Atan2(y,x)-turn,r=Length(x,y);
            a-=MathF.Round(a/step)*step;
            return Stick(r*MathF.Cos(a),r*MathF.Sin(a),from,0,to,0,half);
        }

        static readonly float[] bolt={.10f,.62f,-.36f,-.08f,-.04f,-.08f,-.12f,-.62f,.36f,.12f,.04f,.12f};
        static readonly float[] torch={-.12f,.17f,.20f,.40f,.20f,-.40f,-.12f,-.17f};
        static readonly float[] fang={.18f,.60f,.80f,.60f,.70f,.02f,.50f,-.84f,.30f,.02f};
        static readonly float[] tooth={-.11f,.60f,.11f,.60f,0,.16f};
        static readonly float[] spearHead={.94f,.94f,.74f,.34f,.46f,.46f,.34f,.74f};
        static readonly float[] axeHead={-.20f,.44f,-.20f,.78f,.14f,.78f,.54f,.98f,.68f,.60f,.54f,.20f,.14f,.44f};
        static readonly float[] ingotFront={-.92f,-.52f,.44f,-.52f,.28f,.06f,-.72f,.06f};
        static readonly float[] ingotTop={-.66f,.18f,.26f,.18f,.60f,.50f,-.26f,.50f};
        static readonly float[] ingotSide={.56f,-.50f,.92f,-.16f,.72f,.42f,.40f,.10f};
        static readonly float[] wolfHead={-.10f,-.94f,.13f,-.94f,.27f,-.58f,.42f,-.36f,.86f,-.20f,.67f,.12f,.80f,.96f,.31f,.54f,-.10f,.46f};
        static readonly float[] beak={.58f,.66f,1.04f,.40f,.58f,.30f};
        static readonly float[] tail={-.16f,.08f,-1.0f,-.46f,-.84f,-.70f,-.04f,-.36f};
        static readonly float[] hexagon={.5f,0,.25f,.433f,-.25f,.433f,-.5f,0,-.25f,-.433f,.25f,-.433f};
        static readonly float[] walls={-.60f,-.84f,.60f,-.84f,.60f,.30f,0,.80f,-.60f,.30f};
        static readonly float[] spadeBlade={-.32f,-.10f,.32f,-.10f,.31f,-.62f,.17f,-.88f,0,-1.00f,-.17f,-.88f,-.31f,-.62f};
        static readonly float[] hammerHead={-.60f,.44f,.20f,.44f,.44f,.50f,.74f,.64f,.44f,.80f,.20f,.86f,-.60f,.86f};

        static readonly float[] boot={-.50f,.86f,.12f,.86f,.10f,.14f,.32f,-.04f,.74f,-.18f,.90f,-.44f,-.50f,-.44f};
        static readonly float[] shoulders={-.36f,.16f,.36f,.16f,.13f,.48f,-.13f,.48f};
        static readonly float[] skull={-.24f,-.46f,.24f,-.46f,.17f,-.94f,-.17f,-.94f};

        static readonly float[] cartBox={-.42f,.20f,.92f,.20f,.80f,-.26f,-.34f,-.26f};

        // Stands on a line and points up.
        static float Spike(float x,float y,float half,float tall) =>
            MathF.Max((MathF.Abs(x)*tall-half*(tall-y))/Length(tall,half),-y);

        static float Handle(float x,float y,float half,float foot) =>
            MathF.Max(Line(Slab(x,y-foot,half,.22f,.12f),.065f),foot-y);

        static float Distance(HudIcon icon,float x,float y)
        {
            switch(icon)
            {
                case HudIcon.Heart: return HeartShape(x,y)-.03f;
                case HudIcon.HeartLost: return Line(HeartShape(x,y)+.06f,.065f);
                case HudIcon.Sun: return Both(Disc(x,y,.42f),Rays(x,y,8,0,.68f,.90f,.075f));
                case HudIcon.Moon: return Cut(Disc(x+.06f,y,.82f),Disc(x-.36f,y-.24f,.68f));
                case HudIcon.Coin:
                {
                    float s=Both(Bow(x,y-.215f,.215f,28,270,.082f),Bow(x,y+.215f,.215f,-152,90,.082f));
                    s=Both(s,Both(Stick(x,y,0,.44f,0,.58f,.07f),Stick(x,y,0,-.44f,0,-.58f,.07f)));
                    return Cut(Disc(x,y,.90f),s);
                }
                case HudIcon.Can:
                {
                    float body=Slab(x,y+.16f,.64f,.74f,.16f);
                    float cross=Both(Stick(x,y,-.34f,-.60f,.34f,.26f,.05f),Stick(x,y,-.34f,.26f,.34f,-.60f,.05f));
                    return Both(Cut(body,cross),Both(Handle(x+.16f,y,.32f,.62f),Stick(x,y,.38f,.56f,.60f,.86f,.10f)));
                }
                case HudIcon.LampOn:
                    return Both(Distance(HudIcon.LampOff,x,y),Both(Stick(x,y,.50f,0,.90f,0,.065f),
                        Stick(x,MathF.Abs(y),.46f,.32f,.80f,.56f,.065f)));
                case HudIcon.LampOff:
                    return Cut(Both(Slab(x+.50f,y,.42f,.19f,.07f),Polygon(x,y,torch)-.03f),Slab(x+.50f,y,.13f,.05f,.05f));
                case HudIcon.Bite: return Both(Polygon(MathF.Abs(x),y,fang),Polygon(x,y,tooth))-.045f;
                case HudIcon.Mouse:
                {
                    float shell=Slab(x,y,.56f,.86f,.56f);
                    float seams=Both(Slab(x,y-.50f,.045f,.36f,0),Slab(x,y-.14f,.56f,.045f,0));
                    return Both(Line(shell,.065f),MathF.Max(seams,shell));
                }
                case HudIcon.MouseLeft: return MathF.Max(Slab(x,y,.56f,.86f,.56f)+.13f,MathF.Max(x+.10f,.24f-y));
                case HudIcon.Mark:
                {
                    float d=Slab((x+y)*.70711f,(x-y)*.70711f,.58f,.58f,.12f);
                    return Both(Line(d,.075f),Disc(x,y,.17f));
                }
                case HudIcon.Arrow: return Stick(x,MathF.Abs(y),-.30f,.62f,.34f,0,.13f);
                case HudIcon.Pack:
                {
                    float body=Slab(x,y+.16f,.62f,.72f,.34f);
                    return Both(Cut(body,Line(Slab(x,y+.46f,.36f,.22f,.10f),.05f)),Handle(x,y,.24f,.52f));
                }
                case HudIcon.Mic:
                    return Both(Both(Slab(x,y-.36f,.27f,.52f,.27f),Bow(x,y-.20f,.52f,-180,0,.075f)),
                        Both(Stick(x,y,0,-.34f,0,-.80f,.075f),Stick(x,y,-.26f,-.84f,.26f,-.84f,.075f)));
                case HudIcon.NoiseSource: return Disc(x+.82f,y,.15f);
                case HudIcon.Noise1: return Bow(x+.82f,y,.46f,-36,36,.075f);
                case HudIcon.Noise2: return Bow(x+.82f,y,.82f,-36,36,.075f);
                case HudIcon.Noise3: return Bow(x+.82f,y,1.18f,-36,36,.075f);
                case HudIcon.Noise4: return Bow(x+.82f,y,1.54f,-36,36,.075f);

                case HudIcon.Medkit:
                {
                    float cross=Both(Slab(x,y+.12f,.12f,.36f,.03f),Slab(x,y+.12f,.36f,.12f,.03f));
                    return Both(Cut(Slab(x,y+.12f,.88f,.62f,.16f),cross),Handle(x,y,.32f,.50f));
                }
                case HudIcon.Flare:
                {
                    float stick=Cut(Stick(x,y,-.66f,-.70f,.06f,.02f,.17f),Stick(x,y,-.34f,.06f,.06f,-.34f,.045f));
                    return Both(stick,Both(Disc(x-.40f,y-.36f,.17f),
                        MathF.Max(Rays(x-.40f,y-.36f,8,0,.34f,.50f,.065f),-(x+y)+.36f)));
                }
                case HudIcon.Spear:
                    return Both(Both(Stick(x,y,-.86f,-.86f,.40f,.40f,.075f),Polygon(x,y,spearHead)-.02f),
                        Polygon((x-.42f)*1.45f,(y+.46f)*1.45f,bolt)/1.45f);
                case HudIcon.Defibrillator: return Cut(HeartShape(x,y)-.05f,Polygon(x*1.15f,(y-.02f)*1.15f,bolt)/1.15f-.02f);
                case HudIcon.Axe:
                {
                    float p=x*.8192f-y*.5736f+.04f,q=x*.5736f+y*.8192f;
                    float head=Polygon(p,q,axeHead)-.03f;
                    return Both(Cut(Stick(p,q,0,-.98f,0,.92f,.08f),head-.07f),head);
                }
                case HudIcon.Scrap:
                {
                    float p=(x+y)*.70711f,q=(y-x)*.70711f;
                    float screw=Both(Slab(p,q-.64f,.36f,.18f,.05f),Slab(p,q+.10f,.15f,.72f,.05f));
                    float thread=MathF.Max(MathF.Abs(q-MathF.Round(q/.26f)*.26f)-.045f,q+.10f);
                    float nut=Cut(Polygon((x-.44f)*.98f,(y-.40f)*.98f,hexagon)-.02f,Disc(x-.44f,y-.40f,.22f));
                    return Both(Cut(Cut(screw,thread),nut-.08f),nut);
                }
                case HudIcon.Tools:
                {
                    float p=(x+y)*.70711f,q=(y-x)*.70711f;
                    float wrench=Both(Slab(p,q,.12f,.70f,.05f),Both(Cut(Disc(p,q-.70f,.33f),Slab(p,q-.96f,.13f,.30f,.03f)),
                        Cut(Disc(p,q+.74f,.23f),Disc(p,q+.74f,.09f))));
                    float driver=Both(Slab(q,p+.60f,.18f,.36f,.13f),Both(Slab(q,p-.22f,.06f,.56f,.02f),Slab(q,p-.84f,.10f,.13f,.04f)));
                    return Both(Cut(wrench,driver-.075f),driver);
                }
                case HudIcon.Coil:
                {
                    float wire=float.MaxValue;
                    for(int i=-2;i<=2;i++) wire=MathF.Min(wire,Stick(x,y,i*.225f-.05f,-.50f,i*.225f+.05f,.50f,.078f));
                    return Both(wire,Slab(MathF.Abs(x)-.76f,y,.10f,.74f,.07f));
                }
                case HudIcon.Artifact:
                {
                    float eye=MathF.Max(Disc(x+.40f,y+.18f,.56f),Disc(x-.40f,y+.18f,.56f));
                    return Both(Both(Line(Disc(x,y+.18f,.64f),.085f),eye),Line(Disc(x,y-.70f,.17f),.065f));
                }
                case HudIcon.Case:
                {
                    float latch=Slab(MathF.Abs(x)-.44f,y-.06f,.10f,.14f,.03f);
                    float body=Cut(Cut(Slab(x,y+.14f,.92f,.62f,.10f),Slab(x,y-.08f,1,.04f,0)),latch-.055f);
                    return Both(Both(body,latch),Handle(x,y,.26f,.48f));
                }
                case HudIcon.Gold: return Both(Both(Polygon(x,y,ingotFront),Polygon(x,y,ingotTop)),Polygon(x,y,ingotSide))-.02f;
                case HudIcon.Mushroom:
                {
                    float dome=(Length(x/.90f,(y-.02f)/.86f)-1)*.86f;
                    float cap=MathF.Max(dome,.04f-y)-.02f;
                    cap=Cut(Cut(Cut(cap,Disc(x+.40f,y-.34f,.12f)),Disc(x-.08f,y-.54f,.13f)),Disc(x-.48f,y-.28f,.10f));
                    return Both(cap,Cut(Slab(x,y+.42f,.25f,.50f,.20f),Slab(x,y-.10f,1,.18f,0)));
                }
                case HudIcon.Trap:
                {
                    // Two jaws wide open, seven teeth that fit into one another, a spring at both ends.
                    float side=MathF.Abs(x);
                    float jaws=Bow(x,MathF.Abs(y)+.131f,.791f,9.5f,170.5f,.078f);
                    float above=Both(Spike(side-.15f,.626f-y,.115f,.38f),Spike(side-.45f,.500f-y,.115f,.38f));
                    float below=Both(Spike(side,.640f+y,.115f,.38f),Spike(side-.30f,.581f+y,.115f,.38f));
                    return Both(Both(jaws,Both(above,below)-.012f),Both(Disc(side-.78f,y,.15f),Stick(side,y,.80f,0,.90f,0,.095f)));
                }
                case HudIcon.Wolf: return Cut(Polygon(MathF.Abs(x),y,wolfHead)-.015f,Stick(MathF.Abs(x),y,.17f,-.01f,.42f,.16f,.062f));
                case HudIcon.Crate:
                {
                    // Boards in a frame, one nailed across them. Only the gaps are cut out.
                    float inside=Slab(x,y,.55f,.55f,.02f),across=MathF.Abs(x-y)*.70711f-.21f;
                    float gaps=Both(Line(across,.042f),MathF.Max(Line(MathF.Abs(y)-.20f,.036f),-across));
                    return Cut(Slab(x,y,.82f,.82f,.08f),Both(Line(inside,.042f),MathF.Max(gaps,inside)));
                }
                case HudIcon.Crow:
                {
                    float body=Both(Stick(x,y,-.22f,-.16f,.24f,.14f,.31f),Both(Disc(x-.44f,y-.46f,.27f),Both(Polygon(x,y,beak),Polygon(x,y,tail))-.015f));
                    float legs=Both(Stick(x,y,-.02f,-.40f,-.06f,-.86f,.05f),Stick(x,y,.18f,-.34f,.18f,-.86f,.05f));
                    return Cut(Both(body,legs),Disc(x-.50f,y-.52f,.06f));
                }
                case HudIcon.House:
                {
                    // The roof stands clear of the walls, the door is open.
                    float roof=Both(Stick(MathF.Abs(x),y,.86f,.04f,0,.78f,.10f),Slab(x-.52f,y-.60f,.10f,.24f,.02f));
                    return Both(Cut(Cut(Polygon(x,y,walls),roof-.085f),Slab(x,y+.60f,.18f,.32f,.04f)),roof);
                }
                case HudIcon.Search: return Both(Line(Disc(x+.20f,y-.20f,.52f),.095f),Stick(x,y,.25f,-.25f,.72f,-.72f,.145f));
                case HudIcon.Spade:
                {
                    float p=(x+y)*.62f,q=(y-x)*.62f;
                    float shaft=Both(Stick(q,p,0,-.20f,0,.62f,.07f),Line(Slab(q,p-.80f,.24f,.19f,.12f),.058f));
                    return Both(shaft,Cut(Polygon(q,p,spadeBlade)-.05f,Stick(q,p,0,-.32f,0,-.60f,.035f)))/.877f;
                }
                case HudIcon.Hammer:
                {
                    float p=(x+y)*.68f+.06f,q=(y-x)*.68f+.05f,head=Polygon(q,p,hammerHead)-.03f;
                    return Both(Cut(Stick(q,p,-.06f,-1.04f,-.06f,.70f,.10f),head-.075f),head)/.962f;
                }
                case HudIcon.Question:
                {
                    float sign=Both(Bow(x,y-.24f,.27f,-52,185,.10f),Stick(x,y,.166f,.027f,0,-.16f,.10f));
                    return Cut(Disc(x,y,.90f),Both(sign,Disc(x,y+.50f,.125f)));
                }
                case HudIcon.Boots:
                {
                    float sole=Both(Slab(x-.20f,y+.70f,.72f,.11f,.05f),Slab(x+.27f,y+.80f,.25f,.13f,.04f));
                    float laces=Both(Stick(x,y,-.08f,.56f,.16f,.56f,.045f),Both(Stick(x,y,-.08f,.32f,.16f,.32f,.045f),Stick(x,y,-.02f,.08f,.22f,.13f,.045f)));
                    return Both(Cut(Polygon(x,y,boot)-.05f,laces),sole);
                }
                case HudIcon.Kettle:
                {
                    float body=Both(Slab(x+.10f,y+.30f,.56f,.46f,.28f),Stick(x,y,.30f,-.40f,.86f,.24f,.105f));
                    float lid=Both(Slab(x+.10f,y-.27f,.34f,.055f,.04f),Disc(x+.10f,y-.37f,.085f));
                    return Both(body,Both(lid,Bow(x+.10f,y-.18f,.56f,14,166,.065f)));
                }
                case HudIcon.Brandy:
                {
                    float glass=Both(Slab(x,y+.36f,.40f,.58f,.13f),Both(Polygon(x,y,shoulders)-.03f,Slab(x,y-.52f,.13f,.24f,.04f)));
                    return Both(Cut(glass,Cut(Slab(x,y+.38f,.25f,.24f,.04f),Disc(x,y+.38f,.12f))),Slab(x,y-.89f,.15f,.07f,.03f));
                }
                case HudIcon.Lamp:
                {
                    // Two tubes hold the glass, the flame stands in it.
                    float side=MathF.Abs(x),frame=Both(Slab(x,y+.82f,.48f,.12f,.05f),Slab(x,y-.42f,.30f,.09f,.04f));
                    frame=Both(frame,Both(Stick(side,y,.56f,-.68f,.56f,.28f,.055f),Stick(side,y,.56f,.28f,.28f,.42f,.055f)));
                    float flame=Both(Disc(x,y+.30f,.14f),Spike(x,y+.26f,.13f,.40f));
                    return Both(Both(frame,flame),Both(Bow(x,y+.16f,.36f,-52,52,.05f),Both(Bow(x,y+.16f,.36f,128,232,.05f),Bow(x,y-.48f,.40f,18,162,.05f))));
                }
                case HudIcon.Antlers:
                {
                    float side=MathF.Abs(x),beam=Both(Stick(side,y,.12f,-.48f,.46f,-.22f,.085f),Stick(side,y,.46f,-.22f,.74f,.22f,.08f));
                    beam=Both(beam,Stick(side,y,.74f,.22f,.68f,.86f,.07f));
                    float tines=Both(Stick(side,y,.30f,-.34f,.24f,.14f,.065f),Both(Stick(side,y,.58f,-.03f,.44f,.50f,.065f),Stick(side,y,.74f,.24f,.95f,.62f,.06f)));
                    return Both(Both(beam,tines),Polygon(x,y,skull)-.04f);
                }
                case HudIcon.Radio:
                {
                    float body=Slab(x,y+.26f,.88f,.58f,.12f),speaker=Cut(Disc(x+.38f,y+.26f,.33f),Disc(x+.38f,y+.26f,.17f));
                    float dial=Both(Slab(x-.42f,y+.08f,.30f,.085f,.03f),Disc(x-.42f,y+.50f,.115f));
                    return Both(Cut(body,Both(speaker,dial)),Both(Stick(x,y,-.62f,.34f,.56f,.86f,.052f),Disc(x-.58f,y-.87f,.085f)));
                }
                case HudIcon.Coins:
                {
                    float coins=Both(Disc(x+.23f,y+.54f,.185f),Both(Disc(x-.23f,y+.54f,.185f),Disc(x-.02f,y+.17f,.185f)));
                    return Both(Both(Line(Slab(x,y+.20f,.56f,.70f,.24f),.06f),coins),Slab(x,y-.72f,.44f,.13f,.05f));
                }
                case HudIcon.Binoculars:
                {
                    float side=MathF.Abs(x);
                    float tube=Both(Slab(side-.50f,y+.52f,.36f,.30f,.09f),Both(Slab(side-.45f,y-.16f,.27f,.32f,.07f),Slab(side-.42f,y-.70f,.21f,.14f,.05f)));
                    return Both(tube,Slab(x,y-.10f,.24f,.17f,.02f));
                }
                case HudIcon.Watch:
                {
                    float hands=Both(Stick(x,y,0,-.24f,0,.12f,.06f),Stick(x,y,0,-.24f,.24f,-.36f,.06f));
                    float crown=Both(Slab(x,y-.50f,.10f,.10f,.03f),Line(Disc(x,y-.76f,.155f),.05f));
                    return Both(Both(Line(Disc(x,y+.24f,.60f),.085f),hands),crown);
                }
                case HudIcon.Camera:
                {
                    float body=Both(Slab(x,y+.16f,.90f,.56f,.12f),Both(Slab(x+.04f,y-.46f,.30f,.15f,.06f),Slab(x+.60f,y-.44f,.14f,.10f,.04f)));
                    return Cut(body,Both(Line(Disc(x,y+.18f,.35f),.055f),Both(Disc(x,y+.18f,.12f),Slab(x-.64f,y-.18f,.12f,.07f,.02f))));
                }
                case HudIcon.Candlestick:
                {
                    float foot=Both(Slab(x,y+.86f,.48f,.09f,.04f),Both(Slab(x,y+.70f,.24f,.09f,.05f),Stick(x,y,0,-.70f,0,-.06f,.075f)));
                    float stick=Both(foot,Both(Disc(x,y+.34f,.155f),Slab(x,y+.02f,.38f,.075f,.04f)));
                    return Both(Both(stick,Slab(x,y-.28f,.13f,.24f,.03f)),Both(Disc(x,y-.70f,.105f),Spike(x,y-.73f,.095f,.25f)));
                }
                case HudIcon.Samovar:
                {
                    float urn=Both(Slab(x+.10f,y+.06f,.44f,.46f,.25f),Both(Slab(x+.10f,y+.60f,.17f,.16f,.02f),Slab(x+.10f,y+.82f,.40f,.10f,.04f)));
                    float top=Both(Slab(x+.10f,y-.50f,.31f,.075f,.04f),Both(Slab(x+.10f,y-.67f,.18f,.13f,.05f),Disc(x+.10f,y-.86f,.09f)));
                    float tap=Both(Stick(x,y,.30f,-.20f,.84f,-.20f,.07f),Both(Stick(x,y,.84f,-.20f,.84f,-.44f,.07f),Stick(x,y,.58f,-.20f,.58f,.02f,.055f)));
                    return Both(Both(Cut(urn,top-.045f),top),Both(tap,Bow(x+.56f,y-.02f,.24f,70,290,.06f)));
                }
                case HudIcon.Cart:
                {
                    // Seen from the side: the box with its load, a wheel with a hub, the shaft to the left.
                    float box=Polygon(x,y,cartBox)-.03f,wheel=Both(Line(Disc(x-.20f,y+.44f,.36f),.075f),Disc(x-.20f,y+.44f,.10f));
                    float load=Both(Slab(x+.08f,y-.52f,.24f,.22f,.05f),Slab(x-.50f,y-.44f,.22f,.14f,.05f));
                    return Both(Both(Cut(box,Disc(x-.20f,y+.44f,.50f)),wheel),Both(load,Stick(x,y,-.40f,.02f,-.96f,.30f,.075f)));
                }
                case HudIcon.Violin:
                {
                    float side=MathF.Abs(x),body=Both(Both(Disc(x,y+.52f,.42f),Disc(x,y+.02f,.32f)),Slab(x,y+.26f,.24f,.30f,.02f));
                    // The board under the strings reaches down into the body.
                    float board=Slab(x,y-.42f,.075f,.50f,.02f),holes=Both(Stick(side,y,.205f,-.16f,.235f,-.42f,.038f),Slab(x,y+.66f,.085f,.13f,.02f));
                    holes=Both(holes,board-.05f);
                    float neck=Both(board,Both(Disc(x,y-.88f,.105f),Stick(side,y,0,.72f,.21f,.76f,.05f)));
                    return Both(Cut(body,holes),neck);
                }
                case HudIcon.Check: return Both(Stick(x,y,-.62f,.0f,-.18f,-.46f,.115f),Stick(x,y,-.18f,-.46f,.66f,.50f,.115f));
                default: return Disc(x,y,.92f);
            }
        }

        static byte Cover(float distance,float pixels) => (byte)(Math.Clamp(.5f-distance*pixels,0,1)*255+.5f);

        // --- textures: one alpha per pixel, rows from the bottom as the engine wants them ----------------

        static byte[] sheet;

        // The menu shows the same pictures and has painted them on another thread before a campaign begins.
        internal static byte[] Sheet() => sheet??=Icons();

        static byte[] Icons()
        {
            var a=new byte[SheetWidth*SheetHeight];
            int count=(int)HudIcon.Dot+1;
            for(int g=0;g<count;g++)
            {
                int left=g%Columns*Cell,bottom=(Rows-1-g/Columns)*Cell;
                for(int y=1;y<Cell-1;y++)
                    for(int x=1;x<Cell-1;x++)
                        a[(bottom+y)*SheetWidth+left+x]=
                            Cover(Distance((HudIcon)g,(x+.5f-Cell*.5f)/Unit,(y+.5f-Cell*.5f)/Unit),Unit);
            }
            return a;
        }

        // Circle for the arcs of time, debt and fuel. Its line is as thick as the arc is on the screen.
        internal static byte[] Ring(float share)
        {
            var a=new byte[RingSize*RingSize];
            float outer=RingSize*.5f-2,width=RingSize*share;
            for(int y=0;y<RingSize;y++)
                for(int x=0;x<RingSize;x++)
                    a[y*RingSize+x]=Cover(Line(Disc(x+.5f-RingSize*.5f,y+.5f-RingSize*.5f,outer-width*.5f),width*.5f),1);
            return a;
        }

        // Key cap. Stretched by its middle, the corners keep their shape.
        internal static byte[] Cap(bool line)
        {
            var a=new byte[CapSize*CapSize];
            for(int y=0;y<CapSize;y++)
                for(int x=0;x<CapSize;x++)
                {
                    float d=Slab(x+.5f-CapSize*.5f,y+.5f-CapSize*.5f,CapSize*.5f-1.5f,CapSize*.5f-1.5f,CapBorder-3);
                    a[y*CapSize+x]=Cover(line ? Line(d+1.6f,1.6f) : d,1);
                }
            return a;
        }

        static float Smooth(float t) { t=Math.Clamp(t,0,1); return t*t*(3-2*t); }

        // Slow gradients show steps in the dark. A little noise in the rounding hides them.
        static byte Grain(float value,ref uint seed)
        {
            seed^=seed<<13; seed^=seed>>17; seed^=seed<<5;
            return (byte)Math.Clamp((int)(value*254+(seed&0xffff)/65536f),0,255);
        }

        // Dark cloud behind words. Stretched by its middle.
        internal static byte[] Soft()
        {
            var a=new byte[SoftSize*SoftSize];
            uint seed=9176;
            for(int y=0;y<SoftSize;y++)
                for(int x=0;x<SoftSize;x++)
                {
                    float d=Slab(x+.5f-SoftSize*.5f,y+.5f-SoftSize*.5f,SoftSize*.5f-SoftBorder,SoftSize*.5f-SoftBorder,0);
                    a[y*SoftSize+x]=Grain(Smooth(1-d/(SoftBorder-1)),ref seed);
                }
            return a;
        }

        // Shade of a screen corner, thickest at the lower left of the picture.
        internal static byte[] Corner()
        {
            var a=new byte[SoftSize*SoftSize];
            uint seed=5521;
            for(int y=0;y<SoftSize;y++)
                for(int x=0;x<SoftSize;x++)
                {
                    float r=Length((x+.5f)/SoftSize,(y+.5f)/SoftSize);
                    a[y*SoftSize+x]=Grain(Smooth(1-r),ref seed);
                }
            return a;
        }

        // Round glow without an edge.
        internal static byte[] Glow()
        {
            var a=new byte[SoftSize*SoftSize];
            uint seed=7019;
            for(int y=0;y<SoftSize;y++)
                for(int x=0;x<SoftSize;x++)
                {
                    float r=Length((x+.5f)/SoftSize*2-1,(y+.5f)/SoftSize*2-1);
                    a[y*SoftSize+x]=Grain(MathF.Pow(Smooth(1-r),1.35f),ref seed);
                }
            return a;
        }

        // The rim of the picture: nothing in the middle, full in the corners.
        internal static byte[] Edge()
        {
            var a=new byte[EdgeWidth*EdgeHeight];
            uint seed=3301;
            for(int y=0;y<EdgeHeight;y++)
                for(int x=0;x<EdgeWidth;x++)
                {
                    float u=MathF.Abs((x+.5f)/EdgeWidth*2-1),v=MathF.Abs((y+.5f)/EdgeHeight*2-1);
                    float r=MathF.Pow(MathF.Pow(u,2.6f)+MathF.Pow(v,2.6f),1/2.6f);
                    a[y*EdgeWidth+x]=Grain(Smooth((r-.52f)/.62f),ref seed);
                }
            return a;
        }

        // Blood that creeps in from the rim, torn by slow noise so that it does not look like a frame.
        internal static byte[] Wound()
        {
            var a=new byte[EdgeWidth*EdgeHeight];
            uint seed=9973;
            for(int y=0;y<EdgeHeight;y++)
                for(int x=0;x<EdgeWidth;x++)
                {
                    float u=MathF.Abs((x+.5f)/EdgeWidth*2-1),v=MathF.Abs((y+.5f)/EdgeHeight*2-1);
                    float r=MathF.Pow(u*u*u+v*v*v,1/3f)+(Cloud(x*.026f,y*.026f)-.5f)*.62f;
                    a[y*EdgeWidth+x]=Grain(Smooth((r-.72f)/.46f)*(.5f+.5f*Cloud(x*.06f+31,y*.06f+17)),ref seed);
                }
            return a;
        }

        static float Cloud(float x,float y) => (Noise(x,y)*4+Noise(x*2.1f+7,y*2.1f+3)*2+Noise(x*4.3f+19,y*4.3f+11))/7;

        static float Noise(float x,float y)
        {
            int i=(int)x,j=(int)y;
            float u=Smooth(x-i),v=Smooth(y-j);
            float low=Hash(i,j)+(Hash(i+1,j)-Hash(i,j))*u,high=Hash(i,j+1)+(Hash(i+1,j+1)-Hash(i,j+1))*u;
            return low+(high-low)*v;
        }

        static float Hash(int x,int y)
        {
            uint h=unchecked((uint)(x*374761393+y*668265263));
            h=unchecked((h^(h>>13))*1274126177u);
            return ((h^(h>>16))&0xffff)/65535f;
        }

        // --- binoculars: triangles instead of pixels, because this one fills the screen and has to be clean at every size -----------

        // From the middle between two round openings to their common edge, in a direction whose length is one.
        internal static float Opening(float x,float y,float radius,float apart) =>
            apart*MathF.Abs(x)+MathF.Sqrt(MathF.Max(0,radius*radius-apart*apart*y*y));

        // Pairs across the edge: how far outside of it in shares of the radius, how strong. The black of the tubes comes in softly,
        // the light lies as a veil on the dirty glass before it and as a thin rim on the metal behind it.
        static readonly float[] tube={-.27f,0,-.21f,.025f,-.16f,.075f,-.12f,.145f,-.085f,.25f,-.056f,.39f,-.033f,.57f,-.016f,.77f,-.005f,.92f,.004f,1},
            veil={-.30f,0,-.19f,.45f,-.10f,1,-.045f,.8f,0,0},rim={.0045f,0,.008f,1,.010f,.75f,.0155f,0};
        const int Turns=180;

        // Half: from the middle of the screen to its edges. Mil: a thousandth of the distance as it is seen through them.
        internal static void Glass(HudMesh m,float halfX,float halfY,float radius,float apart,float mil,float pixel,bool night)
        {
            m.Clear();
            float light=night ? HudLook.GlassNight : 1;
            Band(m,veil,radius,apart,1,.05f*light,.25f,.9f,0);
            Dust(m,radius,apart);
            Scale(m,halfX,halfY,apart,mil,pixel,night);
            Band(m,tube,radius,apart,0,1,1,0,Length(halfX,halfY)*1.03f);
            Band(m,rim,radius,apart,1,.24f*light,.05f,2.3f,0);
        }

        // Rings along the edge of both openings. Light comes from one side, and only a part of it from everywhere. Black reaches as
        // far as the corners of the screen.
        static void Band(HudMesh m,float[] steps,float radius,float apart,float tone,float strength,float even,float side,float reach)
        {
            int first=m.Count,rings=steps.Length/2+(reach>0 ? 1 : 0);
            for(int i=0;i<=Turns;i++)
            {
                float turn=i*2*MathF.PI/Turns,x=MathF.Cos(turn),y=MathF.Sin(turn),middle=x<0 ? -apart : apart;
                float edge=Opening(x,y,radius,apart),around=MathF.Atan2(edge*y,edge*x-middle),seed=x<0 ? 4.1f : 1.3f;
                // Nobody has turned these tubes on a good lathe.
                float uneven=.0032f*MathF.Sin(3*around+seed)+.0021f*MathF.Sin(7*around+seed*2.3f)+.0012f*MathF.Sin(16*around+seed*.7f);
                float lit=even+(1-even)*Smooth(.5f+.5f*MathF.Cos(around-side));
                for(int k=0;k<steps.Length;k+=2)
                {
                    float far=Opening(x,y,radius*(1+steps[k]+uneven),apart),a=steps[k+1]*strength*lit;
                    // Blending is linear, the eye is not.
                    m.Corner(x*far,y*far,tone,tone>0 ? a : 1-MathF.Pow(1-a,2.2f));
                }
                if(reach>0) m.Corner(x*reach,y*reach,tone,1);
                if(i==0) continue;
                int now=first+i*rings,last=now-rings;
                for(int k=0;k<rings-1;k++) m.Quad(last+k,last+k+1,now+k+1,now+k);
            }
        }

        // Specks, far too near to be sharp.
        static void Dust(HudMesh m,float radius,float apart)
        {
            const int corners=9;
            for(int i=0;i<24;i++)
            {
                float turn=Hash(i,1)*2*MathF.PI,far=radius*(.16f+.76f*MathF.Sqrt(Hash(i,2))),big=radius*(.003f+.017f*MathF.Pow(Hash(i,3),3));
                float x=(i%2==0 ? apart : -apart)+MathF.Cos(turn)*far,y=MathF.Sin(turn)*far;
                int middle=m.Corner(x,y,0,.10f+.24f*Hash(i,4));
                for(int k=0;k<corners;k++)
                {
                    float a=k*2*MathF.PI/corners;
                    m.Corner(x+MathF.Cos(a)*big,y+MathF.Sin(a)*big,0,0);
                    m.Face(middle,middle+1+k,middle+1+(k+1)%corners);
                }
            }
        }

        // The scale in the right tube is true: from one mark to the next it is five thousandths of the distance. A wolf of two metres
        // who is four marks high stands a hundred metres away.
        static void Scale(HudMesh m,float halfX,float halfY,float middle,float mil,float pixel,bool night)
        {
            float thin=MathF.Max(1,MathF.Floor(1.1f/pixel+.25f))*pixel,step=5*mil;
            void Lay(float left,float low,float wide,float tall,float tone,float a)
            {
                int c=m.Corner(left,low,tone,a);
                m.Corner(left,low+tall,tone,a);
                m.Corner(left+wide,low+tall,tone,a);
                m.Corner(left+wide,low,tone,a);
                m.Quad(c,c+1,c+2,c+3);
            }
            // On whole pixels: a line of one pixel would be two in one place and none in another.
            void Bar(float left,float low,float wide,float tall)
            {
                left=MathF.Round((left+halfX)/pixel)*pixel-halfX;
                low=MathF.Round((low+halfY)/pixel)*pixel-halfY;
                wide=MathF.Max(1,MathF.Round(wide/pixel))*pixel;
                tall=MathF.Max(1,MathF.Round(tall/pixel))*pixel;
                // Etched lines are black against the sky and shine against the forest. At night there is only a little of the shine.
                if(!night) Lay(left+thin,low-thin,wide,tall,0,.40f);
                Lay(left,low,wide,tall,1,night ? .10f : .24f);
            }
            float half=thin*.5f,gap=1.4f*mil;
            Bar(middle-8.6f*step,-half,8.6f*step-gap,thin);
            Bar(middle+gap,-half,8.6f*step-gap,thin);
            for(int i=1;i<=8;i++)
            {
                float tall=(i%2==0 ? 4.6f : 2.3f)*mil;
                Bar(middle-i*step-half,half,thin,tall);
                Bar(middle+i*step-half,half,thin,tall);
                if(i>4) continue;
                Bar(middle-tall*.5f,i*step-half,tall,thin);
                Bar(middle-tall*.5f,-i*step-half,tall,thin);
            }
        }

        // --- eyelids: triangles, too -------------------------------------------------------------------------------

        // How far the lids are apart: 0 open, 1 half shut, 2 a slit. By ratios, because the first half of the way is out of the picture.
        internal static float Gap(float shut) => shut<1 ? HudLook.LidOpen*MathF.Pow(HudLook.LidHalf/HudLook.LidOpen,shut) :
            HudLook.LidHalf*MathF.Pow(HudLook.LidSlit/HudLook.LidHalf,shut-1);

        // Pairs across the edge of a lid: how far outside of it in shares of its softness, how strong.
        static readonly float[] slope={.62f,1,.40f,.95f,.20f,.80f,.02f,.56f,-.14f,.32f,-.28f,.13f,-.42f,0};

        // Two arcs that meet in the corners of the eye, which lie outside of the picture. So near to the eye nothing is sharp.
        internal static void Lids(HudMesh m,float halfX,float halfY,float gap)
        {
            m.Clear();
            Lid(m,halfX,halfY,gap,1);
            Lid(m,halfX,halfY,gap*HudLook.LidLower,-1);
        }

        static void Lid(HudMesh m,float halfX,float halfY,float gap,float side)
        {
            const int columns=24;
            int first=m.Count,rows=slope.Length/2+1;
            // The nearer they come to one another, the less of the edge is left.
            float line=-halfY*HudLook.LidLine,soft=halfY*HudLook.LidSoft*MathF.Min(1,.30f+.70f*gap/HudLook.LidHalf);
            for(int i=0;i<=columns;i++)
            {
                float x=halfX*(2f*i/columns-1),part=x/(halfX*HudLook.LidCorner),edge=gap*halfY*(1-part*part);
                m.Corner(x,line+side*MathF.Max(halfY*1.2f,edge+soft),0,1);
                for(int k=0;k<slope.Length;k+=2)
                    // The skin is thinnest at the edge. Blending is linear, the eye is not.
                    m.Corner(x,line+side*(edge+soft*slope[k]),k==0 ? .45f : 1,1-MathF.Pow(1-slope[k+1],2.2f));
                if(i==0) continue;
                int now=first+i*rows,last=now-rows;
                for(int k=0;k<rows-1;k++) m.Quad(last+k,last+k+1,now+k+1,now+k);
            }
        }

        // Where the blow came from: a thin crescent on the right side of the picture, turned by the caller.
        internal static byte[] Slash()
        {
            var a=new byte[SlashSize*SlashSize];
            for(int y=0;y<SlashSize;y++)
                for(int x=0;x<SlashSize;x++)
                {
                    float u=(x+.5f)/SlashSize*2-1,v=(y+.5f)/SlashSize*2-1;
                    float d=MathF.Max(Disc(u,v,.92f),-Disc(u+.2253f,v,1.1003f));
                    float fade=Smooth((.60f-MathF.Abs(v))/.45f);
                    a[y*SlashSize+x]=(byte)(Cover(d,SlashSize*.5f)*fade);
                }
            return a;
        }
    }

    // A picture made of triangles, drawn in the order in which they were added. Four numbers a corner: x, y, tone (0 black,
    // 1 the light of the letters), alpha.
    internal sealed class HudMesh
    {
        internal readonly List<float> corners=new();
        internal readonly List<int> faces=new();
        internal int Count => corners.Count/4;

        internal void Clear()
        {
            corners.Clear();
            faces.Clear();
        }

        internal int Corner(float x,float y,float tone,float alpha)
        {
            corners.Add(x);
            corners.Add(y);
            corners.Add(tone);
            corners.Add(alpha);
            return Count-1;
        }

        internal void Face(int a,int b,int c)
        {
            faces.Add(a);
            faces.Add(b);
            faces.Add(c);
        }

        internal void Quad(int a,int b,int c,int d)
        {
            Face(a,b,c);
            Face(c,d,a);
        }
    }
}
