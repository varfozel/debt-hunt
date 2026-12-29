using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

namespace DebtHunt.World
{
    // Drawing without assets: strokes on a sheet of coverage, line icons, paper.
    // Every texture is white with a shape in its alpha and gets its colour on the screen. That way the linear colour space
    // of the project cannot change a tone, and one shape serves every state of a button.
    internal static partial class CampaignSkin
    {
        // Coverage from 0 to 1, first row on top. Filled on any thread, turned into a texture on the main one.
        internal sealed class Stencil
        {
            internal readonly int w,h;
            internal readonly float[] a;
            internal Stencil(int w,int h) { this.w=w; this.h=h; a=new float[w*h]; }

            // Radius and strength run from one end to the other. Overlaps never get darker than the darkest stroke.
            internal void Stroke(float x0,float y0,float x1,float y1,float r0,float r1,float ink0=1,float ink1=-1)
            {
                if(ink1<0) ink1=ink0;
                float r=Mathf.Max(r0,r1)+1,dx=x1-x0,dy=y1-y0,len=dx*dx+dy*dy;
                int ax=Mathf.Max(0,(int)(Mathf.Min(x0,x1)-r)),bx=Mathf.Min(w-1,(int)(Mathf.Max(x0,x1)+r));
                int ay=Mathf.Max(0,(int)(Mathf.Min(y0,y1)-r)),by=Mathf.Min(h-1,(int)(Mathf.Max(y0,y1)+r));
                for(int y=ay;y<=by;y++)
                    for(int x=ax;x<=bx;x++)
                    {
                        float px=x+.5f-x0,py=y+.5f-y0;
                        float t=len>0 ? Mathf.Clamp01((px*dx+py*dy)/len) : 0;
                        float ex=px-t*dx,ey=py-t*dy;
                        float c=r0+(r1-r0)*t-Mathf.Sqrt(ex*ex+ey*ey)+.5f;
                        if(c<=0) continue;
                        c=Mathf.Min(1,c)*(ink0+(ink1-ink0)*t);
                        int k=y*w+x;
                        if(c>a[k]) a[k]=c;
                    }
            }

            // An eraser with the shape of a stroke.
            internal void Cut(float x0,float y0,float x1,float y1,float r)
            {
                float dx=x1-x0,dy=y1-y0,len=dx*dx+dy*dy;
                int ax=Mathf.Max(0,(int)(Mathf.Min(x0,x1)-r-1)),bx=Mathf.Min(w-1,(int)(Mathf.Max(x0,x1)+r+1));
                int ay=Mathf.Max(0,(int)(Mathf.Min(y0,y1)-r-1)),by=Mathf.Min(h-1,(int)(Mathf.Max(y0,y1)+r+1));
                for(int y=ay;y<=by;y++)
                    for(int x=ax;x<=bx;x++)
                    {
                        float px=x+.5f-x0,py=y+.5f-y0,t=len>0 ? Mathf.Clamp01((px*dx+py*dy)/len) : 0;
                        float ex=px-t*dx,ey=py-t*dy;
                        a[y*w+x]=Mathf.Min(a[y*w+x],Mathf.Clamp01(Mathf.Sqrt(ex*ex+ey*ey)-r+.5f));
                    }
            }

            // One row of a silhouette.
            internal void Span(int y,float x0,float x1,float ink=1)
            {
                if(y<0 || y>=h || x1<=x0) return;
                int ax=Mathf.Max(0,(int)x0),bx=Mathf.Min(w-1,(int)x1);
                for(int x=ax;x<=bx;x++)
                {
                    float c=(Mathf.Min(x+1,x1)-Mathf.Max(x,x0))*ink;
                    int k=y*w+x;
                    if(c>a[k]) a[k]=c;
                }
            }

            internal void Shape(Vector2[] corners,float ink=1)
            {
                float low=float.MaxValue,high=float.MinValue;
                foreach(var p in corners) { low=Mathf.Min(low,p.y); high=Mathf.Max(high,p.y); }
                for(int y=Mathf.Max(0,(int)low);y<=Mathf.Min(h-1,(int)high);y++)
                {
                    float at=y+.5f,x0=float.MaxValue,x1=float.MinValue;
                    for(int i=0;i<corners.Length;i++)
                    {
                        var p=corners[i];
                        var q=corners[(i+1)%corners.Length];
                        if(p.y>at==q.y>at) continue;
                        float x=p.x+(at-p.y)/(q.y-p.y)*(q.x-p.x);
                        x0=Mathf.Min(x0,x); x1=Mathf.Max(x1,x);
                    }
                    Span(y,x0,x1,ink);
                }
            }

            // Takes ink away, softly at the rim: a clean spot for a name or a house.
            internal void Clear(float x,float y,float rx,float ry,float rim,float left=0)
            {
                for(int j=Mathf.Max(0,(int)(y-ry-rim));j<=Mathf.Min(h-1,(int)(y+ry+rim));j++)
                    for(int i=Mathf.Max(0,(int)(x-rx-rim));i<=Mathf.Min(w-1,(int)(x+rx+rim));i++)
                    {
                        float ex=Mathf.Max(0,Mathf.Abs(i+.5f-x)-rx),ey=Mathf.Max(0,Mathf.Abs(j+.5f-y)-ry);
                        float t=Mathf.Clamp01(Mathf.Sqrt(ex*ex+ey*ey)/rim);
                        a[j*w+i]*=Mathf.Lerp(left,1,t*t*(3-2*t));
                    }
            }

            internal Color32[] Pixels()
            {
                var px=new Color32[w*h];
                for(int y=0;y<h;y++)
                    for(int x=0;x<w;x++)
                        px[(h-1-y)*w+x]=new Color32(255,255,255,(byte)(Mathf.Clamp01(a[y*w+x])*255+.5f));
                return px;
            }
        }

        internal static Texture2D Bake(int w,int h,Color32[] px,bool repeat=false,bool small=false)
        {
            var t=new Texture2D(w,h,TextureFormat.RGBA32,small)
            {
                name="Menu",hideFlags=HideFlags.HideAndDontSave,filterMode=small ? FilterMode.Trilinear : FilterMode.Bilinear,
                wrapMode=repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp
            };
            t.SetPixels32(px);
            t.Apply(small,true);
            return t;
        }
        internal static Texture2D Bake(Stencil s,bool repeat=false,bool small=false) => Bake(s.w,s.h,s.Pixels(),repeat,small);

        // --- noise ------------------------------------------------------------------------------

        static float Hash(int x,int y,int seed)
        {
            unchecked
            {
                uint n=(uint)x*374761393u+(uint)y*668265263u+(uint)seed*2246822519u;
                n=(n^(n>>13))*1274126177u;
                return ((n^(n>>16))&0xffffff)/16777215f;
            }
        }

        // Smooth noise from 0 to 1. With a period it repeats without a seam.
        internal static float Noise(float x,float y,int seed,int wrapX=0,int wrapY=0)
        {
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float fx=x-ix,fy=y-iy;
            fx=fx*fx*(3-2*fx); fy=fy*fy*(3-2*fy);
            int X(int v) => wrapX>0 ? ((v%wrapX)+wrapX)%wrapX : v;
            int Y(int v) => wrapY>0 ? ((v%wrapY)+wrapY)%wrapY : v;
            float a=Hash(X(ix),Y(iy),seed),b=Hash(X(ix+1),Y(iy),seed),c=Hash(X(ix),Y(iy+1),seed),d=Hash(X(ix+1),Y(iy+1),seed);
            return Mathf.Lerp(Mathf.Lerp(a,b,fx),Mathf.Lerp(c,d,fx),fy);
        }

        // --- icons ------------------------------------------------------------------------------

        internal enum Icon
        {
            None, Friends, Back, Dice, Trash, Lock, Check, Cross, Left, Right, Tree, Moon, Fog, Rain, Drop, Paw, Coin,
            Boots, Lamp, Can, Mushroom, Kit, Wolf, Note, Mic, Sound, Skull, Truck, House, Saw, Mast, Homes, Crate, Den,
            Tower, Fire, Stall, Axe, Person, Ear, Road,
            Sun, Trap, Braces, Tins, Flood, Atlas, Safe, Swap, Cart, Pot, Bell, Bolt, Lantern, Phones,
            Drill, Iron, Loupe, Backpack
        }

        // Paths on a grid of 24: M move, L line, C curve, O circle (x y r), D dot (x y r), Z close.
        static readonly string[] paths=
        {
            "",
            "O 9 8 3.4 M 3 19.5 C 3 15.5 5.7 13.8 9 13.8 C 12.3 13.8 15 15.5 15 19.5 M 15.6 4.8 C 17.5 5.2 18.7 6.5 18.7 8.1 C 18.7 9.8 17.5 11 15.8 11.4 M 17.4 14.2 C 19.7 14.9 21 16.6 21 19.5",
            "M 19 12 L 5 12 M 11 6 L 5 12 L 11 18",
            "M 6.5 4 L 17.5 4 C 19 4 20 5 20 6.5 L 20 17.5 C 20 19 19 20 17.5 20 L 6.5 20 C 5 20 4 19 4 17.5 L 4 6.5 C 4 5 5 4 6.5 4 Z D 8.4 8.4 1.35 D 15.6 8.4 1.35 D 12 12 1.35 D 8.4 15.6 1.35 D 15.6 15.6 1.35",
            "M 4.5 7 L 19.5 7 M 9 7 L 9 4.5 L 15 4.5 L 15 7 M 6.5 7 L 7.3 20 L 16.7 20 L 17.5 7 M 10.3 10.5 L 10.5 16.5 M 13.7 10.5 L 13.5 16.5",
            "M 6 11 L 18 11 L 18 20 L 6 20 Z M 8.5 11 L 8.5 8 C 8.5 5.8 10 4.5 12 4.5 C 14 4.5 15.5 5.8 15.5 8 L 15.5 11",
            "M 5 12.5 L 10 17.5 L 19.5 7",
            "M 6 6 L 18 18 M 18 6 L 6 18",
            "M 14.5 6 L 8.5 12 L 14.5 18",
            "M 9.5 6 L 15.5 12 L 9.5 18",
            "M 12 2.8 L 7.8 8.8 L 10 8.8 L 6 14 L 8.8 14 L 4.5 19 L 19.5 19 L 15.2 14 L 18 14 L 14 8.8 L 16.2 8.8 Z M 12 19 L 12 21.8",
            "M 19.5 14.2 C 18.4 14.7 17.3 15 16 15 C 11.9 15 9 12.1 9 8 C 9 6.6 9.3 5.4 9.9 4.3 C 6.4 5.3 4 8.4 4 12 C 4 16.6 7.6 20 12 20 C 15.5 20 18.4 17.7 19.5 14.2 Z",
            "M 4 8 C 6 6.4 8 6.4 10 8 C 12 9.6 14 9.6 16 8 C 17.4 6.9 18.7 6.6 20 7.2 M 4 12.5 C 6 10.9 8 10.9 10 12.5 C 12 14.1 14 14.1 16 12.5 C 17.4 11.4 18.7 11.1 20 11.7 M 4 17 C 6 15.4 8 15.4 10 17 C 12 18.6 14 18.6 16 17 C 17.4 15.9 18.7 15.6 20 16.2",
            "M 7.5 14 C 5.3 14 3.8 12.6 3.8 10.7 C 3.8 8.9 5.2 7.6 7 7.5 C 7.7 5.4 9.6 4 12 4 C 15 4 17.2 6 17.5 8.7 C 19.2 8.9 20.3 10 20.3 11.4 C 20.3 12.9 19.1 14 17.4 14 Z M 8.5 17 L 7.5 20 M 12.5 17 L 11.5 20 M 16.5 17 L 15.5 20",
            "M 12 3.6 C 14.8 7.4 18 10.9 18 14.4 C 18 17.8 15.4 20.2 12 20.2 C 8.6 20.2 6 17.8 6 14.4 C 6 10.9 9.2 7.4 12 3.6 Z M 9.2 14.6 C 9.3 16.1 10.4 17.2 11.9 17.3",
            "M 12 12.2 C 14.6 12.2 17 15 17 17.2 C 17 19 15.6 19.8 14.2 19.6 C 13.2 19.4 12.7 19.2 12 19.2 C 11.3 19.2 10.8 19.4 9.8 19.6 C 8.4 19.8 7 19 7 17.2 C 7 15 9.4 12.2 12 12.2 Z O 5.4 11.6 1.6 O 9.3 6.8 1.8 O 14.7 6.8 1.8 O 18.6 11.6 1.6",
            "O 12 12 8.4 M 12 7 L 12 17 M 14.9 9.3 C 14.2 8.4 13.2 8 12 8 C 10.4 8 9.2 8.8 9.2 10 C 9.2 11.4 10.4 11.8 12 12 C 13.7 12.2 14.9 12.7 14.9 14.1 C 14.9 15.3 13.6 16 12 16 C 10.7 16 9.7 15.6 9 14.7",
            "M 7 3.5 L 14 3.5 L 14 11.5 C 14 13.2 15.4 13.9 17 14.3 C 19 14.8 20.2 15.9 20.2 17.6 L 20.2 19.8 L 7 19.8 Z M 7 16.8 L 20 16.8 M 14 7.6 L 11 7.6 M 14 10.8 L 11 10.8",
            "M 3.5 10 L 11 10 L 14.5 7 L 14.5 17 L 11 14 L 3.5 14 Z M 17.5 8 L 20.5 6 M 18 12 L 21.3 12 M 17.5 16 L 20.5 18",
            "M 6 7 L 14 7 L 18 10.5 L 18 20 L 6 20 Z M 8.5 7 L 8.5 4 L 13 4 L 13 7 M 16 8.6 L 18.4 6 M 9 11.5 L 15 17 M 15 11.5 L 9 17",
            "M 4 12.5 C 4 7.8 7.4 4.5 12 4.5 C 16.6 4.5 20 7.8 20 12.5 C 20 13.4 19.4 13.8 18.6 13.8 L 5.4 13.8 C 4.6 13.8 4 13.4 4 12.5 Z M 9.6 13.8 C 9.9 16 9.6 17.6 9 19.8 L 15 19.8 C 14.4 17.6 14.1 16 14.4 13.8 D 9 9 1 D 13.4 7.8 1 D 15.8 10.8 1",
            "M 4 8 L 20 8 L 20 19 L 4 19 Z M 9 8 L 9 5 L 15 5 L 15 8 M 12 10.7 L 12 16.3 M 9.2 13.5 L 14.8 13.5",
            "M 4.5 3.2 L 8.6 7.4 L 12 6.4 L 15.4 7.4 L 19.5 3.2 L 19.5 11 L 17 15 L 13.7 20.5 L 10.3 20.5 L 7 15 L 4.5 11 Z M 7.8 11.2 L 10.2 12.7 M 16.2 11.2 L 13.8 12.7 M 10.6 17.2 L 13.4 17.2 L 12 18.8 Z",
            "M 6 3.5 L 14.5 3.5 L 18.5 7.5 L 18.5 20.5 L 6 20.5 Z M 14.5 3.5 L 14.5 7.5 L 18.5 7.5 M 9 11.5 L 15.5 11.5 M 9 14.5 L 15.5 14.5 M 9 17.5 L 13 17.5",
            "M 12 3.5 C 13.7 3.5 15 4.8 15 6.5 L 15 11 C 15 12.7 13.7 14 12 14 C 10.3 14 9 12.7 9 11 L 9 6.5 C 9 4.8 10.3 3.5 12 3.5 Z M 5.8 10.5 C 5.8 14.4 8.4 17 12 17 C 15.6 17 18.2 14.4 18.2 10.5 M 12 17 L 12 20.5 M 8.8 20.5 L 15.2 20.5",
            "M 4 9.5 L 8 9.5 L 12.5 5.5 L 12.5 18.5 L 8 14.5 L 4 14.5 Z M 15.5 9 C 16.8 10.6 16.8 13.4 15.5 15 M 18 6.5 C 20.8 9.6 20.8 14.4 18 17.5",
            "M 12 3.5 C 7.3 3.5 4.5 6.6 4.5 10.6 C 4.5 13.2 5.7 15 7.5 16 L 7.5 19.8 L 16.5 19.8 L 16.5 16 C 18.3 15 19.5 13.2 19.5 10.6 C 19.5 6.6 16.7 3.5 12 3.5 Z O 9 11 1.7 O 15 11 1.7 M 10.5 19.8 L 10.5 17.2 M 13.5 19.8 L 13.5 17.2",
            "M 9.6 16.8 L 13.5 16.8 L 13.5 6.5 L 3 6.5 L 3 16.8 L 4.8 16.8 M 13.5 9.5 L 17.5 9.5 L 21 13 L 21 16.8 L 19.6 16.8 O 7.2 17.2 2.3 O 17.2 17.2 2.3 M 13.5 16.8 L 14.9 16.8",
            "M 3.5 11.5 L 12 4.5 L 20.5 11.5 M 6 9.8 L 6 19.5 L 18 19.5 L 18 9.8 M 10 19.5 L 10 14 L 14 14 L 14 19.5",
            "",
            "M 12 8 L 7.8 20.5 M 12 8 L 16.2 20.5 M 9.4 15.8 L 14.6 15.8 M 10.6 12 L 13.4 12 O 12 6 1.5 M 8.3 2.8 C 6.8 4.6 6.8 7.4 8.3 9.2 M 15.7 2.8 C 17.2 4.6 17.2 7.4 15.7 9.2",
            "M 2.5 12.5 L 8 8 L 13.5 12.5 M 4 11.5 L 4 19.5 L 20 19.5 L 20 8.5 M 12 11.5 L 12 19.5 M 11.3 8.7 L 16 5 L 21.7 9.6 M 7 19.5 L 7 15.5 L 9.2 15.5 L 9.2 19.5 M 15 12.5 L 17 12.5",
            "M 4 6 L 20 6 L 20 19 L 4 19 Z M 4 9.8 L 20 9.8 M 4 15.2 L 20 15.2 M 9 6 L 9 19 M 15 6 L 15 19",
            "M 3 19.5 C 3 11 6.5 5 12 5 C 17.5 5 21 11 21 19.5 M 8 19.5 C 8 14 9.5 11.5 12 11.5 C 14.5 11.5 16 14 16 19.5 M 2 19.5 L 22 19.5",
            "M 7 9.2 L 17 9.2 L 17 5.6 L 7 5.6 Z M 5.8 3.4 L 18.2 3.4 M 8.6 9.2 L 6.4 20.5 M 15.4 9.2 L 17.6 20.5 M 8 12.6 L 16.8 17 M 16 12.6 L 7.2 17",
            "M 12 3 C 13 6.2 16.8 8.4 16.8 12.8 C 16.8 15.8 14.7 17.6 12 17.6 C 9.3 17.6 7.2 15.8 7.2 13 C 7.2 11.2 8 9.8 9 8.8 C 9.3 10.2 10 10.8 10.8 11 C 10.4 8.2 10.7 5.6 12 3 Z M 4.8 21 L 19.2 18.6 M 4.8 18.6 L 19.2 21",
            "M 3.2 9.5 L 6 4.8 L 18 4.8 L 20.8 9.5 Z M 5 9.5 L 5 20 M 19 9.5 L 19 20 M 5 14.8 L 19 14.8",
            "M 5.5 20.5 L 15 7 M 11.8 5.2 C 14 4.6 16.6 3.8 18 3.4 C 20 5.8 20.6 8.8 20 11.8 L 15.8 8.6 Z",
            "O 12 8 3.8 M 4.8 20 C 4.8 15.8 7.8 13.9 12 13.9 C 16.2 13.9 19.2 15.8 19.2 20",
            "M 7 10 C 7 6.3 9 4 12.2 4 C 15.6 4 17.8 6.5 17.8 9.7 C 17.8 13.2 15 14 14.3 16.5 C 13.8 18.6 12.9 20 11 20 C 9.2 20 8.2 18.9 8 17.3 M 10 10 C 10 8.2 10.9 7.2 12.3 7.2 C 13.8 7.2 14.7 8.3 14.7 9.7 C 14.7 11.4 13.2 11.7 12.6 13.2",
            "M 9 4 L 5 20 M 15 4 L 19 20 M 12 5 L 12 8 M 12 11 L 12 14 M 12 17 L 12 20",
            "O 12 12 4 M 12 3 L 12 5.2 M 12 18.8 L 12 21 M 3 12 L 5.2 12 M 18.8 12 L 21 12 M 5.6 5.6 L 7.2 7.2 M 16.8 16.8 L 18.4 18.4 M 18.4 5.6 L 16.8 7.2 M 7.2 16.8 L 5.6 18.4",
            "M 3.4 19.4 L 20.6 19.4 M 6 19.4 C 2.4 15 2.8 8.6 7.5 5 L 9.8 8.4 L 5 9.2 L 8.6 12.2 L 4 12.8 L 8 15.6 L 4.6 16.4 M 18 19.4 C 21.6 15 21.2 8.6 16.5 5 L 14.2 8.4 L 19 9.2 L 15.4 12.2 L 20 12.8 L 16 15.6 L 19.4 16.4 M 10 19.4 L 10 17.4 L 14 17.4 L 14 19.4",
            "M 6.8 3.4 L 17.2 3.4 L 17.2 20.6 L 6.8 20.6 Z M 3.2 8.4 L 20.8 8.4 M 3.2 15.6 L 20.8 15.6 M 3.2 6.6 L 3.2 10.2 M 20.8 6.6 L 20.8 10.2 M 3.2 13.8 L 3.2 17.4 M 20.8 13.8 L 20.8 17.4",
            "M 2 5 C 7.5 7.6 16.5 7.6 22 5 M 7.6 6.6 L 7.6 9.6 M 4.8 9.6 L 10.4 9.6 L 10.4 16.4 L 4.8 16.4 Z M 4.8 11.8 L 10.4 11.8 M 16.4 6.6 L 16.4 13 M 13.6 13 L 19.2 13 L 19.2 19.8 L 13.6 19.8 Z M 13.6 15.2 L 19.2 15.2",
            "M 4 21 L 10 21 M 7 21 L 7 6.4 C 7 4.6 8.2 3.4 10 3.4 L 14 3.4 M 10.6 7.6 C 10.6 5 12 3.4 14.4 3.4 C 16.8 3.4 18.2 5 18.2 7.6 Z M 11.2 10.8 L 9.8 15.2 M 14.4 11 L 14.4 16.6 M 17.6 10.8 L 19 15.2",
            "M 3.4 6.6 L 9 4.4 L 15 6.6 L 20.6 4.4 L 20.6 17.4 L 15 19.6 L 9 17.4 L 3.4 19.6 Z M 9 4.4 L 9 17.4 M 15 6.6 L 15 19.6 M 16.6 9.8 L 19 12.2 M 19 9.8 L 16.6 12.2",
            "M 4 3.8 L 20 3.8 L 20 18.6 L 4 18.6 Z O 11 11.2 3.7 M 11 11.2 L 13 8.8 M 17.2 8.6 L 17.2 13.8 M 6.6 18.6 L 6.6 20.8 M 17.4 18.6 L 17.4 20.8",
            "M 4 8.6 L 19.6 8.6 M 16 5 L 19.6 8.6 L 16 12.2 M 20 15.8 L 4.4 15.8 M 8 12.2 L 4.4 15.8 L 8 19.4",
            "M 7 8 L 21 8 L 19.4 14.4 L 8.4 14.4 Z M 7 8 L 2.4 5.4 O 13.6 17.6 2.9",
            "M 5 9.8 L 19 9.8 L 18.2 17.6 C 18 19.4 17 20.2 15.4 20.2 L 8.6 20.2 C 7 20.2 6 19.4 5.8 17.6 Z M 2.8 12.6 L 5.3 12.6 M 18.7 12.6 L 21.2 12.6 M 9.4 7 C 8.4 5.9 10.2 4.9 9.2 3.6 M 14 7 C 13 5.9 14.8 4.9 13.8 3.6",
            "M 12 4.4 C 8.7 4.4 7.2 6.8 7.2 10 C 7.2 13.8 6.2 15.4 4.6 17 L 19.4 17 C 17.8 15.4 16.8 13.8 16.8 10 C 16.8 6.8 15.3 4.4 12 4.4 Z M 12 4.4 L 12 2.8 M 10 19.6 C 10.4 20.7 11.1 21.2 12 21.2 C 12.9 21.2 13.6 20.7 14 19.6",
            "M 13.6 2.8 L 6 13.4 L 11.2 13.4 L 10 21.2 L 18 10 L 12.5 10 Z",
            "M 8.6 8 L 15.4 8 L 17 18 L 7 18 Z M 6 20.8 L 18 20.8 M 9.4 8 C 9.4 5 14.6 5 14.6 8 M 12 5.6 L 12 3 M 12 10.6 C 13.8 12.6 13.6 15.4 12 15.4 C 10.4 15.4 10.2 12.6 12 10.6",
            "M 4.6 15 L 4.6 12 C 4.6 7.6 7.8 4.6 12 4.6 C 16.2 4.6 19.4 7.6 19.4 12 L 19.4 15 M 4.6 13.4 L 7.6 13.4 L 7.6 19.6 L 5.8 19.6 C 5 19.6 4.6 19 4.6 18.2 Z M 19.4 13.4 L 16.4 13.4 L 16.4 19.6 L 18.2 19.6 C 19 19.6 19.4 19 19.4 18.2 Z",
            // Drill press: foot, post, head with its lever, the bit.
            "M 4.4 20.6 L 19.6 20.6 M 8 20.6 L 8 9.4 M 5.4 3.4 L 18 3.4 L 18 9.4 L 5.4 9.4 Z M 18 6.4 L 21.4 9.6 M 14.4 9.4 L 14.4 12 M 12.8 12 L 16 12 L 14.4 16.8 Z M 11.4 20.4 L 11.4 18.6 L 17.4 18.6 L 17.4 20.4",
            // Soldering iron with a thread of smoke, on the coil of its stand.
            "M 20.6 3.4 L 14.2 9.8 M 18.6 2.4 L 21.6 5.4 L 15.2 11.8 L 12.2 8.8 Z M 13.4 10.6 L 7.2 16.8 L 5.4 18.6 M 3 21 L 9.6 21 M 5 14.6 C 3.4 13 6.4 11.6 4.8 9.8 C 3.6 8.4 5.8 7.2 4.8 5.6",
            // Loupe over a cut stone.
            "O 10 9.4 6.6 M 14.8 14.2 L 20.8 20.6 M 7 8.2 L 8.6 6.4 L 11.4 6.4 L 13 8.2 L 10 12.8 Z M 7 8.2 L 13 8.2",
            // Backpack: loop, body, flap with its buckle, pocket.
            "M 9 5.4 L 9 3.4 L 15 3.4 L 15 5.4 M 5.4 20.6 L 5.4 10 C 5.4 7 7.4 5.4 10 5.4 L 14 5.4 C 16.6 5.4 18.6 7 18.6 10 L 18.6 20.6 Z M 5.4 11.4 L 18.6 11.4 M 12 11.4 L 12 13.6 M 8.4 20.6 L 8.4 15.6 L 15.6 15.6 L 15.6 20.6"
        };

        // The strokes of an icon as polylines. A line of one point is a dot, its radius is kept beside it.
        internal static List<(Vector2[] line,float dot)> Strokes(Icon icon)
        {
            var all=new List<(Vector2[],float)>();
            if(icon==Icon.Saw) { Blade(all); return all; }
            var word=paths[(int)icon].Split(' ');
            var line=new List<Vector2>();
            int i=0;
            float F() => float.Parse(word[i++],NumberStyles.Float,CultureInfo.InvariantCulture);
            Vector2 P() { float x=F(); return new Vector2(x,F()); }
            void End() { if(line.Count>1) all.Add((line.ToArray(),0)); line.Clear(); }
            while(i<word.Length)
                switch(word[i++])
                {
                    case "M": End(); line.Add(P()); break;
                    case "L": line.Add(P()); break;
                    case "Z": line.Add(line[0]); End(); break;
                    case "C":
                    {
                        Vector2 a=line[line.Count-1],b=P(),c=P(),d=P();
                        for(int k=1;k<=10;k++)
                        {
                            float t=k*.1f,u=1-t;
                            line.Add(a*(u*u*u)+b*(3*u*u*t)+c*(3*u*t*t)+d*(t*t*t));
                        }
                        break;
                    }
                    case "O": End(); all.Add((Ring(P(),F()),0)); break;
                    case "D": End(); all.Add((new[]{P()},F())); break;
                }
            End();
            return all;
        }

        static Vector2[] Ring(Vector2 at,float r)
        {
            var ring=new Vector2[25];
            for(int k=0;k<25;k++) ring[k]=at+new Vector2(Mathf.Cos(k*Mathf.PI/12),Mathf.Sin(k*Mathf.PI/12))*r;
            return ring;
        }

        static void Blade(List<(Vector2[],float)> all)
        {
            Vector2 At(float turn,float r) => new Vector2(12+Mathf.Cos(turn)*r,12+Mathf.Sin(turn)*r);
            var rim=new List<Vector2>();
            for(int k=0;k<10;k++)
            {
                float a=k*Mathf.PI/5;
                rim.Add(At(a,7));
                rim.Add(At(a+.12f,9.2f));
            }
            rim.Add(rim[0]);
            all.Add((rim.ToArray(),0));
            all.Add((Ring(new Vector2(12,12),2.2f),0));
        }

        static readonly Dictionary<int,Texture2D> icons=new();

        internal static void Sign(Icon icon,Rect r,Color c)
        {
            if(icon==Icon.None || Event.current.type!=EventType.Repaint) return;
            var at=Px(r);
            int n=Mathf.Max(8,Mathf.RoundToInt(Mathf.Min(at.width,at.height)));
            int key=(int)icon*4096+n;
            if(!icons.TryGetValue(key,out var t) || !t)
            {
                var s=new Stencil(n,n);
                float k=n/24f,thick=Mathf.Max(.62f,k*.86f);
                foreach(var (line,dot) in Strokes(icon))
                    if(line.Length==1) s.Stroke(line[0].x*k,line[0].y*k,line[0].x*k,line[0].y*k,dot*k,dot*k);
                    else for(int i=1;i<line.Length;i++) s.Stroke(line[i-1].x*k,line[i-1].y*k,line[i].x*k,line[i].y*k,thick,thick);
                icons[key]=t=Bake(s);
            }
            at=new Rect(at.x+Mathf.Floor((at.width-n)*.5f),at.y+Mathf.Floor((at.height-n)*.5f),n,n);
            GUI.DrawTexture(at,t,ScaleMode.StretchToFill,true,0,Tone(c),0,0);
        }

        // What lies in a hand looks here as it does on the screen of the walk: these are the pictures of the HUD.
        static Texture2D things;
        static Task<Color32[]> pictures;

        static Color32[] Pictures()
        {
            var alpha=HudShapes.Sheet();
            var px=new Color32[alpha.Length];
            for(int i=0;i<px.Length;i++) px[i]=new Color32(255,255,255,alpha[i]);
            return px;
        }

        internal static void Sign(HudIcon icon,Rect r,Color c)
        {
            if(Event.current.type!=EventType.Repaint) return;
            if(!things)
            {
                Prepare();
                if(pictures.Status!=TaskStatus.RanToCompletion) return;
                things=Bake(HudShapes.SheetWidth,HudShapes.SheetHeight,pictures.Result,false,true);
                things.mipMapBias=-.4f;
                pictures=null;
            }
            const float wide=1f/HudShapes.Columns,tall=1f/HudShapes.Rows;
            int at=(int)icon;
            Image(r,things,new Rect(at%HudShapes.Columns*wide,(HudShapes.Rows-1-at/HudShapes.Columns)*tall,wide,tall),c);
        }

        internal static Icon Of(WorldCondition world) => world switch
        {
            WorldCondition.FullMoon => Icon.Moon, WorldCondition.Fog => Icon.Fog, WorldCondition.Downpour => Icon.Rain, _ => Icon.Tree
        };

        internal static Icon Of(Clause one) => one switch
        {
            Clause.Pack => Icon.Paw, Clause.ShortFuel => Icon.Drop, Clause.Greedy => Icon.Coin, Clause.FuelOnly => Icon.Can,
            Clause.NoForecast => Icon.Ear, Clause.LongNights => Icon.Moon, Clause.NoSecondChance => Icon.Skull, _ => Icon.Kit
        };

        internal static Icon Of(NightRule rule) => rule switch
        {
            NightRule.First => Icon.Den, NightRule.Light => Icon.Lamp, NightRule.Pair => Icon.Paw, NightRule.Hearing => Icon.Ear,
            NightRule.Loner => Icon.Person, NightRule.Silence => Icon.Moon, NightRule.Hunger => Icon.Wolf, NightRule.Wire => Icon.Bolt, NightRule.Voices => Icon.Mic,
            _ => Icon.House
        };

        internal static Icon Of(Perk perk) => perk switch
        {
            Perk.QuietBoots => Icon.Boots, Perk.RedFilter => Icon.Lamp, Perk.SpareCanister => Icon.Can, Perk.Herbalist => Icon.Mushroom,
            Perk.FirstAid => Icon.Kit, Perk.WolfFur => Icon.Wolf, _ => Icon.Person
        };

        internal static Icon Of(CampaignRules.Job job) => job switch
        {
            CampaignRules.Job.Read => Icon.Note, CampaignRules.Job.Cook => Icon.Pot, CampaignRules.Job.Mast => Icon.Mast, _ => Icon.Coin
        };

        internal static Icon Of(in CampaignRules.Fitting thing) => CampaignRules.MachineFor(thing.prefab) switch
        {
            CampaignRules.Craft.Metal => Icon.Drill, CampaignRules.Craft.Electric => Icon.Iron, CampaignRules.Craft.Fine => Icon.Loupe,
            _ => thing.id switch {CampaignRules.StrapId => Icon.Crate, CampaignRules.AxleId => Icon.Ear, CampaignRules.WheelsId => Icon.Truck, CampaignRules.BackpackId => Icon.Backpack, _ => thing.prefab==null ? Icon.Tins : Icon.Bolt}
        };

        // A ware as the hand knows it. The trap has no picture on the screen of the walk.
        internal static void Goods(string prefab,Rect r,Color c)
        {
            if(prefab=="Trap") Sign(Icon.Trap,new Rect(r.x+r.width*.06f,r.y+r.height*.06f,r.width*.88f,r.height*.88f),c);
            else Sign(HudWords.Picture(prefab),r,c);
        }

        internal static Icon Of(WorldPoi.Kind kind) => kind switch
        {
            WorldPoi.Kind.Base => Icon.House, WorldPoi.Kind.Sawmill => Icon.Saw, WorldPoi.Kind.Radio => Icon.Mast,
            WorldPoi.Kind.Settlement => Icon.Homes, WorldPoi.Kind.Storage => Icon.Crate, WorldPoi.Kind.Danger => Icon.Den,
            WorldPoi.Kind.Lookout => Icon.Tower, WorldPoi.Kind.Camp => Icon.Fire, WorldPoi.Kind.Shelter => Icon.Stall,
            WorldPoi.Kind.Truck => Icon.Truck, _ => Icon.Axe
        };
    }
}
