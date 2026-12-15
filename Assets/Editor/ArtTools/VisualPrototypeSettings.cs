using UnityEditor;
using UnityEngine;

namespace DebtHunt.Art
{
    public enum SkyPreset { AfterRain, Dusk, Daylight }

    public sealed class VisualPrototypeSettings : ScriptableObject
    {
        const string Path = "Assets/Editor/ArtTools/PrototypeDefaults.asset";
        [Header("Layout")]
        [Range(80, 200)] public int terrainSize = 100;
        public int generationSeed = 8651;
        [Range(0, 2)] public float treeDensity = 1;
        [Range(0, 2)] public float undergrowthDensity = 1;
        [Range(0, 2)] public float grassDensity = 1;
        [Range(0, 2)] public float rockDensity = 1;
        [Range(0, 2)] public float backgroundForestDensity = 1;
        [Header("Atmosphere")]
        public SkyPreset lightingProfile;
        [Range(0, .05f)] public float fogDensity = .0165f;
        [Header("Play and rendering")]
        public bool spawnPlayer = true;
        [Tooltip("The terrain remains solid whenever a player is present.")]
        public bool generateColliders = true;
        [InspectorName("Enable GPU Instancing")] public bool enableGPUInstancing = true;
        [InspectorName("Enable LOD")] public bool enableLOD = true;

        public static VisualPrototypeSettings Get()
        {
            var settings = AssetDatabase.LoadAssetAtPath<VisualPrototypeSettings>(Path);
            if (settings) return settings;
            settings = CreateInstance<VisualPrototypeSettings>();
            AssetDatabase.CreateAsset(settings, Path);
            return settings;
        }
    }

    public sealed class PrototypeWindow : EditorWindow
    {
        SerializedObject config;
        Vector2 scroll;
        string result;
        bool failed;

        [MenuItem("Debt Hunt/Scene Builders/Visual Prototype Settings")]
        static void Open()
        {
            var window = GetWindow<PrototypeWindow>("Visual Prototype");
            window.minSize = new Vector2(365, 450);
        }

        void OnGUI()
        {
            config ??= new SerializedObject(VisualPrototypeSettings.Get());
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("SceneForCodex", EditorStyles.boldLabel);
            config.Update();
            var it = config.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.name != "m_Script") EditorGUILayout.PropertyField(it, true);
            }
            if (config.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(config.targetObject);
            if (!config.FindProperty("enableGPUInstancing").boolValue)
                EditorGUILayout.HelpBox("Individual ground draws are expensive. Use for comparison only.", MessageType.Warning);
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                foreach (BuildStep step in System.Enum.GetValues(typeof(BuildStep)))
                {
                    if (!GUILayout.Button(ObjectNames.NicifyVariableName(step.ToString()), GUILayout.Height(25))) continue;
                    try { result = VisualPrototypeBuilder.Run(step); failed = false; }
                    catch (System.Exception ex) { result = ex.Message; failed = true; Debug.LogException(ex); }
                }
            }
            if (!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result, failed ? MessageType.Error : MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
    }
}
