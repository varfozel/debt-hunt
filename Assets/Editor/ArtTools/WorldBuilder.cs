using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DebtHunt.World;
using static UnityEngine.Mathf;

namespace DebtHunt.Art
{
    public sealed partial class WorldBuilder : EditorWindow
    {
        const string Target="Assets/Scenes/DebtHuntWorld.unity";
        const string Folder="Assets/Terrain/DebtHuntWorld";
        const string Palette="Assets/Art/VisualPrototype/Canopy/";
        [Serializable]
        sealed class Options
        {
            public int seed=8651, size=1000, chunk=250, resolution=257;
            public float relief=1;
            public bool roads=true;
            public float biomes=1,trees=1,vegetation=1,streaming=350,lod=1;

            public bool Matches(WorldGrid g) => g.size==size && g.chunkSize==chunk && g.seed==seed &&
                g.resolution==resolution && g.roads==roads && Approximately(g.relief,relief);
            public void Apply(WorldGrid g)
            {
                g.seed=seed; g.size=size; g.chunkSize=chunk; g.resolution=resolution;
                g.roads=roads; g.relief=relief;
            }
        }

        [SerializeField] Options settings=new Options();
        [MenuItem("Debt Hunt/Scene Builders/World Settings")]
        static void Open() => GetWindow<WorldBuilder>("World Settings");

        static Options Read()
        {
            var grid=AssetDatabase.LoadAssetAtPath<SceneAsset>(Target);
            if(!grid) return new Options();
            string path=Folder+"/Layout.json";
            var saved=new Options();
            if(File.Exists(path)) JsonUtility.FromJsonOverwrite(File.ReadAllText(path),saved);
            return saved;
        }

        void OnEnable() => settings=Read();

        void OnGUI()
        {
            var s=settings;
            EditorGUILayout.LabelField("Debt Hunt   /   Landscape",EditorStyles.boldLabel);
            s.seed=EditorGUILayout.IntField("World Seed",s.seed);
            s.size=EditorGUILayout.IntField("World Size (m)",s.size);
            s.chunk=EditorGUILayout.IntField("Chunk Size (m)",s.chunk);
            s.resolution=EditorGUILayout.IntPopup("Terrain Resolution",s.resolution,
                new[]{"129","257","513"},new[]{129,257,513});
            s.relief=EditorGUILayout.Slider("Relief",s.relief,.6f,1.15f);
            s.roads=EditorGUILayout.Toggle("Road Generation",s.roads);
            s.biomes=EditorGUILayout.Slider("Biome Density",s.biomes,.5f,1.5f);
            s.trees=EditorGUILayout.Slider("Tree Density",s.trees,0,1.5f);
            s.vegetation=EditorGUILayout.Slider("Vegetation Density",s.vegetation,0,2);
            s.streaming=EditorGUILayout.Slider("Streaming Distance (m)",s.streaming,150,600);
            s.lod=EditorGUILayout.Slider("LOD Distance Scale",s.lod,.5f,1.5f);
            if(GUILayout.Button("Build Vegetation")) Generate(s,null,true);
            EditorGUILayout.HelpBox("Roads reshape the terrain. Both operations refresh heights and layer weights. Building a single tile requires the saved layout.",MessageType.Info);
            if(GUILayout.Button("Build Terrain")) Generate(s,null);
            if(GUILayout.Button("Build Roads")) { s.roads=true; Generate(s,null); }
            var tile=Selection.activeGameObject ? Selection.activeGameObject.GetComponent<WorldChunk>() : null;
            using(new EditorGUI.DisabledScope(!tile || tile.gameObject.scene.path!=Target))
                if(GUILayout.Button("Rebuild Selected Chunk")) Generate(s,tile);
            if(GUILayout.Button("Build Full World")) Generate(s,null);
        }

        [MenuItem("Debt Hunt/Scene Builders/Build Full World")]
        public static void Build() => Generate(Read(),null);

        [MenuItem("Debt Hunt/Scene Builders/Build Vegetation")]
        public static void BuildVegetation() => Generate(Read(),null,true);

        static T Need<T>(string path) where T:UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing "+path);

        static void Generate(Options s,WorldChunk selected,bool plantsOnly=false)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Leave Play Mode and Prefab Mode before building.");
            if(s.size<500 || s.size>2000 || s.chunk<100 || s.chunk>500 || s.size%s.chunk!=0 ||
                s.size/s.chunk>8 || !new[]{129,257,513}.Contains(s.resolution) ||
                s.relief<.6f || s.relief>1.15f)
                throw new InvalidOperationException("Use 500–2000 m, evenly divided into up to 8 tiles per side of 100–500 m.");
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene=SceneManager.GetActiveScene();
            bool fresh=!File.Exists(Target);
            if(scene.path!=Target)
                scene=fresh ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single)
                            : EditorSceneManager.OpenScene(Target,OpenSceneMode.Single);
            var grid=scene.GetRootGameObjects().Select(g=>g.GetComponent<WorldGrid>()).SingleOrDefault(g=>g);
            if(!fresh && !grid) throw new InvalidOperationException("Unowned scene at "+Target);
            if(fresh) grid=new GameObject("DebtHuntWorld").AddComponent<WorldGrid>();
            var saved=Read();
            if((plantsOnly || selected) && !s.Matches(grid) || selected && (!grid.chunks.Contains(selected) ||
                saved.trees!=s.trees || saved.biomes!=s.biomes))
                throw new InvalidOperationException("Layout changed. Rebuild the full world first.");
            if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Terrain","DebtHuntWorld");
            s.Apply(grid);
            var landscape=new WorldLandscape(grid);
            var layers=plantsOnly ? null : Layers(s.chunk);
            var material=Need<Material>(Palette+"ForestTerrain.mat");
            var existing=grid.GetComponentsInChildren<WorldChunk>(true).ToDictionary(c=>c.index);
            int side=grid.Side;
            grid.chunks=new WorldChunk[side*side];
            for(int z=0;z<side;z++)
            for(int x=0;x<side;x++)
            {
                var id=new Vector2Int(x,z);
                if(!existing.TryGetValue(id,out var tile))
                {
                    var obj=new GameObject();
                    obj.transform.SetParent(grid.transform,false);
                    tile=obj.AddComponent<WorldChunk>();
                    tile.index=id;
                    tile.surface=obj.GetComponent<Terrain>();
                    obj.name=tile.Id;
                }
                existing.Remove(id);
                grid.chunks[z*side+x]=tile;
                if(!plantsOnly && (!selected || selected==tile)) Bake(tile,grid,landscape,layers,material);
            }
            // Retain unused tiles, GUIDs and any hand-authored children when resizing.
            foreach(var tile in existing.Values)
            {
                tile.surface.SetNeighbors(null,null,null,null);
                tile.surface.enabled=false;
                tile.GetComponent<TerrainCollider>().enabled=false;
            }
            grid.Connect();
            if(fresh) Preview(grid,landscape);
            Validate(grid);
            Vegetation(grid,landscape,s,selected);
            EditorUtility.SetDirty(grid);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene,Target)) throw new IOException(Target);
            string json=JsonUtility.ToJson(s,true)+"\n";
            string layout=Folder+"/Layout.json";
            if(!File.Exists(layout) || File.ReadAllText(layout)!=json)
            {
                File.WriteAllText(layout,json);
                AssetDatabase.ImportAsset(layout);
            }
            if(!Application.isBatchMode) Selection.activeGameObject=selected ? selected.gameObject : grid.gameObject;
        }

        static TerrainLayer[] Layers(int metres)
        {
            // Integer repeat counts prevent a texture phase jump at each terrain origin.
            return new[]{"ForestFloor","TrailDirt","SwampMud","MossyStone"}.Select(name=>
            {
                var source=Need<TerrainLayer>(Palette+name+".terrainlayer");
                var path=Folder+"/"+name+".terrainlayer";
                var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                if(!layer)
                {
                    layer=Instantiate(source);
                    layer.name=name;
                    AssetDatabase.CreateAsset(layer,path);
                }
                layer.tileSize=Vector2.one*(metres/(float)RoundToInt(metres/source.tileSize.x));
                EditorUtility.SetDirty(layer);
                return layer;
            }).ToArray();
        }

        static void Bake(WorldChunk tile,WorldGrid g,WorldLandscape field,TerrainLayer[] layers,Material material)
        {
            string path=Folder+"/"+tile.Id+".asset";
            var data=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            bool create=!data;
            if(create) data=new TerrainData {name=tile.Id};
            int n=g.resolution-1, metres=g.chunkSize;
            if(data.heightmapResolution!=n+1) data.heightmapResolution=n+1;
            data.size=new Vector3(metres,WorldLandscape.HeightRange,metres);
            if(data.alphamapResolution!=n) data.alphamapResolution=n;
            data.baseMapResolution=n;
            data.terrainLayers=layers;
            var heights=new float[n+1,n+1];
            var weights=new float[n,n,4];
            var origin=(Vector2)tile.index*metres-Vector2.one*(g.size*.5f);
            for(int z=0;z<=n;z++)
            for(int x=0;x<=n;x++)
            {
                var p=origin+new Vector2(x,z)*(metres/(float)n);
                heights[z,x]=field.Sample(p,out _,out _)/WorldLandscape.HeightRange;
                if(x==n || z==n) continue;
                p=origin+new Vector2(x*metres/(float)(n-1),z*metres/(float)(n-1));
                float h=field.Sample(p,out float road,out float wet);
                float dry=Max(0,1-road-wet);
                float rock=dry*SmoothStep(.05f,.95f,InverseLerp(25,46,h/(g.relief*Min(1,g.size/1000f))));
                weights[z,x,0]=dry-rock;
                weights[z,x,1]=road;
                weights[z,x,2]=wet;
                weights[z,x,3]=rock;
            }
            data.SetHeights(0,0,heights);
            data.SetAlphamaps(0,0,weights);
            if(create) AssetDatabase.CreateAsset(data,path);
            EditorUtility.SetDirty(data);
            tile.transform.position=new Vector3(origin.x,0,origin.y);
            var surface=tile.surface;
            surface.terrainData=data;
            surface.materialTemplate=material;
            surface.drawInstanced=true;
            surface.allowAutoConnect=false;
            surface.heightmapPixelError=4;
            surface.basemapDistance=300;
            surface.enabled=true;
            var collider=tile.GetComponent<TerrainCollider>();
            collider.terrainData=data;
            collider.enabled=true;
            surface.Flush();
        }

        static void Preview(WorldGrid grid, WorldLandscape field)
        {
            var sun=new GameObject("Overcast sun").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(34,132,0);
            sun.color=new Color(.96f,.89f,.77f);
            sun.intensity=1.7f;
            sun.shadows=LightShadows.Soft;
            RenderSettings.sun=sun;
            RenderSettings.skybox=Need<Material>(Palette+"Haze.mat");
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=new Color(.49f,.6f,.64f);
            RenderSettings.fogDensity=.0038f;
            var camera=new GameObject("World overview").AddComponent<Camera>();
            camera.tag="MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
            var p=grid.sites[(int)WorldGrid.Site.Base];
            camera.transform.position=p+new Vector3(0,64,-65);
            camera.transform.LookAt(p+Vector3.forward*95);
            camera.farClipPlane=grid.size*1.6f;
        }

        static void Validate(WorldGrid grid)
        {
            int edges=0;
            foreach(var c in grid.chunks)
            {
                Check(c,grid.At(c.index.x+1,c.index.y),true);
                Check(c,grid.At(c.index.x,c.index.y+1),false);
            }
            Debug.Log($"World validated: {grid.size} m, {grid.chunks.Length} tiles, {edges} matching height and paint seams, {grid.routes.Length} routes.");
            void Check(WorldChunk a, WorldChunk b, bool east)
            {
                if(!b) return;
                int n=grid.resolution-1;
                var x=a.surface.terrainData;
                var y=b.surface.terrainData;
                var h=x.GetHeights(east?n:0,east?0:n,east?1:n+1,east?n+1:1);
                var k=y.GetHeights(0,0,east?1:n+1,east?n+1:1);
                var u=x.GetAlphamaps(east?n-1:0,east?0:n-1,east?1:n,east?n:1);
                var v=y.GetAlphamaps(0,0,east?1:n,east?n:1);
                for(int i=0;i<=n;i++)
                {
                    int r=east?i:0, col=east?0:i;
                    if(h[r,col]!=k[r,col]) throw new InvalidOperationException("Height seam "+a.Id);
                    if(i<n) for(int j=0;j<4;j++)
                        if(Abs(u[r,col,j]-v[r,col,j])>.004f) throw new InvalidOperationException("Layer seam "+a.Id);
                }
                edges++;
            }
        }
    }
}
