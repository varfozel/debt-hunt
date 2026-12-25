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
        [SerializeField] WorldRecipe settings=new WorldRecipe();
        [MenuItem("Debt Hunt/Scene Builders/World Settings")]
        static void Open() => GetWindow<WorldBuilder>("World Settings");

        static WorldRecipe Read()
        {
            var grid=AssetDatabase.LoadAssetAtPath<SceneAsset>(Target);
            if(!grid) return new WorldRecipe();
            string path=Folder+"/Layout.json";
            var saved=new WorldRecipe();
            if(File.Exists(path)) JsonUtility.FromJsonOverwrite(File.ReadAllText(path),saved);
            return saved;
        }

        Vector2 scroll;
        void OnEnable()
        {
            minSize=new Vector2(375,350);
            settings=Read();
        }

        void OnGUI()
        {
            var s=settings;
            using var view=new EditorGUILayout.ScrollViewScope(scroll);
            scroll=view.scrollPosition;
            EditorGUILayout.LabelField($"Debt Hunt   /   Campaign v{s.version}   ·   LAN v{WorldNetworkManager.Protocol}",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("DebtHuntWorld.unity",EditorStyles.miniLabel);
            s.seed=EditorGUILayout.IntField("World Seed",s.seed);
            if(GUILayout.Button("Randomize Seed")) s.seed=WorldRecipe.RandomSeed();
            if(GUILayout.Button("Reload Saved Settings")) { settings=Read(); return; }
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
            EditorGUILayout.Space();
            string issue=s.Problem();
            bool editing=!EditorApplication.isPlayingOrWillChangePlaymode && PrefabStageUtility.GetCurrentPrefabStage()==null;
            var scene=SceneManager.GetActiveScene();
            var active=scene.path==Target ? scene.GetRootGameObjects().Select(o=>o.GetComponent<WorldGrid>()).FirstOrDefault(g=>g) : null;
            var tile=Selection.activeGameObject ? Selection.activeGameObject.GetComponent<WorldChunk>() : null;
            bool same=active && s.Matches(active);
            if(issue!=null) EditorGUILayout.HelpBox(issue,MessageType.Warning);
            else
            {
                int side=s.size/s.chunk;
                EditorGUILayout.LabelField($"{side} × {side} sectors   ·   {side*side} tiles   ·   {side*(side-1)*2} seams",EditorStyles.boldLabel);
                if(active && s.Problem(active)!=null)
                    EditorGUILayout.HelpBox("Changing grid dimensions requires matching builds for existing saves and LAN peers.",MessageType.Warning);
            }
            if(!editing) EditorGUILayout.HelpBox("Leave Play Mode and Prefab Mode before rebuilding.",MessageType.Info);
            using(new EditorGUI.DisabledScope(!editing || issue!=null))
            {
                if(GUILayout.Button("Build Full World",GUILayout.Height(32))) Generate(s,null);
                EditorGUILayout.HelpBox("Build Full World saves these settings, terrain, roads, vegetation, POIs and FPS rig. Build POIs also rebuilds all 16 location templates.",MessageType.Info);
                if(GUILayout.Button("Build Terrain")) Generate(s,null);
                if(GUILayout.Button("Build POIs")) BuildLocations(s);
                using(new EditorGUI.DisabledScope(!same))
                    if(GUILayout.Button("Build Vegetation")) Generate(s,null,true);
                using(new EditorGUI.DisabledScope(!same || !tile || !active.chunks.Contains(tile) || active.recipe.trees!=s.trees))
                    if(GUILayout.Button("Rebuild Selected Chunk")) Generate(s,tile);
            }
            using(new EditorGUI.DisabledScope(!editing))
                if(GUILayout.Button("Build Roads")) { s.roads=true; Generate(s,null); }
            using(new EditorGUI.DisabledScope(!editing || !active))
                if(GUILayout.Button("Validate Open World")) ValidateOpenWorld();
            using(new EditorGUI.DisabledScope(!editing))
                if(GUILayout.Button("Validate World Seeds (saved settings)")) ValidateSeeds();
        }

        [MenuItem("Debt Hunt/Scene Builders/Build Full World")]
        public static void Build() => Generate(Read(),null);

        [MenuItem("Debt Hunt/Scene Builders/Build Vegetation")]
        public static void BuildVegetation() => Generate(Read(),null,true);

        static T Need<T>(string path) where T:UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing "+path);

        static void Generate(WorldRecipe s,WorldChunk selected,bool plantsOnly=false)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Leave Play Mode and Prefab Mode before building.");
            if(s.Problem() is string problem) throw new InvalidOperationException(problem);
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
            if(fresh) Preview();
            Validate(grid);
            Vegetation(grid,landscape,s,selected);
            BindLocations(grid,landscape);
            CheckLocations(grid);
            SetupExplorer(grid);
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

        [MenuItem("Debt Hunt/Scene Builders/Validate Open World")]
        public static void ValidateOpenWorld()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=Target || EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Open DebtHuntWorld in Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            var grid=roots.Select(o=>o.GetComponent<WorldGrid>()).Single(g=>g);
            if(!grid.recipe.roads || grid.chunks.Length!=grid.Side*grid.Side ||
                grid.chunks.Any(t=>!t || !t.forest || t.GetComponent<TerrainCollider>().terrainData!=t.surface.terrainData))
                throw new InvalidDataException("Incomplete terrain, vegetation or road configuration");
            Validate(grid);
            CheckLocations(grid);
            var reachable=new System.Collections.Generic.HashSet<WorldGrid.Site> {WorldGrid.Site.Base};
            for(int i=0;i<grid.sites.Length;i++)
                foreach(var edge in grid.routes)
                {
                    if(edge.points.Length<2) throw new InvalidDataException("Empty route "+edge.from);
                    if(reachable.Contains(edge.from)) reachable.Add(edge.to);
                    if(reachable.Contains(edge.to)) reachable.Add(edge.from);
                }
            if(reachable.Count!=grid.sites.Length) throw new InvalidDataException("Disconnected main road network");
            var rig=grid.GetComponent<WorldExplorer>();
            if(!rig || !rig.player || roots.Sum(r=>r.GetComponentsInChildren<PlayerController>(true).Length)!=1 ||
                roots.Sum(r=>r.GetComponentsInChildren<Camera>().Count(c=>c.enabled))!=1 ||
                roots.Sum(r=>r.GetComponentsInChildren<AudioListener>().Count(c=>c.enabled))!=1)
                throw new InvalidDataException("Expected a single playable FPS rig");
            Debug.Log($"Campaign {grid.seed} v{grid.recipe.version}: {grid.locations.Length} sites, "+
                $"{grid.locations.Sum(p=>p.loot.Length)} authored loot sockets, "+
                $"{grid.chunks.Sum(t=>t.forest.bytes.Length)} vegetation bytes, digest {WorldNetworkManager.Fingerprint(grid)}");
        }

        [MenuItem("Debt Hunt/Scene Builders/Validate World Seeds")]
        public static void ValidateSeeds()
        {
            var obj=new GameObject("Layout check") {hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var grid=obj.AddComponent<WorldGrid>();
                var template=Read();
                template.roads=true;
                string previous=null;
                foreach(int seed in new[]{template.seed,0,1,-1,int.MinValue,42,1217,987654}.Distinct())
                {
                    var campaign=WorldCampaign.Create(template,seed);
                    var id=WorldCampaign.SpawnId(WorldGrid.Site.Storage,"shelf-01");
                    campaign.Take(id);
                    campaign.recipe.Apply(grid);
                    _=new WorldLandscape(grid);
                    string layout=JsonUtility.ToJson(grid);
                    string sites=string.Join("|",grid.sites.Select(p=>p.ToString("F2")));
                    if(sites==previous) throw new InvalidDataException("Identical sites across seeds");
                    previous=sites;
                    var restored=WorldCampaign.Load(campaign.Save());
                    if(restored.Take(id)) throw new InvalidDataException("Collected spawn restored");
                    var drop=new WorldCampaign.Item {id="poi/1/loot/0",prefab="Loot_OldTools",count=1};
                    var recovery=WorldCampaign.Load(campaign.Save());
                    recovery.dropped.Add(drop);
                    if(WorldCampaign.Load(recovery.Save()).Take(drop.id))
                        throw new InvalidDataException("Restored drop duplicated at its socket");
                    restored.recipe.vegetation=0;
                    restored.recipe.Apply(grid);
                    _=new WorldLandscape(grid);
                    grid.recipe.vegetation=template.vegetation;
                    if(layout!=JsonUtility.ToJson(grid)) throw new InvalidDataException("Unstable layout");
                    Debug.Log($"Validated seed {seed}, {grid.routes.Length} routes");
                }
            }
            finally { DestroyImmediate(obj); }
        }

        public static void ValidateAndBuild()
        {
            ValidateSeeds();
            Build();
        }

        // Copies of the palette with a tile size that fits the chunk. All that makes their look is taken over every time,
        // so a better palette also reaches a world that was built before.
        internal static TerrainLayer[] Layers(int metres)
        {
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
                else EditorUtility.CopySerialized(source,layer);
                // Integer repeat counts prevent a texture phase jump at each terrain origin.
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
            var origin=field.Paint(tile,data,layers);
            if(create) AssetDatabase.CreateAsset(data,path);
            EditorUtility.SetDirty(data);
            tile.transform.position=new Vector3(origin.x,0,origin.y);
            var surface=tile.surface;
            surface.terrainData=data;
            surface.materialTemplate=material;
            surface.drawInstanced=true;
            surface.allowAutoConnect=false;
            surface.heightmapPixelError=4;
            // The far picture of a terrain knows neither moss nor wet ground. Fog ends the view long before.
            surface.basemapDistance=2000;
            surface.enabled=true;
            var collider=tile.GetComponent<TerrainCollider>();
            collider.terrainData=data;
            collider.enabled=true;
            surface.Flush();
        }

        static void Preview()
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
