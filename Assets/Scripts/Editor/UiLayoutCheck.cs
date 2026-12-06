using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Checks the screen UI of a preview render for layout faults and logs each as a
/// "[UiLayoutCheck]" line:
/// - text that does not fit its box (clipped, truncated or spilling out),
/// - screen UI that reaches past the screen edge,
/// - content that spills out of the panel it belongs to,
/// - clickable shop objects (IClickable) hidden under UI that takes the click, or outside the
///   shop camera's view,
/// - UI blocks that overlap, within one canvas or across canvases (a text lying on its own
///   backing panel is a label, not an overlap).
/// A block is a direct child of a screen canvas that draws something; a child that only groups
/// others is looked into. A canvas with a block covering nearly the whole screen is a modal
/// overlay: it dims what is under it on purpose, so its blocks may cover other UI, except UI
/// docked to the screen bottom (a card must not cut through the hint bar).
/// </summary>
public static class UiLayoutCheck
{
    private const float Tolerance = 1.5f; // pixels
    private static readonly List<string> issues = new();
    private static int checkedViews;

    public static void Reset()
    {
        issues.Clear();
        checkedViews = 0;
    }

    /// <summary>Logs a total; in batch mode a run with any fault exits with code 1.</summary>
    public static void Finish()
    {
        Debug.Log($"[UiLayoutCheck] {checkedViews} views checked, {issues.Count} issue(s).");
        if (issues.Count > 0 && Application.isBatchMode) EditorApplication.Exit(1);
    }

    /// <summary>Checks every active screen canvas as rendered by <paramref name="uiCamera"/>; with the
    /// shop camera and the render size also whether clickable objects stay visible and clickable.</summary>
    public static void Run(string view, Camera uiCamera, Camera worldCamera = null, int width = 0, int height = 0)
    {
        checkedViews++;
        Canvas.ForceUpdateCanvases();
        var screen = uiCamera != null ? new Rect(0, 0, uiCamera.pixelWidth, uiCamera.pixelHeight)
            : new Rect(0, 0, Screen.width, Screen.height);
        var blocks = new List<(Canvas canvas, RectTransform rt, Rect rect)>();
        var modal = new HashSet<Canvas>();

        foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas || !canvas.isActiveAndEnabled) continue;
            bool onScreen = canvas.renderMode != RenderMode.WorldSpace;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(false))
                CheckText(view, text, onScreen, cam, screen);

            if (!onScreen) continue;
            foreach (RectTransform block in Blocks(canvas.transform))
            {
                Rect r = ScreenRect(block, cam);
                blocks.Add((canvas, block, r));
                if (r.width * r.height >= 0.9f * screen.width * screen.height) modal.Add(canvas);
                if (!Inside(screen, r)) Report(view, $"{Path(block)} reaches past the screen edge {Fmt(r)}");
                foreach (Graphic inner in block.GetComponentsInChildren<Graphic>(false))
                {
                    if (inner.transform == block || !inner.enabled) continue;
                    Rect ir = ScreenRect(inner.rectTransform, cam);
                    if (!Inside(r, ir)) Report(view, $"{Path(inner.transform)} spills out of {block.name} {Fmt(ir)}");
                }
            }
        }

        if (worldCamera != null && width > 0 && height > 0)
            CheckClickables(view, worldCamera, width, height,
                blocks.Where(b => !modal.Contains(b.canvas)).Select(b => (b.rt, b.rect)).ToList());

        for (int i = 0; i < blocks.Count; i++)
            for (int j = i + 1; j < blocks.Count; j++)
            {
                var a = blocks[i];
                var b = blocks[j];
                bool aModal = modal.Contains(a.canvas), bModal = modal.Contains(b.canvas);
                if (aModal || bModal)
                {
                    if (a.canvas == b.canvas || (aModal && bModal)) continue;
                    var card = aModal ? a : b;
                    var under = aModal ? b : a;
                    bool fullScreen = card.rect.width * card.rect.height >= 0.9f * screen.width * screen.height;
                    if (fullScreen || under.rect.yMin > screen.yMin + Tolerance) continue;
                }
                if (IsLabelOn(a, b) || IsLabelOn(b, a)) continue;
                Rect overlap = Intersect(a.rect, b.rect);
                if (overlap.width > Tolerance && overlap.height > Tolerance)
                    Report(view, $"{Path(a.rt)} overlaps {Path(b.rt)} by {overlap.width:0}x{overlap.height:0} px");
            }
    }

    /// <summary>Every clickable object must lie in the shop camera's view and not under UI that
    /// takes the click (a raycast target at least half opaque).</summary>
    private static void CheckClickables(string view, Camera cam, int width, int height,
        List<(RectTransform rt, Rect rect)> blocks)
    {
        Rect vr = cam.rect;
        cam.aspect = width * vr.width / (height * vr.height); // as rendered
        try
        {
            var hidden = new Dictionary<string, List<string>>();
            foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.InstanceID))
            {
                if (mb is not IClickable || !mb.isActiveAndEnabled) continue;
                Collider col = mb.GetComponentInChildren<Collider>();
                Renderer ren = mb.GetComponentInChildren<Renderer>();
                if (col == null && ren == null) continue;
                Vector3 centre = col != null ? col.bounds.center : ren.bounds.center;
                Vector3 vp = cam.WorldToViewportPoint(centre);
                string name = mb.gameObject.name;
                string where;
                if (vp.z <= 0 || vp.x < 0 || vp.x > 1 || vp.y < 0 || vp.y > 1) where = "outside the shop camera's view";
                else
                {
                    var p = new Vector2((vr.x + vp.x * vr.width) * width, (vr.y + vp.y * vr.height) * height);
                    where = null;
                    foreach (var b in blocks)
                    {
                        Graphic g = b.rt.GetComponent<Graphic>();
                        if (g != null && g.raycastTarget && g.color.a >= 0.5f && b.rect.Contains(p))
                        {
                            where = "under " + Path(b.rt);
                            break;
                        }
                    }
                    if (where == null) continue;
                }
                if (!hidden.TryGetValue(where, out List<string> names)) hidden[where] = names = new List<string>();
                names.Add(name);
            }
            foreach (var kv in hidden)
                Report(view, $"{kv.Value.Count} clickable object(s) {kv.Key}: " +
                             string.Join(", ", kv.Value.Distinct().Take(6)) + (kv.Value.Distinct().Count() > 6 ? ", ..." : ""));
        }
        finally
        {
            cam.ResetAspect();
        }
    }

    private static void CheckText(string view, TMP_Text text, bool onScreen, Camera cam, Rect screen)
    {
        if (!text.enabled || string.IsNullOrWhiteSpace(text.text)) return;
        if (text.GetComponentInParent<RectMask2D>() != null || text.GetComponentInParent<Mask>() != null) return;
        text.ForceMeshUpdate();
        if (text.textInfo.characterCount == 0) return;
        Rect box = text.rectTransform.rect;
        Bounds b = text.textBounds;
        bool spills = b.min.x < box.xMin - Tolerance || b.max.x > box.xMax + Tolerance ||
                      b.min.y < box.yMin - Tolerance || b.max.y > box.yMax + Tolerance;
        if (spills || text.isTextTruncated)
            Report(view, $"text does not fit its box: {Path(text.transform)} \"{Snippet(text.text)}\" " +
                         $"(text {b.size.x:0}x{b.size.y:0}, box {box.width:0}x{box.height:0})");
        if (onScreen)
        {
            Rect r = ScreenRect(text.rectTransform, cam);
            if (!Inside(screen, r)) Report(view, $"text off screen: {Path(text.transform)} {Fmt(r)}");
        }
    }

    /// <summary>Direct children that draw something; pure containers are looked into.</summary>
    private static IEnumerable<RectTransform> Blocks(Transform parent)
    {
        foreach (Transform child in parent)
        {
            if (!child.gameObject.activeInHierarchy || child is not RectTransform rt) continue;
            Graphic g = child.GetComponent<Graphic>();
            bool draws = g != null && g.enabled && g.color.a > 0.02f;
            if (draws) yield return rt;
            else foreach (RectTransform inner in Blocks(child)) yield return inner;
        }
    }

    /// <summary>A text lying inside a backing on the same canvas is that backing's label, not an overlap.</summary>
    private static bool IsLabelOn((Canvas canvas, RectTransform rt, Rect rect) text,
        (Canvas canvas, RectTransform rt, Rect rect) backing) =>
        text.canvas == backing.canvas && text.rt.GetComponent<TMP_Text>() != null &&
        backing.rt.GetComponent<TMP_Text>() == null && Inside(backing.rect, text.rect);

    private static Rect ScreenRect(RectTransform rt, Camera cam)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    private static bool Inside(Rect screen, Rect r) =>
        r.xMin >= screen.xMin - Tolerance && r.yMin >= screen.yMin - Tolerance &&
        r.xMax <= screen.xMax + Tolerance && r.yMax <= screen.yMax + Tolerance;

    private static Rect Intersect(Rect a, Rect b) =>
        Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));

    private static void Report(string view, string issue)
    {
        string line = $"[UiLayoutCheck] {view}: {issue}";
        issues.Add(line);
        Debug.LogWarning(line);
    }

    private static string Path(Transform t)
    {
        var names = new List<string>();
        for (; t != null; t = t.parent) names.Add(t.name);
        names.Reverse();
        return string.Join("/", names.Skip(Mathf.Max(0, names.Count - 3)));
    }

    private static string Snippet(string text)
    {
        string flat = text.Replace("\n", " ");
        return flat.Length > 40 ? flat.Substring(0, 40) + "..." : flat;
    }

    private static string Fmt(Rect r) => $"({r.xMin:0},{r.yMin:0})-({r.xMax:0},{r.yMax:0})";
}
