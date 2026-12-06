using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Small helpers to build uGUI + TextMeshPro elements in code, so the exposure module
    /// needs no prefabs and no manual scene wiring. Reference resolution is 1920x1080.
    /// </summary>
    public static class RuntimeUi
    {
        public static readonly Vector2 ReferenceResolution = new(1920, 1080);

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            EnsureEventSystem();

            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<BlocksWorldInput>();
            return canvas;
        }

        /// <summary>
        /// Height, in <paramref name="own"/>'s units, of screen UI on other canvases that is docked to
        /// the bottom edge left of <paramref name="rightLimit"/> (in <paramref name="own"/>'s units from
        /// its left edge), such as the shop's hint bar. Canvases under <paramref name="ignore"/> (the
        /// lab's own) are not counted. Brings the canvas scale up to date first.
        /// </summary>
        public static float BottomDockedHeight(Canvas own, Transform ignore, float rightLimit = float.MaxValue)
        {
            if (own.TryGetComponent(out CanvasScaler scaler)) { scaler.enabled = false; scaler.enabled = true; }
            var ownRect = (RectTransform)own.transform;
            Camera ownCam = own.renderMode == RenderMode.ScreenSpaceOverlay ? null : own.worldCamera;
            var corners = new Vector3[4];
            ownRect.GetWorldCorners(corners);
            Vector2 screenMin = RectTransformUtility.WorldToScreenPoint(ownCam, corners[0]);
            Vector2 screenMax = RectTransformUtility.WorldToScreenPoint(ownCam, corners[2]);
            float pxPerUnit = (screenMax.x - screenMin.x) / Mathf.Max(1f, ownRect.rect.width);
            float limitPx = rightLimit >= float.MaxValue ? float.MaxValue : screenMin.x + rightLimit * pxPerUnit;

            float top = screenMin.y;
            foreach (Canvas other in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!other.isRootCanvas || !other.isActiveAndEnabled || other.renderMode == RenderMode.WorldSpace) continue;
                if (ignore != null && other.transform.IsChildOf(ignore)) continue;
                Camera cam = other.renderMode == RenderMode.ScreenSpaceOverlay ? null : other.worldCamera;
                foreach (Graphic g in other.GetComponentsInChildren<Graphic>())
                {
                    if (!g.enabled || g.color.a < 0.02f) continue;
                    g.rectTransform.GetWorldCorners(corners);
                    Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                    Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                    if (min.y <= screenMin.y + 2f && min.x < limitPx) top = Mathf.Max(top, max.y);
                }
            }
            return (top - screenMin.y) / pxPerUnit;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        public static Image Panel(string name, Transform parent, Color color, bool raycastTarget = true)
        {
            RectTransform rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            RectTransform rt = Rect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button MakeButton(string name, Transform parent, string label, float fontSize,
            Color background, Color textColor, Action onClick)
        {
            Image img = Panel(name, parent, background);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            TextMeshProUGUI tmp = Label("Label", img.transform, label, fontSize, textColor,
                TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(tmp.rectTransform, 8, 8, 4, 4);
            return button;
        }

        public static void SetButtonLabel(Button button, string label)
        {
            var tmp = button.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.text = label;
        }

        public static LayoutElement Size(Component c, float preferredHeight = -1, float preferredWidth = -1,
            float flexibleWidth = -1)
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
            if (preferredHeight >= 0) { le.preferredHeight = preferredHeight; le.minHeight = preferredHeight; }
            if (preferredWidth >= 0) { le.preferredWidth = preferredWidth; le.minWidth = preferredWidth; }
            if (flexibleWidth >= 0) le.flexibleWidth = flexibleWidth;
            return le;
        }

        public static VerticalLayoutGroup VerticalLayout(Component c, int padding, float spacing,
            TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.spacing = spacing;
            v.childAlignment = alignment;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HorizontalLayout(Component c, float spacing)
        {
            var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            return h;
        }

        /// <summary>Horizontal slider with background, fill and a large handle.</summary>
        public static Slider MakeSlider(string name, Transform parent, Color track, Color fill, Color handle)
        {
            RectTransform root = Rect(name, parent);
            var slider = root.gameObject.AddComponent<Slider>();

            Image bg = Panel("Background", root, track);
            bg.rectTransform.anchorMin = new Vector2(0, 0.3f);
            bg.rectTransform.anchorMax = new Vector2(1, 0.7f);
            bg.rectTransform.offsetMin = Vector2.zero;
            bg.rectTransform.offsetMax = Vector2.zero;

            RectTransform fillArea = Rect("Fill Area", root);
            fillArea.anchorMin = new Vector2(0, 0.3f);
            fillArea.anchorMax = new Vector2(1, 0.7f);
            fillArea.offsetMin = new Vector2(18, 0);
            fillArea.offsetMax = new Vector2(-18, 0);
            Image fillImg = Panel("Fill", fillArea, fill, false);
            fillImg.rectTransform.sizeDelta = Vector2.zero;

            RectTransform handleArea = Rect("Handle Slide Area", root);
            Stretch(handleArea, 18, 18);
            Image handleImg = Panel("Handle", handleArea, handle);
            handleImg.rectTransform.sizeDelta = new Vector2(36, 16);

            slider.fillRect = fillImg.rectTransform;
            slider.handleRect = handleImg.rectTransform;
            slider.targetGraphic = handleImg;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            return slider;
        }
    }
}
