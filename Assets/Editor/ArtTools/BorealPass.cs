using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace DebtHunt.Art
{
    public static partial class BorealPass
    {
        const string Root = "Assets/Art/VisualPrototype/";
        const string Dir = Root + "Canopy/";
        static System.Random random;
        static VisualPrototypeSettings settings;
        static float Scale => data.size.x / 100f;
        static bool Keep(int index,float density) => density>=1 || Mathf.Repeat(index*.618034f+.31f,1)<density;
        static float R(float a=0, float b=1) => a+(float)random.NextDouble()*(b-a);
        static float N(float x,float z) => PerlinNoise(x+103.51f,z+63.12f);
        static float Ease(float a,float b,float x) => SmoothStep(0,1,InverseLerp(a,b,x));
        internal static float Road(float z) => -5 + 4*Sin((z+38)*.149f) + 2.5f*Sin((z+38)*.078f);
        static float Bend(float x,float z) => Abs(x-Road(z));
        static float Spur(float x,float z) => new Vector2(x-Clamp(x, -3,15),z- (.76f*Clamp(x,-3,15)-1.5f)).magnitude;
        static float Width(float z) => 1.72f+.31f*Cos(z*.36f)+.23f*Sin(z*.63f);
        static float Edge(float x,float z) => Min(Bend(x,z)-Width(z),Spur(x,z)-.85f);
        static float Hut(float x,float z) => new Vector2(x-16,z-12).magnitude;
        static float Height(float x,float z)
        {
            var d=Bend(x,z);
            float rim=Ease(33,50,Max(Abs(x),z)) + Ease(40,50,-z);
            float baseY=.89f+.24f*Sin(z*.24f)+.15f*Sin(z*.45f+x*.1f);
            float hills=4.6f*(N(x*.064f,z*.064f)-.34f)+.68f*N(x*.2f,z*.2f);
            float h=baseY+Ease(1.5f,10,Min(d,Spur(x,z)+1))*hills;
            h+=rim*(3+12*N(x*.051f,z*.056f))+Ease(23,44,z)*4;
            // Break up the skyline outside the last ground-cover samples.
            h+=Ease(48.65f,50,Max(Abs(x),Abs(z)))*(1.22f+1.65f*N(x*.18f,z*.18f));
            h+=.15f*(N(x*.67f,z*.67f)-.5f)-.087f*Ease(.34f,.04f,Abs(d-.84f));
            float dist=Hut(x,z);
            if (dist<11)
            {
                var p=Yard(x,z);
                float yard=Max(Abs(p.x)-7.97f,Abs(p.y)-4.52f);
                h=Lerp(1.32f,h,Ease(0,2.02f,yard));
            }
            return Max(.09f,Lerp(1.32f,h,Ease(5,10,dist)));
        }

        static T Load<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception(path);
        static T Asset<T>(string name, Func<T> make) where T:Object
        {
            var obj=AssetDatabase.LoadAssetAtPath<T>(Dir+name);
            if (!obj)
            {
                obj=make();
                AssetDatabase.CreateAsset(obj,Dir+name);
            }
            EditorUtility.SetDirty(obj);
            return obj;
        }
        static Texture2D Map(string name,string channel) =>
            Load<Texture2D>("Assets/Art/Textures/PH_"+name+"_"+channel+".jpg");

        static Material Lit(string name,Color tint,string texture=null)
        {
            var mat=Asset(name+".mat",()=>new Material(Shader.Find("Universal Render Pipeline/Lit")));
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Smoothness",.17f);
            mat.enableInstancing=settings.enableGPUInstancing;
            if(texture!=null)
            {
                mat.SetTexture("_BaseMap",Map(texture,"Albedo"));
                mat.SetTexture("_BumpMap",Map(texture,"Normal"));
                mat.SetTexture("_OcclusionMap",Map(texture,"AO"));
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
                mat.SetFloat("_BumpScale",.74f);
            }
            return mat;
        }
        static TerrainData data;
        static float Y(float x,float z)=>data.GetInterpolatedHeight(x*.01f+.5f,z*.01f+.5f);
        static Vector3 Ground(float x,float z,float lift=0)=>new Vector3(x*Scale,Y(x,z)+lift,z*Scale);
        static void Landscape(Terrain terrain)
        {
            data=terrain.terrainData;
            data.heightmapResolution=513;
            data.alphamapResolution=512;
            data.size=new Vector3(settings.terrainSize,24,settings.terrainSize);
            var height=new float[513,513];
            var paint=new float[512,512,4];
            var layers=new TerrainLayer[4];
            var maps=new[]{"ForestFloor","TrailDirt","SwampMud","MossyStone"};
            for(int i=0;i<4;i++)
            {
                var l=layers[i]=Asset(maps[i]+".terrainlayer",()=>new TerrainLayer());
                l.diffuseTexture=Map(maps[i],"Albedo");
                l.normalMapTexture=Map(maps[i],"Normal");
                if(i==3)
                {
                    // MossyStone is a prop atlas with a black strip, never tile it on the ground.
                    var grass=Load<TerrainLayer>("Assets/Terrain/TL_ForestFloor.terrainlayer");
                    l.diffuseTexture=grass.diffuseTexture;
                    l.normalMapTexture=grass.normalMapTexture;
                }
                l.normalScale=.71f;
                l.tileSize=Vector2.one*new[]{3.4f,2.6f,2.4f,3.2f}[i];
                l.smoothness=i==2?.37f:.1f;
                l.diffuseRemapMax=new[]{new Vector4(.48f,.62f,.54f,1),new Vector4(.67f,.72f,.7f,1),Vector4.one,new Vector4(.49f,.55f,.4f,1)}[i];
            }
            data.terrainLayers=layers;
            for(int j=0;j<=512;j++)
            for(int i=0;i<=512;i++)
            {
                float x=i*100f/512-50,z=j*100f/512-50;
                height[j,i]=Height(x,z)/24;
                if(i==512||j==512)continue;
                x+=.0977f;z+=.0977f;
                float noise=N(x*.65f,z*.65f);
                float track=Ease(.42f,.05f,Abs(Bend(x,z)-.84f));
                float road=Ease(.68f,-.52f,Edge(x,z)+1.5f*(noise-.5f));
                float wear=YardWear(x,z);
                road=Max(road,wear*(.71f+.19f*noise));
                float mud=road*Clamp01(track*.74f+.68f*Ease(.51f,.8f,N(x*.33f,z*.34f)));
                mud=Min(road,mud+.085f*wear);
                float moss=(1-road)*Ease(.28f,.73f,N(x*.21f,z*.21f)+.42f*(noise-.5f));
                paint[j,i,0]=1-road-moss;
                paint[j,i,1]=road-mud;
                paint[j,i,2]=mud;
                paint[j,i,3]=moss;
            }
            data.SetHeights(0,0,height);
            data.SetAlphamaps(0,0,paint);
            EditorUtility.SetDirty(data);
            terrain.materialTemplate=Asset("ForestTerrain.mat",()=>new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")));
            terrain.heightmapPixelError=2;
            terrain.basemapDistance=Max(120,settings.terrainSize);
            terrain.drawInstanced=settings.enableGPUInstancing;
            terrain.drawHeightmap=true;
            terrain.Flush();
        }

        static GameObject Node(string name,Transform parent)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            return go;
        }
        static MeshRenderer Draw(GameObject go,Mesh mesh,params Material[] mats)
        {
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterials=mats;
            return r;
        }
        static GameObject[] Library()
        {
            string path=Dir+"Spray.png";
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            if(!imp.alphaIsTransparency || !imp.mipmapEnabled || !imp.mipMapsPreserveCoverage ||
                !Approximately(imp.alphaTestReferenceValue,.46f) || imp.filterMode!=FilterMode.Trilinear ||
                !Approximately(imp.mipMapBias,.25f) || imp.anisoLevel!=2 || imp.wrapMode!=TextureWrapMode.Clamp)
            {
                imp.alphaIsTransparency=true;
                imp.mipmapEnabled=true;
                imp.mipMapBias=.25f;
                imp.anisoLevel=2;
                imp.mipMapsPreserveCoverage=true;
                imp.alphaTestReferenceValue=.46f;
                imp.filterMode=FilterMode.Trilinear;
                imp.wrapMode=TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            var bark=Lit("Cambium",new Color(.79f,.77f,.71f),"TreeBark");
            var trees=new GameObject[10];
            for(int i=0;i<10;i++)
            {
                var name=(i<5?"Fir":"Pine")+i%5;
                var foliage=Lit("Needles"+i%3,new[]{new Color(.62f,.75f,.71f),new Color(.71f,.79f,.64f),new Color(.55f,.67f,.66f)}[i%3]);
                foliage.shader=Shader.Find("DebtHunt/Moving Needles");
                foliage.SetTexture("_BaseMap",Load<Texture2D>(path));
                foliage.SetFloat("_AlphaClip",1);
                foliage.SetFloat("_Cutoff",.46f);
                foliage.SetFloat("_Cull",0);
                foliage.SetFloat("_Smoothness",.04f);
                foliage.SetTexture("_EmissionMap",Load<Texture2D>(path));
                foliage.SetColor("_EmissionColor",new Color(.023f,.028f,.026f));
                foliage.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                foliage.EnableKeyword("_EMISSION");
                foliage.SetFloat("_SpecularHighlights",0);
                foliage.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                foliage.EnableKeyword("_ALPHATEST_ON");
                foliage.SetOverrideTag("RenderType","TransparentCutout");
                foliage.renderQueue=2450;
                var model=Load<GameObject>(Dir+name+".fbx");
                var root=new GameObject(name);
                var lod=new LOD[3];
                for(int k=0;k<3;k++)
                {
                    var mesh=model.transform.Find(name+"Tier"+k).GetComponent<MeshFilter>().sharedMesh;
                    var r=Draw(Node("Tier"+k,root.transform),mesh,bark,foliage);
                    if(k==2)r.shadowCastingMode=ShadowCastingMode.Off;
                    lod[k]=new LOD(new[]{1f,.58f,.08f}[k],new Renderer[]{r});
                }
                var group=root.AddComponent<LODGroup>();
                group.fadeMode=LODFadeMode.CrossFade;
                group.animateCrossFading=true;
                group.SetLODs(lod);
                group.RecalculateBounds();
                group.size*=.65f;
                var col=root.AddComponent<CapsuleCollider>();
                col.radius=.235f; col.height=5; col.center=Vector3.up*2.35f;
                trees[i]=PrefabUtility.SaveAsPrefabAsset(root,Dir+name+".prefab");
                Object.DestroyImmediate(root);
            }
            return trees;
        }
        static void Forest(Transform root,GameObject[] library)
        {
            var places=new List<Vector2>();
            void Tree(float x,float z,float scale,int id)
            {
                bool keep=Keep(places.Count,settings.treeDensity);
                places.Add(new Vector2(x,z));
                if (!keep) return;
                var tree=(GameObject)PrefabUtility.InstantiatePrefab(library[id],root);
                tree.transform.position=Ground(x,z,-.09f);
                tree.transform.rotation=Quaternion.Euler(R(-3,3),R(0,360),R(-3,3));
                tree.transform.localScale=Vector3.one*scale;
                if(!settings.enableLOD)
                {
                    var group=tree.GetComponent<LODGroup>();
                    group.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(group);
                    for(int k=1;k<3;k++)
                    {
                        var tier=tree.transform.GetChild(k).gameObject;
                        tier.SetActive(false);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(tier);
                    }
                }
            }
            Tree(-8.3f,-33,1.26f,6);
            Tree(4.1f,-30,1.18f,9);
            Tree(-9.2f,-28,.6f,3);
            for(int i=0;i<RoundToInt(165*Max(1,settings.treeDensity));i++)
            {
                float cx=R(-50,50),cz=R(-50,50);
                for(int j=0;j<7;j++)
                {
                    float x=cx+R(-6,6),z=cz+R(-6,6);
                    if(Max(Abs(x),Abs(z))>49 || Edge(x,z)<1.25f || Hut(x,z)<7.8f)continue;
                    if(z>-10 && z<10 && Abs(x-(7+z*.72f))<3.9f)continue;
                    if(z<-8 && (Abs(x+4)<2.1f || Abs(x-(-5+(z+38)*.28f))<2.7f))continue;
                    bool young=j>4;
                    float gap=young?1.6f:3.05f;
                    if(places.Any(p=>(p-new Vector2(x,z)).sqrMagnitude<gap*gap))continue;
                    bool fir=young || R()<.58f;
                    Tree(x,z,young?R(.17f,.47f):R(.72f,1.34f),(fir?0:5)+(int)R(0,5));
                }
            }
        }
        static void Dress(Transform world)
        {
            var stone=Lit("Lichen",new Color(.76f,.82f,.73f),"MossyStone");
            var bark=Lit("Cambium",new Color(.79f,.77f,.71f),"TreeBark");
            var wood=Lit("Timber",new Color(.85f,.77f,.63f),"WoodPlanks");
            var iron=Lit("Oxide",new Color(.67f,.61f,.51f),"RustyMetal");
            var amber=Lit("Honey",new Color(1,.58f,.18f));
            amber.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
            amber.EnableKeyword("_EMISSION");
            amber.SetColor("_EmissionColor",new Color(3.7f,1.23f,.22f));
            var template=Load<GameObject>(VisualPrototypeBuilder.Foundation).transform;
            foreach(Transform t in world.Find("Vegetation"))
            {
                var source=template.Find("Vegetation/"+t.name);
                if (!source) continue;
                var p=source.localPosition;
                t.gameObject.SetActive(Keep(t.GetSiblingIndex(),settings.undergrowthDensity) && !t.name.StartsWith("Tree") && Edge(p.x,p.z)>.45f && Hut(p.x,p.z)>8.9f);
                t.position=Ground(p.x,p.z,-.06f);
            }
            foreach(Transform t in world.Find("Environment"))
            {
                var source=template.Find("Environment/"+t.name);
                if (!source) continue;
                var p=source.localPosition;
                t.position=Ground(p.x,p.z,-.16f);
                t.gameObject.SetActive(Keep(t.GetSiblingIndex(),settings.rockDensity) && Edge(p.x,p.z)>1 && Hut(p.x,p.z)>9);
            }
            foreach(Transform t in world.Find("Props"))
            {
                var source=template.Find("Props/"+t.name);
                if (!source) continue;
                var p=source.localPosition;
                t.position=Ground(p.x,p.z);
                if(t.name=="Abandoned_Ranger_Cabin")
                {
                    t.position=Ground(16,12,.04f);
                    foreach(var r in t.GetComponentsInChildren<Renderer>())
                        if(r.name=="GlassPane")r.sharedMaterial=amber;
                    continue;
                }
                if(t.name=="WeatheredCrate")t.position=Ground(11,10);
                if(t.name=="WarmCampLantern")t.position=Ground(11,10,.91f);
                if(t.name=="RustyBarrel")t.position=Ground(10.2f,10.9f);
                if(t.name.StartsWith("Fallen"))
                {
                    if(t.name=="FallenLog_0")p=new Vector3(-5.3f,0,-25.7f);
                    if(t.name=="FallenLog_1")p=new Vector3(-23.9f,0,7.63f);
                    if(t.name=="FallenLog_2")p=new Vector3(15.43f,0,-18.91f);
                    if(t.name=="FallenLog_5")p=new Vector3(5.5f,0,-20);
                    if(Edge(p.x,p.z)<1.8f)p.x-=5;
                    t.position=Ground(p.x,p.z,-.1f);
                    t.rotation=Quaternion.FromToRotation(Vector3.up,data.GetInterpolatedNormal(p.x*.01f+.5f,p.z*.01f+.5f))*Quaternion.Euler(0,int.Parse(t.name.Substring(10))*51f+15f,0);
                }
                foreach(var r in t.GetComponentsInChildren<Renderer>())
                    r.sharedMaterial=r.name=="Bark"?bark:r.name=="Moss"?stone:r.name=="Glass"?amber:
                        r.name=="Metal"||r.name=="Drum"?iron:wood;
            }
        }

        static void LightRig(Transform world)
        {
            var sun=world.Find("Lighting/Warm_Sun").GetComponent<Light>();
            sun.transform.rotation=Quaternion.Euler(32,135,0);
            sun.color=new Color(1,.83f,.6f);
            sun.intensity=settings.lightingProfile switch { SkyPreset.Dusk=>1.08f, SkyPreset.Daylight=>3.5f, _=>2.32f };
            sun.shadowStrength=.63f;
            sun.shadowNormalBias=.25f;
            sun.shadowBias=.08f;
            sun.shadows=LightShadows.Soft;
            var lamp=world.Find("Lighting/Cabin_Warm_Practical").GetComponent<Light>();
            lamp.transform.position=Ground(13.5f,9.1f,1.95f);
            lamp.shadows=LightShadows.None;
            lamp.intensity=2.35f;
            lamp.range=4.6f;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.73f,.82f,.91f);
            RenderSettings.ambientEquatorColor=new Color(.48f,.58f,.62f);
            RenderSettings.ambientGroundColor=new Color(.24f,.27f,.23f);
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=new Color(.509f,.603f,.616f);
            RenderSettings.sun=sun;
            RenderSettings.fog=settings.fogDensity>0;
            RenderSettings.fogDensity=settings.fogDensity;
            var sky=Asset("Haze.mat",()=>new Material(Shader.Find("DebtHunt/Overcast")));
            sky.shader=Shader.Find("DebtHunt/Overcast");
            RenderSettings.skybox=sky;
            var v=world.GetComponentInChildren<Volume>();
            var profile=Asset("AfterRain.asset",ScriptableObject.CreateInstance<VolumeProfile>);
            T Effect<T>() where T:VolumeComponent
            {
                if(!profile.TryGet(out T c))
                {
                    c=profile.Add<T>();
                    AssetDatabase.AddObjectToAsset(c,profile);
                }
                EditorUtility.SetDirty(c);
                return c;
            }
            Effect<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var grade=Effect<ColorAdjustments>();
            grade.postExposure.Override(.79f);
            grade.contrast.Override(7);
            grade.saturation.Override(-10);
            Effect<Bloom>().intensity.Override(.14f);
            Effect<Vignette>().intensity.Override(.19f);
            v.sharedProfile=profile;
            var cam=world.Find("VisualPrototype_ReviewCamera").GetComponent<Camera>();
            cam.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.GetUniversalAdditionalCameraData().antialiasingQuality=AntialiasingQuality.High;
            cam.transform.position=Ground(-5,-38,1.64f);
            cam.transform.LookAt(new Vector3(5*Scale,3.85f,9*Scale));
        }

        [MenuItem("DebtHunt/Art/Rebuild SceneForCodex forest")]
        public static void Build() => VisualPrototypeBuilder.Run(BuildStep.RebuildVegetation);

        internal static void Generate(Transform world, Terrain terrain, VisualPrototypeSettings config, BuildStep step)
        {
            settings=config;
            data=terrain.terrainData;
            var full=step==BuildStep.BuildFullScene;
            var resize=!Approximately(data.size.x,settings.terrainSize);
            if (full || step==BuildStep.RebuildTerrain)
            {
                terrain.transform.position=new Vector3(-.5f*settings.terrainSize,0,-.5f*settings.terrainSize);
                Landscape(terrain);
            }
            if (full || step==BuildStep.RebuildVegetation || (step==BuildStep.RebuildTerrain && resize))
            {
                random=new System.Random(settings.generationSeed);
                var lib=Library();
                var old=world.Find("Boreal_Generated");
                if(old) Object.DestroyImmediate(old.gameObject);
                var root=Node("Boreal_Generated",world).transform;
                Forest(Node("Conifers",root).transform,lib);
                Dress(world);
                Details(root);
                Glades(root);
                Furnish(root);
                Camp(root);
                EnvironmentAudioBuilder.Create(root,terrain);
                var cover=root.GetComponentInChildren<GroundCover>();
                cover.generated=root.GetComponentsInChildren<Transform>(true);
                VisualPrototypeBuilder.Solids(world,terrain,settings);
            }
            if (full || step==BuildStep.RebuildLighting || (step==BuildStep.RebuildTerrain && resize))
                LightRig(world);
            foreach(var id in AssetDatabase.FindAssets("",new[]{Dir.TrimEnd('/')}))
                AssetDatabase.SaveAssetIfDirty(new GUID(id));
            AssetDatabase.SaveAssetIfDirty(data);
        }
        static partial void Details(Transform root);
    }
}
