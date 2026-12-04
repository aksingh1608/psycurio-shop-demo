using UnityEngine;

/// <summary>
/// Step 3a: supermarket gondola. Plinth, side and back panels in light painted metal,
/// four plywood tiers. The clickable products stand on the eye-level tier
/// (<see cref="ClickableBoardName"/>); the June shelf is switched off, not deleted.
/// </summary>
public static partial class VisualPass
{
    // Gondola footprint (world, metres)
    private const float GondolaLeft = -3.8f, GondolaRight = -0.8f;
    private const float GondolaFront = 2.6f, GondolaBack = 3.15f;
    private const float GondolaHeight = 2.0f;
    private const float TierThickness = 0.035f;
    /// <summary>Top surfaces of the tiers; index 2 is the eye-level (clickable) tier.</summary>
    private static readonly float[] TierTops = { 0.14f, 0.53f, 0.95f, 1.55f };
    private const int EyeTier = 2;

    private static Material GondolaMetal => LitMaterial("Gondola_PaintedMetal", new Color(0.88f, 0.87f, 0.84f), 0.3f, 0.1f);
    private static Material GondolaDark => LitMaterial("Gondola_DarkTrim", new Color(0.16f, 0.17f, 0.19f), 0.35f, 0.1f);

    static partial void SupermarketShelf()
    {
        GameObject june = FindInScene("Shelf");
        if (june != null) june.SetActive(false);

        Transform g = FindOrCreateChild(Root(), "Gondola");
        g.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        float width = GondolaRight - GondolaLeft, depth = GondolaBack - GondolaFront;
        float cx = (GondolaLeft + GondolaRight) * 0.5f, cz = (GondolaFront + GondolaBack) * 0.5f;
        const float panel = 0.04f;

        // Plinth (kick plate) and base deck
        MetricBox(g, "Gondola_Plinth", new Vector3(cx, 0.06f, cz - 0.01f), new Vector3(width - 2 * panel, 0.12f, depth - 0.04f), GondolaDark);
        // Side panels and back panel
        MetricBox(g, "Gondola_Side_L", new Vector3(GondolaLeft + panel / 2, GondolaHeight / 2, cz), new Vector3(panel, GondolaHeight, depth), GondolaMetal);
        MetricBox(g, "Gondola_Side_R", new Vector3(GondolaRight - panel / 2, GondolaHeight / 2, cz), new Vector3(panel, GondolaHeight, depth), GondolaMetal);
        MetricBox(g, "Gondola_Back", new Vector3(cx, GondolaHeight / 2, GondolaBack - 0.02f), new Vector3(width - 2 * panel, GondolaHeight, 0.04f), GondolaMetal);
        // Top header
        MetricBox(g, "Gondola_Top", new Vector3(cx, GondolaHeight - 0.02f, cz), new Vector3(width, 0.04f, depth), GondolaMetal);

        // Tiers: plywood boards with a dark shelf-edge rail
        for (int i = 0; i < TierTops.Length; i++)
        {
            string name = i == EyeTier ? ClickableBoardName : $"Gondola_Tier_{i}";
            float y = TierTops[i] - TierThickness / 2;
            MetricBox(g, name, new Vector3(cx, y, cz - 0.02f), new Vector3(width - 2 * panel, TierThickness, depth - 0.04f), WoodMat);
            if (i != EyeTier)
                MetricBox(g, $"Gondola_Rail_{i}", new Vector3(cx, TierTops[i] - 0.03f, GondolaFront - 0.005f),
                    new Vector3(width - 2 * panel, 0.06f, 0.012f), GondolaDark);
        }

        // Clickable products stand on the eye-level tier (bottom of their bounds on the board).
        foreach (ShelfItem item in Object.FindObjectsByType<ShelfItem>(FindObjectsSortMode.None))
        {
            Bounds b = RendererBounds(item.gameObject);
            float lift = TierTops[EyeTier] - b.min.y;
            Vector3 p = item.transform.position;
            item.transform.position = new Vector3(p.x, p.y + lift, GondolaFront + 0.22f);
        }
    }

    /// <summary>Decoration box with metric UVs (no collider).</summary>
    private static Transform MetricBox(Transform parent, string name, Vector3 worldPos, Vector3 size, Material mat)
    {
        Transform t = Box(parent, name, Vector3.zero, size, mat);
        t.position = worldPos;
        if (t.TryGetComponent(out MeshFilter mf)) MetricMesh(mf);
        return t;
    }
}
