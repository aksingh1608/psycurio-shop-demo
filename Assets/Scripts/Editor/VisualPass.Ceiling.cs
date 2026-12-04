using UnityEngine;

/// <summary>
/// Step 3c: ceiling with LED panels, hanging German aisle signs, a staff door frame on the
/// back wall and a floor mat in front of the checkout. All decoration, no colliders.
/// </summary>
public static partial class VisualPass
{
    private const float CeilingY = 3.4f;

    /// <summary>LED panel centres (x, z); Step 6 puts the baked area lights here.</summary>
    private static readonly Vector2[] LedPanels =
    {
        new(-2.3f, 1.6f), new(2.4f, 1.6f), new(-2.3f, -1.6f), new(2.4f, -1.6f),
        new(-2.3f, 3.2f), new(3.2f, 3.2f), // over the shelf front and the cashier
    };
    private static readonly Vector2 LedPanelSize = new(1.2f, 0.6f);

    private static Material CeilingMat => LitMaterial("Ceiling_Tile", new Color(0.93f, 0.93f, 0.91f), 0.1f);
    private static Material SignMat => LitMaterial("Sign_Green", new Color(0.05f, 0.36f, 0.22f), 0.35f);
    private static Material WireMat => LitMaterial("Sign_Wire", new Color(0.3f, 0.3f, 0.32f), 0.6f, 0.8f);
    private static Material DoorFrameMat => LitMaterial("Door_Frame", new Color(0.32f, 0.33f, 0.35f), 0.4f, 0.3f);
    private static Material DoorLeafMat => LitMaterial("Door_Leaf", new Color(0.78f, 0.78f, 0.76f), 0.3f);
    private static Material MatRubber => LitMaterial("Floor_Mat", new Color(0.13f, 0.14f, 0.15f), 0.15f);
    private static Material MatBorder => LitMaterial("Floor_MatBorder", new Color(0.30f, 0.31f, 0.33f), 0.15f);
    private static Material LedMat
    {
        get
        {
            Material m = LitMaterial("Ceiling_LED", Color.white, 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Mathf.CorrelatedColorTemperatureToRGB(LightKelvin) * 3.2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            return m;
        }
    }

    static partial void CeilingAndSignage()
    {
        Transform root = FindOrCreateChild(Root(), "Room");
        root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        // Ceiling slab inside the walls (x -8..8, z -8..4)
        Transform ceiling = MetricBox(root, "Ceiling", new Vector3(0, CeilingY + 0.025f, -2f), new Vector3(16f, 0.05f, 12f), CeilingMat);
        // The interior is lit from below (Step 6); the slab must not shadow the room.
        ceiling.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < LedPanels.Length; i++)
        {
            Vector2 p = LedPanels[i];
            MetricBox(root, $"LED_Frame_{i}", new Vector3(p.x, CeilingY - 0.01f, p.y), new Vector3(LedPanelSize.x + 0.06f, 0.02f, LedPanelSize.y + 0.06f), DoorFrameMat);
            MetricBox(root, $"LED_Panel_{i}", new Vector3(p.x, CeilingY - 0.022f, p.y), new Vector3(LedPanelSize.x, 0.01f, LedPanelSize.y), LedMat);
        }

        HangingSign(root, "Sign_ObstGemuese", "Obst & Gemüse", new Vector3(-3.0f, 2.45f, 2.85f));
        HangingSign(root, "Sign_Getraenke", "Getränke", new Vector3(-1.55f, 2.45f, 2.85f));
        StaffDoor(root, new Vector3(6.2f, 0f, 4f - 0.1f));
        CheckoutFloorMat(root, new Vector3(0.35f, 0f, 1.0f), new Vector2(1.6f, 0.9f));
    }

    private static void HangingSign(Transform parent, string name, string text, Vector3 center)
    {
        Transform s = FindOrCreateChild(parent, name);
        s.SetPositionAndRotation(center, Quaternion.identity);
        s.localScale = Vector3.one;
        const float w = 1.25f, h = 0.32f;
        Box(s, "Board", Vector3.zero, new Vector3(w, h, 0.025f), SignMat);
        float wireLen = CeilingY - (center.y + h / 2);
        Box(s, "Wire_L", new Vector3(-w * 0.4f, h / 2 + wireLen / 2, 0), new Vector3(0.006f, wireLen, 0.006f), WireMat);
        Box(s, "Wire_R", new Vector3(w * 0.4f, h / 2 + wireLen / 2, 0), new Vector3(0.006f, wireLen, 0.006f), WireMat);
        var label = Text3D(s, "Label", text, new Vector3(0, 0, -0.015f), 1.15f, TMPro.FontStyles.Bold, new Vector2(w - 0.08f, h - 0.04f));
        label.color = Color.white;
    }

    private static void StaffDoor(Transform parent, Vector3 bottomCenter)
    {
        Transform d = FindOrCreateChild(parent, "StaffDoor");
        d.SetPositionAndRotation(bottomCenter, Quaternion.identity);
        d.localScale = Vector3.one;
        const float w = 1.0f, h = 2.1f, f = 0.07f;
        Box(d, "Leaf", new Vector3(0, h / 2, -0.01f), new Vector3(w, h, 0.03f), DoorLeafMat);
        Box(d, "Frame_L", new Vector3(-(w + f) / 2, h / 2, -0.02f), new Vector3(f, h + f, 0.06f), DoorFrameMat);
        Box(d, "Frame_R", new Vector3((w + f) / 2, h / 2, -0.02f), new Vector3(f, h + f, 0.06f), DoorFrameMat);
        Box(d, "Frame_Top", new Vector3(0, h + f / 2, -0.02f), new Vector3(w + 2 * f, f, 0.06f), DoorFrameMat);
        Box(d, "Handle", new Vector3(w / 2 - 0.1f, 1.05f, -0.04f), new Vector3(0.12f, 0.02f, 0.03f), WireMat);
        Box(d, "Plate", new Vector3(0, 1.55f, -0.027f), new Vector3(0.42f, 0.12f, 0.004f), LitMaterial("PriceStrip_White", new Color(0.97f, 0.97f, 0.95f), 0.2f));
        var t = Text3D(d, "Plate_Label", "Nur Personal", new Vector3(0, 1.55f, -0.031f), 0.45f, TMPro.FontStyles.Bold, new Vector2(0.4f, 0.1f));
        t.color = new Color(0.1f, 0.1f, 0.12f);
    }

    private static void CheckoutFloorMat(Transform parent, Vector3 center, Vector2 size)
    {
        Transform m = FindOrCreateChild(parent, "FloorMat");
        m.SetPositionAndRotation(center, Quaternion.identity);
        m.localScale = Vector3.one;
        Box(m, "Border", new Vector3(0, 0.004f, 0), new Vector3(size.x, 0.008f, size.y), MatBorder);
        Box(m, "Inner", new Vector3(0, 0.0055f, 0), new Vector3(size.x - 0.08f, 0.008f, size.y - 0.08f), MatRubber);
    }
}
