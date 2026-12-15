using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DebtHunt.Art
{
    public static partial class BorealPass
    {
        const string Catalogue="Assets/Art/ProceduralProps/";
        static readonly string[] Kit={
            "Bunk","CabinDoor","Cup","Deadfall","FieldGenerator","FireRing","Flue","FrontBay",
            "IronStove","JerryCan","Kettle","Logbook","Pallet","PantrySet","RepairBench","RoofTruss",
            "Runner","RustyBarrel","SideBay","SpindleChair","SplitFence","SplitLogs","StormLamp","Stump",
            "SupplyRack","ToolBoard","TrestleTable","WoodenCabinet","WoodenCrate","Woodshed"
        };

        internal static void CheckCabinKit()
        {
            foreach(var name in Kit)
            {
                var prefab=Load<GameObject>(Catalogue+name+".prefab");
                if(!prefab.GetComponent<MeshFilter>().sharedMesh || !prefab.GetComponent<Collider>())
                    throw new System.InvalidOperationException("Incomplete Sculta prop "+name);
            }
            if(!Shader.Find("DebtHunt/Moving Needles")) throw new System.InvalidOperationException("Missing needle shader");
        }

        // Project the terrain's design coordinates onto the cabin's local X/Z axes.
        static Vector2 Yard(float x,float z)
        {
            x-=16; z-=12;
            return new Vector2(-.7660444f*x+.6427876f*z,-.6427876f*x-.7660444f*z);
        }
        static bool InsideServiceArea(float x,float z)
        {
            if(Hut(x,z)>10) return false;
            var p=Yard(x,z);
            return (Abs(p.x+6.22f)<2.05f && Abs(p.y+1.33f)<2.06f) ||
                   (p-new Vector2(5.89f,1.62f)).sqrMagnitude<1.17f;
        }
        static float YardWear(float x,float z)
        {
            if(Hut(x,z)>10) return 0;
            var p=Yard(x,z);
            var q=new Vector2(Max(0,Abs(p.x)-2.93f),Max(0,Abs(p.y)-2.35f));
            float trail=Abs(q.magnitude-1.21f)-.33f;
            float camp=(p-new Vector2(5.89f,1.62f)).magnitude-1.83f;
            float shelter=Max(Abs(p.x+6.22f)-2,Abs(p.y+.5f)-1.86f);
            float approach=Max(Abs(p.x)-1.48f,Abs(p.y-4.22f)-1.29f);
            var d=Min(Min(trail,approach),Min(camp,shelter));
            return Ease(.58f,-.33f,d+.58f*(N(1.18f*x,1.18f*z)-.5f));
        }

        static Transform Prop(Transform parent,string name,float x,float y,float z,float yaw=0,float size=1)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Catalogue+name+".prefab"),parent);
            var t=go.transform;
            t.localPosition=new Vector3(x,y,z);
            t.localRotation=Quaternion.Euler(0,yaw,0);
            t.localScale=Vector3.one*size;
            if(name=="Runner" || name=="Deadfall") go.GetComponent<Collider>().enabled=false;
            if(settings.enableLOD && (name=="SplitLogs" || name=="FieldGenerator" || name=="PantrySet" ||
                name=="Cup" || name=="Kettle" || name=="Logbook" || name=="Deadfall" || name=="JerryCan"))
            {
                var group=go.AddComponent<LODGroup>();
                group.fadeMode=LODFadeMode.CrossFade;
                group.animateCrossFading=true;
                group.SetLODs(new[]{new LOD(.021f,new Renderer[]{go.GetComponent<MeshRenderer>()})});
                group.RecalculateBounds();
            }
            return t;
        }

        static void Glow(Transform parent,string name,Vector3 pos,float range,float power,Color color)
        {
            var l=Node(name,parent).AddComponent<Light>();
            l.transform.localPosition=pos;
            l.type=LightType.Point;
            l.shadows=LightShadows.None;
            l.color=color; l.range=range; l.intensity=power;
        }

        static void Furnish(Transform root)
        {
            var cabin=root.parent.Find("Props/Abandoned_Ranger_Cabin");
            // Preserve the original kit, replacing its solid window walls and placeholder furniture.
            foreach(string name in new[]{"Interior_CoverWall","Interior_Table","Interior_Crate","Wall_Left",
                "Wall_Right","Wall_Front_Left","Wall_Front_Right","AmberWindows"})
                cabin.Find(name).gameObject.SetActive(false);
            var room=Node("Ranger quarters",root).transform;
            room.SetPositionAndRotation(cabin.position,cabin.rotation);
            room.localScale=cabin.localScale;
            const float floor=.021f;
            foreach(float s in new[]{-1f,1f})
            {
                Prop(room,"FrontBay",s*2.2f,0,2.8f,180);
                Prop(room,"SideBay",s*3.5f,0,0,-s*90);
                Prop(room,"RoofTruss",0,3.14f,s*2.33f);
            }
            Prop(room,"RoofTruss",0,3.14f,0);
            Prop(room,"CabinDoor",-1.10f,.11f,1.98f,107);
            Prop(room,"Runner",-.05f,floor,.89f,2);
            Prop(room,"Bunk",-2.71f,floor,-1.37f,180);
            Prop(room,"WoodenCrate",-1.85f,floor,-2.15f,5,.59f);
            Prop(room,"Logbook",-1.86f,.554f,-2.11f,34);
            Prop(room,"WoodenCabinet",-.94f,floor,-2.32f,180);
            Prop(room,"SupplyRack",.306f,floor,-2.396f,180);
            for(int i=0;i<4;i++)
            {
                float y=floor+.13f+.409f*i;
                Prop(room,"PantrySet",.307f+(i%2==0?.18f:-.15f),y,-2.37f,180);
                if(i%2==0) Prop(room,"WoodenCrate",.012f,y,-2.39f,180,.326f);
                else Prop(room,"Cup",.649f,y,-2.29f,19*i,1.29f);
            }
            Prop(room,"IronStove",2.095f,floor,-1.70f,180);
            Prop(room,"Flue",1.93f,.997f,-1.571f);
            Prop(room,"Kettle",2.237f,.88f,-1.59f,170);
            Prop(room,"SplitLogs",2.932f,floor,-1.738f,93,.82f);
            Glow(room,"Firebox",new Vector3(2.102f,.602f,-1.135f),2.25f,2.12f,new Color(1,.368f,.122f));

            Prop(room,"TrestleTable",1.959f,floor,.8f);
            Prop(room,"SpindleChair",1.709f,floor,1.548f,11);
            Prop(room,"SpindleChair",2.063f,floor,-.013f,192);
            Prop(room,"StormLamp",2.47f,.787f,.819f,8);
            Prop(room,"Cup",1.797f,.787f,1.037f,31);
            Prop(room,"Cup",2.205f,.787f,.572f,184);
            Prop(room,"Logbook",1.647f,.787f,.653f,-18);
            Glow(room,"Supper light",new Vector3(2.46f,1.255f,.82f),4.38f,3.65f,new Color(1,.70f,.405f));

            Prop(room,"RepairBench",-2.835f,floor,1.376f,-90);
            Prop(room,"ToolBoard",-3.288f,1.137f,1.509f,-90);
            Prop(room,"StormLamp",-2.84f,.943f,2.061f);
            Prop(room,"Logbook",-2.703f,.943f,1.303f,76);
            Prop(room,"WoodenCrate",-2.89f,.26f,1.5f,90,.536f);
            Glow(room,"Workbench light",new Vector3(-2.573f,1.493f,1.875f),3.85f,2.64f,new Color(1,.736f,.461f));
        }

        static void Camp(Transform root)
        {
            var yard=Node("Camp",root).transform;
            var hut=root.parent.Find("Props/Abandoned_Ranger_Cabin");
            yard.SetPositionAndRotation(hut.position,hut.rotation);
            Transform Place(string name,float x,float z,float angle=0,float size=1,float lift=0)
            {
                var p=yard.TransformPoint(new Vector3(x*Scale,0,z*Scale));
                return Prop(yard,name,x*Scale,Y(p.x/Scale,p.z/Scale)-yard.position.y+lift,z*Scale,angle,size);
            }
            var shed=Place("Woodshed",-6.22f,-.78f,180,1,-.043f);
            Prop(shed,"Pallet",-.925f,.049f,0);
            Prop(shed,"SplitLogs",-.937f,.185f,-.18f,0,.86f);
            Prop(shed,"SplitLogs",-.939f,.185f,.30f,0,.63f);
            Prop(shed,"FieldGenerator",.606f,.05f,-.146f,-4);
            Prop(shed,"JerryCan",1.384f,.046f,-.157f,15);
            Prop(shed,"JerryCan",1.34f,.046f,.089f,-8);
            Prop(shed,"StormLamp",1.44f,.047f,.474f);
            Place("Pallet",-5.99f,-2.727f,4);
            var basePallet=Place("Pallet",-5.99f,-2.727f,4,1,.136f);
            Prop(basePallet,"RustyBarrel",-.269f,.136f,.063f);
            Prop(basePallet,"RustyBarrel",.326f,.136f,-.019f,127,.855f);
            Place("FireRing",5.89f,1.62f,37,1.06f,-.032f);
            Place("Stump",6.92f,.539f,41,.83f,-.081f);
            Place("Stump",5.544f,3.035f,13,.824f,-.089f);
            Place("WoodenCrate",7.384f,1.77f,9,.69f,-.014f);
            for(int i=0;i<3;i++) Place("SplitFence",4.833f,-4.32f+2.37f*i,89,1,-.117f);
            Place("SplitFence",6.092f,-5.321f,-8,1,-.155f);
            Place("SplitFence",-5.887f,3.483f,-14,1,-.143f);
        }

        // Move existing trees from two clearings to their edges. Keep the placement RNG untouched.
        static void Glades(Transform root)
        {
            var trees=root.Find("Conifers");
            var all=new Vector2[trees.childCount];
            for(int i=0;i<all.Length;i++)
            {
                var p=trees.GetChild(i).position/Scale;
                all[i]=new Vector2(p.x,p.z);
            }
            var a=new Vector2(-21,7); var b=new Vector2(13,-18); var hut=new Vector2(16,12);
            for(int i=0;i<all.Length;i++)
            {
                var p=all[i];
                var center=(p-a).sqrMagnitude<33?a:(p-b).sqrMagnitude<19?b:hut;
                if(center==hut && (p-hut).sqrMagnitude>86) continue;
                for(int j=0;j<48;j++)
                {
                    float radius=(center==hut?9.56f:center==a?5.97f:4.57f)+.108f*j;
                    float angle=2.4f*j+i*.24f;
                    var q=center+new Vector2(Cos(angle),Sin(angle))*radius;
                    if(Edge(q.x,q.y)<1.89f || (q-hut).sqrMagnitude<86) continue;
                    bool clear=true;
                    for(int k=0;k<all.Length;k++)
                        if(k!=i && (q-all[k]).sqrMagnitude<3.81f) { clear=false; break; }
                    if(!clear)continue;
                    trees.GetChild(i).position=Ground(q.x,q.y,-.09f);
                    all[i]=q;
                    break;
                }
            }
            var breaks=Node("Windfall",root).transform;
            void At(string name,float x,float z,float yaw,float size,float lift)
            {
                var item=Prop(breaks,name,0,0,0,yaw,size);
                item.position=Ground(x,z,lift);
                item.rotation=Quaternion.FromToRotation(Vector3.up,data.GetInterpolatedNormal(.5f+x*.01f,.5f+z*.01f))*item.rotation;
            }
            At("Stump",-17.38f,5.88f,11,1.1f,-.14f);
            At("Stump",-24.17f,9.64f,78,.89f,-.132f);
            At("Stump",12.724f,-20.903f,31,1.26f,-.135f);
            At("Stump",-6.68f,-27.32f,62,.98f,-.124f);
            At("Stump",5.875f,-16.06f,5,.75f,-.128f);
            for(int i=0;i<13;i++)
            {
                float z=-34+i*5.49f,x=Road(z)+(i%2==0?-1:1)*(3.3f+1.2f*Sin(i*7.14f));
                if(Edge(x,z)>.84f)At("Deadfall",x,z,i*131f,.76f+.208f*Cos(i*2.9f),-.032f);
            }
        }
    }
}
