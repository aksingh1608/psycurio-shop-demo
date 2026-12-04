using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Speech bubble and hint bar, laid out for the fixed camera at 1920x1080.
/// The bubble is a world-space canvas sized in screen pixels: its bottom-right corner sits just
/// left of the shopkeeper's head and a small tail points at her face; it grows upward with the
/// text and turns with the camera (see SpeechBubble.LateUpdate), so it always reads square.
/// The hint bar gets a dark backing strip that stops short of the Checkout/Reset column, and
/// the shop buttons get primary and secondary styles.
/// </summary>
public static partial class VisualPass
{
    private const float FrameWidth = 1920f, FrameHeight = 1080f;
    private const float BubbleWidth = 540f;
    private const float BubbleDepth = 4.3f;        // metres in front of the camera: in front of the counter
    private const float TailHeight = 40f;          // tail centre above the bubble's bottom edge (px)
    private const float TailSize = 36f;
    private static readonly Color BubbleFill = new(1f, 1f, 1f, 1f);
    private static readonly Color BubbleBorder = new(0.16f, 0.18f, 0.20f, 1f);
    private static readonly Color BubbleText = new(0.05f, 0.05f, 0.06f, 1f);

    private const float ButtonColumn = 270f;       // right edge reserved for Checkout/Reset (px)
    private const float HintHeight = 72f;

    static partial void SpeechBubbleFix()
    {
        var bubble = Object.FindAnyObjectByType<SpeechBubble>(FindObjectsInactive.Include);
        var keeper = Object.FindAnyObjectByType<Shopkeeper>(FindObjectsInactive.Include);
        Camera cam = Camera.main;
        if (bubble == null || keeper == null || cam == null) { Debug.LogWarning("[VisualPass] Speech bubble, shopkeeper or camera missing"); return; }

        UnpackMissingPrefab(bubble.gameObject);

        // Where the head is in the 1920x1080 frame.
        Vector3 head = HeadPosition(keeper);
        Vector2 headPx = ToScreen(cam, head);
        // Tail tip just left of the face, slightly below eye level; corner derived from it.
        Vector2 tip = headPx + new Vector2(-70f, -4f);
        Vector2 corner = tip - new Vector2(TailSize * 0.7f, TailHeight);

        var rt = (RectTransform)bubble.transform;
        float worldPerPx = 2f * BubbleDepth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / FrameHeight;
        float parentScale = rt.parent != null ? rt.parent.lossyScale.x : 1f;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.sizeDelta = new Vector2(BubbleWidth + TailSize, 520f);
        rt.localScale = Vector3.one * (worldPerPx / parentScale);
        rt.position = FromScreen(cam, corner + new Vector2(TailSize * 0.5f, 0f), BubbleDepth);
        rt.rotation = cam.transform.rotation;

        // Old single plate from the first pass is replaced by Body.
        Transform oldPlate = rt.Find("Plate");
        if (oldPlate != null) Object.DestroyImmediate(oldPlate.gameObject);

        // Tail: a diamond behind the body, half of it sticking out on the right.
        Transform tailT = FindOrCreateChild(rt, "Tail");
        tailT.SetSiblingIndex(0);
        if (!tailT.TryGetComponent(out Image tail)) tail = tailT.gameObject.AddComponent<Image>();
        tail.sprite = null;
        tail.color = BubbleFill;
        tail.raycastTarget = false;
        var trt = (RectTransform)tailT;
        trt.anchorMin = trt.anchorMax = new Vector2(1f, 0f);
        trt.pivot = new Vector2(0.5f, 0.5f);
        trt.sizeDelta = Vector2.one * TailSize;
        trt.anchoredPosition = new Vector2(-TailSize * 0.5f, TailHeight);
        trt.localRotation = Quaternion.Euler(0, 0, 45f);
        trt.localScale = Vector3.one;
        Border(tail.gameObject);

        // Body: plate that fits the text height and grows upward from the bottom-right corner.
        Transform bodyT = FindOrCreateChild(rt, "Body");
        bodyT.SetSiblingIndex(1);
        var brt = (RectTransform)bodyT;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 0f);
        brt.anchoredPosition = new Vector2(-TailSize * 0.5f, 0f);
        brt.localRotation = Quaternion.identity;
        brt.localScale = Vector3.one;
        brt.sizeDelta = new Vector2(BubbleWidth, brt.sizeDelta.y);
        if (!bodyT.TryGetComponent(out Image plate)) plate = bodyT.gameObject.AddComponent<Image>();
        plate.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        plate.type = Image.Type.Sliced;
        plate.pixelsPerUnitMultiplier = 0.35f;
        plate.color = BubbleFill;
        plate.raycastTarget = false;
        Border(plate.gameObject);
        if (!bodyT.TryGetComponent(out VerticalLayoutGroup layout)) layout = bodyT.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(30, 30, 22, 24);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        if (!bodyT.TryGetComponent(out ContentSizeFitter fit)) fit = bodyT.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TextMeshProUGUI label = bubble.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.transform.SetParent(bodyT, false);
            label.margin = Vector4.zero;
            label.color = BubbleText;
            label.fontStyle = FontStyles.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = false;
            label.fontSize = 30f;
            label.lineSpacing = 12f;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.fontSharedMaterial = SolidTextMaterial(label.font);
            label.raycastTarget = false;
        }
        EditorUtility.SetDirty(bubble);
    }

    static partial void HintBar()
    {
        GameObject hintGo = FindInScene("HintText");
        if (hintGo == null || !hintGo.TryGetComponent(out TextMeshProUGUI hint)) { Debug.LogWarning("[VisualPass] HintText missing"); return; }
        Transform canvas = hintGo.transform.parent;

        // Backing strip: full width minus the button column, so it can never cover the buttons.
        Transform backT = FindOrCreateChild(canvas, "HintBacking");
        if (!backT.TryGetComponent(out Image back)) back = backT.gameObject.AddComponent<Image>();
        back.sprite = null;
        back.color = new Color(0.05f, 0.06f, 0.08f, 0.72f);
        back.raycastTarget = false; // clicks pass through to the scene
        var brt = (RectTransform)backT;
        brt.anchorMin = new Vector2(0f, 0f);
        brt.anchorMax = new Vector2(1f, 0f);
        brt.pivot = new Vector2(0.5f, 0f);
        brt.offsetMin = new Vector2(0f, 0f);
        brt.offsetMax = new Vector2(-ButtonColumn, HintHeight);
        brt.localScale = Vector3.one;
        // Backing directly before the text (drawn under it); stable on reruns.
        if (backT.GetSiblingIndex() > hintGo.transform.GetSiblingIndex()) backT.SetSiblingIndex(hintGo.transform.GetSiblingIndex());

        var hrt = hint.rectTransform;
        hrt.anchorMin = new Vector2(0f, 0f);
        hrt.anchorMax = new Vector2(1f, 0f);
        hrt.pivot = new Vector2(0.5f, 0f);
        hrt.offsetMin = new Vector2(18f, 4f);
        hrt.offsetMax = new Vector2(-ButtonColumn - 18f, HintHeight - 4f);
        hint.color = Color.white;
        hint.fontSharedMaterial = SolidTextMaterial(hint.font);
        hint.fontStyle = FontStyles.Normal;
        hint.alignment = TextAlignmentOptions.Center;
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 14f;
        hint.fontSizeMax = 22f;
        hint.textWrappingMode = TextWrappingModes.Normal;
        hint.raycastTarget = false;
        EditorUtility.SetDirty(hint);
    }

    /// <summary>
    /// The bubble was saved as an instance of a prefab that is not in the repository; Unity keeps
    /// it only through the scene backup, which any change to its hierarchy invalidates (the bubble
    /// then vanishes on load). Unpacking makes it plain scene objects.
    /// </summary>
    private static void UnpackMissingPrefab(GameObject go)
    {
        if (!PrefabUtility.IsPartOfPrefabInstance(go)) return;
        GameObject root = PrefabUtility.GetNearestPrefabInstanceRoot(go);
        if (root == null || !PrefabUtility.IsPrefabAssetMissing(root)) return;
        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Debug.Log($"[VisualPass] Unpacked missing prefab instance {root.name}");
    }

    // Shop buttons: Checkout (also "Yes, pack it up!") is primary, Reset Counter secondary.
    private static readonly Color PrimaryFill = new(0.04f, 0.45f, 0.24f, 1f);   // store green, as the aisle signs
    private static readonly Color SecondaryFill = new(0.97f, 0.97f, 0.96f, 1f);
    private static readonly Color ButtonInk = new(0.10f, 0.12f, 0.14f, 1f);

    static partial void ShopButtons()
    {
        StyleButton(FindInScene("CheckoutButton"), PrimaryFill, Color.white, FontStyles.Bold, null);
        StyleButton(FindInScene("Reset Counter"), SecondaryFill, ButtonInk, FontStyles.Normal, ButtonInk);
        WireResetButton();
    }

    /// <summary>
    /// ShopManager hides Checkout and Reset while the cart is empty, but the scene had lost its
    /// reference to the Reset button, so Reset stayed visible with nothing on the counter.
    /// </summary>
    private static void WireResetButton()
    {
        var shop = Object.FindAnyObjectByType<ShopManager>(FindObjectsInactive.Include);
        GameObject reset = FindInScene("Reset Counter");
        if (shop == null || reset == null) { Debug.LogWarning("[VisualPass] ShopManager or Reset button missing"); return; }
        var so = new SerializedObject(shop);
        so.FindProperty("resetButton").objectReferenceValue = reset;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Colours and text only; size and position stay as they are.</summary>
    private static void StyleButton(GameObject go, Color fill, Color ink, FontStyles style, Color? outline)
    {
        if (go == null || !go.TryGetComponent(out Button button) || !go.TryGetComponent(out Image img))
        { Debug.LogWarning("[VisualPass] Shop button missing: " + (go != null ? go.name : "null")); return; }
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.5f;
        img.color = fill;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock c = button.colors;
        c.normalColor = Color.white;
        c.highlightedColor = new Color(0.90f, 0.90f, 0.90f, 1f);
        c.selectedColor = Color.white;
        c.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        c.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
        c.colorMultiplier = 1f;
        button.colors = c;

        bool hasOutline = go.TryGetComponent(out Outline o);
        if (outline.HasValue)
        {
            if (!hasOutline) o = go.AddComponent<Outline>();
            o.effectColor = outline.Value;
            o.effectDistance = new Vector2(2f, -2f);
        }
        else if (hasOutline) Object.DestroyImmediate(o);

        TextMeshProUGUI label = go.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.color = ink;
            label.fontStyle = style;
            label.enableAutoSizing = true; // "Yes, pack it up!" is longer than "Checkout"
            label.fontSizeMin = 16f;
            label.fontSizeMax = 24f;
            label.alignment = TextAlignmentOptions.Center;
            label.margin = new Vector4(10f, 0f, 10f, 0f);
            label.raycastTarget = false;
            label.fontSharedMaterial = SolidTextMaterial(label.font);
            EditorUtility.SetDirty(label);
        }
        EditorUtility.SetDirty(go);
    }

    private static void Border(GameObject go)
    {
        if (!go.TryGetComponent(out Outline o)) o = go.AddComponent<Outline>();
        o.effectColor = BubbleBorder;
        o.effectDistance = new Vector2(3f, -3f);
    }

    /// <summary>Slightly heavier SDF face so the bubble text is not thin (a copy; other text keeps the default).</summary>
    private static Material SolidTextMaterial(TMP_FontAsset font)
    {
        const string path = MaterialFolder + "/Bubble_Text_SDF.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(font.material);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = font.material.shader;
        mat.SetTexture("_MainTex", font.material.GetTexture("_MainTex"));
        mat.SetFloat("_FaceDilate", 0.18f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Vector3 HeadPosition(Shopkeeper keeper)
    {
        if (keeper.TryGetComponent(out Animator a) || (a = keeper.GetComponentInChildren<Animator>()) != null)
            if (a.isHuman && a.GetBoneTransform(HumanBodyBones.Head) is Transform h) return h.position + Vector3.up * 0.06f;
        Bounds b = RendererBounds(keeper.gameObject);
        return new Vector3(b.center.x, b.max.y - 0.12f, b.center.z);
    }

    /// <summary>World point to pixels in the 1920x1080 frame of the fixed camera.</summary>
    private static Vector2 ToScreen(Camera cam, Vector3 world)
    {
        Vector3 l = Quaternion.Inverse(cam.transform.rotation) * (world - cam.transform.position);
        float t = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), aspect = FrameWidth / FrameHeight;
        return new Vector2((l.x / (l.z * t * aspect) + 1f) * 0.5f * FrameWidth, (l.y / (l.z * t) + 1f) * 0.5f * FrameHeight);
    }

    /// <summary>Pixel in the 1920x1080 frame to a world point at a given depth along the view axis.</summary>
    private static Vector3 FromScreen(Camera cam, Vector2 px, float depth)
    {
        float t = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), aspect = FrameWidth / FrameHeight;
        float nx = px.x / FrameWidth * 2f - 1f, ny = px.y / FrameHeight * 2f - 1f;
        Vector3 local = new(nx * t * aspect * depth, ny * t * depth, depth);
        return cam.transform.position + cam.transform.rotation * local;
    }
}
