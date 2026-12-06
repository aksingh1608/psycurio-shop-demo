using System.Globalization;
using System.Linq;
using System.Text;
using PsyCurio.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Summary of an ended session for the therapist, built at runtime: duration, purchases,
    /// SUDS ratings with the stressors active at the time, hesitation times, suggestions, the
    /// session chart and where the CSV and chart PNG are stored.
    /// Uses the therapist panel colors because it is part of the therapist view.
    /// </summary>
    public class SessionSummary : MonoBehaviour
    {
        private static readonly Color Dim = new(0f, 0f, 0f, 0.55f);
        private static readonly Color Slate = new(0.11f, 0.15f, 0.19f, 0.98f);
        private static readonly Color SlateLight = new(0.18f, 0.23f, 0.28f, 1f);
        private static readonly Color Teal = new(0.17f, 0.70f, 0.64f, 1f);
        private static readonly Color TextMain = new(0.93f, 0.95f, 0.96f, 1f);

        private Canvas canvas;
        private TextMeshProUGUI body;
        private RawImage chartImage;
        private TextMeshProUGUI sideText;
        private System.Action onNewSession;

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        /// <summary>Builds the overlay once (hidden). Called by Show; the editor preview calls it directly.</summary>
        public void EnsureBuilt()
        {
            if (canvas == null) Build();
        }

        /// <param name="chart">Session chart texture (owned by the caller), or null.</param>
        /// <param name="sideNote">Extra text under the chart (rich text), or null.</param>
        public void Show(SessionLog log, string csvPath, Texture2D chart, string chartPath, string sideNote,
            System.Action newSession)
        {
            EnsureBuilt();
            onNewSession = newSession;
            body.text = Compose(log, csvPath, chartPath);
            chartImage.texture = chart;
            chartImage.color = chart != null ? Color.white : Color.clear;
            sideText.text = (chart != null
                ? "<color=#2BB3A3><b>SESSION CHART</b></color>  SUDS (left, 0 to 100), ladder level (right), dashed: suggestion applied, faint: thresholds\n"
                : "") + (sideNote ?? "");
            canvas.gameObject.SetActive(true);
            FitCard();
        }

        public void Hide()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        public static string Compose(SessionLog log, string csvPath, string chartPath = null)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append($"Session <b>{log.SessionId.Substring(0, 8)}</b>     Duration <b>{Clock(log.Elapsed)}</b>\n\n");

            sb.Append("<color=#2BB3A3><b>ITEMS BOUGHT</b></color>\n");
            if (log.Purchases.Count == 0) sb.Append("No purchase completed.\n");
            foreach (PurchaseEntry p in log.Purchases)
            {
                string items = string.Join(", ", p.Snapshot.Lines.Select(l => $"{l.Quantity}x {l.Name}"));
                sb.Append($"{Clock(p.Time)}   {items}   <b>total {Money.Format(p.Snapshot.Total)}</b>\n");
            }

            sb.Append("\n<color=#2BB3A3><b>SUDS RATINGS</b></color>  (0 = calm, 100 = extreme tension)\n");
            if (log.SudsRatings.Count == 0) sb.Append("No rating given.\n");
            foreach (SudsEntry s in log.SudsRatings)
                sb.Append($"{Clock(s.Time)}   <b>{s.Rating}</b>   stressors: {Readable(s.Stressors)}\n");

            sb.Append("\n<color=#2BB3A3><b>HESITATION BEFORE CHECKOUT</b></color>  (last cart change to opening the receipt)\n");
            if (log.Hesitations.Count == 0) sb.Append("Checkout was not opened.\n");
            else
            {
                sb.Append(string.Join(",  ", log.Hesitations.Select(h => h.ToString("0.0", inv) + " s")));
                if (log.Hesitations.Count > 1)
                    sb.Append($"     (mean {log.Hesitations.Average().ToString("0.0", inv)} s)");
                sb.Append('\n');
            }

            int Count(SessionEventType t) => log.Events.Count(e => e.Type == t);
            sb.Append("\n<color=#2BB3A3><b>SUGGESTIONS</b></color>  (graded exposure assistant)\n");
            sb.Append($"shown {Count(SessionEventType.SuggestionShown)},  applied {Count(SessionEventType.SuggestionApplied)},  " +
                      $"dismissed {Count(SessionEventType.SuggestionDismissed)}\n");

            sb.Append("\n<color=#2BB3A3><b>FILES</b></color>  (stored on this device only)\n");
            sb.Append(csvPath != null ? $"<size=80%>{csvPath}</size>\n" : "CSV could not be written, see the Console.\n");
            if (chartPath != null) sb.Append($"<size=80%>{chartPath}</size>\n");

            sb.Append("\n<size=80%><i>Prototype data to support the therapist's own observation. Not a clinical measure.</i></size>");
            return sb.ToString();
        }

        private static string Readable(string stressors)
        {
            if (string.IsNullOrEmpty(stressors)) return "none";
            return stressors.Replace("manner=", "manner ").Replace("queue=", "queue ").Replace(";", ", ");
        }

        private static string Clock(double seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt((float)seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        private RectTransform card;
        private Vector2Int fittedFor;

        // Refit when the window size changes while the summary is open (after the scalers ran).
        private void LateUpdate()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (IsOpen && size != fittedFor) { fittedFor = size; FitCard(); }
        }
        private const float CardWidth = 1680f, CardHeight = 960f, Margin = 16f;

        /// <summary>
        /// Centres the card in the space above UI docked to the screen bottom (the shop's hint bar),
        /// scaled down when that space is smaller than the card, so no line of the hint is cut.
        /// </summary>
        public void FitCard()
        {
            if (card == null) return;
            var area = (RectTransform)canvas.transform;
            float reserve = RuntimeUi.BottomDockedHeight(canvas, transform);
            float scale = Mathf.Min(1f, (area.rect.height - reserve - 2 * Margin) / CardHeight,
                (area.rect.width - 2 * Margin) / CardWidth);
            card.localScale = new Vector3(scale, scale, 1f);
            card.anchoredPosition = new Vector2(0, reserve * 0.5f);
        }

        private void Build()
        {
            canvas = RuntimeUi.CreateCanvas("Session Summary", 150);
            canvas.transform.SetParent(transform, false);

            Image dim = RuntimeUi.Panel("Dim", canvas.transform, Dim);
            RuntimeUi.Stretch(dim.rectTransform);

            Image card = RuntimeUi.Panel("Card", canvas.transform, Slate);
            this.card = card.rectTransform;
            RuntimeUi.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(CardWidth, CardHeight));
            RuntimeUi.VerticalLayout(card, 36, 14);

            var title = RuntimeUi.Label("Title", card.transform, "SESSION SUMMARY", 40, Teal,
                TextAlignmentOptions.Left, FontStyles.Bold);
            RuntimeUi.Size(title, 52);

            RectTransform columns = RuntimeUi.Rect("Columns", card.transform);
            RuntimeUi.Size(columns, 740);
            HorizontalLayoutGroup cols = RuntimeUi.HorizontalLayout(columns, 32);
            cols.childForceExpandWidth = false;
            cols.childAlignment = TextAnchor.UpperLeft;

            body = RuntimeUi.Label("Body", columns, "", 24, TextMain);
            body.enableAutoSizing = true;
            body.fontSizeMin = 14;
            body.fontSizeMax = 24;
            body.overflowMode = TextOverflowModes.Ellipsis;
            RuntimeUi.Size(body, 740, 760, 0);

            RectTransform side = RuntimeUi.Rect("Side", columns);
            RuntimeUi.Size(side, 740, 816, 0);
            RuntimeUi.VerticalLayout(side, 0, 10);
            RectTransform chartRect = RuntimeUi.Rect("Chart", side);
            chartImage = chartRect.gameObject.AddComponent<RawImage>();
            chartImage.raycastTarget = false;
            RuntimeUi.Size(chartImage, 408, 816);
            sideText = RuntimeUi.Label("SideText", side, "", 20, TextMain, TextAlignmentOptions.TopLeft);
            sideText.enableAutoSizing = true;
            sideText.fontSizeMin = 12;
            sideText.fontSizeMax = 20;
            RuntimeUi.Size(sideText, 320);

            RectTransform row = RuntimeUi.Rect("Buttons", card.transform);
            RuntimeUi.Size(row, 70);
            RuntimeUi.HorizontalLayout(row, 16);
            RuntimeUi.MakeButton("Close", row, "Close", 26, SlateLight, TextMain, Hide);
            RuntimeUi.MakeButton("NewSession", row, "Start new session", 26, Teal, Color.white, () =>
            {
                Hide();
                onNewSession?.Invoke();
            });

            canvas.gameObject.SetActive(false);
        }
    }
}
