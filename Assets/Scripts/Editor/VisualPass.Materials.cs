using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Step 2: CC0 PBR materials from Poly Haven (1K). Texture repeat sizes are the real-world
/// sizes Poly Haven publishes; meshes get UVs in metres (see <see cref="MetricMesh"/>), so one
/// material tiles at the same scale on every object regardless of its transform scale.
/// </summary>
public static partial class VisualPass
{
    private const string PolyHavenFolder = "Assets/Art/PolyHaven";
    private const string MeshFolder = "Assets/Art/Meshes";

    // Poly Haven asset id, real-world repeat in metres (from the asset's published dimensions).
    private static readonly (string id, float repeat)[] PolyHavenAssets =
    {
        ("interior_tiles", 1.9f),
        ("painted_plaster_wall", 2.0f),
        ("plywood", 0.5f),
        ("laminate_floor_02", 1.7f),
    };

    private static Material FloorMat => Pbr("PH_Floor_InteriorTiles", "interior_tiles", 1.9f, new Color(0.98f, 1.0f, 1.04f));
    /// <summary>
    /// Clean painted wall: flat light paint colour, matte, with only the CC0 plaster normal map
    /// at low strength for a subtle surface. The plaster's albedo (stains) is not used.
    /// </summary>
    private static Material WallMat
    {
        get
        {
            const string id = "painted_plaster_wall";
            Material mat = LitMaterial("PH_Wall_Plaster", new Color(0.88f, 0.90f, 0.92f), 0.18f);
            mat.SetTexture("_BaseMap", null);
            mat.SetTexture("_MetallicGlossMap", null);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{PolyHavenFolder}/{id}/{id}_nor_gl_1k.jpg"));
            mat.SetFloat("_BumpScale", 0.35f);
            mat.EnableKeyword("_NORMALMAP");
            Vector2 tiling = Vector2.one / 2.0f;
            mat.SetTextureScale("_BaseMap", tiling);
            mat.mainTextureScale = tiling;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
    private static Material WoodMat => Pbr("PH_Shelf_Plywood", "plywood", 0.5f, Color.white);
    private static Material LaminateMat => Pbr("PH_Counter_Laminate", "laminate_floor_02", 1.7f, Color.white);

    static partial void CC0Materials()
    {
        EnsureFolder(MeshFolder);
        foreach (var (id, _) in PolyHavenAssets) ConfigureImporters(id);

        Assign("Floor", FloorMat);
        foreach (string wall in new[] { "BackWall", "SideWall_Left", "SideWall_Right" })
            Assign(wall, WallMat);

        GameObject shelf = FindInScene("Shelf");
        if (shelf != null)
            foreach (Transform t in shelf.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Board_") || t.name.StartsWith("Panel_")) Assign(t.gameObject, WoodMat);

        Assign("Counter", LaminateMat);
    }

    private static void Assign(string objectName, Material mat)
    {
        GameObject go = FindInScene(objectName);
        if (go != null) Assign(go, mat);
    }

    private static void Assign(GameObject go, Material mat)
    {
        if (!go.TryGetComponent(out Renderer r)) return;
        r.sharedMaterial = mat;
        if (go.TryGetComponent(out MeshFilter mf)) MetricMesh(mf);
        EditorUtility.SetDirty(r);
    }

    private static void ConfigureImporters(string id)
    {
        string folder = $"{PolyHavenFolder}/{id}";
        SetImporter($"{folder}/{id}_diff_1k.jpg", TextureImporterType.Default, sRGB: true);
        SetImporter($"{folder}/{id}_red_diff_1k.jpg", TextureImporterType.Default, sRGB: true);
        SetImporter($"{folder}/{id}_nor_gl_1k.jpg", TextureImporterType.NormalMap, sRGB: false);
        SetImporter($"{folder}/{id}_metallic_smoothness_1k.png", TextureImporterType.Default, sRGB: false);
    }

    private static void SetImporter(string path, TextureImporterType type, bool sRGB)
    {
        // Not every asset ships every map (the wall uses only its normal map).
        if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
        bool changed = ti.textureType != type || ti.sRGBTexture != sRGB || ti.maxTextureSize != 1024 ||
                       ti.textureShape != TextureImporterShape.Texture2D ||
                       ti.mipmapEnabled != true || ti.anisoLevel != 4;
        if (!changed) return;
        ti.textureType = type;
        ti.textureShape = TextureImporterShape.Texture2D;
        ti.sRGBTexture = sRGB;
        ti.maxTextureSize = 1024;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 4;
        ti.SaveAndReimport();
    }

    /// <summary>URP Lit material with albedo, OpenGL normal map and metallic/smoothness map.</summary>
    /// <param name="albedoSuffix">Albedo file suffix, e.g. "red_diff" for a recoloured copy.</param>
    private static Material Pbr(string name, string id, float repeatMeters, Color tint, string albedoSuffix = "diff")
    {
        string folder = $"{PolyHavenFolder}/{id}";
        Material mat = LitMaterial(name, tint, 1f);
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{id}_{albedoSuffix}_1k.jpg");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{id}_nor_gl_1k.jpg");
        var ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{id}_metallic_smoothness_1k.png");

        if (albedo == null || normal == null || ms == null)
            Debug.LogWarning($"[VisualPass] Textures for {id}: albedo={albedo != null} normal={normal != null} ms={ms != null} " +
                             $"type={AssetDatabase.GetMainAssetTypeAtPath($"{folder}/{id}_diff_1k.jpg")}");
        mat.SetTexture("_BaseMap", albedo);
        mat.SetTexture("_BumpMap", normal);
        mat.SetFloat("_BumpScale", 1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetTexture("_MetallicGlossMap", ms);
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_Smoothness", 1f); // with a map this scales the map's alpha (1 - roughness)
        mat.SetFloat("_Metallic", 0f);

        // Mesh UVs are in metres, so the texture repeats every repeatMeters.
        Vector2 tiling = Vector2.one / repeatMeters;
        mat.SetTextureScale("_BaseMap", tiling);
        mat.mainTextureScale = tiling;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static readonly Dictionary<string, Mesh> MeshCache = new();

    /// <summary>
    /// Replaces the mesh with a copy whose UVs are planar projections of the scaled vertex
    /// positions (in metres), picked per vertex by its dominant normal axis. Saved as an asset
    /// per source mesh and scale, so reruns reuse it.
    /// </summary>
    private static void MetricMesh(MeshFilter mf)
    {
        Mesh src = mf.sharedMesh;
        if (src == null) return;
        string baseName = src.name.Split(new[] { "__m_" }, System.StringSplitOptions.None)[0];
        Vector3 s = mf.transform.lossyScale;
        string key = $"{baseName}__m_{s.x:0.###}x{s.y:0.###}x{s.z:0.###}".Replace(',', '.');
        string path = $"{MeshFolder}/{key}.asset";

        if (!MeshCache.TryGetValue(key, out Mesh mesh))
        {
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                Mesh source = src.name.Contains("__m_") ? Resources.GetBuiltinResource<Mesh>(baseName + ".fbx") : src;
                mesh = Object.Instantiate(source);
                mesh.name = key;
                Vector3[] v = mesh.vertices, n = mesh.normals;
                var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = Vector3.Scale(v[i], s);
                    Vector3 an = new(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
                    uv[i] = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z)
                          : an.x >= an.z ? new Vector2(p.z, p.y)
                          : new Vector2(p.x, p.y);
                }
                mesh.uv = uv;
                mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, path);
            }
            MeshCache[key] = mesh;
        }
        mf.sharedMesh = mesh;
        EditorUtility.SetDirty(mf);
    }
}
