using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Hover help for a control of the therapist panel. The text shows in one shared box beside
    /// the panel, level with the control, so it never covers another control. Disabled buttons
    /// show their help as well (for example why AI dialogue is unavailable).
    /// </summary>
    public class UiTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string Text;
        public TooltipBox Box;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Box != null && !string.IsNullOrEmpty(Text)) Box.Show(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Box != null) Box.Hide(this);
        }

        private void OnDisable()
        {
            if (Box != null) Box.Hide(this);
        }
    }

    /// <summary>The shared tooltip box of one canvas, placed to the right of a given edge.</summary>
    public class TooltipBox : MonoBehaviour
    {
        private const float MaxWidth = 440f;
        private const float Padding = 12f;

        private RectTransform box;
        private TextMeshProUGUI label;
        private RectTransform edge;
        private UiTooltip current;

        public bool IsOpen => box != null && box.gameObject.activeSelf;
        public string ShownText => IsOpen ? label.text : null;

        /// <summary>Builds the box on the canvas; it appears to the right of <paramref name="rightOf"/>.</summary>
        public static TooltipBox Create(Canvas canvas, RectTransform rightOf, Color background, Color text)
        {
            Image bg = RuntimeUi.Panel("Tooltip", canvas.transform, background, false);
            var tooltip = bg.gameObject.AddComponent<TooltipBox>();
            tooltip.box = bg.rectTransform;
            tooltip.box.anchorMin = tooltip.box.anchorMax = new Vector2(0, 1);
            tooltip.box.pivot = new Vector2(0, 0.5f);
            tooltip.label = RuntimeUi.Label("Text", bg.transform, "", 17, text);
            tooltip.label.textWrappingMode = TextWrappingModes.Normal;
            RuntimeUi.Stretch(tooltip.label.rectTransform, Padding, Padding, Padding, Padding);
            tooltip.edge = rightOf;
            bg.gameObject.SetActive(false);
            return tooltip;
        }

        /// <summary>Adds hover help to a control.</summary>
        public void Attach(Component control, string text)
        {
            var t = control.gameObject.GetComponent<UiTooltip>() ?? control.gameObject.AddComponent<UiTooltip>();
            t.Text = text;
            t.Box = this;
        }

        public void Show(UiTooltip source)
        {
            current = source;
            label.text = source.Text;
            Vector2 size = label.GetPreferredValues(source.Text, MaxWidth - 2 * Padding, 0);
            float width = Mathf.Min(MaxWidth, size.x + 2 * Padding);
            label.rectTransform.ForceUpdateRectTransforms();
            float height = label.GetPreferredValues(source.Text, width - 2 * Padding, 0).y + 2 * Padding;
            box.sizeDelta = new Vector2(width, height);

            // Level with the control, just right of the panel edge, kept on screen vertically.
            var canvasRect = (RectTransform)box.parent;
            Vector3[] corners = new Vector3[4];
            ((RectTransform)source.transform).GetWorldCorners(corners);
            Vector3 centre = canvasRect.InverseTransformPoint((corners[0] + corners[2]) * 0.5f);
            edge.GetWorldCorners(corners);
            float x = canvasRect.InverseTransformPoint(corners[2]).x - canvasRect.rect.xMin + 12f;
            float y = centre.y - canvasRect.rect.yMax;
            float half = height * 0.5f;
            y = Mathf.Clamp(y, -canvasRect.rect.height + half + 8f, -half - 8f);
            box.anchoredPosition = new Vector2(x, y);
            box.SetAsLastSibling();
            box.gameObject.SetActive(true);
        }

        public void Hide(UiTooltip source)
        {
            if (source != current) return;
            current = null;
            if (box != null) box.gameObject.SetActive(false);
        }
    }
}
