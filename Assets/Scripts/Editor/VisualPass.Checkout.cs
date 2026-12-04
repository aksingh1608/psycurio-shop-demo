using UnityEditor;
using UnityEngine;

/// <summary>
/// Step 3b: checkout. A dark rubber belt with steel side rails and a divider bar on the
/// counter, and a register built from body, keypad and customer display. The register keeps
/// its root collider and CashRegister/HoverHighlight components; its parts are children, so
/// the hover scale still applies to the whole register.
/// </summary>
public static partial class VisualPass
{
    private const float CounterTop = 1.0f;
    private const float BeltStartX = 1.05f, BeltEndX = 3.05f;
    private const float BeltNearZ = 1.2f, BeltFarZ = 1.8f;
    private const float BeltThickness = 0.03f;

    private static Material BeltMat => LitMaterial("Checkout_Belt", new Color(0.09f, 0.09f, 0.10f), 0.25f);
    private static Material SteelMat => LitMaterial("Checkout_Steel", new Color(0.72f, 0.73f, 0.75f), 0.7f, 0.9f);
    private static Material DividerMat => LitMaterial("Checkout_Divider", new Color(0.78f, 0.12f, 0.12f), 0.4f);
    private static Material RegisterBodyMat => LitMaterial("Register_Body", new Color(0.20f, 0.21f, 0.23f), 0.45f);
    private static Material RegisterKeyMat => LitMaterial("Register_Key", new Color(0.85f, 0.85f, 0.83f), 0.35f);
    private static Material RegisterScreenMat
    {
        get
        {
            Material m = LitMaterial("Register_Screen", new Color(0.02f, 0.08f, 0.07f), 0.85f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.02f, 0.12f, 0.10f));
            // A nonzero GI flag keeps URP from stripping _EMISSION on reimport (realtime GI is off).
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }
    }

    static partial void CheckoutCounter()
    {
        Transform c = FindOrCreateChild(Root(), "Checkout");
        c.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        float len = BeltEndX - BeltStartX, midX = (BeltStartX + BeltEndX) / 2, midZ = (BeltNearZ + BeltFarZ) / 2;
        float beltTop = CounterTop + BeltThickness;
        MetricBox(c, "Belt", new Vector3(midX, CounterTop + BeltThickness / 2, midZ), new Vector3(len, BeltThickness, BeltFarZ - BeltNearZ), BeltMat);
        MetricBox(c, "Belt_Rail_Near", new Vector3(midX, beltTop + 0.005f, BeltNearZ - 0.01f), new Vector3(len, 0.04f, 0.02f), SteelMat);
        MetricBox(c, "Belt_Rail_Far", new Vector3(midX, beltTop + 0.005f, BeltFarZ + 0.01f), new Vector3(len, 0.04f, 0.02f), SteelMat);
        // Divider bar (Warentrenner) lying across the belt at its start.
        MetricBox(c, "Divider", new Vector3(BeltStartX + 0.09f, beltTop + 0.022f, midZ), new Vector3(0.045f, 0.045f, BeltFarZ - BeltNearZ - 0.06f), DividerMat);

        // Items (pivot at their base) placed on the counter stand on the belt surface.
        GameObject slots = FindInScene("CounterSlots");
        if (slots != null)
            foreach (Transform s in slots.transform)
                s.SetPositionAndRotation(new Vector3(s.position.x, beltTop + 0.002f, s.position.z), Quaternion.identity);

        Register();
    }

    private static void Register()
    {
        GameObject reg = FindInScene("CashRegister");
        if (reg == null) { Debug.LogWarning("[VisualPass] CashRegister missing"); return; }

        // Real-metre children instead of one scaled cube; the collider keeps the old footprint.
        Transform r = reg.transform;
        r.localScale = Vector3.one;
        // Left of the line of sight to the shopkeeper's face and chest, right after the belt.
        r.position = new Vector3(3.3f, CounterTop + 0.15f, 1.5f);
        if (reg.TryGetComponent(out BoxCollider col)) { col.size = new Vector3(0.5f, 0.3f, 0.4f); col.center = Vector3.zero; }
        if (reg.TryGetComponent(out MeshRenderer own)) own.enabled = false;

        // Body with drawer
        Box(r, "Body", new Vector3(0, -0.09f, 0), new Vector3(0.44f, 0.12f, 0.38f), RegisterBodyMat);
        Box(r, "Drawer", new Vector3(0, -0.12f, 0.192f), new Vector3(0.40f, 0.045f, 0.01f), RegisterKeyMat);

        // Keypad tilted toward the cashier (+z)
        Transform pad = Box(r, "Keypad", new Vector3(0.04f, -0.02f, 0.07f), new Vector3(0.30f, 0.02f, 0.18f), RegisterBodyMat);
        pad.localRotation = Quaternion.Euler(-14f, 0, 0);
        Transform keys = FindOrCreateChild(r, "Keys");
        keys.localPosition = new Vector3(0.04f, -0.008f, 0.07f);
        keys.localRotation = Quaternion.Euler(-14f, 0, 0);
        keys.localScale = Vector3.one;
        for (int row = 0; row < 4; row++)
            for (int col2 = 0; col2 < 4; col2++)
                Box(keys, $"Key_{row}{col2}", new Vector3(-0.105f + col2 * 0.07f, 0, -0.06f + row * 0.04f),
                    new Vector3(0.05f, 0.012f, 0.028f), col2 == 3 ? DividerMat : RegisterKeyMat);

        // Customer display on a post, facing the customer (-z)
        Box(r, "Display_Post", new Vector3(-0.14f, 0.06f, -0.12f), new Vector3(0.03f, 0.18f, 0.03f), RegisterBodyMat);
        Transform disp = Box(r, "Display", new Vector3(-0.14f, 0.17f, -0.13f), new Vector3(0.24f, 0.13f, 0.03f), RegisterBodyMat);
        disp.localRotation = Quaternion.Euler(-10f, 0, 0);
        Transform screen = Box(disp, "Screen", new Vector3(0, 0, -0.55f), new Vector3(0.88f, 0.78f, 0.1f), RegisterScreenMat);
        screen.localRotation = Quaternion.identity;

        // Display text (unscaled child of the register; TMP size 0.4 is about 4 cm)
        Transform textRoot = FindOrCreateChild(r, "Display_Text");
        textRoot.localPosition = new Vector3(-0.14f, 0.17f, -0.156f);
        textRoot.localRotation = Quaternion.Euler(-10f, 0, 0);
        textRoot.localScale = Vector3.one;
        var tmp = Text3D(textRoot, "Label", "Kasse 1", Vector3.zero, 0.4f, TMPro.FontStyles.Bold, new Vector2(0.2f, 0.08f));
        tmp.color = new Color(0.45f, 1f, 0.75f);

        EditorUtility.SetDirty(reg);
    }
}
