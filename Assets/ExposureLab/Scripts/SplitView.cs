using UnityEngine;
using UnityEngine.InputSystem;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Split operator view: while the therapist panel is open, the shop camera draws only in the
    /// area right of the panel, so the panel never hides the shelf or anything clickable. The
    /// vertical field of view grows so the view is at least as wide as the shop's composition at
    /// 16:9 full screen (and never narrower than before), so the whole width of the shop stays in
    /// the picture, also in a narrow window. Clicks, hover and the world-space speech bubble go through
    /// the same camera, so they keep lining up. A plain backdrop camera fills the screen strip the
    /// shop camera leaves out. Closing the panel restores the full-screen view.
    /// </summary>
    public class SplitView : MonoBehaviour
    {
        private static readonly Color BackdropColor = new(0.05f, 0.06f, 0.08f, 1f);
        /// <summary>Aspect the shop camera is composed for (the UI reference resolution).</summary>
        public static readonly float ComposedAspect = RuntimeUi.ReferenceResolution.x / RuntimeUi.ReferenceResolution.y;

        private Camera cam;
        private Camera backdrop;
        private Rect fullRect;
        private float fullFov;

        /// <summary>Share of the screen width left of the shop view (0 = full screen).</summary>
        public float LeftEdge { get; private set; }
        public bool IsSplit => LeftEdge > 0f;
        public Camera ShopCamera => cam;

        public void Init(Camera shopCamera)
        {
            cam = shopCamera;
        }

        /// <summary>Puts the shop view right of <paramref name="leftEdge"/> (0 to 0.9 of the screen width);
        /// <paramref name="screenAspect"/> is the aspect of the whole screen or render target.</summary>
        public void SetLeftEdge(float leftEdge, float screenAspect)
        {
            if (cam == null) return;
            leftEdge = Mathf.Clamp(leftEdge, 0f, 0.9f);
            if (leftEdge <= 0.001f)
            {
                Restore();
                return;
            }
            if (!IsSplit)
            {
                fullRect = cam.rect;
                fullFov = cam.fieldOfView;
            }
            LeftEdge = leftEdge;
            float width = 1f - leftEdge;
            cam.rect = new Rect(leftEdge, fullRect.y, width, fullRect.height);
            // tan(hfov/2) = tan(vfov/2) * aspect: keep the horizontal view of the composed 16:9 frame.
            float viewAspect = Mathf.Max(0.1f, screenAspect * width);
            float tanHalf = Mathf.Tan(fullFov * 0.5f * Mathf.Deg2Rad) * Mathf.Max(1f, ComposedAspect / viewAspect);
            cam.fieldOfView = 2f * Mathf.Atan(tanHalf) * Mathf.Rad2Deg;
            cam.ResetAspect();
            EnsureBackdrop().enabled = true;
        }

        public void Restore()
        {
            if (cam != null && IsSplit)
            {
                cam.rect = fullRect;
                cam.fieldOfView = fullFov;
                cam.ResetAspect();
            }
            LeftEdge = 0f;
            if (backdrop != null) backdrop.enabled = false;
        }

        /// <summary>False while the pointer is outside the shop view (over the strip left of it).</summary>
        public bool ContainsPointer()
        {
            if (!IsSplit || cam == null || Mouse.current == null) return true;
            return cam.pixelRect.Contains(Mouse.current.position.ReadValue());
        }

        private Camera EnsureBackdrop()
        {
            if (backdrop != null) return backdrop;
            var go = new GameObject("SplitViewBackdrop");
            go.transform.SetParent(transform, false);
            backdrop = go.AddComponent<Camera>();
            backdrop.clearFlags = CameraClearFlags.SolidColor;
            backdrop.backgroundColor = BackdropColor;
            backdrop.cullingMask = 0;
            backdrop.depth = cam.depth - 1;
            backdrop.useOcclusionCulling = false;
            return backdrop;
        }

        private void OnDestroy()
        {
            Restore();
            if (backdrop == null) return;
            if (Application.isPlaying) Destroy(backdrop.gameObject);
            else DestroyImmediate(backdrop.gameObject); // editor preview
        }
    }
}
