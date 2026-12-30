using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Small parts for the work at the bench, made when they are needed: turned ones (bolts, knobs, lenses), cut ones (plates, wheels,
    // fragments) and cables. Metres. The one who works looks along +z, so everything grows towards -z.
    internal static class MendForge
    {
        static readonly Dictionary<string,Mesh> meshes=new();
        static readonly Dictionary<(Color,float,float,Color),Material> materials=new();
        internal static readonly Color Steel=new(.62f,.64f,.66f),Dark=new(.10f,.105f,.11f),Brass=new(.80f,.60f,.27f),Copper=new(.80f,.42f,.24f),Rust=new(.42f,.21f,.11f),
            Leather=new(.33f,.19f,.10f),Marble=new(.83f,.81f,.76f),Board=new(.10f,.27f,.17f),Cream=new(.84f,.79f,.66f),Rubber=new(.055f,.055f,.06f),Amber=new(1,.62f,.2f),Wood=new(.36f,.23f,.13f);
        // Wires differ by their letter first and by their colour second: not everybody sees colours alike.
        internal static readonly Color[] Wires={new(.78f,.16f,.12f),new(.16f,.36f,.75f),new(.88f,.72f,.18f),new(.88f,.88f,.85f),new(.30f,.60f,.28f)};
        internal const string Letters="ABCDE";

        internal static Material Mat(Color color,float metal=0,float smooth=.35f,Color glow=default)
        {
            var key=(color,metal,smooth,glow);
            if(materials.TryGetValue(key,out var m) && m) return m;
            return materials[key]=Own(color,metal,smooth,glow);
        }
        internal static Material Own(Color color,float metal=0,float smooth=.35f,Color glow=default)
        {
            var from=CampaignKit.Active.bright ? CampaignKit.Active.bright : CampaignKit.Active.ink;
            var m=new Material(from) {name="Mend"};
            m.SetColor("_BaseColor",color);
            m.SetFloat("_Metallic",metal);
            m.SetFloat("_Smoothness",smooth);
            m.SetColor("_EmissionColor",glow);
            return m;
        }

        internal static Transform Put(Transform parent,string name,Mesh mesh,Material material,Vector3 at,Quaternion turn=default,bool shadow=true)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            go.transform.localPosition=at;
            go.transform.localRotation=turn==default ? Quaternion.identity : turn;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
        internal static Transform Node(Transform parent,string name,Vector3 at=default)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=at;
            return t;
        }

        internal static TMPro.TextMeshPro Label(Transform parent,string words,Vector3 at,float size,Color color,float wide=.1f)
        {
            var t=new GameObject("Label").AddComponent<TMPro.TextMeshPro>();
            t.transform.SetParent(parent,false);
            t.rectTransform.sizeDelta=new Vector2(wide,size*1.4f);
            t.transform.localPosition=at;
            if(CampaignFonts.Strong) t.font=CampaignFonts.Strong;
            t.fontSize=size*10;
            t.alignment=TMPro.TextAlignmentOptions.Center;
            t.textWrappingMode=TMPro.TextWrappingModes.NoWrap;
            t.color=color;
            t.text=words;
            return t;
        }

        // --- meshes ----------------------------------------------------------------------------------------------

        sealed class Heap
        {
            internal readonly List<Vector3> at=new(),normal=new();
            internal readonly List<Vector2> uv=new();
            internal readonly List<int> faces=new();
            internal int Add(Vector3 p,Vector3 n,Vector2 t) { at.Add(p); normal.Add(n); uv.Add(t); return at.Count-1; }
            // Whichever way round the corners come, the front is where the normals point.
            internal void Face(int a,int b,int c)
            {
                var way=Vector3.Cross(at[b]-at[a],at[c]-at[a]);
                if(Vector3.Dot(way,normal[a]+normal[b]+normal[c])<0) (b,c)=(c,b);
                faces.Add(a); faces.Add(b); faces.Add(c);
            }
            internal Mesh Make(string name)
            {
                var m=new Mesh {name=name};
                m.SetVertices(at);
                m.SetNormals(normal);
                m.SetUVs(0,uv);
                m.SetTriangles(faces,0);
                m.RecalculateBounds();
                return m;
            }
        }

        // Turned on a lathe: pairs of radius and height towards the eye, from the back to the front. Six sides make a nut.
        internal static Mesh Lathe(int sides,params float[] line)
        {
            string key="l"+sides+":"+string.Join(",",line);
            if(meshes.TryGetValue(key,out var had) && had) return had;
            var h=new Heap();
            bool round=sides>10;
            for(int k=0;k+3<line.Length;k+=2)
            {
                float r0=line[k],h0=line[k+1],r1=line[k+2],h1=line[k+3];
                if(Mathf.Abs(r0-r1)+Mathf.Abs(h0-h1)<1e-6f) continue;
                // Across the line, outwards.
                float nr=h1-h0,nz=r0-r1,l=Mathf.Sqrt(nr*nr+nz*nz);
                nr/=l; nz/=l;
                for(int i=0;i<sides;i++)
                {
                    float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides,m=(a+b)*.5f;
                    Vector3 P(float r,float z,float w) => new(Mathf.Cos(w)*r,Mathf.Sin(w)*r,-z);
                    Vector3 N(float w) => new(Mathf.Cos(round ? w : m)*nr,Mathf.Sin(round ? w : m)*nr,-nz);
                    int p=h.Add(P(r0,h0,a),N(a),new Vector2(i/(float)sides,h0*8)),q=h.Add(P(r0,h0,b),N(b),new Vector2((i+1)/(float)sides,h0*8)),
                        s=h.Add(P(r1,h1,b),N(b),new Vector2((i+1)/(float)sides,h1*8)),t=h.Add(P(r1,h1,a),N(a),new Vector2(i/(float)sides,h1*8));
                    if(r0>1e-6f) h.Face(p,q,s);
                    if(r1>1e-6f) h.Face(p,s,t);
                }
            }
            return meshes[key]=h.Make("Turned");
        }

        // Cut out of a plate. The rim of the front is broken a little, that is what catches the light.
        internal static Mesh Slab(IReadOnlyList<Vector2> outline,float deep,float edge=.0012f,string key=null)
        {
            if(key!=null && meshes.TryGetValue(key,out var had) && had) return had;
            var o=new List<Vector2>(outline);
            float area=0;
            for(int i=0;i<o.Count;i++) { var a=o[i]; var b=o[(i+1)%o.Count]; area+=a.x*b.y-b.x*a.y; }
            if(area<0) o.Reverse();
            int n=o.Count;
            var inner=new Vector2[n];
            for(int i=0;i<n;i++)
            {
                Vector2 a=(o[i]-o[(i+n-1)%n]).normalized,b=(o[(i+1)%n]-o[i]).normalized;
                Vector2 na=new(-a.y,a.x),nb=new(-b.y,b.x),m=(na+nb).normalized;
                inner[i]=o[i]+m*(edge/Mathf.Max(.5f,Vector2.Dot(m,na)));
            }
            var h=new Heap();
            Vector2 U(Vector2 p) => p*4+new Vector2(.5f,.5f);
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                var way=(o[j]-o[i]).normalized;
                var side=new Vector3(way.y,-way.x,0);
                Vector3 a=new(o[i].x,o[i].y,0),b=new(o[j].x,o[j].y,0),c=new(o[j].x,o[j].y,edge-deep),d=new(o[i].x,o[i].y,edge-deep),
                    e=new(inner[j].x,inner[j].y,-deep),f=new(inner[i].x,inner[i].y,-deep);
                int p=h.Add(a,side,U(a)),q=h.Add(b,side,U(b)),r=h.Add(c,side,U(c)),s=h.Add(d,side,U(d));
                h.Face(p,q,r); h.Face(p,r,s);
                var slant=(side+Vector3.back).normalized;
                p=h.Add(d,slant,U(d)); q=h.Add(c,slant,U(c)); r=h.Add(e,slant,U(e)); s=h.Add(f,slant,U(f));
                h.Face(p,q,r); h.Face(p,r,s);
            }
            int first=h.at.Count;
            for(int i=0;i<n;i++) h.Add(new Vector3(inner[i].x,inner[i].y,-deep),Vector3.back,U(inner[i]));
            foreach(var (a,b,c) in Ears(inner)) h.Face(first+a,first+b,first+c);
            var made=h.Make("Cut");
            if(key!=null) meshes[key]=made;
            return made;
        }

        static IEnumerable<(int,int,int)> Ears(Vector2[] p)
        {
            var left=new List<int>();
            for(int i=0;i<p.Length;i++) left.Add(i);
            static float Side(Vector2 a,Vector2 b,Vector2 c) => (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
            int guard=p.Length*p.Length;
            while(left.Count>3 && guard-->0)
            {
                bool cut=false;
                for(int i=0;i<left.Count && !cut;i++)
                {
                    int a=left[(i+left.Count-1)%left.Count],b=left[i],c=left[(i+1)%left.Count];
                    if(Side(p[a],p[b],p[c])<=0) continue;
                    bool free=true;
                    foreach(int k in left)
                        if(k!=a && k!=b && k!=c && Side(p[a],p[b],p[k])>=0 && Side(p[b],p[c],p[k])>=0 && Side(p[c],p[a],p[k])>=0) { free=false; break; }
                    if(!free) continue;
                    yield return (a,b,c);
                    left.RemoveAt(i);
                    cut=true;
                }
                if(!cut) break;
            }
            for(int i=1;i+1<left.Count;i++) yield return (left[0],left[i],left[i+1]);
        }

        internal static Mesh Plate(float wide,float tall,float deep,float round=.004f,float edge=.0015f) =>
            Slab(Rounded(wide,tall,round),deep,edge,$"p{wide},{tall},{deep},{round},{edge}");
        internal static List<Vector2> Rounded(float wide,float tall,float round)
        {
            var o=new List<Vector2>();
            float x=wide*.5f-round,y=tall*.5f-round;
            foreach(var (cx,cy,from) in new[]{(x,y,0f),(-x,y,90f),(-x,-y,180f),(x,-y,270f)})
                for(int i=0;i<=4;i++) { float a=(from+i*22.5f)*Mathf.Deg2Rad; o.Add(new Vector2(cx+Mathf.Cos(a)*round,cy+Mathf.Sin(a)*round)); }
            return o;
        }
        internal static Mesh Gear(int teeth,float radius,float deep)
        {
            var o=new List<Vector2>();
            float tall=.0052f;
            for(int i=0;i<teeth;i++)
                foreach(var (part,r) in new[]{(-.30f,-.5f),(-.16f,.5f),(.16f,.5f),(.30f,-.5f)})
                { float a=(i+part)*2*Mathf.PI/teeth,far=radius+tall*r; o.Add(new Vector2(Mathf.Cos(a)*far,Mathf.Sin(a)*far)); }
            return Slab(o,deep,.0008f,$"g{teeth},{radius},{deep}");
        }

        // A cable that is laid anew whenever its ends move.
        internal sealed class Cable
        {
            const int Sides=7;
            readonly Mesh mesh;
            readonly int n;
            readonly Vector3[] at,normal;
            internal readonly Transform body;
            readonly float thick;
            internal Cable(Transform parent,int points,float thick,Material material)
            {
                n=points;
                this.thick=thick;
                at=new Vector3[n*Sides];
                normal=new Vector3[n*Sides];
                mesh=new Mesh {name="Cable"};
                mesh.MarkDynamic();
                mesh.vertices=at;
                var f=new int[(n-1)*Sides*6];
                int k=0;
                for(int i=0;i+1<n;i++)
                    for(int s=0;s<Sides;s++)
                    {
                        int a=i*Sides+s,b=i*Sides+(s+1)%Sides,c=a+Sides,d=b+Sides;
                        f[k++]=a; f[k++]=b; f[k++]=c; f[k++]=b; f[k++]=d; f[k++]=c;
                    }
                mesh.triangles=f;
                body=Put(parent,"Cable",mesh,material,Vector3.zero);
                body.gameObject.AddComponent<Gone>().mesh=mesh;
            }
            internal void Lay(System.Func<float,Vector3> way)
            {
                Vector3 before=way(0),side=Vector3.zero;
                for(int i=0;i<n;i++)
                {
                    var p=way(i/(n-1f));
                    var along=(way(Mathf.Min(1,(i+.5f)/(n-1f)))-way(Mathf.Max(0,(i-.5f)/(n-1f)))).normalized;
                    if(along==Vector3.zero) along=Vector3.right;
                    side=i==0 ? Vector3.Cross(along,Mathf.Abs(along.z)<.9f ? Vector3.forward : Vector3.up).normalized : Vector3.ProjectOnPlane(side,along).normalized;
                    var over=Vector3.Cross(along,side);
                    for(int s=0;s<Sides;s++)
                    {
                        float a=s*Mathf.PI*2/Sides;
                        var o=side*Mathf.Cos(a)+over*Mathf.Sin(a);
                        at[i*Sides+s]=p+o*thick;
                        normal[i*Sides+s]=o;
                    }
                    before=p;
                }
                mesh.vertices=at;
                mesh.normals=normal;
                mesh.RecalculateBounds();
            }
            // From here to there, hanging a little and lifted towards the eye.
            internal void Hang(Vector3 a,Vector3 b,float sag,float lift) => Lay(t=>Vector3.Lerp(a,b,t)+new Vector3(0,-sag,-lift)*(4*t*(1-t)));
            internal void Coil(Vector3 a,Vector3 b,float radius,int turns) => Lay(t=>
            {
                float w=t*turns*2*Mathf.PI,r=radius*Mathf.Clamp01(Mathf.Min(t,1-t)*12);
                var side=Vector3.Cross((b-a).normalized,Vector3.forward);
                return Vector3.Lerp(a,b,t)+side*(Mathf.Cos(w)*r)+Vector3.back*(Mathf.Sin(w)*r);
            });
        }
        sealed class Gone : MonoBehaviour { internal Mesh mesh; void OnDestroy() { if(mesh) Destroy(mesh); } }
    }
}
