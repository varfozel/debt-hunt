using System;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Where the words of the map go, so that every name stands at its own sign and nothing lies on anything else, in any forest.
    // Names and the bows of dots choose their places together: each one takes the best place left to it, again and again, from a few
    // different beginnings. Only numbers, so that a worker thread and a console check can run it.
    internal sealed class MapLayout
    {
        internal const float Edge=52;                                   // the rim of the paper, of 1000
        const int Turns=24,Bows=32,Starts=36;
        static readonly float[] rings={2,9,18,30,44};

        internal readonly Vector2[] signs;                              // where the signs are drawn. Two that stand on each other move apart
        internal readonly Rect[] names;                                 // room for the name and the check behind or before it
        internal readonly bool[] before;                                // the check stands before the name
        internal readonly float[] turns;                                // the middle of the bow of dots
        internal readonly int[] most;
        internal readonly List<Rect> filled=new();
        readonly Vector2[] road;
        readonly Func<Vector2,bool> wet;

        internal const float CheckWide=28,NameTall=28;

        // How far the sign of a place goes. The cabin wears a ring.
        internal static float Girth(int i) => i==0 ? 44 : i<6 ? 26 : 22;
        internal static float Size(int i) => i<6 ? 24.4f : 21.2f;

        internal MapLayout(Vector2[] spots,float[] wide,int[] dots,Vector2[] road,Func<Vector2,bool> wet)
        {
            int n=spots.Length;
            signs=Spread(spots);
            most=dots;
            names=new Rect[n];
            before=new bool[n];
            turns=new float[n];
            this.road=road;
            this.wet=wet;
            Settle(wide);
        }

        // The small places give way, the cabin and the big ones stay where they are.
        static Vector2[] Spread(Vector2[] spots)
        {
            var p=(Vector2[])spots.Clone();
            for(int round=0;round<60;round++)
            {
                bool moved=false;
                for(int i=6;i<p.Length;i++)
                    for(int j=0;j<p.Length;j++)
                    {
                        if(i==j) continue;
                        var way=p[i]-p[j];
                        float d=way.magnitude,need=j==0 ? 64 : Girth(i)+Girth(j)+3;
                        if(d>=need) continue;
                        if(d<.1f) way=new Vector2(1,.3f*i);
                        p[i]+=way.normalized*((need-d)*(j<6 ? 1 : .5f)+.1f);
                        moved=true;
                    }
                if(!moved) break;
            }
            for(int i=6;i<p.Length;i++) p[i]=new Vector2(Mathf.Clamp(p[i].x,Edge+22,978-Edge),Mathf.Clamp(p[i].y,Edge+22,978-Edge));
            return p;
        }

        internal static float Shared(Rect a,Rect b) => Mathf.Max(0,Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin))*
            Mathf.Max(0,Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin));
        internal static float Apart(Rect r,Vector2 p) => Apart(r,new Rect(p.x,p.y,0,0));
        static float Apart(Rect a,Rect b)
        {
            float x=Mathf.Max(0,Mathf.Max(a.xMin-b.xMax,b.xMin-a.xMax)),y=Mathf.Max(0,Mathf.Max(a.yMin-b.yMax,b.yMin-a.yMax));
            return Mathf.Sqrt(x*x+y*y);
        }

        // A box that touches the circle of this radius around a point, seen from there in this direction.
        static Rect Around(Vector2 p,float turn,float reach,float wide,float tall)
        {
            float x=Mathf.Cos(turn),y=Mathf.Sin(turn),t=reach;
            for(;t<500;t+=1.5f)
            {
                float dx=Mathf.Max(0,Mathf.Abs(x)*t-wide*.5f),dy=Mathf.Max(0,Mathf.Abs(y)*t-tall*.5f);
                if(dx*dx+dy*dy>=reach*reach) break;
            }
            return new Rect(p.x+x*t-wide*.5f,p.y+y*t-tall*.5f,wide,tall);
        }

        // What a box costs by itself: far from its own sign, near to another one, over a road or the water, out of the paper.
        float Alone(Rect box,int own,Vector2 p,float reach)
        {
            float mine=Mathf.Max(0,Apart(box,p)-reach),cost=mine*1.5f;
            if(box.xMin<Edge-8 || box.xMax>1008-Edge || box.yMin<Edge-8 || box.yMax>1008-Edge) cost+=6000;
            for(int j=0;j<signs.Length;j++)
            {
                float room=Apart(box,signs[j])-Girth(j);
                if(room<0) cost+=2500-room*60;
                if(j!=own && room<mine+9) cost+=(mine+9-room)*22+(room<mine ? 400 : 0);
            }
            foreach(var q in road) if(box.Contains(q)) cost+=4;
            for(int q=0;q<=4;q++) if(wet!=null && wet(new Vector2(Mathf.Lerp(box.xMin,box.xMax,q/4f),box.center.y))) cost+=5;
            return cost;
        }

        internal Vector2 Dot(int i,float turn,int q,int count)
        {
            float a=turn+(q-(count-1)*.5f)*(i<6 ? .36f : .42f);
            return signs[i]+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(Girth(i)+7);
        }

        void Settle(float[] wide)
        {
            int n=signs.Length,all=Turns*rings.Length;
            var box=new Rect[n,all];
            var alone=new float[n,all];
            for(int i=0;i<n;i++)
                for(int k=0;k<all;k++)
                {
                    float turn=k%Turns*2*Mathf.PI/Turns;
                    box[i,k]=Around(signs[i],turn,Girth(i)+rings[k/Turns],wide[i]+(i==0 ? 0 : CheckWide),NameTall);
                    // Below its sign a name reads best, then above it, then to the right.
                    alone[i,k]=Alone(box[i,k],i,signs[i],Girth(i))+6*(1-Mathf.Sin(turn))+(Mathf.Sin(turn)<.9f && Mathf.Sin(turn)>-.9f ? Mathf.Cos(turn)>0 ? 4 : 9 : 0);
                }
            var bow=new float[n,Bows];
            var dots=new Vector2[n,Bows][];
            for(int i=0;i<n;i++)
                for(int k=0;k<Bows && most[i]>0;k++)
                {
                    var at=dots[i,k]=new Vector2[most[i]];
                    for(int q=0;q<at.Length;q++)
                    {
                        var p=at[q]=Dot(i,k*2*Mathf.PI/Bows,q,at.Length);
                        if(p.x<Edge || p.y<Edge || p.x>1000-Edge || p.y>1000-Edge) bow[i,k]+=3000;
                        for(int j=0;j<n;j++) if(j!=i) bow[i,k]+=Mathf.Max(0,Girth(j)+9-(signs[j]-p).magnitude)*60;
                    }
                }
            float Both(Rect a,Rect b)
            {
                float s=Shared(new Rect(a.x-2,a.y-1,a.width+4,a.height+2),b);
                return s>0 ? 700+s*4 : 0;
            }
            float Dotted(Rect a,Vector2[] at)
            {
                float sum=0;
                if(at!=null) foreach(var p in at) { float d=Apart(a,p); if(d<9) sum+=250+(9-d)*30; }
                return sum;
            }
            float Mixed(Vector2[] a,Vector2[] b)
            {
                float sum=0;
                if(a!=null && b!=null) foreach(var p in a) foreach(var q in b) sum+=Mathf.Max(0,24-(p-q).magnitude)*8;
                return sum;
            }
            float least=float.MaxValue;
            int[] name=new int[n],arc=new int[n],bestName=null,bestArc=null;
            var rng=new System.Random(7);
            for(int start=0;start<Starts;start++)
            {
                for(int i=0;i<n;i++) { name[i]=start==0 ? Turns/4 : rng.Next(all); arc[i]=start==0 ? Bows*3/4 : rng.Next(Bows); }
                float total=0;
                for(int sweep=0;sweep<9;sweep++)
                {
                    bool moved=false;
                    total=0;
                    for(int i=0;i<n;i++)
                    {
                        float low=float.MaxValue;
                        int had=name[i],to=had;
                        for(int k=0;k<all;k++)
                        {
                            float cost=alone[i,k];
                            for(int j=0;j<n && cost<low;j++)
                            {
                                if(j!=i) cost+=Both(box[i,k],box[j,name[j]]);
                                cost+=Dotted(box[i,k],dots[j,arc[j]]);
                            }
                            if(cost<low) { low=cost; to=k; }
                        }
                        name[i]=to;
                        moved|=to!=had;
                        total+=low;
                        if(most[i]<=0) continue;
                        low=float.MaxValue;
                        to=had=arc[i];
                        for(int k=0;k<Bows;k++)
                        {
                            float cost=bow[i,k];
                            for(int j=0;j<n && cost<low;j++)
                            {
                                cost+=Dotted(box[j,name[j]],dots[i,k]);
                                if(j!=i) cost+=Mixed(dots[i,k],dots[j,arc[j]]);
                            }
                            if(cost<low) { low=cost; to=k; }
                        }
                        arc[i]=to;
                        moved|=to!=had;
                        total+=low;
                    }
                    if(!moved) break;
                }
                if(total>=least) continue;
                least=total;
                bestName=(int[])name.Clone();
                bestArc=(int[])arc.Clone();
            }
            for(int i=0;i<n;i++)
            {
                names[i]=box[i,bestName[i]];
                before[i]=i!=0 && names[i].center.x<signs[i].x-20 && names[i].xMax<=signs[i].x;
                turns[i]=bestArc[i]*2*Mathf.PI/Bows;
            }
        }

        // Far from its sign, or as close to another one: a pencil line leads from the name to what it belongs to.
        internal bool Led(int i)
        {
            float mine=Apart(names[i],signs[i])-Girth(i);
            if(mine>14) return true;
            for(int j=0;j<signs.Length;j++) if(j!=i && Apart(names[i],signs[j])-Girth(j)<mine+3) return true;
            return false;
        }

        // The words alone, without the room for the check.
        internal Rect Words(int i)
        {
            var r=names[i];
            float check=i==0 ? 0 : CheckWide;
            return new Rect(r.x+(before[i] ? check : 0),r.y,r.width-check,r.height);
        }

        // --- what comes and goes over the finished map: the red words. The dots are there first. ---------

        internal void Begin(int[] stock)
        {
            filled.Clear();
            for(int i=0;i<signs.Length && i<stock.Length;i++)
                for(int q=0;q<stock[i];q++) { var p=Dot(i,turns[i],q,stock[i]); filled.Add(new Rect(p.x-7,p.y-7,14,14)); }
        }

        // Room for a few red words: beside the name, or around the sign, close to it or a little farther off.
        internal Rect Beside(int own,Vector2 p,float reach,float wide,float tall)
        {
            var best=new Rect();
            float least=float.MaxValue;
            for(int i=own<0 ? 4 : 0;i<4+Turns*rings.Length;i++)
            {
                Rect box;
                float cost;
                if(i<4)
                {
                    var name=names[own];
                    var at=i switch
                    {
                        0 => new Vector2(name.center.x,name.yMax+tall*.5f),1 => new Vector2(name.xMax+wide*.5f+3,name.center.y),
                        2 => new Vector2(name.center.x,name.yMin-tall*.5f),_ => new Vector2(name.xMin-wide*.5f-3,name.center.y)
                    };
                    box=new Rect(at.x-wide*.5f,at.y-tall*.5f,wide,tall);
                    // Beside its name it cannot be mistaken, however far the sign is.
                    cost=Alone(box,own,p,Mathf.Max(reach,Apart(box,p)))+i;
                }
                else
                {
                    int k=i-4;
                    box=Around(p,k%Turns*2*Mathf.PI/Turns,reach+rings[k/Turns],wide,tall);
                    cost=Alone(box,own,p,reach)+3;
                }
                foreach(var f in filled) { float s=Shared(box,f); if(s>0) cost+=500+s*4; }
                for(int j=0;j<names.Length;j++)
                {
                    float s=Shared(box,names[j]);
                    if(s>0) cost+=700+s*4;
                    else if(j!=own) cost+=Mathf.Max(0,10-Apart(box,names[j]))*3;
                }
                if(cost<least) { least=cost; best=box; }
            }
            filled.Add(best);
            return best;
        }

        // For the check: everything that lies on something else, in words.
        internal List<string> Faults(int[] stock,Rect[] red)
        {
            var bad=new List<string>();
            int n=signs.Length;
            for(int i=0;i<n;i++)
            {
                var r=names[i];
                if(r.xMin<Edge-8 || r.xMax>1008-Edge || r.yMin<Edge-8 || r.yMax>1008-Edge) bad.Add($"name {i} leaves the paper");
                float mine=Apart(r,signs[i])-Girth(i);
                for(int j=0;j<n;j++)
                {
                    float room=Apart(r,signs[j])-Girth(j);
                    if(room<-1) bad.Add($"name {i} on sign {j}");
                    if(j!=i && room<mine && !Led(i)) bad.Add($"name {i} is nearer to sign {j}");
                    if(j<i && Shared(r,names[j])>0) bad.Add($"name {i} on name {j}");
                    if(j<i && (signs[i]-signs[j]).magnitude<(j==0 ? 60 : Girth(i)+Girth(j)-4)) bad.Add($"sign {i} on sign {j}");
                }
                for(int q=0;q<stock[i];q++)
                {
                    var p=Dot(i,turns[i],q,stock[i]);
                    for(int j=0;j<n;j++)
                    {
                        if(Apart(names[j],p)<5) bad.Add($"dot of {i} on name {j}");
                        if(j!=i && (signs[j]-p).magnitude<Girth(j)+4) bad.Add($"dot of {i} on sign {j}");
                    }
                }
            }
            for(int i=0;i<red.Length;i++)
            {
                if(red[i].width<=0) continue;
                for(int j=0;j<n;j++)
                {
                    if(Shared(red[i],names[j])>0) bad.Add($"red words {i} on name {j}");
                    if(Apart(red[i],signs[j])<Girth(j)-1) bad.Add($"red words {i} on sign {j}");
                    for(int q=0;q<stock[j];q++) if(Apart(red[i],Dot(j,turns[j],q,stock[j]))<4) bad.Add($"red words {i} on a dot of {j}");
                }
                for(int j=0;j<i;j++) if(Shared(red[i],red[j])>0) bad.Add($"red words {i} on {j}");
            }
            return bad;
        }
    }
}
