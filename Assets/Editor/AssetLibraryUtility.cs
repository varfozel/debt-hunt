using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Central 3D Asset Discovery, HDRP/Built-in -> URP Material Upgrader, and Visual Bounds Normalizer.
/// Scans Assets/ZNS3D (and other imported 3D packs) so builders replace placeholder geometry inside
/// each prefab's child Visual container without ever touching root NetworkIdentity, Colliders, or scripts.
/// </summary>
public static class AssetLibraryUtility
{
    public const string PrimaryAssetRoot = "Assets/ZNS3D";
    public const string CustomArtModelsRoot = "Assets/Art/Models";

    public enum AssetCategory
    {
        PineTree,
        DeciduousTree,
        Shrub,
        GrassFern,
        Rock,
        FuelCanister,
        ForestMushroom,
        SwampMushroom,
        BerryCluster,
        Medkit,
        Flare,
        Defibrillator,
        HuntingWeapon,
        Werewolf,
        PlayerCharacter,
        WoodenHouse,
        BaseShelter,
        Watchtower,
        SawmillCanopy,
        WoodenFence,
        OldCart,
        BaseGenerator,
        BaseTerminal,
        LootDropCrates,
        StreetLampPost,
        DeathBackpack,
        FallenMossyLog,
        WoodenCrate,
        MetalBarrel,
        CampLantern
    }

    private static readonly string[] IgnoredAssetFolders =
    {
        "Assets/Prefabs",
        "Assets/Mirror",
        "Assets/Scenes",
        "Assets/Scripts",
        "Assets/Editor",
        "Assets/Settings",
        "Assets/Terrain",
        "Assets/Materials",
        "Assets/Textures",
        "Assets/Animations",
        "Assets/TextMesh Pro",
        "Assets/TutorialInfo"
    };

    private static bool materialsUpgradedThisPass;

    [MenuItem("DebtHunt/Tools/Upgrade ZNS3D Materials to URP")]
    public static void MenuUpgradeZns3dMaterialsToURP()
    {
        int upgraded = UpgradeAllImportedMaterialsToURP(force: true);
        Debug.Log($"[AssetLibraryUtility] Конвертовано/перевірено {upgraded} матеріалів у URP Lit (Assets/ZNS3D).");
    }

    public static void ResetPassCache()
    {
        materialsUpgradedThisPass = false;
    }

    /// <summary>
    /// Converts HDRP/Lit and Built-in Standard materials inside Assets/ZNS3D to Universal Render Pipeline/Lit,
    /// mapping _BaseColorMap -> _BaseMap, _NormalMap -> _BumpMap, and enabling Alpha Clipping + Double-Sided for foliage.
    /// </summary>
    public static int UpgradeAllImportedMaterialsToURP(bool force = false)
    {
        if (materialsUpgradedThisPass && !force)
            return 0;

        materialsUpgradedThisPass = true;

        if (!AssetDatabase.IsValidFolder(PrimaryAssetRoot))
            return 0;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (urpLit == null)
            return 0;

        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { PrimaryAssetRoot });
        int convertedCount = 0;

        for (int i = 0; i < matGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
                continue;

            if (EnsureMaterialIsURP(mat, path, urpLit))
                convertedCount++;
        }

        if (convertedCount > 0)
            AssetDatabase.SaveAssets();

        return convertedCount;
    }

    public static bool EnsureMaterialIsURP(Material mat, string assetPathHint = null, Shader urpLitOverride = null)
    {
        if (mat == null)
            return false;

        Shader urpLit = urpLitOverride != null ? urpLitOverride : Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            return false;

        string currentShaderName = mat.shader != null ? mat.shader.name : string.Empty;
        bool alreadyUrp = currentShaderName.StartsWith("Universal Render Pipeline/", StringComparison.OrdinalIgnoreCase);

        string lowerName = ((assetPathHint ?? mat.name) ?? string.Empty).ToLowerInvariant();
        bool isFoliage =
            lowerName.Contains("leaf") ||
            lowerName.Contains("leaves") ||
            lowerName.Contains("grass") ||
            lowerName.Contains("fern") ||
            lowerName.Contains("needle") ||
            lowerName.Contains("foliage") ||
            lowerName.Contains("bush");

        if (alreadyUrp && mat.enableInstancing && (!isFoliage || (mat.HasProperty("_AlphaClip") && mat.GetFloat("_AlphaClip") > 0.5f)))
            return false;

        // Extract textures & colors BEFORE changing shader (SerializedObject preserves HDRP property values even when HDRP isn't installed!)
        SerializedObject matSo = new SerializedObject(mat);
        Texture albedoTex =
            ReadTextureFromSerializedMaterial(matSo, "_BaseColorMap") ??
            ReadTextureFromSerializedMaterial(matSo, "_BaseMap") ??
            ReadTextureFromSerializedMaterial(matSo, "_MainTex");

        Texture normalTex =
            ReadTextureFromSerializedMaterial(matSo, "_NormalMap") ??
            ReadTextureFromSerializedMaterial(matSo, "_BumpMap");

        Color baseColor = ReadColorFromSerializedMaterial(matSo, "_BaseColor",
            ReadColorFromSerializedMaterial(matSo, "_Color", Color.white));
        if (baseColor.a <= 0.01f)
            baseColor.a = 1f;

        // Switch shader to URP Lit
        mat.shader = urpLit;

        if (albedoTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedoTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedoTex);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

        if (normalTex != null && mat.HasProperty("_BumpMap"))
        {
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normalTex);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
        }

        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", isFoliage ? 0.14f : 0.22f);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", 0f);

        if (isFoliage)
        {
            // Opaque Alpha-Clipped Double-Sided foliage: casts crisp shadows & blends accurately with ExponentialSquared fog!
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.42f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f); // Back-face culling
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = -1;
        }

        // Enable GPU Instancing on all URP materials (critical for 900+ ZNS3D trees & Terrain Detail meshes!)
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return true;
    }

    public static void EnsureRenderersUseURP(GameObject root)
    {
        if (root == null)
            return;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
            return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            if (mats == null)
                continue;

            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null)
                    continue;

                string matPath = AssetDatabase.GetAssetPath(mat);
                if (!string.IsNullOrEmpty(matPath) && matPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    EnsureMaterialIsURP(mat, matPath, urpLit);
            }
        }
    }

    #region Asset Discovery

    public static GameObject FindBestModelAsset(AssetCategory category)
    {
        List<GameObject> all = FindAllModelAssets(category);
        return all.Count > 0 ? all[0] : null;
    }

    public static List<GameObject> FindAllModelAssets(AssetCategory category)
    {
        List<GameObject> results = new List<GameObject>();
        string[] includeKeywords;
        string[] excludeKeywords;
        GetCategoryKeywords(category, out includeKeywords, out excludeKeywords);

        // 1. Search Assets/ZNS3D first (highest priority for vegetation/rocks/buildings)
        if (AssetDatabase.IsValidFolder(PrimaryAssetRoot))
            CollectMatchingModelsInFolder(PrimaryAssetRoot, includeKeywords, excludeKeywords, results);

        // Never fall back to procedural .obj models for trees — trees must come strictly from real imported 3D packs!
        bool isTreeCategory = category == AssetCategory.PineTree || category == AssetCategory.DeciduousTree;

        // 2. Search Assets/Art/Models (stylized low-poly props, items, generator, werewolf)
        if (!isTreeCategory && results.Count == 0 && AssetDatabase.IsValidFolder(CustomArtModelsRoot))
            CollectMatchingModelsInFolder(CustomArtModelsRoot, includeKeywords, excludeKeywords, results);

        // 3. Also scan other user-imported folders under Assets/ (excluding project built-ins & generated prefabs)
        if (results.Count == 0)
        {
            string[] subFolders = AssetDatabase.GetSubFolders("Assets");
            for (int i = 0; i < subFolders.Length; i++)
            {
                string folder = subFolders[i];
                if (folder == PrimaryAssetRoot || folder == "Assets/Art" || IsIgnoredFolder(folder))
                    continue;

                CollectMatchingModelsInFolder(folder, includeKeywords, excludeKeywords, results);
            }
        }

        return results;
    }

    /// <summary>
    /// Searches Assets/ZNS3D for high-res PBR Terrain textures (Grass, Rocky Ground, Soil Ground) before falling back to procedural textures.
    /// </summary>
    public static bool TryFindZns3dTerrainTextures(int layerIndex, out Texture2D albedo, out Texture2D normal)
    {
        albedo = null;
        normal = null;

        if (!AssetDatabase.IsValidFolder(PrimaryAssetRoot))
            return false;

        string albedoPath = null;
        string normalPath = null;

        switch (layerIndex)
        {
            case 0: // Forest floor (grass / pine needles)
                albedoPath = "Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/TERRAIN/GRASS/plane_Grass_BaseColor.png";
                normalPath = "Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/TERRAIN/GRASS/plane_Grass_Normal.png";
                break;
            case 1: // Moss / rocky damp ground
                albedoPath = "Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/TERRAIN/ROCKY_GROUND/plane_Rocky_Ground_BaseColor.png";
                normalPath = "Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/TERRAIN/ROCKY_GROUND/plane_Rocky_Ground_Normal.png";
                break;
            case 3: // Worn dirt trail
                albedoPath = "Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/TERRAIN/SOIL_GROUND/plane_Ground_BaseMap.png";
                normalPath = "Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/TERRAIN/SOIL_GROUND/plane_Ground_Normal.png";
                break;
        }

        if (!string.IsNullOrEmpty(albedoPath))
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        if (!string.IsNullOrEmpty(normalPath))
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

        return albedo != null;
    }

    private static void CollectMatchingModelsInFolder(
        string folder,
        string[] includeKeywords,
        string[] excludeKeywords,
        List<GameObject> results)
    {
        // Prefer .prefab assets first, then raw .fbx/.obj/.glb models if no prefab wrapper exists
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
        HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < prefabGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
            string nameNoExt = System.IO.Path.GetFileNameWithoutExtension(path);
            if (!MatchesKeywords(nameNoExt, path, includeKeywords, excludeKeywords))
                continue;

            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null && go.GetComponentInChildren<Renderer>(true) != null && !results.Contains(go))
            {
                results.Add(go);
                seenNames.Add(nameNoExt);
            }
        }

        string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { folder });
        for (int i = 0; i < modelGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(modelGuids[i]);
            string nameNoExt = System.IO.Path.GetFileNameWithoutExtension(path);
            if (seenNames.Contains(nameNoExt))
                continue;

            if (!MatchesKeywords(nameNoExt, path, includeKeywords, excludeKeywords))
                continue;

            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null && go.GetComponentInChildren<Renderer>(true) != null && !results.Contains(go))
            {
                results.Add(go);
                seenNames.Add(nameNoExt);
            }
        }
    }

    private static bool MatchesKeywords(string fileName, string fullPath, string[] include, string[] exclude)
    {
        string lowerName = fileName.ToLowerInvariant();
        string lowerPath = fullPath.ToLowerInvariant();

        if (exclude != null)
        {
            for (int i = 0; i < exclude.Length; i++)
            {
                if (lowerName.Contains(exclude[i]) || lowerPath.Contains("/" + exclude[i]))
                    return false;
            }
        }

        if (include == null || include.Length == 0)
            return false;

        for (int i = 0; i < include.Length; i++)
        {
            if (lowerName.Contains(include[i]))
                return true;
        }

        return false;
    }

    private static void GetCategoryKeywords(AssetCategory category, out string[] include, out string[] exclude)
    {
        exclude = new[] { "demo", "female_base", "mannequin", "test" };

        switch (category)
        {
            case AssetCategory.PineTree:
                include = new[] { "pine", "spruce", "fir", "conifer", "cypress" };
                break;
            case AssetCategory.DeciduousTree:
                include = new[] { "birch", "plane_tree", "oak", "maple", "aspen", "alder" };
                exclude = new[] { "demo", "pine", "spruce", "shrub", "grass", "rock" };
                break;
            case AssetCategory.Shrub:
                include = new[] { "shrub", "bush", "berry_bush", "hedge" };
                break;
            case AssetCategory.GrassFern:
                include = new[] { "grass", "fern", "weed", "tuft" };
                exclude = new[] { "demo", "terrain", "ground", "texture" };
                break;
            case AssetCategory.Rock:
                include = new[] { "rock", "boulder", "stone" };
                exclude = new[] { "demo", "terrain", "ground", "texture" };
                break;
            case AssetCategory.FuelCanister:
                include = new[] { "canister", "jerrycan", "gascan", "fuel_can", "gasoline" };
                break;
            case AssetCategory.ForestMushroom:
                include = new[] { "mushroom", "toadstool", "fungi", "boletus" };
                exclude = new[] { "demo", "swamp", "glow", "toxic" };
                break;
            case AssetCategory.SwampMushroom:
                include = new[] { "swamp_mushroom", "glow_mushroom", "toxic_mushroom", "mushroom" };
                break;
            case AssetCategory.BerryCluster:
                include = new[] { "berry", "berries" };
                exclude = new[] { "demo", "bush" };
                break;
            case AssetCategory.Medkit:
                include = new[] { "medkit", "firstaid", "first_aid", "aidkit", "medical_box" };
                break;
            case AssetCategory.Flare:
                include = new[] { "flare", "signal_flare", "road_flare" };
                break;
            case AssetCategory.Defibrillator:
                include = new[] { "defib", "defibrillator", "aed" };
                break;
            case AssetCategory.HuntingWeapon:
                include = new[] { "rifle", "shotgun", "spear", "harpoon", "gun", "weapon" };
                break;
            case AssetCategory.Werewolf:
                include = new[] { "werewolf", "lycan", "wolf_monster", "beast", "monster", "wendigo" };
                break;
            case AssetCategory.PlayerCharacter:
                include = new[] { "hunter", "survivor", "player_model", "ranger_char", "stalker" };
                break;
            case AssetCategory.WoodenHouse:
                include = new[] { "cabin", "house", "cottage", "hut", "shack", "village_house" };
                break;
            case AssetCategory.BaseShelter:
                include = new[] { "shelter", "cabin", "outpost", "lodge", "house" };
                break;
            case AssetCategory.Watchtower:
                include = new[] { "watchtower", "firetower", "lookout", "tower" };
                break;
            case AssetCategory.SawmillCanopy:
                include = new[] { "sawmill", "canopy", "barn", "shed", "timber_shed" };
                break;
            case AssetCategory.WoodenFence:
                include = new[] { "fence", "palisade", "railing" };
                break;
            case AssetCategory.OldCart:
                include = new[] { "cart", "wagon", "barrow" };
                break;
            case AssetCategory.BaseGenerator:
                include = new[] { "basegenerator", "generator" };
                break;
            case AssetCategory.BaseTerminal:
                include = new[] { "baseterminal", "terminal_model" };
                break;
            case AssetCategory.LootDropCrates:
                include = new[] { "lootdropcrates", "dropcrates" };
                break;
            case AssetCategory.StreetLampPost:
                include = new[] { "streetlamppost", "lamppost" };
                break;
            case AssetCategory.DeathBackpack:
                include = new[] { "deathbackpack_model", "rucksack" };
                break;
            case AssetCategory.FallenMossyLog:
                include = new[] { "fallenmossylog", "fallen_log" };
                break;
            case AssetCategory.WoodenCrate:
                include = new[] { "woodencrate", "crate" };
                break;
            case AssetCategory.MetalBarrel:
                include = new[] { "metalbarrel", "barrel", "drum" };
                break;
            case AssetCategory.CampLantern:
                include = new[] { "camplantern", "lantern" };
                break;
            default:
                include = Array.Empty<string>();
                break;
        }
    }

    private static bool IsIgnoredFolder(string folder)
    {
        for (int i = 0; i < IgnoredAssetFolders.Length; i++)
        {
            if (folder.Equals(IgnoredAssetFolders[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    #endregion

    #region Visual Instantiation & Bounds Normalization

    /// <summary>
    /// Instantiates a 3D model prefab inside a parent Visual container, strips unwanted internal colliders,
    /// ensures URP-compatible materials, and automatically normalizes localScale & localPosition so its
    /// Renderer bounds fit targetSize and align cleanly to targetCenter (or bottom Y = targetCenter.y).
    /// </summary>
    public static GameObject InstantiateNormalizedVisual(
        GameObject modelPrefab,
        Transform visualParent,
        string instanceName,
        Vector3 targetSize,
        Vector3 targetCenter,
        bool alignBottomToTargetY,
        bool stripInternalColliders = true)
    {
        if (modelPrefab == null || visualParent == null)
            return null;

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, visualParent);
        if (instance == null)
            instance = Object.Instantiate(modelPrefab, visualParent);

        instance.name = instanceName;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        if (stripInternalColliders)
            StripCollidersRecursive(instance);

        EnsureRenderersUseURP(instance);

        if (TryCalculateLocalBounds(instance, visualParent, out Bounds localBounds))
        {
            Vector3 currentSize = localBounds.size;
            float scaleX = currentSize.x > 0.0001f && targetSize.x > 0f ? targetSize.x / currentSize.x : float.PositiveInfinity;
            float scaleY = currentSize.y > 0.0001f && targetSize.y > 0f ? targetSize.y / currentSize.y : float.PositiveInfinity;
            float scaleZ = currentSize.z > 0.0001f && targetSize.z > 0f ? targetSize.z / currentSize.z : float.PositiveInfinity;

            float uniformScale = Mathf.Min(scaleX, Mathf.Min(scaleY, scaleZ));
            if (float.IsInfinity(uniformScale) || float.IsNaN(uniformScale) || uniformScale <= 0.0001f)
                uniformScale = 1f;

            instance.transform.localScale = Vector3.one * uniformScale;

            // Recalculate bounds after scaling so centering / grounding is pixel-exact
            if (TryCalculateLocalBounds(instance, visualParent, out Bounds scaledBounds))
            {
                Vector3 offset = new Vector3(
                    targetCenter.x - scaledBounds.center.x,
                    alignBottomToTargetY
                        ? (targetCenter.y - scaledBounds.min.y)
                        : (targetCenter.y - scaledBounds.center.y),
                    targetCenter.z - scaledBounds.center.z);

                instance.transform.localPosition += offset;
            }
        }

        return instance;
    }

    /// <summary>
    /// Normalizes a 3D prop or vegetation model to a specific target height (preserving proportions)
    /// and seats its bounding box bottom flush at local Y = bottomOffsetY.
    /// </summary>
    public static GameObject InstantiateNormalizedByHeight(
        GameObject modelPrefab,
        Transform parent,
        string instanceName,
        float targetHeight,
        float bottomOffsetY = 0f,
        bool stripInternalColliders = true)
    {
        if (modelPrefab == null || parent == null)
            return null;

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, parent);
        if (instance == null)
            instance = Object.Instantiate(modelPrefab, parent);

        instance.name = instanceName;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        if (stripInternalColliders)
            StripCollidersRecursive(instance);

        EnsureRenderersUseURP(instance);

        if (TryCalculateLocalBounds(instance, parent, out Bounds b) && b.size.y > 0.001f)
        {
            float scale = targetHeight / b.size.y;
            instance.transform.localScale = Vector3.one * scale;

            if (TryCalculateLocalBounds(instance, parent, out Bounds sb))
            {
                instance.transform.localPosition += new Vector3(
                    -sb.center.x,
                    bottomOffsetY - sb.min.y,
                    -sb.center.z);
            }
        }

        return instance;
    }

    /// <summary>
    /// Assigns URP materials to sub-meshes of an instantiated .obj/.fbx model by matching child GameObject names
    /// (case-insensitive substring match against groupOverrides) with a clean defaultMaterial fallback.
    /// </summary>
    public static void ApplyGroupMaterials(
        GameObject root,
        Material defaultMaterial,
        Dictionary<string, Material> groupOverrides = null)
    {
        if (root == null)
            return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
                continue;

            Material chosen = defaultMaterial;
            if (groupOverrides != null)
            {
                string lower = r.gameObject.name.ToLowerInvariant();
                foreach (KeyValuePair<string, Material> kv in groupOverrides)
                {
                    if (kv.Value != null && lower.Contains(kv.Key.ToLowerInvariant()))
                    {
                        chosen = kv.Value;
                        break;
                    }
                }
            }

            if (chosen != null)
                r.sharedMaterial = chosen;
        }
    }

    public static void StripCollidersRecursive(GameObject root)
    {
        if (root == null)
            return;

        Collider[] cols = root.GetComponentsInChildren<Collider>(true);
        for (int i = cols.Length - 1; i >= 0; i--)
        {
            if (cols[i] != null)
                Object.DestroyImmediate(cols[i]);
        }
    }

    public static bool TryCalculateLocalBounds(GameObject target, Transform relativeTo, out Bounds localBounds)
    {
        localBounds = default;
        if (target == null || relativeTo == null)
            return false;

        MeshFilter[] filters = target.GetComponentsInChildren<MeshFilter>(true);
        bool hasAny = false;
        Matrix4x4 parentWorldToLocal = relativeTo.worldToLocalMatrix;

        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i].sharedMesh;
            if (mesh == null)
                continue;

            Matrix4x4 toParent = parentWorldToLocal * filters[i].transform.localToWorldMatrix;
            Bounds mb = mesh.bounds;
            Vector3 min = mb.min;
            Vector3 max = mb.max;

            // Encapsulate all 8 mesh AABB corners transformed into relativeTo local space
            for (int cx = 0; cx <= 1; cx++)
            {
                for (int cy = 0; cy <= 1; cy++)
                {
                    for (int cz = 0; cz <= 1; cz++)
                    {
                        Vector3 corner = new Vector3(
                            cx == 0 ? min.x : max.x,
                            cy == 0 ? min.y : max.y,
                            cz == 0 ? min.z : max.z);

                        Vector3 localPt = toParent.MultiplyPoint3x4(corner);
                        if (!hasAny)
                        {
                            localBounds = new Bounds(localPt, Vector3.zero);
                            hasAny = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localPt);
                        }
                    }
                }
            }
        }

        if (!hasAny)
        {
            SkinnedMeshRenderer[] skinned = target.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                Bounds sb = skinned[i].localBounds;
                Matrix4x4 toParent = parentWorldToLocal * skinned[i].transform.localToWorldMatrix;
                Vector3 min = sb.min;
                Vector3 max = sb.max;
                for (int cx = 0; cx <= 1; cx++)
                {
                    for (int cy = 0; cy <= 1; cy++)
                    {
                        for (int cz = 0; cz <= 1; cz++)
                        {
                            Vector3 corner = new Vector3(
                                cx == 0 ? min.x : max.x,
                                cy == 0 ? min.y : max.y,
                                cz == 0 ? min.z : max.z);
                            Vector3 localPt = toParent.MultiplyPoint3x4(corner);
                            if (!hasAny)
                            {
                                localBounds = new Bounds(localPt, Vector3.zero);
                                hasAny = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(localPt);
                            }
                        }
                    }
                }
            }
        }

        return hasAny;
    }

    public static string BuildDiscoverySummary()
    {
        int pines = FindAllModelAssets(AssetCategory.PineTree).Count;
        int deciduous = FindAllModelAssets(AssetCategory.DeciduousTree).Count;
        int shrubs = FindAllModelAssets(AssetCategory.Shrub).Count;
        int grasses = FindAllModelAssets(AssetCategory.GrassFern).Count;
        int rocks = FindAllModelAssets(AssetCategory.Rock).Count;
        int houses = FindAllModelAssets(AssetCategory.WoodenHouse).Count;
        int props =
            (FindBestModelAsset(AssetCategory.FuelCanister) != null ? 1 : 0) +
            (FindBestModelAsset(AssetCategory.ForestMushroom) != null ? 1 : 0) +
            (FindBestModelAsset(AssetCategory.Medkit) != null ? 1 : 0) +
            (FindBestModelAsset(AssetCategory.Werewolf) != null ? 1 : 0);

        return $"ZNS3D / 3D-асети — Хвойні: {pines}, Листяні: {deciduous}, Кущі: {shrubs}, Трава/папороть: {grasses}, " +
               $"Камені: {rocks}, Будівлі: {houses}, Інтерактивні пропси/монстр: {props} (відсутні автоматично використовують URP-fallback)";
    }

    #endregion

    #region Serialized Material Readers (Safe across HDRP -> URP)

    private static Texture ReadTextureFromSerializedMaterial(SerializedObject matSo, string propertyName)
    {
        SerializedProperty texEnvs = matSo.FindProperty("m_SavedProperties.m_TexEnvs");
        if (texEnvs == null || !texEnvs.isArray)
            return null;

        for (int i = 0; i < texEnvs.arraySize; i++)
        {
            SerializedProperty entry = texEnvs.GetArrayElementAtIndex(i);
            SerializedProperty keyProp = entry.FindPropertyRelative("first");
            if (keyProp != null && keyProp.stringValue == propertyName)
            {
                SerializedProperty texProp = entry.FindPropertyRelative("second.m_Texture");
                if (texProp != null && texProp.objectReferenceValue is Texture tex)
                    return tex;
            }
        }

        return null;
    }

    private static Color ReadColorFromSerializedMaterial(SerializedObject matSo, string propertyName, Color fallback)
    {
        SerializedProperty colors = matSo.FindProperty("m_SavedProperties.m_Colors");
        if (colors == null || !colors.isArray)
            return fallback;

        for (int i = 0; i < colors.arraySize; i++)
        {
            SerializedProperty entry = colors.GetArrayElementAtIndex(i);
            SerializedProperty keyProp = entry.FindPropertyRelative("first");
            if (keyProp != null && keyProp.stringValue == propertyName)
            {
                SerializedProperty valProp = entry.FindPropertyRelative("second");
                if (valProp != null)
                    return valProp.colorValue;
            }
        }

        return fallback;
    }

    #endregion
}
