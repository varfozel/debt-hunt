using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // The ruts with their boards, the tree across the road and the strap around a thing on the cart.
    public sealed partial class CampaignScenery
    {
        internal Transform FallenTree { get; private set; }
        BoxCollider trunk;
        NavMeshObstacle trunkBlocks;
        Transform ruts;
        Mesh rutsMesh;
        Material rutsLook,webbing;
        Texture2D rut;
        readonly List<Transform> rutPosts=new();

        void Hazards()
        {
            FallenTree=new GameObject("Fallen tree").transform;
            FallenTree.SetParent(root,false);
            FallenTree.position=nowhere;
            var forest=Undergrowth.Active;
            if(forest && forest.kinds!=null && System.Array.FindIndex(forest.kinds,k=>k.name=="Fallen") is var kind and >=0)
            {
                var look=forest.kinds[kind].tiers[0];
                FallenTree.gameObject.AddComponent<MeshFilter>().sharedMesh=look.mesh;
                FallenTree.gameObject.AddComponent<MeshRenderer>().sharedMaterials=look.materials;
                FallenTree.localScale=Vector3.one*(Rules.TrunkHalf/3.5f*forest.kinds[kind].unit);
            }
            else
            {
                var plain=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                DestroyImmediate(plain.GetComponent<Collider>());
                plain.SetParent(FallenTree,false);
                plain.localScale=new Vector3(2*Rules.TrunkHalf,.5f,.5f);
                plain.localPosition=Vector3.up*.25f;
            }
            // High enough that nobody steps over it with the shafts in his hands. Without them one can jump.
            float unit=FallenTree.localScale.x;
            trunk=FallenTree.gameObject.AddComponent<BoxCollider>();
            trunk.center=new Vector3(0,.3f,0)/unit;
            trunk.size=new Vector3(2*Rules.TrunkHalf,.8f,.6f)/unit;
            if(!Mirror.NetworkClient.active || Mirror.NetworkServer.active)
            {
                trunkBlocks=FallenTree.gameObject.AddComponent<NavMeshObstacle>();
                trunkBlocks.shape=NavMeshObstacleShape.Box;
                trunkBlocks.center=trunk.center;
                trunkBlocks.size=trunk.size;
                trunkBlocks.carveOnlyStationary=false;
                trunkBlocks.carving=true;
            }
            FallenTree.gameObject.SetActive(false);
            if(!CampaignKit.Active.smoke) return;
            rut=Rut();
            rutsLook=Flat(CampaignKit.Active.smoke,rut,new Color(.085f,.062f,.042f,.6f),"Ruts");
            rutsLook.SetFloat("_Dense",1.15f);
            ruts=Sheet("Ruts",rutsLook,out rutsMesh);
        }

        void ForgetHazards() { foreach(var o in new Object[]{rutsMesh,rutsLook,rut,webbing}) if(o) Destroy(o); }

        bool ShowHazard(string id,float value)
        {
            if(id==CampaignState.RutsId) { ShowRuts((int)value==CampaignState.InTheWay); return true; }
            if(id!=CampaignState.TreeId) return false;
            int how=(int)value;
            bool lies=how==CampaignState.InTheWay;
            FallenTree.gameObject.SetActive(lies || how==CampaignState.Cleared);
            trunk.enabled=lies;
            if(trunkBlocks) trunkBlocks.enabled=lies;
            if(!FallenTree.gameObject.activeSelf) return true;
            var pose=state.PoseOf(id);
            float off=state.Level(id+"/side"),half=state.WidthAt(id)*.5f;
            Vector3 along=pose.rotation*Vector3.forward,around=pose.rotation*Vector3.right*Mathf.Sign(off);
            // Its thin end leaves room for the way around. Cleared it lies beside the road, on the other side.
            if(lies) Rest(pose.position+around*(half+Rules.TrunkOver-2*Rules.TrunkHalf),pose.position+around*(half+Rules.TrunkOver));
            else Rest(pose.position-around*(half+1.8f)-along*Rules.TrunkHalf,pose.position-around*(half+1.8f)+along*Rules.TrunkHalf);
            Physics.SyncTransforms();
            state.PathsChanged();
            return true;
        }

        // From end to end over the ground, as high as the highest place below it asks for.
        void Rest(Vector3 thick,Vector3 thin)
        {
            Vector3 a=Floor(thick+Vector3.up*3),b=Floor(thin+Vector3.up*3);
            float lift=0;
            for(int i=1;i<6;i++)
            {
                var p=Vector3.Lerp(a,b,i/6f);
                lift=Mathf.Max(lift,Floor(p+Vector3.up*3).y-p.y);
            }
            FallenTree.SetPositionAndRotation((a+b)*.5f+Vector3.up*(lift-.04f),Quaternion.LookRotation(Vector3.Cross(b-a,Vector3.up))*Quaternion.identity);
            // The model lies along its X.
            FallenTree.rotation=Quaternion.FromToRotation(FallenTree.right,(b-a).normalized)*FallenTree.rotation;
        }

        void ShowRuts(bool on)
        {
            if(ruts) ruts.gameObject.SetActive(on);
            foreach(var post in rutPosts) if(post) post.gameObject.SetActive(on);
            if(!on) return;
            var pose=state.PoseOf(CampaignState.RutsId);
            float off=state.Level(CampaignState.RutsId+"/side"),half=state.WidthAt(CampaignState.RutsId)*.5f;
            Vector3 along=pose.rotation*Vector3.forward,side=pose.rotation*Vector3.right;
            if(ruts)
            {
                var v=new List<Vector3>();
                var uv=new List<Vector2>();
                var t=new List<int>();
                var rng=new System.Random(state.Grid.recipe.Stream(WorldRecipe.Domain.Hazards,2));
                float Any(float a,float b) => a+(b-a)*(float)rng.NextDouble();
                // Two deep tracks that swing, and holes between and beside them.
                for(float z=-Rules.RutsLong*.5f+1;z<Rules.RutsLong*.5f;z+=1.5f)
                    foreach(float x in new[]{-.75f,.75f})
                        Patch(v,uv,t,pose.position+along*z+side*(x+Any(-.14f,.14f)),Quaternion.Euler(0,Any(-7,7),0)*along,Any(.62f,.85f),2.5f,6);
                for(int i=0;i<16;i++)
                    Patch(v,uv,t,pose.position+along*Any(-Rules.RutsLong*.48f,Rules.RutsLong*.48f)+side*Any(-half+.4f,half-.4f),Quaternion.Euler(0,Any(0,360),0)*along,Any(.5f,1.1f),Any(.6f,1.5f),5);
                Fill(rutsMesh,v,uv,t);
                rutsMesh.RecalculateBounds();
            }
            if(rutPosts.Count>0) return;
            // A board for each direction, on the side where nobody has to go around, early enough to stop.
            foreach(int way in new[]{-1,1})
            {
                var p=pose.position+along*(way*(Rules.RutsLong*.5f+9))-side*(Mathf.Sign(off)*(half+1.1f));
                var post=CampaignKit.Place("DH_WAYPOST_V01",root,Floor(p+Vector3.up*3)+Vector3.down*.06f,Quaternion.LookRotation(along*-way)*Quaternion.Euler(0,20*Mathf.Sign(off)*way,0));
                post.name="Ruts post";
                foreach(var c in post.GetComponentsInChildren<Collider>()) Destroy(c);
                Letter(post,new Vector3(.225f,1.85f,-.109f),3,"DEEP RUTS");
                Letter(post,new Vector3(-.235f,1.55f,-.109f),-4,"TIE LOADS");
                rutPosts.Add(post);
            }
        }

        // Pressed earth: dark in the middle, broken at the edge.
        static Texture2D Rut()
        {
            const int n=64;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,true) {name="Rut",wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            var px=new Color32[n*n];
            for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    float u=(x+.5f)/n*2-1,w=(y+.5f)/n*2-1,torn=Mathf.PerlinNoise(x*.17f+4,y*.13f+9);
                    float a=Mathf.SmoothStep(0,1,(1-Mathf.Sqrt(u*u+w*w*w*w)-.3f*torn)*1.5f);
                    px[y*n+x]=new Color32(128,128,255,(byte)(a*255));
                }
            t.SetPixels32(px);
            t.Apply(true,true);
            return t;
        }

        // --- the strap ----------------------------------------------------------------------------------------------

        internal Vector3 TestCargoAt(int i) => Cart.TransformPoint(cargo[i].transform.localPosition);
        Transform strap;
        int strapShown=-2;
        Transform strapOn;
        Vector3 strapAt;

        void ShowStrap()
        {
            int tied=state.Tied;
            var thing=tied>=0 && tied<cargo.Count && cargo[tied] ? cargo[tied].transform : null;
            if(tied==strapShown && strapOn==thing && (!thing || thing.localPosition==strapAt)) return;
            strapShown=tied;
            strapOn=thing;
            if(thing) strapAt=thing.localPosition;
            if(strap && strap.gameObject.activeSelf!=(bool)thing) strap.gameObject.SetActive(thing);
            if(!thing) return;
            if(!strap)
            {
                strap=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                strap.name="Strap";
                DestroyImmediate(strap.GetComponent<Collider>());
                strap.SetParent(Cart,false);
                if(CampaignKit.Active.metal)
                {
                    // Woven and orange, so that one sees from the shafts what it holds.
                    webbing=new Material(CampaignKit.Active.metal) {name="Webbing"};
                    foreach(string map in new[]{"_BaseMap","_MetallicGlossMap","_BumpMap","_OcclusionMap"}) if(webbing.HasProperty(map)) webbing.SetTexture(map,null);
                    webbing.SetColor("_BaseColor",new Color(.9f,.42f,.08f));
                    webbing.SetFloat("_Metallic",0);
                    webbing.SetFloat("_Smoothness",.2f);
                    strap.GetComponent<MeshRenderer>().sharedMaterial=webbing;
                }
            }
            var b=LocalBounds(thing);
            var scale=thing.localScale;
            strap.localRotation=thing.localRotation;
            strap.localPosition=thing.localPosition+thing.localRotation*Vector3.Scale(b.center,scale);
            // A band all around: a little larger than the thing in two directions, narrow in the third.
            var size=Vector3.Scale(b.size,scale);
            strap.localScale=new Vector3(size.x+.03f,size.y+.03f,.08f);
        }
    }
}
