using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Step 4b: stock the non-clickable tiers. Each product keeps its own column (as in a real
/// supermarket facing) with a different variant per tier. Filler has no collider, ShelfItem or
/// HoverHighlight, so it never takes clicks or hover. Apples sit in plywood crates as one
/// merged low-poly mesh per crate. Small deterministic jitter keeps the rows from looking cloned.
/// </summary>
public static partial class VisualPass
{
    private static readonly int[] FillerTiers = { 0, 1, 3 };
    private const float PanelInset = 0.04f;

    static partial void ShelfFiller()
    {
        Transform gondola = FindOrCreateChild(Root(), "Gondola");
        Transform filler = FindOrCreateChild(gondola, "Filler");
        filler.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        filler.localScale = Vector3.one;
        var keep = new HashSet<string>();

        float left = GondolaLeft + PanelInset, right = GondolaRight - PanelInset;
        // Column borders halfway between the hero items (Camera step x positions).
        float apple = ItemX["Item_Apple"], bottle = ItemX["Item_Bottle"], box = ItemX["Item_Box"], can = ItemX["Item_Can"];
        var cols = new (float min, float max)[]
        {
            (left, (apple + bottle) / 2), ((apple + bottle) / 2, (bottle + box) / 2),
            ((bottle + box) / 2, (box + can) / 2), ((box + can) / 2, right),
        };

        string[] waters = { "water_still", "water_medium", "water_classic" };
        string[] boxes = { "box_oats", "box_muesli", "box_choco" };
        string[] cans = { "can_lemon", "can_orange", "can_grapefruit" };
        // Fresh reds with slight variation between crates (matching the clickable apple).
        Color[] apples = { new(0.66f, 0.05f, 0.04f), new(0.56f, 0.04f, 0.06f), new(0.74f, 0.10f, 0.05f) };

        Mesh bottleMesh = BottleMesh(), canMesh = CanMesh(), boxMesh = BoxMesh(), pile = ApplePileMesh();
        for (int v = 0; v < FillerTiers.Length; v++)
        {
            int tier = FillerTiers[v];
            float y = TierTops[tier];
            Crate(filler, keep, $"T{tier}_Apples", cols[0], y, pile,
                LitMaterial($"Filler_Apple_{v}", apples[v], 0.65f));
            Row(filler, keep, $"T{tier}_Bottle", cols[1], y, BottleRadius * 2, bottleMesh, BottleMaterials(waters[v]), 2);
            Row(filler, keep, $"T{tier}_Box", cols[2], y, BoxSize.x, boxMesh, new[] { LabelMaterial(boxes[v]) }, 2, BoxSize.z);
            Row(filler, keep, $"T{tier}_Can", cols[3], y, CanRadius * 2, canMesh, CanMaterials(cans[v]), 2);
        }

        // Remove filler left over from earlier layouts.
        for (int i = filler.childCount - 1; i >= 0; i--)
            if (!keep.Contains(filler.GetChild(i).name)) Object.DestroyImmediate(filler.GetChild(i).gameObject);
    }

    /// <summary>Rows of one product filling a column, front row at the shelf edge.</summary>
    private static void Row(Transform parent, HashSet<string> keep, string prefix, (float min, float max) col, float y,
        float width, Mesh mesh, Material[] mats, int rows, float depth = -1)
    {
        if (depth < 0) depth = width;
        const float gap = 0.012f;
        int n = Mathf.FloorToInt((col.max - col.min - gap) / (width + gap));
        float used = n * (width + gap) - gap, x0 = (col.min + col.max) / 2 - used / 2 + width / 2;
        for (int r = 0; r < rows; r++)
            for (int i = 0; i < n; i++)
            {
                string name = $"{prefix}_{r}_{i}";
                float jx = Jitter(name, 0) * 0.004f, jz = Jitter(name, 1) * 0.006f, yaw = Jitter(name, 2) * 7f;
                Vector3 pos = new(x0 + i * (width + gap) + jx, y, GondolaFront + 0.05f + depth / 2 + r * (depth + 0.02f) + jz);
                Placed(parent, keep, name, pos, yaw, mesh, mats);
            }
    }

    private static void Crate(Transform parent, HashSet<string> keep, string name, (float min, float max) col, float y,
        Mesh pile, Material appleMat)
    {
        Transform c = FindOrCreateChild(parent, name);
        keep.Add(name);
        float w = col.max - col.min - 0.04f, d = 0.42f, h = 0.13f, t = 0.012f;
        c.SetPositionAndRotation(new Vector3((col.min + col.max) / 2, y, GondolaFront + 0.04f + d / 2), Quaternion.identity);
        c.localScale = Vector3.one;
        MetricBox(c, "Bottom", c.position + new Vector3(0, t / 2, 0), new Vector3(w, t, d), WoodMat);
        MetricBox(c, "Front", c.position + new Vector3(0, h * 0.35f, -d / 2 + t / 2), new Vector3(w, h * 0.7f, t), WoodMat);
        MetricBox(c, "Back", c.position + new Vector3(0, h / 2, d / 2 - t / 2), new Vector3(w, h, t), WoodMat);
        MetricBox(c, "Left", c.position + new Vector3(-w / 2 + t / 2, h / 2, 0), new Vector3(t, h, d - 2 * t), WoodMat);
        MetricBox(c, "Right", c.position + new Vector3(w / 2 - t / 2, h / 2, 0), new Vector3(t, h, d - 2 * t), WoodMat);
        Transform apples = Placed(c, null, "Apples", c.position + new Vector3(0, t, 0), 0, pile, new[] { appleMat });
        apples.localScale = new Vector3((w - 2 * t) / 0.70f, 1f, (d - 2 * t) / 0.40f); // pile is built for 0.70 x 0.40
    }

    private static Transform Placed(Transform parent, HashSet<string> keep, string name, Vector3 pos, float yaw, Mesh mesh, Material[] mats)
    {
        Transform t = FindOrCreateChild(parent, name);
        keep?.Add(name);
        t.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        t.localScale = Vector3.one;
        if (!t.TryGetComponent(out MeshFilter mf)) mf = t.gameObject.AddComponent<MeshFilter>();
        if (!t.TryGetComponent(out MeshRenderer mr)) mr = t.gameObject.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;
        mr.sharedMaterials = mats;
        return t;
    }

    /// <summary>Deterministic value in [-1, 1] from a name, so reruns place filler identically.</summary>
    private static float Jitter(string name, int salt)
    {
        unchecked
        {
            uint h = 2166136261u ^ (uint)salt * 16777619u;
            foreach (char ch in name) h = (h ^ ch) * 16777619u;
            return (h % 20001u) / 10000f - 1f;
        }
    }

    /// <summary>Two layers of slightly irregular low-poly apples merged into one mesh (0.70 x 0.40 m).</summary>
    private static Mesh ApplePileMesh()
    {
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        const int lon = 12, lat = 8;
        const float r = 0.04f;
        int k = 0;
        for (int layer = 0; layer < 2; layer++)
            for (int ix = 0; ix < 8; ix++)
                for (int iz = 0; iz < 4; iz++)
                {
                    if (layer == 1 && (ix == 7 || iz == 3)) continue;
                    string key = $"apple{k++}";
                    float off = layer * 0.043f;
                    Vector3 c = new(-0.30f + ix * 0.086f + off + Jitter(key, 0) * 0.008f,
                                    r * 0.95f + layer * 0.055f,
                                    -0.15f + iz * 0.1f + off + Jitter(key, 1) * 0.008f);
                    float squash = 0.9f + Jitter(key, 2) * 0.05f;
                    int start = verts.Count;
                    for (int a = 0; a <= lat; a++)
                    {
                        float th = Mathf.PI * a / lat;
                        for (int b = 0; b <= lon; b++)
                        {
                            float ph = 2 * Mathf.PI * b / lon;
                            Vector3 n = new(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                            // Dimple at top and bottom like a real apple.
                            float rr = r * (1f - 0.18f * Mathf.Pow(Mathf.Abs(Mathf.Cos(th)), 6));
                            verts.Add(c + new Vector3(n.x * rr, n.y * rr * squash, n.z * rr));
                            norms.Add(n);
                            uvs.Add(new Vector2((float)b / lon, (float)a / lat)); // the baker needs UVs
                        }
                    }
                    for (int a = 0; a < lat; a++)
                        for (int b = 0; b < lon; b++)
                        {
                            int i0 = start + a * (lon + 1) + b, i1 = i0 + lon + 1;
                            tris.AddRange(new[] { i0, i0 + 1, i1 + 1, i0, i1 + 1, i1 });
                        }
                }
        Mesh m = MeshAsset("Filler_ApplePile");
        m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        UnityEditor.EditorUtility.SetDirty(m);
        return m;
    }
}
