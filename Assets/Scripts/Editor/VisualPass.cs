using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Visual pass for ShopScene, kept as code so every scene change is reviewable.
/// Tools > PsyCurio > Apply Visual Pass, or in batch mode:
/// Unity -batchmode -quit -projectPath . -executeMethod VisualPass.ApplyBatch -logFile -
/// Idempotent: objects are found or created by name under the "VisualPass" root, and
/// existing June objects are set to absolute values, so running it twice gives the same scene.
/// </summary>
public static partial class VisualPass
{
    private const string ScenePath = "Assets/Scenes/ShopScene.unity";
    private const string ArtFolder = "Assets/Art";
    private const string MaterialFolder = "Assets/Art/Materials";
    private const string RootName = "VisualPass";

    [MenuItem("Tools/PsyCurio/Apply Visual Pass")]
    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ApplyAll();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[VisualPass] Applied and saved ShopScene.");
    }

    /// <summary>Batch entry: apply, save, then render the preview PNGs.</summary>
    public static void ApplyBatch()
    {
        Apply();
        PreviewCapture.Capture();
    }

    private static void ApplyAll()
    {
        EnsureFolder(ArtFolder);
        EnsureFolder(MaterialFolder);
        SpeechBubbleFix();
        CameraComposition();
        ProductMeshes();
        SupermarketShelf();
        ShelfFiller();
        PriceStrips();
        CC0Materials();
        CheckoutCounter();
        CeilingAndSignage();
        IndoorLighting();
    }

    // Each later step lives in its own file (VisualPass.<Step>.cs); missing steps are skipped.
    static partial void CameraComposition();
    static partial void ProductMeshes();
    static partial void SupermarketShelf();
    static partial void ShelfFiller();
    static partial void PriceStrips();
    static partial void CC0Materials();
    static partial void CheckoutCounter();
    static partial void CeilingAndSignage();
    static partial void IndoorLighting();

    // Step 1.1: speech bubble -------------------------------------------------

    private static void SpeechBubbleFix()
    {
        var bubble = Object.FindAnyObjectByType<SpeechBubble>(FindObjectsInactive.Include);
        var keeper = Object.FindAnyObjectByType<Shopkeeper>(FindObjectsInactive.Include);
        if (bubble == null || keeper == null) { Debug.LogWarning("[VisualPass] Speech bubble or shopkeeper missing"); return; }

        var rt = (RectTransform)bubble.transform;
        // Above the shopkeeper's head, shifted toward the counter so it stays inside the frame.
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(620, 430);
        rt.localScale = Vector3.one * 0.0024f;
        rt.position = keeper.transform.position + BubbleOffset;
        rt.rotation = Quaternion.LookRotation(rt.position - Camera.main.transform.position);

        Transform plateT = FindOrCreateChild(rt, "Plate");
        if (!plateT.TryGetComponent(out Image plate)) plate = plateT.gameObject.AddComponent<Image>();
        plate.transform.SetSiblingIndex(0);
        Stretch((RectTransform)plate.transform);
        plate.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        plate.type = Image.Type.Sliced;
        plate.pixelsPerUnitMultiplier = 0.25f; // softer, larger corner radius
        plate.color = new Color(0.99f, 0.98f, 0.95f, 1f);
        plate.raycastTarget = false;
        if (!plate.TryGetComponent(out Outline outline)) outline = plate.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.2f, 0.22f, 0.25f, 0.9f);
        outline.effectDistance = new Vector2(4, -4);

        TextMeshProUGUI label = bubble.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            var lrt = label.rectTransform;
            Stretch(lrt);
            label.margin = new Vector4(30, 22, 30, 22);
            label.color = new Color(0.10f, 0.11f, 0.13f, 1f);
            label.fontStyle = FontStyles.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 20;
            label.fontSizeMax = 40;
            label.lineSpacing = 0;
            label.overflowMode = TextOverflowModes.Overflow;
            label.transform.SetAsLastSibling();
        }
        EditorUtility.SetDirty(bubble);
    }

    /// <summary>World offset of the bubble's bottom centre from the shopkeeper's feet.</summary>
    private static readonly Vector3 BubbleOffset = new(-1.2f, 1.95f, -0.45f);

    // Helpers -----------------------------------------------------------------

    private static Transform Root()
    {
        GameObject go = FindInScene(RootName) ?? new GameObject(RootName);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static GameObject FindInScene(string name)
    {
        foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name == name) return go;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        }
        return null;
    }

    private static Transform FindOrCreateChild(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null) return t;
        var go = parent is RectTransform ? new GameObject(name, typeof(RectTransform)) : new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    /// <summary>A primitive cube child without collider (decoration never takes clicks).</summary>
    private static Transform Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat,
        PrimitiveType type = PrimitiveType.Cube)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            t = go.transform;
        }
        t.localPosition = localPos;
        t.localRotation = Quaternion.identity;
        t.localScale = size;
        t.GetComponent<Renderer>().sharedMaterial = mat;
        return t;
    }

    private static TextMeshPro Text3D(Transform parent, string name, string text, Vector3 localPos, float size,
        FontStyles style, Vector2 box)
    {
        Transform t = FindOrCreateChild(parent, name);
        if (!t.TryGetComponent(out TextMeshPro tmp)) tmp = t.gameObject.AddComponent<TextMeshPro>();
        t = tmp.transform; // adding TMP replaces the Transform with a RectTransform
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = new Color(0.08f, 0.08f, 0.10f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = false;
        tmp.overflowMode = TextOverflowModes.Overflow;
        RectTransform rt = tmp.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = box;
        rt.anchoredPosition3D = localPos; // localPosition is overridden by the anchored position
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        return tmp;
    }

    private static Material LitMaterial(string name, Color color, float smoothness, float metallic = 0f)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Bounds RendererBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
