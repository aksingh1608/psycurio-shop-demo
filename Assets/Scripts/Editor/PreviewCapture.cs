using System.Collections.Generic;
using System.IO;
using PsyCurio.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Renders ShopScene to PNGs for review, without entering Play mode:
/// Unity -batchmode -quit -projectPath . -executeMethod PreviewCapture.Capture -logFile -
/// (no -nographics: the GPU must render). Writes two 1920x1080 views of the fixed camera to
/// docs/screens/core: wide.png (default, welcome line) and wide_receipt.png (five items on the
/// belt, receipt bubble, "Yes, pack it up!" and Reset shown). Close-ups
/// of the shelf and the counter go to Temp/PreviewCapture for review only. The hint canvas is
/// switched to camera space so it shows up in the images. The scene is reopened afterwards
/// and never saved.
/// </summary>
public static class PreviewCapture
{
    private const string ScenePath = "Assets/Scenes/ShopScene.unity";
    private const string OutFolder = "docs/screens/core";
    private const string DetailFolder = "Temp/PreviewCapture";
    /// <summary>Render size of every preview; 1920x1080 unless a review run sets another.</summary>
    public static int Width { get; private set; } = 1920;
    public static int Height { get; private set; } = 1080;

    /// <summary>Folder for review renders at several sizes (ignored by git).</summary>
    public const string ReviewFolder = "docs/screens/tmp";
    public static readonly Vector2Int[] ReviewSizes = { new(1920, 1080), new(1280, 720) };

    public static void SetResolution(int width, int height)
    {
        Width = width;
        Height = height;
    }

    // Same layout as ShopManager.GetReceiptText plus the pack question.
    private static readonly string SampleReceipt =
        $"Your purchase:\n2x Apple – {Money.Format(3.00m)}\nBottle – {Money.Format(2.20m)}\n" +
        $"Box – {Money.Format(4.00m)}\nCan – {Money.Format(0.90m)}\n" +
        $"<b>Total: {Money.Format(10.10m)}</b>\nShall I pack everything up for you?";
    private static readonly string[] ReceiptItems = { "Apple", "Apple", "Bottle", "Box", "Can" };

    [MenuItem("Tools/PsyCurio/Capture Preview Screens")]
    public static void Capture() => CaptureTo(OutFolder);

    /// <summary>
    /// Renders the previews at 1920x1080 and 1280x720 into docs/screens/tmp/&lt;size&gt;/core and
    /// logs any UI overlap or clipped text ([UiLayoutCheck] lines; exit code 1 if there is any):
    /// -executeMethod PreviewCapture.CaptureReview
    /// </summary>
    [MenuItem("Tools/PsyCurio/Capture Review Screens (1080p and 720p)")]
    public static void CaptureReview()
    {
        UiLayoutCheck.Reset();
        try
        {
            foreach (Vector2Int size in ReviewSizes)
            {
                SetResolution(size.x, size.y);
                CaptureTo(Path.Combine(ReviewFolder, $"{size.x}x{size.y}", "core"));
            }
        }
        finally
        {
            SetResolution(1920, 1080);
        }
        UiLayoutCheck.Finish();
    }

    private static void CaptureTo(string outFolder)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var temp = new List<GameObject>();
        try
        {
            Directory.CreateDirectory(outFolder);
            Directory.CreateDirectory(DetailFolder);
            Camera main = Camera.main;
            if (main == null) throw new System.Exception("No Main Camera in ShopScene");
            ShowOverlayInRenders(main);

            // 1. Default: empty counter, welcome line (Shopkeeper.Start).
            SetButtons(false);
            SetBubble(main, "Hey there! Welcome to my shop.");
            RenderPosed(main, Path.Combine(outFolder, "wide.png"));

            // 2. Five items on the belt, receipt question, buttons shown (cart has items);
            // during the question Checkout reads "Yes, pack it up!" (ShopManager.BeginCheckout).
            temp.AddRange(SpawnCounterItems());
            SetButtons(true);
            SetCheckoutLabel("Yes, pack it up!");
            SetBubble(main, SampleReceipt);
            RenderPosed(main, Path.Combine(outFolder, "wide_receipt.png"));

            // Close-ups for review only.
            GameObject shelf = GameObject.Find("Gondola") ?? GameObject.Find("Shelf");
            Bounds shelfBounds = BoundsOf(shelf);
            RenderFrom(main, temp, Path.Combine(DetailFolder, "shelf.png"),
                shelfBounds.center + new Vector3(0.3f, 0.15f, -2.6f), shelfBounds.center + new Vector3(0, -0.05f, 0), 50f);
            Vector3 counter = GameObject.Find("Counter").transform.position;
            RenderFrom(main, temp, Path.Combine(DetailFolder, "counter.png"),
                counter + new Vector3(0.3f, 1.25f, -2.9f), counter + new Vector3(0.6f, 0.75f, 0.5f), 55f);

            Debug.Log($"[PreviewCapture] Wrote screens to {Path.GetFullPath(outFolder)} and {Path.GetFullPath(DetailFolder)}");
        }
        finally
        {
            foreach (GameObject go in temp) if (go != null) Object.DestroyImmediate(go);
            EndOverlay();
            // Discard every preview change.
            EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
        }
    }

    /// <summary>Poses the characters and renders the camera to a PNG (shared with the Exposure Lab capture).</summary>
    public static void RenderPosed(Camera main, string path)
    {
        PoseCharacters();
        Canvas.ForceUpdateCanvases();
        Render(main, path); // warm-up: the first frame after posing has stale skinning
        Render(main, path);
        UiLayoutCheck.Run($"{Width}x{Height} {Path.GetFileName(path)}", uiCamera, main, Width, Height);
    }

    private static Camera uiCamera;

    /// <summary>
    /// Overlay canvases are not drawn into a render texture. They go to a second camera that sees
    /// only the UI layer, has no post-processing and renders on a transparent background; the
    /// result is alpha-blended over the main image, as the overlay is at runtime (after tonemapping).
    /// </summary>
    public static void ShowOverlayInRenders(Camera main)
    {
        int ui = LayerMask.NameToLayer("UI");
        var go = new GameObject("PreviewUiCamera");
        uiCamera = go.AddComponent<Camera>();
        uiCamera.CopyFrom(main);
        uiCamera.rect = new Rect(0, 0, 1, 1); // screen UI covers the whole frame, even if the shop view does not
        uiCamera.cullingMask = 1 << ui;
        uiCamera.clearFlags = CameraClearFlags.SolidColor;
        uiCamera.backgroundColor = Color.clear;
        uiCamera.enabled = false;
        uiCamera.allowHDR = false;
        uiCamera.allowMSAA = false;
        // A fixed target of the render size from the start, so stretched UI gets the right canvas size
        // even on canvases that are activated later.
        uiCamera.targetTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        uiCamera.aspect = (float)Width / Height;
        var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
        main.cullingMask &= ~(1 << ui);
        // Inactive canvases too, so overlays shown after this call are composited as well.
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool nested = c.transform.parent != null && c.transform.parent.GetComponentInParent<Canvas>(true) != null;
            if (nested || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = uiCamera;
            // Higher sorting order nearer to the camera, so overlays stack as they do on screen.
            c.planeDistance = uiCamera.nearClipPlane + 0.05f + Mathf.Clamp(1000 - c.sortingOrder, 0, 2000) * 0.001f;
            foreach (Transform t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ui;
        }
    }

    /// <summary>Removes the UI camera made by <see cref="ShowOverlayInRenders"/>.</summary>
    public static void EndOverlay()
    {
        if (uiCamera != null)
        {
            RenderTexture target = uiCamera.targetTexture;
            uiCamera.targetTexture = null;
            if (target != null) { target.Release(); Object.DestroyImmediate(target); }
            Object.DestroyImmediate(uiCamera.gameObject);
        }
        uiCamera = null;
    }

    public static void SetButtons(bool visible)
    {
        foreach (string name in new[] { "CheckoutButton", "Reset Counter" })
        {
            GameObject go = FindIncludingInactive(name);
            if (go != null) go.SetActive(visible);
        }
    }

    private static void SetCheckoutLabel(string text)
    {
        GameObject go = FindIncludingInactive("CheckoutButton");
        var label = go != null ? go.GetComponentInChildren<TMPro.TextMeshProUGUI>(true) : null;
        if (label != null) label.text = text;
    }

    private static GameObject FindIncludingInactive(string name)
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }

    public static void SetBubble(Camera cam, string text)
    {
        GameObject go = FindIncludingInactive("SpeechBubble");
        if (go == null || !go.TryGetComponent(out SpeechBubble bubble)) return;
        bubble.gameObject.SetActive(text != null);
        if (text == null) return;
        var label = bubble.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (label != null) label.text = text;
        bubble.transform.rotation = cam.transform.rotation; // as SpeechBubble.LateUpdate does
        Canvas.ForceUpdateCanvases();
        foreach (var fitter in bubble.GetComponentsInChildren<UnityEngine.UI.ContentSizeFitter>(true))
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)fitter.transform);
    }

    private static IEnumerable<GameObject> SpawnCounterItems()
    {
        GameObject slots = FindIncludingInactive("CounterSlots");
        if (slots == null) yield break;
        var items = new Dictionary<string, ShelfItem>();
        foreach (ShelfItem s in Object.FindObjectsByType<ShelfItem>(FindObjectsSortMode.None))
            if (s.data != null) items[s.data.itemName] = s;
        for (int i = 0; i < ReceiptItems.Length && i < slots.transform.childCount; i++)
        {
            if (!items.TryGetValue(ReceiptItems[i], out ShelfItem src)) continue;
            Transform slot = slots.transform.GetChild(i);
            yield return Object.Instantiate(src.gameObject, slot.position, slot.rotation);
        }
    }

    /// <summary>Edit mode does not animate: sample the Idle clip so characters are not in T-pose.</summary>
    private static void PoseCharacters()
    {
        foreach (Animator a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
        {
            if (a.runtimeAnimatorController == null) continue;
            AnimationClip idle = null;
            foreach (AnimationClip c in a.runtimeAnimatorController.animationClips)
                if (idle == null || c.name.ToLowerInvariant().Contains("idle")) idle = c;
            if (idle == null) continue;
            Vector3 pos = a.transform.position;
            Quaternion rot = a.transform.rotation;
            idle.SampleAnimation(a.gameObject, idle.length * 0.3f);
            a.transform.SetPositionAndRotation(pos, rot); // root motion must not move them
        }
    }

    private static void RenderFrom(Camera main, List<GameObject> temp, string file, Vector3 pos, Vector3 target, float fov)
    {
        var go = new GameObject("PreviewCamera");
        temp.Add(go);
        var cam = go.AddComponent<Camera>();
        cam.CopyFrom(main);
        // Keep URP post-processing settings of the main camera
        var src = main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        var dst = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (src != null)
        {
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
        }
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(target - pos);
        cam.fieldOfView = fov;
        Render(cam, file);
    }

    private static void Render(Camera cam, string file)
    {
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        RenderTexture prevTarget = cam.targetTexture;
        try
        {
            // Aspect of the camera's viewport (a layer may draw the shop in part of the screen).
            cam.aspect = Width * cam.rect.width / (Height * cam.rect.height);
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.black); // outside a partial viewport
            RenderTexture.active = null;
            cam.targetTexture = rt; // camera-space canvases size themselves to the target
            Canvas.ForceUpdateCanvases();
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request))
                RenderPipeline.SubmitRenderRequest(cam, request);
            else
            {
                cam.targetTexture = rt;
                cam.Render();
            }

            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            if (uiCamera != null && cam == Camera.main) OverlayUi(tex);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        finally
        {
            RenderTexture.active = null;
            cam.targetTexture = prevTarget;
            cam.ResetAspect(); // back to following the screen
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }

    private static void OverlayUi(Texture2D scene)
    {
        RenderTexture rt = uiCamera.targetTexture;
        try
        {
            Canvas.ForceUpdateCanvases();
            uiCamera.Render();
            RenderTexture.active = rt;
            var ui = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            ui.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            Color32[] top = ui.GetPixels32(), dst = scene.GetPixels32();
            // Premultiplied UI over the scene, blended in linear space like the GPU does.
            var toLinear = new float[256];
            for (int v = 0; v < 256; v++) toLinear[v] = Mathf.GammaToLinearSpace(v / 255f);
            byte Blend(byte top, byte under, float keep) =>
                (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(toLinear[top] + toLinear[under] * keep) * 255f), 0, 255);
            for (int i = 0; i < dst.Length; i++)
            {
                if (top[i].a == 0) continue;
                float keep = 1f - top[i].a / 255f;
                dst[i].r = Blend(top[i].r, dst[i].r, keep);
                dst[i].g = Blend(top[i].g, dst[i].g, keep);
                dst[i].b = Blend(top[i].b, dst[i].b, keep);
            }
            scene.SetPixels32(dst);
            Object.DestroyImmediate(ui);
        }
        finally
        {
            RenderTexture.active = null;
        }
    }

    private static Bounds BoundsOf(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }
}
