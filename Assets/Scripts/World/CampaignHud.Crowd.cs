using System;
using System.Collections.Generic;

namespace DebtHunt.World
{
    // Where the signs stand: never on words, never on one another. Everything is counted from the middle of the screen.
    // No engine types, so that a console check can play it through.
    internal sealed class HudCrowd
    {
        // None: somewhere in the picture. Side: on the left or the right rim. Level: on the upper or the lower one.
        internal enum Rim { None, Side, Level }

        internal sealed class Spot
        {
            internal float half=HudLook.SignHalf,rise=HudLook.SignBare,drop=HudLook.SignDrop;   // how far the sign reaches from its point
            internal Rim rim;
            internal float x,y;             // where it belongs
            internal float aside,lift;      // how far from there the free place is that it has found
            internal float wasX,wasY,lastX,lastY;   // where it belonged a frame ago, and its place then
            internal float across,up;       // what is left of the way there after a hop
            internal bool fresh,leaves;     // leaves: it is going out, no tag makes room for it any more
            internal float X => x+aside+across;
            internal float Y => y+lift+up;
        }

        struct Box { internal float left,bottom,right,top; }

        readonly Box[] words=new Box[32],near=new Box[64];
        readonly List<Spot> spots=new(48);
        int count,nearCount;

        internal void Clear()
        {
            count=0;
            spots.Clear();
        }

        // Something that has to be read.
        internal void Keep(float left,float bottom,float right,float top)
        {
            if(count<words.Length) words[count++]=new Box {left=left,bottom=bottom,right=right,top=top};
        }

        // A sign that belongs there.
        internal void Put(Spot s,float x,float y,bool fresh)
        {
            if(fresh)
            {
                s.aside=s.lift=s.across=s.up=0;
                s.x=x;
                s.y=y;
            }
            s.lastX=s.x+s.aside;
            s.lastY=s.y+s.lift;
            s.wasX=s.x;
            s.wasY=s.y;
            s.x=x;
            s.y=y;
            s.fresh=fresh;
            spots.Add(s);
        }

        // One after the other they take the nearest free place. What lies in the picture chooses first: a sign on the rim only points
        // somewhere. Nothing here depends on what the others will do, so a head that does not move sees no sign that does.
        internal void Settle(float dt,float halfWide,float halfTall)
        {
            for(int i=0;i<spots.Count;i++) if(spots[i].rim==Rim.None) Choose(i,halfWide,halfTall);
            for(int i=0;i<spots.Count;i++) if(spots[i].rim!=Rim.None) Choose(i,halfWide,halfTall);
            float step=700*dt,part=1-MathF.Exp(-12*dt);
            foreach(var s in spots)
            {
                // The turning head is followed at once, also along the edge of something. Only a hop to another place comes softly.
                float x=s.x+s.aside-s.lastX,y=s.y+s.lift-s.lastY;
                if(!s.fresh && !(Steady(x,s.x-s.wasX) && Steady(y,s.y-s.wasY)))
                {
                    s.across-=x;
                    s.up-=y;
                }
                float far=Length(s.across,s.up),left=far<=step ? 0 : 1-MathF.Max(step/far,part);
                s.across*=left;
                s.up*=left;
            }
        }

        // It stood still, or it went as far as the thing itself.
        static bool Steady(float moved,float led) => MathF.Abs(moved)<24 || MathF.Abs(moved-led)<24;

        void Choose(int who,float halfWide,float halfTall)
        {
            var s=spots[who];
            bool inside=s.rim==Rim.None;
            // Along the rim it still says the same. What lies behind him goes beside the pockets and the sentences there, not above them:
            // that is where he looks. In the picture it stays above the thing or below it rather than beside it.
            float dear=s.rim==Rim.Level ? 1 : 1.5f,tall=s.rim==Rim.Level ? 3.2f : 1,offX=s.aside,offY=s.lift;
            float right=halfWide-s.half,top=halfTall-s.rise,low=s.drop-halfTall;
            s.aside=s.lift=0;
            for(float reach=s.rim==Rim.Level ? 300 : 150;reach<700;reach*=2)
            {
                nearCount=0;
                for(int i=0;i<count;i++) Mind(s,words[i],reach);
                for(int i=0;i<spots.Count;i++)
                {
                    var o=spots[i];
                    bool earlier=(o.rim==Rim.None)==inside ? i<who : !inside;
                    if(!earlier) continue;
                    float x=o.x+o.aside,y=o.y+o.lift;
                    Mind(s,new Box {left=x-o.half,bottom=y-o.drop,right=x+o.half,top=y+o.rise},reach);
                }
                if(Free(s.x,s.y)) return;
                float best=float.MaxValue;
                // The nearest free place lies on an edge of something, or where two edges meet.
                for(int i=-1;i<nearCount*2;i++)
                {
                    float x=i<0 ? s.x : (i&1)==0 ? near[i>>1].left : near[i>>1].right;
                    if(MathF.Abs(x)>right && i>=0) continue;
                    for(int j=-1;j<nearCount*2;j++)
                    {
                        float y=j<0 ? s.y : (j&1)==0 ? near[j>>1].bottom : near[j>>1].top;
                        if((y>top || y<low) && j>=0) continue;
                        float cost=Length((x-s.x)*dear,(y-s.y)*tall);
                        if(cost>=best) continue;
                        // Of two places that are about as good it keeps the one it has, on the screen or beside the thing.
                        cost+=.35f*MathF.Min(Length((x-s.lastX)*dear,(y-s.lastY)*tall),Length((x-s.x-offX)*dear,(y-s.y-offY)*tall));
                        if(cost>=best || MathF.Abs(x-s.x)>reach || MathF.Abs(y-s.y)>reach || !Free(x,y)) continue;
                        best=cost;
                        s.aside=x-s.x;
                        s.lift=y-s.y;
                    }
                }
                if(best<float.MaxValue) return;
            }
        }

        // Does anything lie there, words or a sign that has found its place? How high up it reaches.
        // `but` is no obstacle: the tag of a thing takes the place of the mark that has led to it.
        internal bool Covers(float left,float bottom,float right,float top,out float over,Spot but=null)
        {
            over=bottom;
            bool any=false;
            for(int i=0;i<count;i++)
            {
                var w=words[i];
                if(w.right<=left || w.left>=right || w.top<=bottom || w.bottom>=top) continue;
                any=true;
                over=MathF.Max(over,w.top);
            }
            foreach(var s in spots)
            {
                if(s.leaves || ReferenceEquals(s,but)) continue;
                float x=s.X,y=s.Y;
                if(x+s.half<=left || x-s.half>=right || y+s.rise<=bottom || y-s.drop>=top) continue;
                any=true;
                over=MathF.Max(over,y+s.rise);
            }
            return any;
        }

        // Are there words?
        internal bool Says(float left,float bottom,float right,float top)
        {
            for(int i=0;i<count;i++)
            {
                var w=words[i];
                if(right>w.left && left<w.right && top>w.bottom && bottom<w.top) return true;
            }
            return false;
        }

        // What lies straight below a point: how high it reaches, or `foot` when the way down is free.
        internal float Roof(float x,float y,float foot,Spot but=null)
        {
            for(int i=0;i<count;i++)
            {
                var w=words[i];
                if(x>w.left && x<w.right && w.top<=y && w.top>foot) foot=w.top;
            }
            foreach(var s in spots)
            {
                if(s.leaves || ReferenceEquals(s,but)) continue;
                float at=s.X,top=s.Y+s.rise;
                if(x>at-s.half && x<at+s.half && top<=y && top>foot) foot=top;
            }
            return foot;
        }

        static float Length(float x,float y) => MathF.Sqrt(x*x+y*y);

        // Remembered as the area where the point of this sign may not be.
        void Mind(Spot s,Box w,float reach)
        {
            w.left-=s.half;
            w.right+=s.half;
            w.bottom-=s.rise;
            w.top+=s.drop;
            if(nearCount<near.Length && w.left<s.x+reach && w.right>s.x-reach && w.bottom<s.y+reach && w.top>s.y-reach) near[nearCount++]=w;
        }

        bool Free(float x,float y)
        {
            for(int i=0;i<nearCount;i++)
            {
                var w=near[i];
                if(x>w.left+.05f && x<w.right-.05f && y>w.bottom+.05f && y<w.top-.05f) return false;
            }
            return true;
        }

        // The place of something that may be out of sight. Comes in as the camera sees it, mirrored when it lies behind, and goes out
        // on the rim: of the screen, or of the two openings of the binoculars when they have a radius. Behind is 0 beside the viewer
        // and 1 well behind him. There it belongs to the lower half, whether he looks up or down: an arrow that points up means ahead.
        internal static Rim Reach(ref float x,ref float y,bool ahead,float behind,float halfWide,float halfTall,float radius,float apart)
        {
            if(y>0) y*=1-2*behind;
            float far=MathF.Sqrt(x*x+y*y);
            if(far<1)
            {
                if(ahead) return Rim.None;
                x=0;
                y=-1;
                far=1;
            }
            if(radius>0)
            {
                float room=HudShapes.Opening(x/far,y/far,radius,apart);
                if(ahead && far<=room) return Rim.None;
                x*=room/far;
                y*=room/far;
                return MathF.Abs(x)>=MathF.Abs(y) ? Rim.Side : Rim.Level;
            }
            if(ahead && MathF.Abs(x)<=halfWide && MathF.Abs(y)<=halfTall) return Rim.None;
            float side=halfWide/MathF.Max(.001f,MathF.Abs(x)),level=halfTall/MathF.Max(.001f,MathF.Abs(y)),t=MathF.Min(side,level);
            x*=t;
            y*=t;
            return side<=level ? Rim.Side : Rim.Level;
        }
    }
}
