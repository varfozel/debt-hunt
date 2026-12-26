using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace DebtHunt.World
{
    // Who builds a watch tower fells what stands in its view: a ring around the posts and a wedge the way the binoculars look, which is
    // against the forward axis of the place. The hut hung among the crowns before, and the glass showed needles. Nor do trees stand in the
    // small places. They stay in the bytes of the world, so worlds and their fingerprints are the same as ever, and are only left out
    // where the list is read.
    internal readonly struct Glade
    {
        const float Patch=8;
        readonly bool there;
        readonly float x,z,aheadX,aheadZ,corner;
        readonly Spot[] spots;
        readonly short[] patches;       // which small place reaches into this square of eight metres, plus one. They lie far apart: never two.
        readonly int side;

        internal Glade(WorldGrid grid)
        {
            var tower=grid.locations==null ? null : Array.Find(grid.locations,l=>l && l.kind==WorldPoi.Kind.Lookout);
            there=tower;
            var at=there ? tower.transform.position : Vector3.zero;
            var ahead=there ? -tower.transform.forward : Vector3.forward;
            x=at.x;
            z=at.z;
            aheadX=ahead.x;
            aheadZ=ahead.z;
            spots=grid.Spots;
            float half=corner=grid.size*.5f;
            int last=side=Mathf.CeilToInt(grid.size/Patch);
            patches=new short[side*side];
            for(int i=0;i<spots.Length;i++)
            {
                float r=spots[i].radius+2;
                int Square(float v) => Mathf.Clamp((int)((v+half)/Patch),0,last-1);
                for(int row=Square(spots[i].at.z-r);row<=Square(spots[i].at.z+r);row++)
                    for(int column=Square(spots[i].at.x-r);column<=Square(spots[i].at.x+r);column++) patches[row*side+column]=(short)(i+1);
            }
        }

        // No tree here.
        internal bool Holds(float px,float pz)
        {
            if(Yard(px,pz,1.3f)) return true;
            if(!there) return false;
            float dx=px-x,dz=pz-z,ahead=dx*aheadX+dz*aheadZ,off=dx*aheadZ-dz*aheadX;
            return dx*dx+dz*dz<15*15 || ahead>0 && ahead<130 && Math.Abs(off)<9+ahead*.42f;
        }

        // Inside a small place, or so many metres around it.
        internal bool Yard(float px,float pz,float more)
        {
            if(patches==null) return false;
            int column=(int)((px+corner)/Patch),row=(int)((pz+corner)/Patch);
            if(column<0 || row<0 || column>=side || row>=side || patches[row*side+column]==0) return false;
            var s=spots[patches[row*side+column]-1];
            float dx=px-s.at.x,dz=pz-s.at.z,r=s.radius+more;
            return dx*dx+dz*dz<r*r;
        }
    }

    // One texel per metre of the generated world for the shaders of ground and plants, see Weather.hlsl.
    // r tree crowns, g open meadow, b moist ground, a distance from the middle of a road.
    // Worked out on another thread from the bytes the forest is planted from. Nothing waits for it: until it is there the ground is plain.
    internal sealed class ForestMap
    {
        struct Tile { public byte[] bytes; public int x,z; }

        static readonly int Map=Shader.PropertyToID("_DhHabitat"),World=Shader.PropertyToID("_DhWorld");
        readonly int size,chunk;
        readonly Vector2 corner;
        Task<byte[]> work;
        readonly System.Diagnostics.Stopwatch since=System.Diagnostics.Stopwatch.StartNew();
        byte[] cells;
        Texture2D texture;

        internal ForestMap(WorldGrid grid)
        {
            size=grid.size;
            chunk=grid.chunkSize;
            corner=Vector2.one*(-size*.5f);
            var tiles=new List<Tile>();
            foreach(var c in grid.chunks)
            {
                var bytes=c.generated ?? (c.forest ? c.forest.bytes : null);
                if(bytes!=null) tiles.Add(new Tile {bytes=bytes,x=c.index.x*chunk,z=c.index.y*chunk});
            }
            var roads=new List<Vector3[]>();
            if(grid.routes!=null) foreach(var r in grid.routes) if(r.points!=null) roads.Add(r.points);
            // x, z and radius of the clearings.
            var yards=new List<Vector3>();
            for(int i=0;grid.locations!=null && i<grid.locations.Length;i++)
                if(grid.locations[i]) yards.Add(new Vector3(grid.locations[i].transform.position.x,grid.locations[i].transform.position.z,YardPlan.Pad(i)));
            var glade=new Glade(grid);
            work=Task.Run(()=>Draw(tiles,roads,yards,glade));
        }

        // Ask every frame until it says yes. Behind the loading screen it is worth waiting.
        internal bool Ready(bool wait)
        {
            if(texture) return true;
            long before=since.ElapsedMilliseconds;
            if(wait && work!=null) ((IAsyncResult)work).AsyncWaitHandle.WaitOne(20000);
            if(work==null || !work.IsCompleted) return false;
            Debug.Log($"Map of the forest drawn within {since.ElapsedMilliseconds} ms, {since.ElapsedMilliseconds-before} ms of them waited for");
            if(work.IsFaulted) Debug.LogException(work.Exception);
            else
            {
                cells=work.Result;
                texture=new Texture2D(size,size,TextureFormat.RGBA32,false,true) {name="Forest map",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                texture.SetPixelData(cells,0);
                texture.Apply(false,true);
                Shader.SetGlobalTexture(Map,texture);
                Shader.SetGlobalVector(World,new Vector4(corner.x,corner.y,1f/size,1));
            }
            work=null;
            return texture;
        }

        internal float Crown(Vector3 p) => Read(p,0);
        internal float Damp(Vector3 p) => Read(p,2);

        // How closed the wood is around a place, 0 to 1. Eight metres around count, so one fir at the edge of a meadow changes nothing.
        internal float Shade(Vector3 p)
        {
            float sum=Read(p,0);
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6,r=i%2==0 ? 7.5f : 4;
                sum+=Read(new Vector3(p.x+Mathf.Cos(a)*r,0,p.z+Mathf.Sin(a)*r),0);
            }
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.40f,sum/13));
        }

        float Read(Vector3 p,int channel)
        {
            if(cells==null) return 0;
            int x=Mathf.FloorToInt(p.x-corner.x),z=Mathf.FloorToInt(p.z-corner.y);
            return x<0 || z<0 || x>=size || z>=size ? 0 : cells[(z*size+x)*4+channel]/255f;
        }

        internal void Forget()
        {
            Shader.SetGlobalVector(World,Vector4.zero);
            Shader.SetGlobalTexture(Map,Texture2D.blackTexture);
            if(texture) UnityEngine.Object.Destroy(texture);
            texture=null;
            cells=null;
        }

        // --- on the other thread: plain numbers only ----------------------------------------------------------

        byte[] Draw(List<Tile> tiles,List<Vector3[]> roads,List<Vector3> yards,Glade glade)
        {
            int n=size;
            var crown=new float[n*n];
            var open=new float[n*n];
            var damp=new float[n*n];
            foreach(var t in tiles)
            {
                for(int z=0;z<chunk;z++)
                    for(int x=0;x<chunk;x++)
                    {
                        var biome=(Biome)(t.bytes[z*chunk+x]>>5);
                        int i=(t.z+z)*n+t.x+x;
                        open[i]=biome==Biome.Meadow ? 1 : 0;
                        damp[i]=biome switch { Biome.Wetlands => 1, Biome.DenseForest => .75f, Biome.PineForest => .45f, Biome.RockyHills => .35f, _ => .15f };
                    }
                Trees(t.bytes,crown,glade);
            }
            // Where trees were felled for a house, grass grows.
            foreach(var y in yards)
            {
                float x0=y.x-corner.x,z0=y.y-corner.y,reach=y.z+8;
                for(int z=Math.Max(0,(int)(z0-reach));z<=Math.Min(n-1,(int)(z0+reach));z++)
                    for(int x=Math.Max(0,(int)(x0-reach));x<=Math.Min(n-1,(int)(x0+reach));x++)
                    {
                        float dx=x+.5f-x0,dz=z+.5f-z0,away=(float)Math.Sqrt(dx*dx+dz*dz);
                        open[z*n+x]=Math.Max(open[z*n+x],1-YardPlan.Fade(y.z+1,y.z+8,away));
                    }
            }
            var spare=new float[n*n];
            Blur(open,spare);
            Blur(damp,spare);
            var middle=Roads(roads);
            var bytes=new byte[n*n*4];
            for(int i=0;i<n*n;i++)
            {
                bytes[i*4]=Byte(crown[i]);
                bytes[i*4+1]=Byte(open[i]);
                bytes[i*4+2]=Byte(damp[i]);
                bytes[i*4+3]=Byte(middle[i]);
            }
            return bytes;
        }

        static byte Byte(float v) => (byte)(Math.Min(Math.Max(v,0),1)*255+.5f);

        // The list of plants behind the mask of a tile, written by WorldLandscape and read by WorldStreamingController in the same way.
        void Trees(byte[] bytes,float[] crown,Glade glade)
        {
            int side=(chunk+WorldStreamingController.CellSize-1)/WorldStreamingController.CellSize,at=chunk*chunk;
            for(int c=0;c<side*side;c++)
            {
                int count=BitConverter.ToUInt16(bytes,at);
                at+=2;
                for(int k=0;k<count;k++,at+=21)
                {
                    int model=bytes[at];
                    if(model>=WorldStreamingController.Trees) continue;
                    float x=BitConverter.ToSingle(bytes,at+1),z=BitConverter.ToSingle(bytes,at+9);
                    if(glade.Holds(x,z)) continue;
                    x-=corner.x;
                    z-=corner.y;
                    float reach=(model<5 ? 3 : 3.6f)*BitConverter.ToSingle(bytes,at+13);
                    int x0=(int)x,z0=(int)z;
                    for(int j=Math.Max(0,z0-5);j<=Math.Min(size-1,z0+5);j++)
                        for(int i=Math.Max(0,x0-5);i<=Math.Min(size-1,x0+5);i++)
                        {
                            float dx=i+.5f-x,dz=j+.5f-z;
                            float shade=1.25f-(float)Math.Sqrt(dx*dx+dz*dz)/reach;
                            if(shade>0) crown[j*size+i]+=Math.Min(shade,1)*.7f;
                        }
                }
            }
        }

        // Five by five metres, in two passes.
        void Blur(float[] a,float[] spare)
        {
            int n=size;
            for(int pass=0;pass<2;pass++)
            {
                for(int z=0;z<n;z++)
                    for(int x=0;x<n;x++)
                    {
                        float sum=0;
                        for(int k=-2;k<=2;k++) sum+=a[z*n+Math.Min(Math.Max(x+k,0),n-1)];
                        spare[x*n+z]=sum*.2f;   // turned, so the second pass goes along the rows again
                    }
                Array.Copy(spare,a,a.Length);
            }
        }

        // Half is the middle of the road, less and more are its two sides, nothing is no road within six metres.
        float[] Roads(List<Vector3[]> roads)
        {
            const float Wide=6;
            var best=new float[size*size];
            var middle=new float[size*size];
            for(int i=0;i<best.Length;i++) best[i]=Wide;
            foreach(var road in roads)
                for(int s=1;s<road.Length;s++)
                {
                    float ax=road[s-1].x-corner.x,az=road[s-1].z-corner.y,dx=road[s].x-road[s-1].x,dz=road[s].z-road[s-1].z;
                    float length=dx*dx+dz*dz;
                    if(length<1e-6f) continue;
                    int x0=Math.Max(0,(int)(Math.Min(ax,ax+dx)-Wide-1)),x1=Math.Min(size-1,(int)(Math.Max(ax,ax+dx)+Wide+1));
                    int z0=Math.Max(0,(int)(Math.Min(az,az+dz)-Wide-1)),z1=Math.Min(size-1,(int)(Math.Max(az,az+dz)+Wide+1));
                    for(int z=z0;z<=z1;z++)
                        for(int x=x0;x<=x1;x++)
                        {
                            float px=x+.5f-ax,pz=z+.5f-az,t=Math.Min(Math.Max((px*dx+pz*dz)/length,0),1);
                            float ex=px-dx*t,ez=pz-dz*t,away=(float)Math.Sqrt(ex*ex+ez*ez);
                            int i=z*size+x;
                            if(away>=best[i]) continue;
                            best[i]=away;
                            middle[i]=.5f+Math.Min(away,5.7f)*(dx*ez-dz*ex<0 ? -1 : 1)/12;
                        }
                }
            return middle;
        }
    }
}
