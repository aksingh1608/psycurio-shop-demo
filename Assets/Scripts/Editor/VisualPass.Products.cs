using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Step 4a: product meshes with fictional brands. Each shelf item keeps its root (ShelfItem,
/// HoverHighlight, collider), now at scale 1 with the pivot at the bottom; the visible mesh
/// is a child named "Visual", so the counter copy, fly effect and hover scale carry it along.
/// Bottle and can are lathe meshes, the cereal box a textured cuboid, the apple the CC0
/// Poly Haven model. Labels come from Tools/labels/make_labels.py.
/// </summary>
public static partial class VisualPass
{
    private const string LabelFolder = "Assets/Art/Labels";
    private const string AppleModel = "Assets/Art/PolyHaven/food_apple_01/food_apple_01_1k.fbx";

    // Product dimensions in metres (slightly larger than real for readability on a 3 m shelf).
    private const float AppleSize = 0.13f;
    private const float BottleRadius = 0.055f, BottleHeight = 0.36f;
    private const float CanRadius = 0.048f, CanHeight = 0.18f;
    private static readonly Vector3 BoxSize = new(0.22f, 0.32f, 0.08f);

    static partial void ProductMeshes()
    {
        EnsureFolder(MeshFolder);
        ConfigureImporters("food_apple_01");
        ConfigureAppleImporter();
        foreach (string f in AssetDatabase.FindAssets("t:Texture2D", new[] { LabelFolder }))
            ConfigureLabelImporter(AssetDatabase.GUIDToAssetPath(f));

        BuildItem("Item_Apple", AppleVisual);
        BuildItem("Item_Bottle", root => MeshVisual(root, BottleMesh(), BottleMaterials("water_still")));
        BuildItem("Item_Box", root => MeshVisual(root, BoxMesh(), new[] { LabelMaterial("box_oats") }));
        BuildItem("Item_Can", root => MeshVisual(root, CanMesh(), CanMaterials("can_lemon")));
    }

    private static void BuildItem(string name, System.Action<Transform> visual)
    {
        GameObject item = FindInScene(name);
        if (item == null) { Debug.LogWarning("[VisualPass] Missing " + name); return; }
        Transform t = item.transform;
        t.localScale = Vector3.one;
        t.rotation = Quaternion.identity;
        // The primitive on the root is replaced by the child visual.
        if (item.TryGetComponent(out MeshRenderer mr)) Object.DestroyImmediate(mr);
        if (item.TryGetComponent(out MeshFilter mf)) Object.DestroyImmediate(mf);

        visual(t);
        FitCollider(item);
        EditorUtility.SetDirty(item);
    }

    /// <summary>Fits the root's existing collider (sphere, capsule or box) to the visual.</summary>
    private static void FitCollider(GameObject item)
    {
        Bounds b = RendererBounds(item);
        Vector3 c = Round4(item.transform.InverseTransformPoint(b.center));
        Vector3 s = Round4(b.size);
        switch (item.GetComponent<Collider>())
        {
            case SphereCollider sc: sc.center = c; sc.radius = Mathf.Max(s.x, s.y, s.z) * 0.55f; break;
            case CapsuleCollider cc: cc.center = c; cc.direction = 1; cc.height = s.y; cc.radius = Mathf.Max(s.x, s.z) * 0.55f; break;
            case BoxCollider bc: bc.center = c; bc.size = s * 1.02f; break;
        }
    }

    private static Transform MeshVisual(Transform root, Mesh mesh, Material[] mats)
    {
        Transform v = FindOrCreateChild(root, "Visual");
        v.localPosition = Vector3.zero;
        v.localRotation = Quaternion.identity;
        v.localScale = Vector3.one;
        if (!v.TryGetComponent(out MeshFilter mf)) mf = v.gameObject.AddComponent<MeshFilter>();
        if (!v.TryGetComponent(out MeshRenderer mr)) mr = v.gameObject.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;
        mr.sharedMaterials = mats;
        return v;
    }

    // Apple ------------------------------------------------------------------

    private static void AppleVisual(Transform root)
    {
        Transform old = root.Find("Visual");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(AppleModel);
        if (old != null && PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) != model)
        { Object.DestroyImmediate(old.gameObject); old = null; }
        Transform v = old;
        if (v == null)
        {
            v = ((GameObject)PrefabUtility.InstantiatePrefab(model, root)).transform;
            v.name = "Visual";
        }
        // Recoloured by Tools/products/make_red_apple.py: the original orange reads brown in the store light.
        Material mat = Pbr("Product_Apple", "food_apple_01", 1f, Color.white, "red_diff");
        mat.SetFloat("_Smoothness", 0.9f);
        foreach (Renderer r in v.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;

        // Normalise: largest horizontal extent = AppleSize, bottom on the pivot, centred.
        v.localRotation = Quaternion.identity;
        v.localScale = Vector3.one;
        v.localPosition = Vector3.zero;
        Bounds b = RendererBounds(v.gameObject);
        float scale = Mathf.Round(AppleSize / Mathf.Max(b.size.x, b.size.z) * 1e5f) / 1e5f;
        v.localScale = Vector3.one * scale;
        b = RendererBounds(v.gameObject);
        Vector3 offset = root.position - new Vector3(b.center.x, b.min.y, b.center.z);
        v.localPosition = Round4(root.InverseTransformVector(offset));
    }

    /// <summary>Rounds to 0.1 mm so values derived from world bounds are stable across reruns.</summary>
    private static Vector3 Round4(Vector3 v) =>
        new(Mathf.Round(v.x * 1e4f) / 1e4f, Mathf.Round(v.y * 1e4f) / 1e4f, Mathf.Round(v.z * 1e4f) / 1e4f);

    private static void ConfigureAppleImporter()
    {
        if (!(AssetImporter.GetAtPath(AppleModel) is ModelImporter mi)) { Debug.LogWarning("[VisualPass] Missing " + AppleModel); return; }
        if (mi.materialImportMode == ModelImporterMaterialImportMode.None && !mi.importAnimation &&
            !mi.importCameras && !mi.importLights) return;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.SaveAndReimport();
    }

    // Materials ----------------------------------------------------------------

    private static void ConfigureLabelImporter(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
        if (ti.textureType == TextureImporterType.Default && ti.sRGBTexture && ti.maxTextureSize == 1024 &&
            ti.wrapMode == TextureWrapMode.Clamp && ti.anisoLevel == 4 &&
            ti.textureShape == TextureImporterShape.Texture2D) return;
        ti.textureType = TextureImporterType.Default;
        ti.textureShape = TextureImporterShape.Texture2D;
        ti.sRGBTexture = true;
        ti.maxTextureSize = 1024;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.anisoLevel = 4;
        ti.SaveAndReimport();
    }

    private static Material LabelMaterial(string label)
    {
        Material m = LitMaterial("Label_" + label, Color.white, 0.35f);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{LabelFolder}/{label}.png"));
        m.SetTextureScale("_BaseMap", Vector2.one);
        return m;
    }

    private static Material[] BottleMaterials(string label) => new[]
    {
        LitMaterial("Bottle_Plastic", new Color(0.78f, 0.88f, 0.95f), 0.9f),
        LabelMaterial(label),
        LitMaterial("Bottle_Cap", new Color(0.10f, 0.28f, 0.62f), 0.5f),
    };

    private static Material[] CanMaterials(string label) => new[]
    {
        LitMaterial("Can_Aluminium", new Color(0.80f, 0.81f, 0.83f), 0.75f, 0.9f),
        LabelMaterial(label),
    };

    // Meshes --------------------------------------------------------------------

    /// <summary>Profile point: radius, height, submesh of the segment that starts here.</summary>
    private readonly struct P
    {
        public readonly float R, Y; public readonly int Sub;
        public P(float r, float y, int sub) { R = r; Y = y; Sub = sub; }
    }

    private static Mesh BottleMesh()
    {
        float r = BottleRadius, h = BottleHeight;
        var prof = new[]
        {
            new P(0, 0, 0), new P(r * 0.92f, 0, 0), new P(r, 0.03f, 0), new P(r, 0.30f * h, 1),
            new P(r, 0.66f * h, 0), new P(r * 0.97f, 0.72f * h, 0), new P(r * 0.36f, 0.86f * h, 0),
            new P(r * 0.33f, 0.9f * h, 2), new P(r * 0.40f, 0.9f * h, 2), new P(r * 0.40f, h, 2), new P(0, h, 2),
        };
        return Lathe("Product_Bottle", prof, 3, 32);
    }

    private static Mesh CanMesh()
    {
        float r = CanRadius, h = CanHeight;
        var prof = new[]
        {
            new P(0, 0.006f, 0), new P(r * 0.82f, 0.006f, 0), new P(r * 0.86f, 0, 0), new P(r, 0.012f, 1),
            new P(r, h - 0.016f, 0), new P(r * 0.86f, h - 0.004f, 0), new P(r * 0.88f, h, 0),
            new P(r * 0.82f, h, 0), new P(r * 0.80f, h - 0.004f, 0), new P(0, h - 0.004f, 0),
        };
        return Lathe("Product_Can", prof, 2, 32);
    }

    /// <summary>
    /// Revolves a profile around Y. Label submeshes (index 1) get u around the body with
    /// u = 0.5 facing -Z (the shopper), v from the bottom to the top of the label band.
    /// </summary>
    private static Mesh Lathe(string name, P[] prof, int subCount, int seg)
    {
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>();
        var tris = new List<int>[subCount];
        for (int s = 0; s < subCount; s++) tris[s] = new List<int>();

        float labelMin = float.MaxValue, labelMax = float.MinValue;
        for (int i = 0; i < prof.Length - 1; i++)
            if (prof[i].Sub == 1) { labelMin = Mathf.Min(labelMin, prof[i].Y, prof[i + 1].Y); labelMax = Mathf.Max(labelMax, prof[i].Y, prof[i + 1].Y); }

        for (int i = 0; i < prof.Length - 1; i++)
        {
            P a = prof[i], b = prof[i + 1];
            var n2 = new Vector2(b.Y - a.Y, -(b.R - a.R)).normalized; // outward normal in (r, y)
            int start = verts.Count;
            foreach (P p in new[] { a, b })
                for (int j = 0; j <= seg; j++)
                {
                    float u = (float)j / seg, th = 2 * Mathf.PI * u + Mathf.PI / 2;
                    float c = Mathf.Cos(th), s = Mathf.Sin(th);
                    verts.Add(new Vector3(p.R * c, p.Y, p.R * s));
                    norms.Add(new Vector3(n2.x * c, n2.y, n2.x * s));
                    float v = a.Sub == 1 ? (p.Y - labelMin) / (labelMax - labelMin) : p.Y;
                    uvs.Add(new Vector2(u, v));
                }
            for (int j = 0; j < seg; j++)
            {
                int i0 = start + j, i1 = start + seg + 1 + j;
                tris[a.Sub].AddRange(new[] { i0, i1, i1 + 1, i0, i1 + 1, i0 + 1 });
            }
        }

        Mesh m = MeshAsset(name);
        m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs);
        m.subMeshCount = subCount;
        for (int s = 0; s < subCount; s++) m.SetTriangles(tris[s], s);
        m.RecalculateTangents();
        m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Cereal box: front and back show the label, the other faces its solid border.</summary>
    private static Mesh BoxMesh()
    {
        float w = BoxSize.x / 2, h = BoxSize.y, d = BoxSize.z / 2;
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        Vector2[] full = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
        Vector2[] edge = { new(0.005f, 0.3f), new(0.025f, 0.3f), new(0.025f, 0.7f), new(0.005f, 0.7f) };

        // Corners as seen from outside: bottom-left, bottom-right, top-right, top-left.
        void Quad(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 n, Vector2[] uv)
        {
            int s = verts.Count;
            verts.AddRange(new[] { bl, br, tr, tl });
            norms.AddRange(new[] { n, n, n, n });
            uvs.AddRange(uv);
            tris.AddRange(new[] { s, s + 3, s + 2, s, s + 2, s + 1 });
        }
        Quad(new(-w, 0, -d), new(w, 0, -d), new(w, h, -d), new(-w, h, -d), Vector3.back, full);
        Quad(new(w, 0, d), new(-w, 0, d), new(-w, h, d), new(w, h, d), Vector3.forward, full);
        Quad(new(w, 0, -d), new(w, 0, d), new(w, h, d), new(w, h, -d), Vector3.right, edge);
        Quad(new(-w, 0, d), new(-w, 0, -d), new(-w, h, -d), new(-w, h, d), Vector3.left, edge);
        Quad(new(-w, h, -d), new(w, h, -d), new(w, h, d), new(-w, h, d), Vector3.up, edge);
        Quad(new(-w, 0, d), new(w, 0, d), new(w, 0, -d), new(-w, 0, -d), Vector3.down, edge);

        Mesh m = MeshAsset("Product_Box");
        m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs);
        m.subMeshCount = 1;
        m.SetTriangles(tris, 0);
        m.RecalculateTangents();
        m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Loads or creates a mesh asset and clears it, so regenerating keeps its GUID.</summary>
    private static Mesh MeshAsset(string name)
    {
        string path = $"{MeshFolder}/{name}.asset";
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null)
        {
            m = new Mesh { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        m.Clear();
        return m;
    }
}
