using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;
using Domain=DebtHunt.World.WorldRecipe.Domain;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The map on the wall of the cabin. The forest is measured when the campaign begins, a worker thread draws it with ink,
    // the page shows the finished picture.
    public sealed partial class CampaignMenu
    {
        const int Cells=97;
        // The picture is 1000 units wide, the forest leaves a rim for the frame.
        const float Edge=52,Span=1000-2*Edge;

        sealed class Land
        {
            internal readonly float[] height=new float[Cells*Cells],wet=new float[Cells*Cells];
            internal Vector2[] spots;
            internal Kind[] kinds;
            internal (Vector2[] line,bool road)[] ways;
            internal int seed,pixels;
            internal float metres;
        }

        sealed class Picture
        {
            internal int n;
            internal Color32[] ink,water,loop,hatch;
            internal Rect[] names;
            internal Vector2 north,ruler;
            internal float bar;
        }

        Task<Picture> drawing;
        Picture picture;
        Land land;
        Texture2D inkMap,waterMap,loop,hatch;

        Vector2 OnMap(Vector3 p) => new(Edge+Span*(p.x/state.Grid.size+.5f),Edge+Span*(.5f-p.z/state.Grid.size));

        // Everything that may only be asked on the main thread. About ten thousand samples, a few milliseconds.
        void Survey()
        {
            var grid=state.Grid;
            float half=grid.size*.5f;
            land=new Land
            {
                seed=grid.seed,metres=grid.size,pixels=Mathf.Clamp(Mathf.RoundToInt(930*Unit),720,1300),
                spots=Array.ConvertAll(grid.locations,l=>OnMap(l.transform.position)),
                kinds=Array.ConvertAll(grid.locations,l=>l.kind),
                ways=Array.ConvertAll(grid.routes,r=>(Array.ConvertAll(r.points,OnMap),r.width>=4))
            };
            // The marsh comes from the same numbers as in WorldLandscape. The terrain itself does not remember where it is wet.
            var rng=new System.Random(grid.recipe.Stream(Domain.Terrain));
            var offset=new Vector2(rng.Next(20,4000),rng.Next(20,4000));
            rng=new System.Random(grid.recipe.Stream(Domain.Water));
            var marsh=new Vector2(rng.Next(-255,256),rng.Next(-255,256));
            float scale=grid.size/1000f;
            for(int j=0;j<Cells;j++)
                for(int i=0;i<Cells;i++)
                {
                    var p=new Vector3(Mathf.Lerp(1-half,half-1,i/(Cells-1f)),0,Mathf.Lerp(half-1,1-half,j/(Cells-1f)));
                    var tile=grid.At(p);
                    int k=j*Cells+i;
                    if(tile && tile.surface) land.height[k]=tile.surface.SampleHeight(p);
                    float x=p.x/scale,z=p.z/scale;
                    float basin=new Vector2((x-marsh.x)*.8f,z-marsh.y).magnitude+26*(Mathf.PerlinNoise(offset.x+x/65,offset.y+z/65)-.5f);
                    land.wet[k]=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(43,97,basin));
                }
            var task=land;
            drawing=Task.Run(()=>Engrave(task));
        }

        bool Engraved()
        {
            if(inkMap) return true;
            if(drawing==null || !drawing.IsCompleted) return false;
            if(drawing.IsFaulted)
            {
                Debug.LogException(drawing.Exception);
                drawing=null;
                return false;
            }
            picture=drawing.Result;
            drawing=null;
            inkMap=Bake(picture.n,picture.n,picture.ink);
            waterMap=Bake(picture.n,picture.n,picture.water);
            loop=Bake(256,256,picture.loop);
            hatch=Bake(256,256,picture.hatch);
            picture.ink=picture.water=picture.loop=picture.hatch=null;
            Learn(true);
            return true;
        }

        // --- the hand that drew it --------------------------------------------------------------------

        static Picture Engrave(Land l)
        {
            int n=l.pixels;
            float k=n/1000f;
            Stencil ink=new(n,n),water=new(n,n);
            var pic=new Picture {n=n};
            var rng=new System.Random(l.seed);
            float R(float a,float b) => a+(float)rng.NextDouble()*(b-a);
            void Pen(Vector2 a,Vector2 b,float r,float dark) => ink.Stroke(a.x*k,a.y*k,b.x*k,b.y*k,r*k,r*k,dark);
            void Rub(Vector2 a,Vector2 b,float r) => ink.Cut(a.x*k,a.y*k,b.x*k,b.y*k,r*k);

            float From(float[] map,Vector2 p)
            {
                float x=Mathf.Clamp01((p.x-Edge)/Span)*(Cells-1),y=Mathf.Clamp01((p.y-Edge)/Span)*(Cells-1);
                int i=Mathf.Min(Cells-2,(int)x),j=Mathf.Min(Cells-2,(int)y);
                x-=i; y-=j;
                int c=j*Cells+i;
                return Mathf.Lerp(Mathf.Lerp(map[c],map[c+1],x),Mathf.Lerp(map[c+Cells],map[c+Cells+1],x),y);
            }

            // Paths get the small tremble of a hand.
            var ways=Array.ConvertAll(l.ways,w=>(line:Tremble(w.line,2.2f,l.seed),w.road));
            float ToWay(Vector2 p)
            {
                float best=1e9f;
                foreach(var (line,_) in ways)
                    for(int i=1;i<line.Length;i++)
                    {
                        Vector2 a=line[i-1],d=line[i]-a;
                        best=Mathf.Min(best,(p-a-d*Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude))).sqrMagnitude);
                    }
                return Mathf.Sqrt(best);
            }
            float ToSpot(Vector2 p)
            {
                float best=1e9f;
                foreach(var s in l.spots) best=Mathf.Min(best,(p-s).magnitude);
                return best;
            }

            // Marsh: a wash that dries darker at its rim.
            for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    var p=new Vector2((x+.5f)/k,(y+.5f)/k);
                    if(p.x<Edge-14 || p.y<Edge-14 || p.x>1014-Edge || p.y>1014-Edge) continue;
                    float w=From(l.wet,p);
                    if(w<.08f) continue;
                    w+=.2f*(Noise(p.x*.03f,p.y*.03f,7)-.5f)+.07f*(Noise(p.x*.13f,p.y*.13f,8)-.5f);
                    float body=Ease((w-.3f)*9);
                    water.a[y*n+x]=body*(.36f+.34f*Mathf.Clamp01(1-(w-.32f)*7)+.12f*(Noise(p.x*.05f,p.y*.02f,9)-.5f));
                }

            // Hills as thin lines of equal height.
            float low=float.MaxValue,high=float.MinValue;
            foreach(float h in l.height) { low=Mathf.Min(low,h); high=Mathf.Max(high,h); }
            float step=Mathf.Max(3,(high-low)/10);
            var cross=new Vector2[4];
            for(int level=1;low+level*step<high;level++)
            {
                float at=low+level*step;
                for(int j=0;j<Cells-1;j++)
                    for(int i=0;i<Cells-1;i++)
                    {
                        int c=j*Cells+i,hits=0;
                        float a=l.height[c]-at,b=l.height[c+1]-at,d=l.height[c+Cells+1]-at,e=l.height[c+Cells]-at;
                        void Hit(float u,float v,float x0,float y0,float x1,float y1)
                        {
                            if(u>0==v>0) return;
                            float t=u/(u-v);
                            cross[hits++]=new Vector2(Edge+Span*(i+x0+(x1-x0)*t)/(Cells-1),Edge+Span*(j+y0+(y1-y0)*t)/(Cells-1));
                        }
                        Hit(a,b,0,0,1,0); Hit(b,d,1,0,1,1); Hit(d,e,1,1,0,1); Hit(e,a,0,1,0,0);
                        for(int q=0;q+1<hits;q+=2)
                        {
                            // The survey thins out towards the frame instead of ending at a wall.
                            var p=cross[q];
                            float rim=Ease((Mathf.Min(Mathf.Min(p.x,1000-p.x),Mathf.Min(p.y,1000-p.y))-Edge)/52);
                            if(rim>.04f) Pen(p,cross[q+1],.55f,(level%4==0 ? .36f : .2f)*rim);
                        }
                    }
            }

            // Trees and reeds, thinner where the forest is.
            for(float y=Edge+10;y<990-Edge;y+=22)
                for(float x=Edge+10;x<990-Edge;x+=22)
                {
                    var p=new Vector2(x+R(-10,10),y+R(-9,9));
                    float wet=From(l.wet,p),thick=Noise(p.x*.012f,p.y*.012f,l.seed&0xffff);
                    if(R(0,1)>.35f+1.1f*thick || ToSpot(p)<34 || ToWay(p)<11) continue;
                    if(wet>.4f)
                    {
                        if(R(0,1)<.4f) continue;
                        for(int i=-1;i<=1;i++) Pen(p+new Vector2(i*2.6f,0),p+new Vector2(i*4.1f,-7+Mathf.Abs(i)*1.8f),.6f,.5f);
                        Pen(p+new Vector2(-6,1.4f),p+new Vector2(6,1.1f),.55f,.4f);
                        continue;
                    }
                    if(wet>.2f) continue;
                    float tall=R(11,17),dark=R(.34f,.52f);
                    Pen(p,p+new Vector2(0,-tall),.6f,dark);
                    for(int i=1;i<=3;i++)
                    {
                        float up=tall*(1.12f-i*.27f),half=1.4f+i*1.35f;
                        Pen(p+new Vector2(0,-up),p+new Vector2(-half,-up+half*.95f),.6f,dark);
                        Pen(p+new Vector2(0,-up),p+new Vector2(half,-up+half*.95f),.6f,dark);
                    }
                }

            // Trails first, roads over them. The road is a thick line with its inside rubbed out, so crossings stay open.
            foreach(var (line,road) in ways) for(int i=1;i<line.Length;i++) Rub(line[i-1],line[i],road ? 8 : 6);
            foreach(var (line,road) in ways)
            {
                if(road) continue;
                float walked=0;
                for(int i=1;i<line.Length;i++)
                {
                    float len=(line[i]-line[i-1]).magnitude;
                    for(float t=0;t<len;t+=1.5f)
                        if(Mathf.Repeat(walked+t,15)<8.5f) Pen(Vector2.Lerp(line[i-1],line[i],t/len),Vector2.Lerp(line[i-1],line[i],Mathf.Min(1,(t+1.5f)/len)),1.1f,.82f);
                    walked+=len;
                }
            }
            foreach(var (line,road) in ways) if(road) for(int i=1;i<line.Length;i++) Pen(line[i-1],line[i],4.7f,.86f);
            foreach(var (line,road) in ways) if(road) for(int i=1;i<line.Length;i++) Rub(line[i-1],line[i],3.4f);

            pic.names=Label(l,ways);
            for(int i=0;i<l.spots.Length;i++)
            {
                var p=l.spots[i];
                bool large=i<6;
                float size=large ? 46 : 36;
                ink.Clear(p.x*k,p.y*k,size*.42f*k,size*.42f*k,9*k);
                var name=pic.names[i];
                ink.Clear(name.center.x*k,name.center.y*k,name.width*.5f*k-6*k,name.height*.5f*k-9*k,10*k);
                foreach(var (line,dot) in Strokes(Of(l.kinds[i])))
                {
                    Vector2 On(Vector2 v) => p+(v-new Vector2(12,12))*(size/24);
                    if(line.Length==1) { Pen(On(line[0]),On(line[0]),dot*size/24,1); continue; }
                    var bent=Tremble(Array.ConvertAll(line,On),.8f,l.seed+i);
                    for(int q=1;q<bent.Length;q++) Pen(bent[q-1],bent[q],large ? 1.55f : 1.3f,.96f);
                }
            }

            Corners(l,ways,pic);
            var c0=pic.north;
            ink.Clear(c0.x*k,c0.y*k,34*k,46*k,10*k);
            for(int i=0;i<40;i++)
            {
                Vector2 On(float t) => c0+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*(27+.8f*Mathf.Sin(t*3+1));
                Pen(On(i*Mathf.PI/20),On((i+1)*Mathf.PI/20),.8f,.8f);
            }
            ink.Shape(new[]{(c0+new Vector2(0,-22))*k,(c0+new Vector2(6.5f,0))*k,(c0+new Vector2(-6.5f,0))*k},.95f);
            Pen(c0+new Vector2(6.5f,0),c0+new Vector2(0,22),.8f,.85f);
            Pen(c0+new Vector2(-6.5f,0),c0+new Vector2(0,22),.8f,.85f);
            pic.bar=200/l.metres*Span;
            var r0=pic.ruler;
            ink.Clear((r0.x+pic.bar*.5f)*k,(r0.y-8)*k,(pic.bar*.5f+8)*k,20*k,10*k);
            Pen(r0,r0+new Vector2(pic.bar,.6f),1,.9f);
            for(int i=0;i<=4;i++) Pen(r0+new Vector2(pic.bar*i/4,i%2==0 ? -7 : -4),r0+new Vector2(pic.bar*i/4,2),.9f,.9f);

            Frame(Pen);
            pic.ink=ink.Pixels();
            pic.water=water.Pixels();
            pic.loop=Loop();
            pic.hatch=Hatch();
            return pic;
        }

        // Splits a line into short pieces and moves them a little aside.
        static Vector2[] Tremble(Vector2[] line,float by,int seed)
        {
            var all=new List<Vector2> {line[0]};
            for(int i=1;i<line.Length;i++)
            {
                int parts=Mathf.Max(1,(int)((line[i]-line[i-1]).magnitude/7));
                for(int q=1;q<=parts;q++)
                {
                    var p=Vector2.Lerp(line[i-1],line[i],q/(float)parts);
                    all.Add(p+new Vector2(Noise(p.x*.07f,p.y*.07f,seed)-.5f,Noise(p.x*.07f,p.y*.07f,seed+9)-.5f)*by);
                }
            }
            return all.ToArray();
        }

        // Every name takes the side where it covers the least.
        static Rect[] Label(Land l,(Vector2[] line,bool road)[] ways)
        {
            var names=new Rect[l.spots.Length];
            for(int i=0;i<names.Length;i++)
            {
                // The cabin wears a red ring, its name stays outside of it.
                float wide=CampaignState.PlaceName(l.kinds[i]).Length*14.6f+16,tall=34,r=i==0 ? 48 : i<6 ? 25 : 20,best=float.MaxValue;
                var p=l.spots[i];
                foreach(var at in new[]{p+new Vector2(0,r+tall*.5f),p-new Vector2(0,r+tall*.5f),p+new Vector2(r+wide*.5f,0),p-new Vector2(r+wide*.5f,0)})
                {
                    var box=new Rect(at.x-wide*.5f,at.y-tall*.5f,wide,tall);
                    float cost=at.x!=p.x ? 60 : 0;
                    if(box.xMin<Edge-8 || box.xMax>1008-Edge || box.yMin<Edge-8 || box.yMax>1008-Edge) cost+=4000;
                    for(int j=0;j<names.Length;j++)
                    {
                        if(j!=i) cost+=Shared(box,new Rect(l.spots[j].x-26,l.spots[j].y-26,52,52))*4;
                        if(j<i) cost+=Shared(box,names[j])*6;
                    }
                    foreach(var (line,_) in ways) foreach(var q in line) if(box.Contains(q)) cost+=22;
                    if(cost<best) { best=cost; names[i]=box; }
                }
            }
            return names;
        }

        static float Shared(Rect a,Rect b) => Mathf.Max(0,Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin))*
            Mathf.Max(0,Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin));

        // The compass and the scale go where nothing is.
        static void Corners(Land l,(Vector2[] line,bool road)[] ways,Picture pic)
        {
            float Crowd(Rect r)
            {
                float sum=0;
                foreach(var s in l.spots) sum+=Shared(r,new Rect(s.x-30,s.y-30,60,60))*3;
                foreach(var n in pic.names) sum+=Shared(r,n)*3;
                foreach(var (line,_) in ways) foreach(var q in line) if(r.Contains(q)) sum+=120;
                return sum;
            }
            float best=float.MaxValue,wide=200/l.metres*Span;
            var taken=new Rect();
            foreach(var at in new[]{new Vector2(928-Edge,Edge+82),new Vector2(Edge+72,Edge+82),new Vector2(928-Edge,930-Edge),new Vector2(Edge+72,930-Edge)})
            {
                var r=new Rect(at.x-46,at.y-66,92,112);
                float cost=Crowd(r);
                if(cost>=best) continue;
                best=cost;
                pic.north=at;
                taken=r;
            }
            best=float.MaxValue;
            foreach(var at in new[]{new Vector2(Edge+30,972-Edge),new Vector2(970-Edge-wide,972-Edge),new Vector2(500-wide*.5f,972-Edge),new Vector2(Edge+30,Edge+48),new Vector2(970-Edge-wide,Edge+48)})
            {
                var r=new Rect(at.x-12,at.y-36,wide+24,52);
                float cost=Crowd(r)+Shared(r,taken)*9;
                if(cost<best) { best=cost; pic.ruler=at; }
            }
        }

        // The rim of an old survey: two lines and between them a ladder of black and white.
        static void Frame(Action<Vector2,Vector2,float,float> pen)
        {
            const float a=22,b=33;
            foreach(float d in new[]{a,b})
            {
                var ring=Tremble(new[]{new Vector2(d,d),new Vector2(1000-d,d),new Vector2(1000-d,1000-d),new Vector2(d,1000-d),new Vector2(d,d)},1.1f,3);
                for(int i=1;i<ring.Length;i++) pen(ring[i-1],ring[i],d==a ? 1.2f : .8f,.85f);
            }
            const float mid=(a+b)*.5f;
            for(int i=0;i<20;i+=2)
            {
                float from=b+(1000-2*b)*i/20,to=b+(1000-2*b)*(i+1)/20;
                pen(new Vector2(from,mid),new Vector2(to,mid),2.3f,.7f);
                pen(new Vector2(1000-from,1000-mid),new Vector2(1000-to,1000-mid),2.3f,.7f);
                pen(new Vector2(mid,1000-from),new Vector2(mid,1000-to),2.3f,.7f);
                pen(new Vector2(1000-mid,from),new Vector2(1000-mid,to),2.3f,.7f);
            }
        }

        // Red pencil: somebody went around the cabin twice.
        static Color32[] Loop()
        {
            var s=new Stencil(256,256);
            var last=new Vector2();
            for(int i=0;i<=150;i++)
            {
                float t=i/150f,turn=-2.1f+t*13.6f,r=104-7*t+5*Mathf.Sin(turn*1.7f)+3*Mathf.Sin(turn*.6f+2);
                var p=new Vector2(128+Mathf.Cos(turn)*r*1.04f,128+Mathf.Sin(turn)*r*.93f);
                float dry=.55f+.45f*Noise(i*.23f,.5f,12);
                if(i>0) s.Stroke(last.x,last.y,p.x,p.y,2.5f-1.2f*t,2.5f-1.2f*t,dry);
                last=p;
            }
            return s.Pixels();
        }

        // And crossed out the place where nobody should sleep.
        static Color32[] Hatch()
        {
            var s=new Stencil(256,256);
            for(int i=0;i<13;i++)
            {
                float t=i/12f*2-1,reach=Mathf.Sqrt(Mathf.Max(.04f,1-t*t*.86f))*104;
                Vector2 at=new Vector2(128,128)+new Vector2(.7f,.7f)*t*96,way=new Vector2(.72f,-.69f)*reach;
                float a=Noise(i*2.3f,1,13)*22-11,b=Noise(i*1.7f,2,14)*22-11;
                s.Stroke(at.x-way.x+a,at.y-way.y+a*.4f,at.x+way.x+b,at.y+way.y-b*.4f,2.3f,1.3f,.8f,.5f);
            }
            return s.Pixels();
        }

        // --- the page -----------------------------------------------------------------------------------

        static readonly string saw=$"A fuel can earns {Money(CampaignRules.SawPay)} a day. The saw jams once. The wolf hears it.";
        static string About(Kind kind) => kind switch
        {
            Kind.Base => "Generator, workbench, cash box, stove. The only place that holds at night.",
            Kind.Sawmill => saw,
            Kind.Radio => "A coil brings prices and warnings. After dark, listen for the wolf.",
            Kind.Settlement => "Rations for a heart, a cart, and a bell that calls the wolf after dark.",
            Kind.Storage => "Tools or an axe open the containers.",
            Kind.Danger => "Relics and gold. By day the wolf sleeps here.",
            Kind.Lookout => "Binoculars, and a lamp the wolf sees, too. It can't climb, but it can shake.",
            Kind.Camp => "A fire keeps the wolf away while it burns. Mushrooms roast on it.",
            Kind.Shelter => "The trader pays half for anything and swaps one thing a day.",
            Kind.Truck => "Needs a coil, tools and a fuel can. Leaves at night, from day 3 on.",
            _ => "Every morning a new axe hangs here."
        };

        string[] doings=Array.Empty<string>();
        string hereLine="";
        int over=-1,home;
        float about=17,measured;
        Rect hereBox;

        void LearnPlaces()
        {
            var places=state.Grid.locations;
            if(doings.Length!=places.Length) doings=new string[places.Length];
            int day=state.Clock.CurrentDay;
            for(int i=0;i<places.Length;i++)
            {
                int tank=Mathf.CeilToInt(state.Level(CampaignState.Fuel));
                doings[i]=places[i].kind switch
                {
                    Kind.Base => state.On(CampaignState.Hostage) ? "generator taken" : (state.On(CampaignState.Power) ? "power on" : "power off")+$", tank at {tank}%",
                    Kind.Sawmill => state.On(state.Key(Kind.Sawmill,"done")) ? "done for today" : "",
                    Kind.Radio => (int)state.Level(mast)==day+1 ? "working" : "",
                    Kind.Settlement => state.On(state.Key(Kind.Settlement,"cooked")) ? "no rations left today" : "",
                    Kind.Storage => Sealed() is var left && left>0 ? $"{left} sealed" : "all open",
                    Kind.Danger => CampaignRules.SleepsInLair(day) && !state.Clock.IsNight ? "don't wake the wolf" : "",
                    Kind.Camp => state.World==WorldCondition.Downpour ? "the wood is soaked" : state.On(state.Key(Kind.Camp,"burnt")) ? "no brushwood left" : "",
                    Kind.Truck => WayOut(day),
                    Kind.Shed => state.On(state.Key(Kind.Shed,"taken")) ? "axe taken" : "",
                    _ => ""
                };
            }
            // Where the others are nobody knows, only who has come home.
            var cabin=state.Home.transform.position;
            home=1;
            string friend="";
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && p!=health && !p.IsDead && (p.transform.position-cabin).sqrMagnitude<900) { home++; friend=state.NameOf(p.gameObject); }
            hereLine=home switch { 1 => "you are here", 2 => $"you and {friend}", 3 => "three of you", _ => "all four of you" };
            LearnStock(places);
            if(picture==null) return;
            for(int i=0;i<2;i++)
            {
                bool open=errands[i].stand==Stand.Open && errands[i].at!=null;
                Vector2 at=open ? OnMap(errands[i].at.Value) : nowhere;
                flagged[i]=-1;
                for(int j=0;j<land.spots.Length && open;j++) if((land.spots[j]-at).sqrMagnitude<900) { flagged[i]=j; at=land.spots[j]; break; }
                target[i]=at;
            }
            Arrange();
        }

        // --- where there is something to do or to carry home ---------------------------------------------

        // A sun or a moon in red pencil and the pay. The cart may stand anywhere, so the place comes from the world and not from the list.
        static readonly Vector2 nowhere=new(-1,-1);
        readonly Vector2[] target={nowhere,nowhere};
        readonly Rect[] flags=new Rect[2];
        readonly int[] flagged={-1,-1};                                 // the place in the list, if it is one

        // "1:3;4:2" is the number of a place and how many things lie there. The map of the rangers says it every morning,
        // the binoculars on the tower say it once.
        string stockWord;
        int[] stock=Array.Empty<int>();
        bool stocked;

        void LearnStock(WorldPoi[] places)
        {
            string word=state.Word("stock");
            stocked=word.Length>0 || state.On(CampaignRules.Atlas);
            if(word==stockWord && stock.Length==places.Length) return;
            stockWord=word;
            stock=new int[places.Length];
            foreach(string one in word.Split(';'))
            {
                int colon=one.IndexOf(':');
                if(colon<1 || !int.TryParse(one.Substring(0,colon),out int kind) || !int.TryParse(one.Substring(colon+1),out int n)) continue;
                for(int i=0;i<places.Length;i++) if((int)places[i].kind==kind) stock[i]=Mathf.Clamp(n,0,9);
            }
        }

        // What comes and goes over the finished map: first the red words, then the dots, and none of them where it could be
        // taken for the neighbour's. Places can be as close together as a village and its shed.
        readonly List<Rect> filled=new();
        Rect[] titles=Array.Empty<Rect>();                              // the names as they are drawn, with the check behind them
        float[] turns=Array.Empty<float>();                             // where the dots stand, seen from their place
        (Picture,string,string,int,int,Vector2,Vector2) arranged;

        void Arrange()
        {
            var now=(picture,hereLine,stockWord,seen,errands[0].work.pay*1000+errands[1].work.pay,target[0],target[1]);
            if(now.Equals(arranged)) return;
            arranged=now;
            int n=land.spots.Length;
            if(titles.Length!=n) { titles=new Rect[n]; turns=new float[n]; }
            for(int i=0;i<n;i++)
            {
                float wide=Wide(CampaignState.PlaceName(land.kinds[i]),Face.Hand,i<6 ? 24.4f : 21.2f);
                var at=picture.names[i].center;
                float check=(seen>>i&1)!=0 && i!=0 ? 28 : 0;
                titles[i]=new Rect(at.x-wide*.5f-(Before(i) ? check : 0),at.y-14,wide+check,28);
            }
            filled.Clear();
            hereBox=Beside(0,land.spots[0],Girth(0)+5,Wide(hereLine,Face.Hand,19)+12,26);
            filled.Add(hereBox);
            for(int i=0;i<2;i++)
            {
                flags[i]=default;
                if(target[i]==nowhere) continue;
                int own=flagged[i];
                if(own<0) filled.Add(new Rect(target[i].x-15,target[i].y-15,30,30));
                flags[i]=Beside(own,target[i],own<0 ? 17 : Girth(own)+(own==0 ? 5 : 0),Wide(errands[i].pay,Face.Hand,20)+38,28);
                filled.Add(flags[i]);
            }
            for(int i=0;i<n && i<stock.Length;i++) if(stock[i]>0) Scatter(i);
        }

        // A name to the left of its sign has the check in front, between the two there is no room for it.
        bool Before(int i) => picture.names[i].center.x<land.spots[i].x-20 && Mathf.Abs(picture.names[i].center.y-land.spots[i].y)<12;

        // How far the sign of a place goes. The cabin wears a ring.
        static float Girth(int i) => i==0 ? 44 : i<6 ? 26 : 22;

        static float Apart(Rect r,Vector2 p) => Apart(r,new Rect(p.x,p.y,0,0));
        static float Apart(Rect a,Rect b)
        {
            float x=Mathf.Max(0,Mathf.Max(a.xMin-b.xMax,b.xMin-a.xMax)),y=Mathf.Max(0,Mathf.Max(a.yMin-b.yMax,b.yMin-a.yMax));
            return Mathf.Sqrt(x*x+y*y);
        }

        // Room for a few red words: at the four sides of the name, or all around the sign, close to it or a little farther off.
        Rect Beside(int own,Vector2 p,float reach,float wide,float tall)
        {
            var best=new Rect();
            float least=float.MaxValue;
            for(int i=own<0 ? 4 : 0;i<52;i++)
            {
                Vector2 at;
                float cost=0;
                if(i<4)
                {
                    var name=titles[own];
                    bool below=name.center.y>p.y+12,above=name.center.y<p.y-12;
                    if(i==1 && !below || i==2 && !above) continue;
                    if(i==0 && !below && !above && name.x<p.x || i==3 && !below && !above && name.x>p.x) continue;
                    at=i switch
                    {
                        0 => new Vector2(name.xMax+wide*.5f+5,name.center.y),1 => new Vector2(name.center.x,name.yMax+tall*.5f-1),
                        2 => new Vector2(name.center.x,name.yMin-tall*.5f+1),_ => new Vector2(name.xMin-wide*.5f-3,name.center.y)
                    };
                    cost+=i==0 ? 4 : 10;
                }
                else
                {
                    int ring=(i-4)/16*13;
                    float a=(i-4)%16*Mathf.PI/8,x=Mathf.Cos(a),y=Mathf.Sin(a),t=reach;
                    for(;t<400;t+=2)
                    {
                        float dx=Mathf.Max(0,Mathf.Abs(x)*t-wide*.5f),dy=Mathf.Max(0,Mathf.Abs(y)*t-tall*.5f);
                        if(dx*dx+dy*dy>=(reach+ring)*(reach+ring)) break;
                    }
                    at=p+new Vector2(x,y)*t;
                    cost+=ring;
                }
                var box=new Rect(at.x-wide*.5f,at.y-tall*.5f,wide,tall);
                if(box.xMin<Edge || box.xMax>1000-Edge || box.yMin<Edge || box.yMax>1000-Edge) cost+=9000;
                for(int q=0;q<=6;q++) if(Wet(new Vector2(Mathf.Lerp(box.xMin,box.xMax,q/6f),box.center.y))) cost+=30;
                foreach(var f in filled) cost+=Shared(box,f)*8;
                float mine=Mathf.Max(0,Apart(box,p)-reach);
                if(own>=0) mine=Mathf.Min(mine,Apart(box,titles[own]));
                for(int j=0;j<titles.Length;j++)
                {
                    cost+=Shared(box,titles[j])*6;
                    if(j==own) { cost+=Shared(box,new Rect(p.x-20,p.y-20,40,40))*4; continue; }
                    float room=Girth(j),theirs=Mathf.Min(Mathf.Max(0,Apart(box,land.spots[j])-room),Apart(box,titles[j]));
                    cost+=Shared(box,new Rect(land.spots[j].x-room,land.spots[j].y-room,2*room,2*room))*4+Mathf.Max(0,16-(theirs-mine))*7;
                }
                if(cost>=least) continue;
                foreach(var (line,_) in land.ways)
                    for(int q=1;q<line.Length;q++)
                    {
                        float len=(line[q]-line[q-1]).magnitude;
                        for(float t=0;t<len;t+=5) if(box.Contains(Vector2.Lerp(line[q-1],line[q],t/len))) cost+=12;
                    }
                if(cost<least) { least=cost; best=box; }
            }
            return best;
        }

        // The dots stand on a bow around their place.
        Vector2 Dot(int i,float turn,int q)
        {
            float a=turn+(q-(stock[i]-1)*.5f)*(i<6 ? .36f : .42f);
            return land.spots[i]+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(Girth(i)+7);
        }

        void Scatter(int i)
        {
            float least=float.MaxValue;
            var name=titles[i].center-land.spots[i];
            for(int k=0;k<32;k++)
            {
                float turn=k*Mathf.PI/16,cost=Vector2.Dot(name.normalized,new Vector2(Mathf.Cos(turn),Mathf.Sin(turn)))*4;
                for(int q=0;q<stock[i];q++)
                {
                    var p=Dot(i,turn,q);
                    if(p.x<Edge || p.y<Edge || p.x>1000-Edge || p.y>1000-Edge) cost+=900;
                    // From the dots of a neighbour farther than from words.
                    foreach(var f in filled) cost+=Mathf.Max(0,(f.width>10 ? 11 : 26)-Apart(f,p))*(f.width>10 ? 9 : 3);
                    for(int j=0;j<titles.Length;j++)
                    {
                        cost+=Mathf.Max(0,8-Apart(titles[j],p))*8;
                        if(j!=i) cost+=Mathf.Max(0,Girth(j)+20-(land.spots[j]-p).magnitude)*2;
                    }
                }
                if(cost<least) { least=cost; turns[i]=turn; }
            }
            for(int q=0;q<stock[i];q++) { var p=Dot(i,turns[i],q); filled.Add(new Rect(p.x-5,p.y-5,10,10)); }
        }

        string WayOut(int day)
        {
            string id=state.Key(Kind.Truck,"truck"),need=state.Missing(id);
            return state.On(id+"/run") ? "the engine is warming up" : need.Length>0 ? "missing: "+need : day<3 ? "ready for the night of day 3" :
                state.Clock.IsNight ? "ready, the engine needs a minute" : "ready, leave after dark";
        }

        bool Wet(Vector2 p) => land.wet[Mathf.RoundToInt(Mathf.Clamp01((p.y-Edge)/Span)*(Cells-1))*Cells+
            Mathf.RoundToInt(Mathf.Clamp01((p.x-Edge)/Span)*(Cells-1))]>.25f;

        int Sealed()
        {
            int left=0;
            foreach(var d in state.devices.Values) if(d && d.action==WorldDevice.Action.Freight && !state.On(d.id)) left++;
            return left;
        }

        void Board()
        {
            Dim(.62f);
            float side=Mathf.Min(H-140,W*.545f),column=Mathf.Clamp(W-side-180,560,720),x=(W-side-76-column)*.5f,y=(H-side)*.5f;
            Glow(x+side+76+column*.5f,H*.5f,column*1.05f,H*.72f,new Color(0,0,0,.5f));
            var paper=new Rect(x,y,side,side);
            CampaignSkin.Sheet(paper,state.Grid.seed,1,7);
            int touched=-1;
            if(Engraved()) touched=Chart(paper);
            else Write(paper,"The map is still being drawn",Face.Hand,28,Fade(Pencil,.6f),TextAnchor.MiddleCenter);
            x+=side+76;
            y+=2;
            Write(new Rect(x,y,column,60),dayLine.ToUpperInvariant(),Face.Title,44,Pale);
            Write(new Rect(x,y+14,column,34),timeLine,Face.Text,21,Muted,TextAnchor.UpperRight);
            y+=76;
            float took=Tonight(x,y,column);
            if(took>0) y+=took+18;
            Remark(x,ref y,column,Icon.Coin,payLine);
            if(radioLine.Length>0) Remark(x,ref y,column,Icon.Mast,radioLine);
            else if(prices.Contains(state.Clock.CurrentDay)) Remark(x,ref y,column,Icon.Mast,marketLine);
            for(int i=0;i<2;i++) if(errands[i].stand==Stand.Open) Remark(x,ref y,column,i==0 ? Icon.Sun : Icon.Moon,errands[i].line);
            y+=8;
            Rule(x,y,column);
            y+=10;
            var places=state.Grid.locations;
            // One size for all of these lines: the longest of them decides.
            if(measured!=column*Unit)
            {
                measured=column*Unit;
                about=17;
                foreach(var p in places) about=Fits(About(p.kind),about,column-48);
            }
            // With much to say above it the list goes on below the edge of the paper.
            float foot=Mathf.Min(H-30,Mathf.Max(paper.yMax,y+places.Length*46+44)),step=Mathf.Clamp((foot-44-y)/places.Length,46,60);
            for(int i=0;i<places.Length;i++,y+=step)
            {
                var r=new Rect(x-14,y,column+28,step-2);
                Press(10+i,r,out float lit);
                if(lit>.4f) touched=i;
                if(Event.current.type!=EventType.Repaint) continue;
                float on=Mathf.Max(lit,over==i ? 1 : 0);
                if(on>0) Round(r,10,Fade(Amber,.12f*on));
                var kind=places[i].kind;
                Sign(Of(kind),new Rect(x,r.center.y-15,30,30),Color.Lerp(Muted,Amber,on));
                string name=CampaignState.PlaceName(kind);
                Write(new Rect(x+48,r.y+3,300,28),name,Face.Strong,19,Pale);
                float at=x+54+Wide(name,Face.Strong,19);
                if((seen>>i&1)!=0) { Sign(Icon.Check,new Rect(at,r.y+6,18,18),Fade(Amber,.75f)); at+=24; }
                for(int q=0;q<2;q++) if(flagged[q]==i) { Sign(q==0 ? Icon.Sun : Icon.Moon,new Rect(at,r.y+5,20,20),Amber); at+=26; }
                for(int q=0;i<stock.Length && q<stock[i];q++,at+=11) Round(new Rect(at+1,r.y+12,7,7),3.5f,Fade(Amber,.85f));
                float from=Mathf.Max(x+200,at+10);
                Write(new Rect(from,r.y+4,x+column-from,26),Short(doings[i] ?? "",Face.Text,17,x+column-from),Face.Text,17,Amber,TextAnchor.UpperRight);
                Write(new Rect(x+48,r.y+27,column-48,26),About(kind),Face.Text,about,Muted);
            }
            Hint(x+column-Wide("Close",Face.Text,19)-56,foot-14,"E","Close");
            Sign(Icon.Check,new Rect(x,foot-24,20,20),Fade(Amber,.75f));
            Write(new Rect(x+30,foot-30,200,32),"You have been there.",Face.Text,17,Muted,TextAnchor.MiddleLeft);
            if(stocked)
            {
                Round(new Rect(x+216,foot-18,8,8),4,Fade(Amber,.85f));
                Write(new Rect(x+234,foot-30,200,32),"Something lies there.",Face.Text,17,Muted,TextAnchor.MiddleLeft);
            }
            if(Event.current.type==EventType.Repaint) over=touched;
        }

        static void Remark(float x,ref float y,float wide,Icon icon,string text)
        {
            Sign(icon,new Rect(x+8,y,28,28),Fade(Muted,.9f));
            y+=Mathf.Max(28,Para(x+68,y+1,wide-68,text,Face.Text,19,Pale))+10;
        }

        // Returns the place under the pointer.
        int Chart(Rect paper)
        {
            if(Event.current.type!=EventType.Repaint) return -1;
            float k=paper.width/1000;
            Vector2 On(Vector2 p) => paper.position+p*k;
            Image(paper,waterMap,new Color(.16f,.3f,.31f,.85f));
            int touched=-1;
            float near=46*k;
            for(int i=0;i<land.spots.Length;i++)
            {
                float d=(Mouse-On(land.spots[i])).magnitude;
                if(d<near) { near=d; touched=i; }
            }
            var cabin=On(land.spots[0]);
            for(int i=0;i<land.spots.Length;i++)
            {
                if(land.kinds[i]!=Kind.Danger) continue;
                var p=On(land.spots[i]);
                Image(new Rect(p.x-44*k,p.y-44*k,88*k,88*k),hatch,Fade(Stamp,.5f));
            }
            if(over>=0 && over<land.spots.Length && over!=0)
            {
                var p=On(land.spots[over]);
                Glow(p.x,p.y,74*k,74*k,Fade(Amber,.55f));
            }
            Image(paper,inkMap,Fade(Pencil,.94f));
            Image(new Rect(cabin.x-50*k,cabin.y-50*k,100*k,100*k),loop,Fade(Stamp,over==0 ? 1 : .8f));
            for(int i=0;i<home;i++) Round(new Rect(cabin.x+(i*11-home*5.5f+1.5f)*k,cabin.y+23*k,8*k,8*k),4*k,Stamp);
            for(int i=0;i<land.spots.Length;i++)
            {
                var box=picture.names[i];
                var r=new Rect(paper.x+box.x*k-30,paper.y+box.y*k,box.width*k+60,box.height*k);
                string name=CampaignState.PlaceName(land.kinds[i]);
                float size=(i<6 ? 24.4f : 21.2f)*k;
                Write(r,name,Face.Hand,size,Fade(Pencil,.96f),TextAnchor.MiddleCenter);
                if((seen>>i&1)==0 || i==0) continue;
                float half=Wide(name,Face.Hand,size)*.5f+3*k;
                Sign(Icon.Check,new Rect(r.center.x+(Before(i) ? -half-24*k : half),r.center.y-12*k,24*k,24*k),Fade(Stamp,.85f));
            }
            for(int i=0;i<stock.Length && i<turns.Length;i++)
                for(int q=0;q<stock[i];q++)
                {
                    var p=On(Dot(i,turns[i],q));
                    Glow(p.x,p.y,12*k,12*k,Fade(CampaignSkin.Paper,.95f));
                    Round(new Rect(p.x-4.5f*k,p.y-4.5f*k,9*k,9*k),4.5f*k,Ochre);
                }
            Rect Slip(Rect box)
            {
                var r=new Rect(paper.x+box.x*k,paper.y+box.y*k,box.width*k,box.height*k);
                Glow(r.center.x,r.center.y,r.width*.75f,r.height*.95f,Fade(CampaignSkin.Paper,.9f));
                return r;
            }
            Write(Slip(hereBox),hereLine,Face.Hand,19*k,Stamp,TextAnchor.MiddleCenter);
            for(int i=0;i<2;i++)
            {
                if(flags[i].width<=0) continue;
                if(flagged[i]<0)
                {
                    var p=On(target[i]);
                    Glow(p.x,p.y,24*k,24*k,Fade(CampaignSkin.Paper,.95f));
                    Sign(Icon.Cart,new Rect(p.x-14*k,p.y-14*k,28*k,28*k),Stamp);
                }
                var r=Slip(flags[i]);
                Sign(i==0 ? Icon.Sun : Icon.Moon,new Rect(r.x+3*k,r.center.y-13*k,26*k,26*k),Stamp);
                Write(new Rect(r.x+33*k,r.y,r.width-33*k,r.height),errands[i].pay,Face.Hand,20*k,Stamp,TextAnchor.MiddleLeft);
            }
            var n=On(picture.north);
            Write(new Rect(n.x-40,n.y-62*k,80,32*k),"N",Face.Hand,20*k,Fade(Pencil,.95f),TextAnchor.MiddleCenter);
            var b=On(picture.ruler);
            Write(new Rect(b.x,b.y-36*k,picture.bar*k,28*k),"200 m",Face.Hand,17*k,Fade(Pencil,.95f),TextAnchor.MiddleCenter);
            return touched;
        }
    }
}
