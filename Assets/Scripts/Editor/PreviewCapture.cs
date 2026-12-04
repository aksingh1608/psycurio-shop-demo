using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Renders ShopScene to PNGs for review, without entering Play mode:
/// Unity -batchmode -quit -projectPath . -executeMethod PreviewCapture.Capture -logFile -
/// (no -nographics: the GPU must render). Writes docs/screens/wide.png, shelf.png and
/// counter.png at 1920x1080. Screen-space UI does not appear. For the preview only, the
/// speech bubble shows a sample receipt; the scene is reopened afterwards and never saved.
/// </summary>
public static class PreviewCapture
{
    private const string ScenePath = "Assets/Scenes/ShopScene.unity";
    private const string OutFolder = "docs/screens";
    private const int Width = 1920, Height = 1080;

    private const string SampleReceipt =
        "Your purchase:\n2x Apple – 3.00 €\nBottle – 2.20 €\nBox – 4.00 €\nCan – 0.90 €\n" +
        "<b>Total: 10.10 €</b>\nShall I pack everything up for you?";

    [MenuItem("Tools/PsyCurio/Capture Preview Screens")]
    public static void Capture()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var temp = new List<GameObject>();
        try
        {
            Directory.CreateDirectory(OutFolder);
            Camera main = Camera.main;
            if (main == null) throw new System.Exception("No Main Camera in ShopScene");

            PrepareBubble();
            PoseCharacters();

            Render(main, "wide.png"); // warm-up: the first frame after posing has stale skinning
            Render(main, "wide.png");

            GameObject shelf = GameObject.Find("Gondola") ?? GameObject.Find("Shelf");
            Bounds shelfBounds = BoundsOf(shelf);
            RenderFrom(main, temp, "shelf.png",
                shelfBounds.center + new Vector3(0.3f, 0.15f, -2.6f), shelfBounds.center + new Vector3(0, -0.05f, 0), 50f);

            Vector3 counter = GameObject.Find("Counter").transform.position;
            RenderFrom(main, temp, "counter.png",
                counter + new Vector3(0.3f, 1.25f, -2.9f), counter + new Vector3(0.6f, 0.75f, 0.5f), 55f);

            Debug.Log($"[PreviewCapture] Wrote screens to {Path.GetFullPath(OutFolder)}");
        }
        finally
        {
            foreach (GameObject go in temp) if (go != null) Object.DestroyImmediate(go);
            // Discard every preview change.
            EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
        }
    }

    private static void PrepareBubble()
    {
        var bubble = Object.FindAnyObjectByType<SpeechBubble>(FindObjectsInactive.Include);
        if (bubble == null) return;
        bubble.gameObject.SetActive(true);
        var label = bubble.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (label != null) label.text = SampleReceipt;
        // Billboard like at runtime
        Camera cam = Camera.main;
        bubble.transform.rotation = Quaternion.LookRotation(bubble.transform.position - cam.transform.position);
        Canvas.ForceUpdateCanvases();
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
        float prevAspect = cam.aspect;
        try
        {
            cam.aspect = (float)Width / Height;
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
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutFolder, file), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        finally
        {
            RenderTexture.active = null;
            cam.targetTexture = prevTarget;
            cam.aspect = prevAspect;
            rt.Release();
            Object.DestroyImmediate(rt);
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
