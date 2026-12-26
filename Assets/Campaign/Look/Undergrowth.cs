using System;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // What grows and lies between the trunks: young firs and pines, fallen trunks, stumps, brushwood, bare bushes. The list and its meshes are
    // written by work/forest_lab/build.py, nobody edits them by hand. WorldStreamingController draws them, Undergrowth.Planner says where.
    public sealed class Undergrowth : ScriptableObject
    {
        [Serializable] public struct Tier { public Mesh mesh; public Material[] materials; }

        // A straight piece with flat sides that nobody walks through: from a to b, half as thick as ra and rb.
        [Serializable] public struct Beam { public Vector3 a,b; public float ra,rb; public int sides; }

        [Serializable] public struct Kind
        {
            public string name;
            public float unit;          // metres of one step of the mesh
            public Vector3 reach;       // metres to the second mesh, to the third, and where it ends
            public int shadow,parts;    // the kind whose second mesh throws the shadow, -1 for none, and how many of its materials
            public Tier[] tiers;
            public Beam[] beams;
        }

        public Kind[] kinds;

        static Undergrowth active;
        internal static Undergrowth Active
        {
            get => active ? active : active=Resources.Load<Undergrowth>("Undergrowth");
            set => active=value;
        }

        internal int Find(string name)
        {
            for(int i=0;i<kinds.Length;i++) if(kinds[i].name==name) return i;
            throw new InvalidOperationException("No undergrowth called "+name);
        }

        internal struct Thing
        {
            internal Matrix4x4 at;
            internal Vector3 middle;
            internal float size,limit;  // limit: squared metres
            internal int kind;
            internal bool solid;
        }

        // Worked out once from the recipe, the ground, the roads and the trees that stand already. The tiles are asked in their order, so every
        // machine gets the same forest. Nothing of it is saved or sent.
        internal sealed class Planner
        {
            const byte Shut=1,Trunk=2,Lies=4,Beside=8,Tight=16;
            readonly WorldGrid grid;
            readonly Glade glade;
            readonly Undergrowth forest;
            readonly byte[] map;        // one byte per metre
            readonly int side;
            readonly float half;
            readonly int[] young,pines,solid,stumps,bushes;
            readonly int fallen,mossy,windthrow,birch,log,snag,brush,dead;
            readonly Bounds[] boxes;
            System.Random rng;
            Terrain ground;
            Vector3 corner;
            List<Thing> things;
            List<WorldStreamingController.Instance> stones;

            float Any() => (float)rng.NextDouble();
            float Any(float a,float b) => a+(b-a)*(float)rng.NextDouble();

            internal Planner(WorldGrid grid,Glade glade,Undergrowth forest)
            {
                this.grid=grid;
                this.glade=glade;
                this.forest=forest;
                side=grid.size;
                half=side*.5f;
                map=new byte[side*side];
                young=new[]{forest.Find("FirTall"),forest.Find("FirBroad"),forest.Find("FirSmall")};
                pines=new[]{forest.Find("PineTall"),forest.Find("PineSmall")};
                dead=forest.Find("FirDead");
                stumps=new[]{forest.Find("StumpCut"),forest.Find("StumpBroken"),forest.Find("StumpMossy")};
                bushes=new[]{forest.Find("BushTall"),forest.Find("BushLow")};
                fallen=forest.Find("Fallen");
                mossy=forest.Find("Mossy");
                windthrow=forest.Find("Windthrow");
                birch=forest.Find("Birch");
                log=forest.Find("Log");
                snag=forest.Find("Snag");
                brush=forest.Find("Brush");
                boxes=new Bounds[forest.kinds.Length];
                for(int i=0;i<boxes.Length;i++) boxes[i]=forest.kinds[i].tiers[0].mesh.bounds;
                Roads();
            }

            void Roads()
            {
                void Way(Vector3 a,Vector3 b,float edge)
                {
                    float length=Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
                    int steps=Mathf.Max(1,Mathf.CeilToInt(length));
                    for(int i=0;i<=steps;i++)
                    {
                        var p=Vector3.Lerp(a,b,i/(float)steps);
                        Mark(p.x,p.z,edge+10,Beside);
                        Mark(p.x,p.z,edge+3,Shut);
                    }
                }
                foreach(var route in grid.routes)
                    for(int i=1;i<route.points.Length;i++) Way(route.points[i-1],route.points[i],route.width*.5f);
                for(int i=0;grid.roadsideLinks!=null && i<grid.roadsideLinks.Length;i++) Way(grid.roadsideLinks[i],grid.roadside[i],1);
                for(int i=0;grid.locations!=null && i<grid.locations.Length;i++)
                    if(grid.locations[i])
                    {
                        var p=grid.locations[i].transform.position;
                        Mark(p.x,p.z,Mathf.Max(grid.locations[i].radius,YardPlan.Pad(i))+9,Shut);
                    }
            }

            internal void Stands(Vector3 p,bool tree,float radius) => Mark(p.x,p.z,tree ? .85f : radius+.4f,Trunk);

            void Mark(float x,float z,float radius,byte bit)
            {
                int x0=Mathf.Max(0,(int)(x-radius+half)),x1=Mathf.Min(side-1,(int)(x+radius+half));
                int z0=Mathf.Max(0,(int)(z-radius+half)),z1=Mathf.Min(side-1,(int)(z+radius+half));
                for(int row=z0;row<=z1;row++)
                    for(int column=x0;column<=x1;column++)
                    {
                        float dx=column+.5f-half-x,dz=row+.5f-half-z;
                        if(dx*dx+dz*dz<=radius*radius) map[row*side+column]|=bit;
                    }
            }

            int At(float x,float z)
            {
                int column=(int)(x+half),row=(int)(z+half);
                return column<3 || row<3 || column>=side-3 || row>=side-3 ? Shut : map[row*side+column];
            }

            bool Free(float x,float z,int bits) => (At(x,z)&(bits|Shut))==0 && !glade.Yard(x,z,1.5f) && !glade.Holds(x,z);

            // How many metres of the ring at this distance belong to a trunk: an open place has few near and some farther away.
            int Crowd(float x,float z,int reach)
            {
                int n=0;
                for(int row=-reach;row<=reach;row+=2)
                    for(int column=-reach;column<=reach;column+=2) if((At(x+column,z+row)&Trunk)!=0) n++;
                return n;
            }

            float Height(float x,float z)
            {
                var data=ground.terrainData;
                return corner.y+data.GetInterpolatedHeight((x-corner.x)/data.size.x,(z-corner.z)/data.size.z);
            }

            // One cell of sixteen metres. What reaches over its edge belongs to it all the same.
            internal void Fill(WorldChunk tile,int cell,int cellX,int cellZ,int cellSize,Func<float,float,Biome> biome,List<Thing> into,
                List<WorldStreamingController.Instance> rocks)
            {
                rng=new System.Random(grid.recipe.Stream(WorldRecipe.Domain.Undergrowth,tile.index.x,tile.index.y,cell));
                ground=tile.surface;
                corner=ground.transform.position;
                things=into;
                stones=rocks;
                float x0=corner.x+cellX,z0=corner.z+cellZ;
                var kind=biome(cellX+cellSize*.5f,cellZ+cellSize*.5f);
                bool dense=kind==Biome.DenseForest,wood=dense || kind==Biome.PineForest,wet=kind==Biome.Wetlands,open=kind==Biome.Meadow;
                bool stony=kind==Biome.RockyHills,yard=kind==Biome.IndustrialArea;
                int before=things.Count+stones.Count;

                // The big pieces first, they need the room.
                float trunk=dense ? .46f : wood ? .28f : stony ? .16f : wet ? .40f : yard ? .10f : .06f;
                if(Any()<trunk)
                {
                    float r=Any();
                    int what=wet ? r<.75f ? birch : mossy : open ? r<.3f ? birch : fallen : yard ? log : dense ? r<.44f ? mossy : r<.70f ? windthrow : fallen :
                        r<.50f ? fallen : r<.68f ? windthrow : r<.92f ? mossy : snag;
                    Lay(what,x0,z0,cellSize,.86f,1.24f);
                }
                if(Any()<(stony ? .60f : dense ? .10f : wood ? .13f : open ? .10f : .05f)) Stones(x0,z0,cellSize,stony);

                float stump=dense ? .55f : wood ? .34f : yard ? .55f : stony ? .16f : .06f;
                if(Any()<stump)
                {
                    float r=Any();
                    int n=yard && Any()<.6f ? 3 : 1;
                    for(int i=0;i<n;i++) Stand(yard ? stumps[0] : dense ? r<.5f ? stumps[2] : r<.8f ? stumps[1] : snag : r<.42f ? stumps[0] : r<.80f ? stumps[1] : stumps[2],
                        x0,z0,cellSize,.8f,1.35f,.8f,.05f);
                }
                if(Any()<(dense ? .42f : wood ? .26f : yard ? .40f : stony ? .10f : .04f)) Stand(brush,x0,z0,cellSize,.8f,1.3f,1.3f,.02f);

                // Young trees in groups, where light comes in: near a road, under a gap, along the edge of a clearing.
                float groups=dense ? 1.55f : wood ? 1f : stony ? .35f : open ? .24f : wet ? .10f : .25f;
                bool beside=(At(x0+cellSize*.5f,z0+cellSize*.5f)&Beside)!=0;
                if(beside && (wood || open || stony)) groups+=.35f;
                for(;groups>0;groups--) if(Any()<groups) Group(x0,z0,cellSize,dense,wood);
                // And some that came up alone. They fill the band between the grass and the lowest branches.
                for(float alone=dense ? 2.2f : wood ? 1.4f : stony ? .5f : open ? .25f : .15f;alone>0;alone--)
                    if(Any()<alone)
                    {
                        float x=x0+Any()*cellSize,z=z0+Any()*cellSize,r=Any();
                        if(!Free(x,z,Trunk|Lies|Tight)) continue;
                        Put(r>.965f ? dead : r<(dense ? .12f : .34f) ? pines[rng.Next(0,2)] : young[rng.Next(0,3)],x,z,Any()*360,Any(.6f,1.45f),.03f,.05f);
                        Mark(x,z,.7f,Tight);
                    }

                int shrubs=Any()<(dense ? .55f : wood ? .50f : open ? .42f : wet ? .75f : .35f) ? 1+rng.Next(0,3) : 0;
                for(int i=0;i<shrubs;i++) Stand(bushes[rng.Next(0,2)],x0,z0,cellSize,.75f,1.3f,.5f,.04f);

                // No empty cell in the woods.
                if((wood || stony) && things.Count+stones.Count==before)
                    if(Any()<.5f) Group(x0,z0,cellSize,dense,wood); else Stand(Any()<.5f ? brush : stumps[rng.Next(0,3)],x0,z0,cellSize,.8f,1.3f,1.2f,.03f);
            }

            void Group(float x0,float z0,int cell,bool dense,bool wood)
            {
                float x=0,z=0;
                int best=int.MinValue;
                for(int i=0;i<4;i++)
                {
                    float px=x0+Any()*cell,pz=z0+Any()*cell;
                    if(!Free(px,pz,Trunk|Lies)) continue;
                    int near=Crowd(px,pz,3),far=Crowd(px,pz,11),score=Mathf.Min(far,14)-near*4;
                    if(score<=best) continue;
                    best=score;
                    x=px;
                    z=pz;
                }
                if(best==int.MinValue) return;
                int count=3+rng.Next(0,dense ? 6 : 5);
                bool pine=Any()<(dense ? .12f : wood ? .42f : .5f);
                float age=Any(.72f,1.18f);
                for(int i=0;i<count;i++)
                    for(int attempt=0;attempt<5;attempt++)
                    {
                        float turn=Any()*Mathf.PI*2,far=Mathf.Sqrt(Any())*(.75f+.62f*Mathf.Sqrt(count));
                        float px=x+Mathf.Cos(turn)*far,pz=z+Mathf.Sin(turn)*far;
                        if(!Free(px,pz,Trunk|Lies|Tight)) continue;
                        float r=Any();
                        int what=r>.955f ? dead : pine ? pines[r<.55f ? 0 : 1] : young[r<.36f ? 0 : r<.70f ? 1 : 2];
                        Put(what,px,pz,Any()*360,age*Any(.78f,1.25f),.03f,.05f);
                        Mark(px,pz,.7f,Tight);
                        break;
                    }
            }

            void Stand(int what,float x0,float z0,int cell,float small,float large,float room,float deep)
            {
                for(int attempt=0;attempt<6;attempt++)
                {
                    float x=x0+Any()*cell,z=z0+Any()*cell,size=Any(small,large);
                    if(!Free(x,z,Trunk|Lies|Tight) || room>.9f && (!Free(x+room,z,Trunk|Lies) || !Free(x-room,z,Trunk|Lies) || !Free(x,z+room,Trunk|Lies) || !Free(x,z-room,Trunk|Lies))) continue;
                    if(Steep(x,z,Mathf.Max(.6f,room))>.62f) continue;
                    Put(what,x,z,Any()*360,size,room>.9f ? .9f : .12f,deep);
                    if(forest.kinds[what].beams.Length>0) Mark(x,z,room,Lies);
                    return;
                }
            }

            // Rise over run.
            float Steep(float x,float z,float r) =>
                Mathf.Max(Mathf.Abs(Height(x+r,z)-Height(x-r,z)),Mathf.Abs(Height(x,z+r)-Height(x,z-r)))/(2*r);

            // A long piece that follows the ground from end to end.
            void Lay(int what,float x0,float z0,int cell,float small,float large)
            {
                if(what==snag) { Stand(snag,x0,z0,cell,small,large,.8f,.05f); return; }
                var box=boxes[what];
                float unit=forest.kinds[what].unit;
                for(int attempt=0;attempt<9;attempt++)
                {
                    float x=x0+Any()*cell,z=z0+Any()*cell,turn=Any()*Mathf.PI*2,size=Any(small,large)*unit;
                    float dx=Mathf.Cos(turn),dz=Mathf.Sin(turn),from=box.min.x*size,to=box.max.x*size;
                    if(what==birch) (from,to)=(0,box.max.x*size);
                    float a=Height(x+dx*from,z+dz*from),b=Height(x+dx*to,z+dz*to),slope=(b-a)/(to-from);
                    if(Mathf.Abs(slope)>.42f) continue;
                    bool fits=true;
                    for(float t=from;t<=to+.01f && fits;t+=.5f)
                    {
                        float px=x+dx*t,pz=z+dz*t,line=a+(t-from)*slope,h=Height(px,pz);
                        fits=Free(px,pz,Trunk|Lies) && h-line<.16f && line-h<(what==windthrow || what==birch ? .5f : .24f);
                        if(what==windthrow && t<from+1.4f) fits&=Free(px-dz*1.1f,pz+dx*1.1f,Trunk|Lies) && Free(px+dz*1.1f,pz-dx*1.1f,Trunk|Lies);
                    }
                    if(!fits) continue;
                    var along=new Vector3(dx,slope,dz).normalized;
                    var up=Vector3.Cross(Vector3.Cross(along,Vector3.up),along).normalized;
                    var stands=Quaternion.LookRotation(Vector3.Cross(along,up),up);
                    Add(what,new Vector3(x,a-from*slope-.02f,z),stands,size);
                    for(float t=from;t<=to;t+=.8f) Mark(x+dx*t,z+dz*t,what==windthrow && t<from+1.2f ? 1.5f : .8f,Lies);
                    return;
                }
            }

            // One big stone and what has come off it.
            void Stones(float x0,float z0,int cell,bool stony)
            {
                for(int attempt=0;attempt<6;attempt++)
                {
                    float x=x0+Any()*cell,z=z0+Any()*cell,big=stony ? Any(.75f,1.7f) : Any(.55f,1.25f);
                    if(!Free(x,z,Trunk|Lies) || !Free(x+1.2f,z,Trunk|Lies) || !Free(x-1.2f,z,Trunk|Lies) || !Free(x,z+1.2f,Trunk|Lies) || !Free(x,z-1.2f,Trunk|Lies)) continue;
                    Stone(x,z,big);
                    Mark(x,z,1+big*.6f,Lies);
                    int n=2+rng.Next(0,4);
                    for(int i=0;i<n;i++)
                    {
                        float turn=Any()*Mathf.PI*2,far=big*Any(.95f,1.6f)+Any()*1.1f,px=x+Mathf.Cos(turn)*far,pz=z+Mathf.Sin(turn)*far;
                        if(Free(px,pz,Trunk)) Stone(px,pz,big*Any(.16f,.48f));
                    }
                    return;
                }
            }

            void Stone(float x,float z,float size) => stones.Add(new WorldStreamingController.Instance {model=WorldStreamingController.Trees+rng.Next(0,3),
                position=new Vector3(x,Height(x,z)-.10f*size,z),scale=size,yaw=Any()*360});

            // level: how much of the slope it takes over. A tree grows upwards, a heap lies on the ground.
            void Put(int what,float x,float z,float yaw,float size,float level,float deep)
            {
                var data=ground.terrainData;
                var normal=data.GetInterpolatedNormal((x-corner.x)/data.size.x,(z-corner.z)/data.size.z);
                var up=Vector3.Slerp(Vector3.up,normal,level);
                Add(what,new Vector3(x,Height(x,z)-deep,z),Quaternion.FromToRotation(Vector3.up,up)*Quaternion.Euler(Any(-2f,2f),yaw,Any(-2f,2f)),size*forest.kinds[what].unit);
            }

            void Add(int what,Vector3 p,Quaternion turn,float size)
            {
                var at=Matrix4x4.TRS(p,turn,Vector3.one*size);
                var k=forest.kinds[what];
                float limit=k.reach.z*Any(.82f,1);
                things.Add(new Thing {kind=what,at=at,middle=at.MultiplyPoint3x4(boxes[what].center),size=boxes[what].extents.magnitude*size,
                    limit=limit*limit,solid=k.beams.Length>0});
            }
        }
    }
}
