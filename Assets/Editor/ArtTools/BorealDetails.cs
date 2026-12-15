using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace DebtHunt.Art
{
    public static partial class BorealPass
    {
        static Vector3 DirAt(float angle) => new Vector3(Cos(angle),0,Sin(angle));
        static Mesh CoverMesh(int id)
        {
            var points=new List<Vector3>();
            var colors=new List<Color>();
            var indices=new List<int>();
            void Tri(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc)
            {
                int i=points.Count;
                points.Add(a);points.Add(b);points.Add(c);
                colors.Add(ca);colors.Add(cb);colors.Add(cc);
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            }
            void Stem(Vector3 a,Vector3 b,float w,Color color)
            {
                var side=Cross((b-a).normalized,right).normalized*w;
                Tri(a-side,a+side,b-side,color*.66f,color,color);
                Tri(b-side,b+side,a+side,color,color,color);
            }
            var green=new Color(.088f,.148f,.052f,1);
            var dry=new Color(.32f,.22f,.095f,1);
            var soil=new Color(.084f,.048f,.021f,0);
            if(id<3)
            {
                for(int i=0;i<28;i++)
                {
                    var d=DirAt(R(0,6.28f));
                    var s=Cross(up,d)*R(.004f,.015f);
                    var a=d*R(0,.23f)-up*.042f;
                    var mid=a+up*R(.1f,.32f)+d*.052f;
                    var tip=mid+d*R(.05f,.22f)+(mid-a)*R(.05f,.82f);
                    var tint=(id==2?dry:green)*R(.46f,1.27f);
                    var bend=s*.75f+d*.003f;
                    Tri(a-s,a+s,mid-bend,soil,soil,tint*.36f);
                    Tri(mid-bend,mid+bend,a+s,tint*.36f,tint*.87f,soil);
                    Tri(mid-bend,mid+bend,tip,tint*.36f,tint*.87f,tint*1.28f);
                }
            }
            else if(id==3 || id==4)
            {
                for(int i=0;i<10;i++)
                {
                    var d=DirAt(i*2.4f);
                    var side=Cross(up,d);
                    float length=R(.28f,.72f);
                    float h=R(.25f,.62f);
                    var tint=green*R(.68f,1.56f);
                    Vector3 Leaf(float t) => d*t*length+up*(h*Sin(t*2.48f)-.025f);
                    for(int j=0;j<10;j++)
                    {
                        float t=j*.1f;
                        var a=Leaf(t);var b=Leaf(t+.1f);
                        Stem(a,b,.006f,tint*.65f);
                        if(j==0)continue;
                        for(int k=-1;k<=1;k+=2)
                        {
                            var tip=b+side*k*(1-t*.83f)*.14f+up*.025f;
                            var inner=Vector3.LerpUnclamped(a,b,.36f);
                            var c=tint*(.5f+.49f*t);
                            Tri(a,inner,tip,c*.55f,c*.76f,c);
                            if(id==4)Tri(a,tip,(a+inner)*.5f+side*k*.028f,c,c,c*.85f);
                        }
                    }
                }
            }
            else if(id==5 || id==6)
            {
                for(int i=0;i<(id==5?8:3);i++)
                {
                    var p=DirAt(i*2.4f)*R(0,.29f);
                    float r=id==5?R(.018f,.09f):R(.038f,.083f);
                    var tint=id==5?new Color(.16f,.145f,.11f,0)*R(.48f,1.38f):new Color(.46f,.142f,.045f,0);
                    if(id==6)
                    {
                        var top=p+up*r*1.53f;
                        for(int k=0;k<4;k++)Stem(p-up*.04f+DirAt(k*1.57f)*r*.13f,top,r*.2f,dry);
                        p=top;
                    }
                    for(int k=0;k<8;k++)
                    {
                        Vector3 Rim(int n)=>p+DirAt(n*PI/4)*r*(id==6?1:.88f+.19f*Sin(n*PI*.75f+i))
                            + up*r*(id==6?.12f:.14f+.12f*Cos(n*PI*.5f+i));
                        var a=Rim(k);var b=Rim(k+1);
                        var peak=p+up*r*(id==6?.73f:.36f+.14f*Sin(i))+DirAt(i)*r*(id==6?0:.34f);
                        Tri(a,peak,b,tint*.58f,tint,tint*.83f);
                        Tri(a,b,p+down*(id==6?.012f:r),tint*.52f,tint*.5f,soil);
                    }
                }
            }
            else
            {
                for(int i=0;i<26;i++)
                {
                    var p=DirAt(i*2.4f)*R(.05f,.53f)+up*.018f;
                    var d=DirAt(R(0,6.28f));
                    var side=Cross(up,d);
                    float w=i<17?.003f:.029f;
                    var c=new Color(.31f,.142f,.037f,0)*R(.33f,1.1f);
                    Tri(p-side*w,p+side*w,p+d*.105f+up*.015f,c,c*.65f,c);
                    Tri(p-side*w,p+side*w,p-d*.052f,c,c*.65f,soil);
                    if(i<1)Stem(p,p+d*.36f,.012f,soil);
                }
            }
            var mesh=Asset("Cover"+id+".asset",()=>new Mesh());
            mesh.Clear();
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Accents(Transform root)
        {
            var rockRoot=Node("Outcrops",root).transform;
            var rand=random;
            random=new System.Random(settings.generationSeed ^ 8651 ^ 783);
            var anchors=new[]{new Vector2(-7.85f,-32),new Vector2(3.8f,-27),new Vector2(-8,-16),
                new Vector2(1.3f,-10),new Vector2(21.3f,3.17f),new Vector2(7.7f,18.13f),new Vector2(-13,-21),new Vector2(-19,-12)};
            foreach(var a in anchors)
            for(int i=0;i<RoundToInt(5*settings.rockDensity);i++)
            {
                float x=a.x+R(-1.32f,1.32f), z=a.y+R(-1.2f,1.2f);
                if(Edge(x,z)<.46f || Hut(x,z)<8.6f)continue;
                var rock=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(
                    "Assets/ZNS3D/FREE_VEGETATION_PACK/PREFABS/Rock_"+(1+i%3)+".prefab"),rockRoot);
                float scale=i==0?1.28f:R(.32f,1.06f);
                rock.transform.SetPositionAndRotation(Ground(x,z,-.18f*scale),Quaternion.Euler(R(-12,12),R(0,360),R(-15,15)));
                rock.transform.localScale=new Vector3(scale,scale*R(.74f,1.23f),scale);
            }
            var hut=root.parent.Find("Props/Abandoned_Ranger_Cabin");
            var trim=Node("Joinery",root).transform;
            trim.SetPositionAndRotation(hut.position,hut.rotation);
            trim.localScale=hut.localScale;
            var wood=Lit("Cladding",new Color(.78f,.84f,.82f),"WoodPlanks");
            var trimMat=Lit("Ochre",new Color(.88f,.56f,.29f),"WoodPlanks");
            var sill=Lit("Pitch",new Color(.46f,.5f,.48f),"WoodPlanks");
            var metal=Lit("Oxide",new Color(.67f,.61f,.51f),"RustyMetal");
            var cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            void Beam(Material mat,float x,float y,float z,float w,float h,float d,float roll=0,float pitch=0)
            {
                var g=Node("Timber",trim);
                g.transform.localPosition=new Vector3(x,y,z);
                g.transform.localRotation=Quaternion.Euler(pitch,0,roll);
                g.transform.localScale=new Vector3(w,h,d);
                Draw(g,cube,mat);
            }
            foreach(var r in hut.GetComponentsInChildren<Renderer>())
                if(r.name.StartsWith("Wall_")||r.name.StartsWith("Gable_"))r.sharedMaterial=wood;
            wood.SetTextureScale("_BaseMap",new Vector2(1.35f,1.15f));
            foreach(float s in new[]{-1f,1f})
            {
                Beam(sill,3.45f*s,1.7f,2.99f,.2f,3.4f,.23f);
                Beam(trimMat,.92f*s,1.2f,3,.14f,2.4f,.22f);
                Beam(wood,1.51f*s,1.34f,4.19f,.16f,2.68f,.16f);
                Beam(sill,1.51f*s,.15f,4.19f,.2f,.35f,.2f);
                Beam(wood,1.18f*s,2.27f,4.19f,.87f,.105f,.12f,42*s);
                Beam(trimMat,1.93f*s,4.16f,3.38f,4.3f,.17f,.16f,-22*s);
                Beam(sill,3.49f*s,1.7f,-2.82f,.211f,3.41f,.244f);
                Beam(wood,3.48f*s,3.32f,0,.229f,.215f,5.79f);
                Beam(sill,4.095f*s,3.228f,0,.161f,.202f,6.97f);
                Beam(sill,3.6f*s,.139f,0,.177f,.278f,5.91f);
                Beam(trimMat,1.93f*s,4.16f,-3.38f,4.3f,.17f,.16f,-22*s);
                for(int j=0;j<5;j++)
                {
                    float z=-2.58f+j*1.29f;
                    Beam(wood,3.805f*s,3.135f,z,.86f,.122f,.136f,-22*s);
                    Beam(sill,3.676f*s,.26f,z,.103f,.524f,.243f);
                }
                // Return rail and short step leave a full-width walkable centre.
                Beam(wood,1.516f*s,.997f,3.536f,.115f,.107f,1.203f);
                for(int j=0;j<4;j++) Beam(sill,1.517f*s,.515f,3.174f+.239f*j,.053f,.84f,.053f);
                Beam(wood,2.26f*s,.28f,2.99f,2.54f,.34f,.135f);
                for(int i=0;i<4;i++)Beam(sill,s*(1.3f+i*.57f),.87f,3,.056f,.85f,.07f);
            }
            Beam(sill,0,3.38f,3.06f,7.4f,.23f,.24f);
            Beam(trimMat,0,2.465f,3,2.13f,.14f,.22f);
            Beam(wood,0,2.61f,4.17f,3.66f,.17f,.2f);
            Beam(metal,0,2.85f,3.66f,3.89f,.13f,1.84f,0,12);
            for(int i=0;i<9;i++)Beam(wood,0,.044f,3.05f+i*.184f,3.55f,.119f,.175f);
            Beam(sill,0,-.03f,4.62f,3.6f,.24f,.11f);
            Beam(sill,0,.142f,-2.93f,7.02f,.325f,.184f);
            Beam(wood,0,.027f,4.82f,3.48f,.083f,.344f);
            Beam(metal,0,5.122f,0,.31f,.095f,7.095f);
            Beam(sill,0,3.325f,-2.695f,6.785f,.165f,.171f);
            Beam(metal,1.08f,2.48f,3.8f,.026f,.586f,.026f);
            Prop(trim,"StormLamp",1.08f,1.778f,3.8f);
            var porch=Node("Lamp spill",trim).AddComponent<Light>();
            porch.transform.localPosition=new Vector3(1.08f,1.67f,3.8f);
            porch.type=LightType.Point;
            porch.range=5;
            porch.color=new Color(1,.63f,.31f);
            porch.intensity=2.23f;
            var border=Node("Outer forest",root).transform;
            for(int i=0;i<RoundToInt(168*settings.backgroundForestDensity);i++)
            {
                float angle=i*2.4f;
                var p=DirAt(angle);
                p*=R(51,69)/Max(Abs(p.x),Abs(p.z));
                int variant=i%5;
                var mesh=Load<GameObject>(Dir+"Fir"+variant+".fbx").transform.Find("Fir"+variant+"Tier2").GetComponent<MeshFilter>().sharedMesh;
                var r=Draw(Node("Far fir",border),mesh,Load<Material>(Dir+"Cambium.mat"),Load<Material>(Dir+"Needles1.mat"));
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.transform.position=Ground(p.x,p.z,-3);
                r.transform.localRotation=Quaternion.Euler(0,R(0,360),0);
                r.transform.localScale=one*R(.85f,1.79f);
            }
            random=rand;
        }

        static partial void Details(Transform root)
        {
            Accents(root);
            var cover=Node("Field layer",root).AddComponent<GroundCover>();
            cover.terrain=Terrain.activeTerrain;
            cover.material=Asset("Meadow.mat",()=>new Material(Shader.Find("DebtHunt/Forest litter")));
            cover.material.enableInstancing=settings.enableGPUInstancing;
            cover.material.SetTexture("_LitterMap",Map("ForestFloor","Albedo"));
            cover.patches=new GroundCover.Patch[8];
            for(int k=0;k<8;k++)
            {
                var mesh=CoverMesh(k);
                var items=new List<Vector4>();
                int total=new[]{12300,12900,3600,1350,720,4600,380,5100}[k];
                float density=k<3?settings.grassDensity:k==5?settings.rockDensity:settings.undergrowthDensity;
                for(int i=0;i<RoundToInt(total*Max(1,density));i++)
                {
                    float x=R(-48,48),z=R(-48,48);
                    if(i%3==0)x=Road(z)+R(-6,6);
                    float edge=Edge(x,z);
                    if(Hut(x,z)<4.8f||data.GetSteepness(.5f+x/100,.5f+z/100)>39)continue;
                    float n=N(x*.27f+3*k,z*.27f);
                    if(k==5||k==7)
                    {
                        if(edge<-.72f&&R()<.77f)continue;
                    }
                    else if(edge<-.18f || n<.36f || (k==6&&Y(x,z)>2.4f))continue;
                    float scale=R(.55f,1.4f);
                    if(k<3)scale*=Lerp(.43f,1.31f,n)*Lerp(.3f,1,Ease(-.15f,.86f,edge));
                    if(k==3||k==4)scale*=.82f;
                    if(k==5)scale*=edge<0?.46f:1.35f;
                    float yaw=R(0,360);
                    if(Keep(i,density) && YardWear(x,z)<.36f && !InsideServiceArea(x,z))items.Add(new Vector4(x*Scale,z*Scale,yaw,scale));
                }
                cover.patches[k]=new GroundCover.Patch{mesh=mesh,placements=items.ToArray(),distance=k<5?28:13};
            }
        }
    }
}
