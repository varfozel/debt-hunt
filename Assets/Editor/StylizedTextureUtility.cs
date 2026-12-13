using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates seamless procedural Stylized Realism PBR textures (Albedo + Normal Map)
/// and particle materials for URP so terrain, base structures, and VFX look rich out of the box.
/// </summary>
public static class StylizedTextureUtility
{
    public const string TexturesFolder = "Assets/Textures/Stylized";
    public const string PolyHavenTexturesFolder = "Assets/Art/Textures";
    public const string VfxMaterialsFolder = "Assets/Materials/VFX";

    public enum StylizedSurfaceType
    {
        ForestFloor,
        TrailDirt,
        WoodPlanks,
        RustyMetal,
        WeatheredConcrete,
        SwampMud,
        TreeBark,
        BirchBark,
        MossyStone,
        WetMoss
    }

    public static void GetOrCreateSurfaceTextures(StylizedSurfaceType surfaceType, out Texture2D albedo, out Texture2D normalMap)
    {
        EnsureTexturesForSurface(surfaceType, out albedo, out normalMap, out _);
    }

    public static void ApplyStylizedPBR(
        Material mat,
        StylizedSurfaceType surfaceType,
        Vector2 tiling,
        float bumpScale = 0.65f,
        float smoothness = 0.25f,
        float metallic = 0f)
    {
        if (mat == null)
            return;

        EnsureTexturesForSurface(surfaceType, out Texture2D albedo, out Texture2D normalMap, out Texture2D aoMap);

        if (albedo != null)
        {
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", albedo);
                mat.SetTextureScale("_MainTex", tiling);
            }
        }

        if (normalMap != null && mat.HasProperty("_BumpMap"))
        {
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap", normalMap);
            mat.SetTextureScale("_BumpMap", tiling);
            if (mat.HasProperty("_BumpScale"))
                mat.SetFloat("_BumpScale", bumpScale);
        }

        if (aoMap != null && mat.HasProperty("_OcclusionMap"))
        {
            mat.SetTexture("_OcclusionMap", aoMap);
            if (mat.HasProperty("_OcclusionStrength"))
                mat.SetFloat("_OcclusionStrength", 0.65f);
        }

        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", metallic);

        EditorUtility.SetDirty(mat);
    }

    public static Material GetOrCreateParticleMaterial(string matName, Color tint, bool additive)
    {
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(VfxMaterialsFolder);

        string path = $"{VfxMaterialsFolder}/{matName}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

        Texture2D softDot = EnsureSoftParticleTexture();
        Material mat = new Material(shader) { name = matName };

        if (mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", softDot);
        if (mat.HasProperty("_MainTex"))
            mat.SetTexture("_MainTex", softDot);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", tint);

        // Transparent surface in URP Particles/Unlit
        if (mat.HasProperty("_Surface"))
            mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend"))
            mat.SetFloat("_Blend", additive ? 2f : 0f); // 2 = Additive, 0 = Alpha
        if (mat.HasProperty("_ZWrite"))
            mat.SetFloat("_ZWrite", 0f);

        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", additive ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.renderQueue = 3000;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static bool TryLoadPolyHavenTextures(StylizedSurfaceType type, out Texture2D albedo, out Texture2D normalMap, out Texture2D aoMap)
    {
        albedo = null;
        normalMap = null;
        aoMap = null;

        if (!AssetDatabase.IsValidFolder(PolyHavenTexturesFolder))
            return false;

        string key = type.ToString();
        albedo = LoadAndConfigureArtTexture($"{PolyHavenTexturesFolder}/PH_{key}_Albedo", isNormal: false, isSrgb: true);
        normalMap = LoadAndConfigureArtTexture($"{PolyHavenTexturesFolder}/PH_{key}_Normal", isNormal: true, isSrgb: false);
        aoMap = LoadAndConfigureArtTexture($"{PolyHavenTexturesFolder}/PH_{key}_AO", isNormal: false, isSrgb: false);

        return albedo != null && normalMap != null;
    }

    private static Texture2D LoadAndConfigureArtTexture(string basePathWithoutExt, bool isNormal, bool isSrgb)
    {
        string[] exts = { ".jpg", ".png" };
        for (int i = 0; i < exts.Length; i++)
        {
            string fullPath = basePathWithoutExt + exts[i];
            if (!File.Exists(fullPath))
                continue;

            TextureImporter imp = AssetImporter.GetAtPath(fullPath) as TextureImporter;
            if (imp != null)
            {
                bool dirty = false;
                if (imp.wrapMode != TextureWrapMode.Repeat)
                {
                    imp.wrapMode = TextureWrapMode.Repeat;
                    dirty = true;
                }
                if (isNormal && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                else if (!isNormal && imp.sRGBTexture != isSrgb)
                {
                    imp.sRGBTexture = isSrgb;
                    dirty = true;
                }

                if (dirty)
                    imp.SaveAndReimport();
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPath);
            if (tex != null)
                return tex;
        }

        return null;
    }

    private static void EnsureTexturesForSurface(StylizedSurfaceType type, out Texture2D albedo, out Texture2D normalMap, out Texture2D aoMap)
    {
        if (TryLoadPolyHavenTextures(type, out albedo, out normalMap, out aoMap))
            return;

        aoMap = null;
        EnsureFolderExists("Assets/Textures");
        EnsureFolderExists(TexturesFolder);

        string key = type.ToString();
        string albedoPath = $"{TexturesFolder}/Tex_{key}_Albedo.png";
        string normalPath = $"{TexturesFolder}/Tex_{key}_Normal.png";

        albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

        if (albedo != null && normalMap != null)
            return;

        const int size = 256;
        float[] heightMap = new float[size * size];
        Color[] colors = new Color[size * size];

        GenerateStylizedSurface(type, size, colors, heightMap);

        if (albedo == null)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);
            tex.SetPixels(colors);
            tex.Apply();
            File.WriteAllBytes(albedoPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(albedoPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(albedoPath) as TextureImporter;
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Bilinear;
                imp.sRGBTexture = true;
                imp.SaveAndReimport();
            }

            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        }

        if (normalMap == null)
        {
            Color[] normals = BuildNormalMapFromHeight(heightMap, size, strength: 2.2f);
            Texture2D nTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);
            nTex.SetPixels(normals);
            nTex.Apply();
            File.WriteAllBytes(normalPath, nTex.EncodeToPNG());
            Object.DestroyImmediate(nTex);

            AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }

            normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        }
    }

    private static Texture2D EnsureSoftParticleTexture()
    {
        EnsureFolderExists("Assets/Textures");
        EnsureFolderExists(TexturesFolder);

        string path = $"{TexturesFolder}/Tex_SoftParticle.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
            return existing;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - d), 1.9f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void GenerateStylizedSurface(StylizedSurfaceType type, int size, Color[] colors, float[] heights)
    {
        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                int idx = y * size + x;

                float n1 = TileableFbm(u, v, 4f, 11);
                float n2 = TileableFbm(u, v, 10f, 37);
                float n3 = TileableFbm(u, v, 24f, 73);

                Color c;
                float h;

                switch (type)
                {
                    case StylizedSurfaceType.ForestFloor:
                    {
                        // Stylized pine needles + forest moss + dark damp soil patches
                        Color grassMoss = new Color(0.22f, 0.34f, 0.17f);
                        Color pineNeedles = new Color(0.30f, 0.25f, 0.16f);
                        Color dampSoil = new Color(0.15f, 0.14f, 0.10f);
                        float patch = Mathf.SmoothStep(0.32f, 0.68f, n1);
                        c = Color.Lerp(dampSoil, grassMoss, patch);
                        float needleMask = Mathf.SmoothStep(0.50f, 0.82f, n2);
                        c = Color.Lerp(c, pineNeedles, needleMask * 0.58f);
                        c *= 0.86f + n3 * 0.28f;
                        h = n1 * 0.45f + n2 * 0.35f + n3 * 0.20f;
                        break;
                    }
                    case StylizedSurfaceType.TrailDirt:
                    {
                        Color dirtBase = new Color(0.42f, 0.33f, 0.23f);
                        Color dirtWet = new Color(0.26f, 0.20f, 0.14f);
                        Color pebble = new Color(0.55f, 0.51f, 0.45f);
                        c = Color.Lerp(dirtWet, dirtBase, n1);
                        if (n3 > 0.78f)
                            c = Color.Lerp(c, pebble, (n3 - 0.78f) * 3.2f);
                        h = n1 * 0.4f + n3 * 0.6f;
                        break;
                    }
                    case StylizedSurfaceType.WoodPlanks:
                    {
                        // Stylized hand-painted wooden planks with seams & wood grain
                        int plankIndex = Mathf.FloorToInt(v * 6f);
                        float seamDist = Mathf.Abs((v * 6f) - Mathf.Floor(v * 6f) - 0.5f) * 2f;
                        float seam = seamDist > 0.92f ? 0f : 1f;
                        float grain = TileableFbm(u * 0.35f + plankIndex * 0.17f, v * 3.5f, 8f, 53);
                        float shade = 0.82f + ((plankIndex * 37) % 10) * 0.025f;
                        Color woodLight = new Color(0.62f, 0.46f, 0.28f);
                        Color woodDark = new Color(0.34f, 0.24f, 0.15f);
                        c = Color.Lerp(woodDark, woodLight, grain) * shade * (0.45f + seam * 0.55f);
                        h = seam * (0.5f + grain * 0.45f);
                        break;
                    }
                    case StylizedSurfaceType.RustyMetal:
                    {
                        Color steel = new Color(0.36f, 0.38f, 0.40f);
                        Color rust = new Color(0.46f, 0.23f, 0.13f);
                        Color darkOil = new Color(0.20f, 0.21f, 0.23f);
                        float rustMask = Mathf.SmoothStep(0.48f, 0.76f, n1 * 0.7f + n2 * 0.3f);
                        c = Color.Lerp(darkOil, steel, n2);
                        c = Color.Lerp(c, rust, rustMask * 0.78f);
                        h = n2 * 0.4f + rustMask * 0.6f;
                        break;
                    }
                    case StylizedSurfaceType.WeatheredConcrete:
                    {
                        // Concrete slabs with subtle cracks & mossy dampness
                        float tileX = Mathf.Abs((u * 2f) - Mathf.Floor(u * 2f) - 0.5f) * 2f;
                        float tileY = Mathf.Abs((v * 2f) - Mathf.Floor(v * 2f) - 0.5f) * 2f;
                        float joint = (tileX > 0.96f || tileY > 0.96f) ? 0.62f : 1f;
                        Color concrete = new Color(0.56f, 0.57f, 0.55f);
                        Color grime = new Color(0.34f, 0.36f, 0.32f);
                        c = Color.Lerp(grime, concrete, n1 * 0.6f + n2 * 0.4f) * joint;
                        h = joint * (0.5f + n2 * 0.3f + n3 * 0.2f);
                        break;
                    }
                    case StylizedSurfaceType.SwampMud:
                    {
                        Color mudDark = new Color(0.11f, 0.15f, 0.09f);
                        Color algae = new Color(0.18f, 0.28f, 0.14f);
                        c = Color.Lerp(mudDark, algae, Mathf.SmoothStep(0.38f, 0.72f, n1));
                        c *= 0.85f + n2 * 0.3f;
                        h = n1 * 0.65f + n2 * 0.35f;
                        break;
                    }
                    case StylizedSurfaceType.BirchBark:
                    {
                        // Contrasting white-cream birch bark with dark horizontal lenticels & mossy base specks
                        Color whiteBark = new Color(0.90f, 0.91f, 0.88f);
                        Color creamShadow = new Color(0.74f, 0.76f, 0.73f);
                        Color darkStripe = new Color(0.14f, 0.15f, 0.16f);
                        float horizBand = TileableFbm(u * 0.45f, v * 5.2f, 8f, 113);
                        float blotch = TileableFbm(u * 1.4f, v * 2.8f, 6f, 139);
                        c = Color.Lerp(creamShadow, whiteBark, n2);
                        float stripeMask = Mathf.SmoothStep(0.66f, 0.78f, horizBand * 0.72f + blotch * 0.35f);
                        c = Color.Lerp(c, darkStripe, stripeMask);
                        h = 0.65f - stripeMask * 0.35f + n3 * 0.15f;
                        break;
                    }
                    case StylizedSurfaceType.MossyStone:
                    {
                        // Wet dark forest slate rock covered with rich green moss patches
                        Color stoneDark = new Color(0.20f, 0.24f, 0.25f);
                        Color stoneLight = new Color(0.36f, 0.40f, 0.41f);
                        Color mossGreen = new Color(0.16f, 0.34f, 0.18f);
                        Color mossBright = new Color(0.28f, 0.46f, 0.20f);
                        c = Color.Lerp(stoneDark, stoneLight, n2);
                        float mossMask = Mathf.SmoothStep(0.42f, 0.70f, n1 * 0.75f + n3 * 0.25f);
                        Color mossCol = Color.Lerp(mossGreen, mossBright, n3);
                        c = Color.Lerp(c, mossCol, mossMask * 0.85f);
                        h = n1 * 0.45f + n2 * 0.35f + n3 * 0.20f;
                        break;
                    }
                    case StylizedSurfaceType.WetMoss:
                    {
                        // Damp dark forest earth blended with rich deep forest moss
                        Color wetEarth = new Color(0.11f, 0.12f, 0.09f);
                        Color deepMoss = new Color(0.14f, 0.28f, 0.15f);
                        Color brightMoss = new Color(0.24f, 0.39f, 0.18f);
                        float mossPatch = Mathf.SmoothStep(0.30f, 0.72f, n1 * 0.7f + n2 * 0.3f);
                        c = Color.Lerp(wetEarth, deepMoss, mossPatch);
                        c = Color.Lerp(c, brightMoss, Mathf.SmoothStep(0.62f, 0.88f, n2) * mossPatch * 0.7f);
                        c *= 0.84f + n3 * 0.28f;
                        h = n1 * 0.45f + n2 * 0.35f + n3 * 0.20f;
                        break;
                    }
                    default: // TreeBark
                    {
                        float ridges = TileableFbm(u * 2.5f, v * 0.5f, 10f, 91);
                        Color barkDark = new Color(0.22f, 0.15f, 0.10f);
                        Color barkLight = new Color(0.38f, 0.27f, 0.18f);
                        c = Color.Lerp(barkDark, barkLight, ridges);
                        h = ridges * 0.8f + n3 * 0.2f;
                        break;
                    }
                }

                c.a = 1f;
                colors[idx] = c;
                heights[idx] = h;
            }
        }
    }

    private static Color[] BuildNormalMapFromHeight(float[] heights, int size, float strength)
    {
        Color[] normals = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            int ym = (y - 1 + size) % size;
            int yp = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xm = (x - 1 + size) % size;
                int xp = (x + 1) % size;

                float dx = (heights[y * size + xp] - heights[y * size + xm]) * strength;
                float dy = (heights[yp * size + x] - heights[ym * size + x]) * strength;
                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                normals[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }

        return normals;
    }

    private static float TileableFbm(float u, float v, float frequency, int seed)
    {
        float value = 0f;
        float amp = 0.5f;
        float freq = frequency;
        for (int o = 0; o < 3; o++)
        {
            value += TileableValueNoise(u * freq, v * freq, Mathf.RoundToInt(freq), seed + o * 17) * amp;
            freq *= 2f;
            amp *= 0.5f;
        }
        return Mathf.Clamp01(value);
    }

    private static float TileableValueNoise(float x, float y, int period, int seed)
    {
        period = Mathf.Max(1, period);
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float fx = x - x0;
        float fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        int px0 = ((x0 % period) + period) % period;
        int py0 = ((y0 % period) + period) % period;
        int px1 = (px0 + 1) % period;
        int py1 = (py0 + 1) % period;

        float a = Hash01(px0, py0, seed);
        float b = Hash01(px1, py0, seed);
        float c = Hash01(px0, py1, seed);
        float d = Hash01(px1, py1, seed);

        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    private static float Hash01(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7fffffff) / (float)0x7fffffff;
        }
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        int slashIndex = folderPath.LastIndexOf('/');
        string parentFolder = folderPath.Substring(0, slashIndex);
        string newFolderName = folderPath.Substring(slashIndex + 1);
        AssetDatabase.CreateFolder(parentFolder, newFolderName);
    }
}
