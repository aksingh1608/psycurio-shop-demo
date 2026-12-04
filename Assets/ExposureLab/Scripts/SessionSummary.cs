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
    /// SUDS ratings with the stressors active at the time, hesitation times and the CSV path.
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
        private System.Action onNewSession;

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        /// <summary>Builds the overlay once (hidden). Called by Show; the editor preview calls it directly.</summary>
        public void EnsureBuilt()
        {
            if (canvas == null) Build();
        }

        public void Show(SessionLog log, string csvPath, System.Action newSession)
        {
            EnsureBuilt();
            onNewSession = newSession;
            body.text = Compose(log, csvPath);
            canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        public static string Compose(SessionLog log, string csvPath)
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

            sb.Append("\n<color=#2BB3A3><b>CSV FILE</b></color>  (stored on this device only)\n");
            sb.Append(csvPath != null ? $"<size=80%>{csvPath}</size>\n" : "Could not be written, see the Console.\n");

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

        private void Build()
        {
            canvas = RuntimeUi.CreateCanvas("Session Summary", 150);
            canvas.transform.SetParent(transform, false);

            Image dim = RuntimeUi.Panel("Dim", canvas.transform, Dim);
            RuntimeUi.Stretch(dim.rectTransform);

            Image card = RuntimeUi.Panel("Card", canvas.transform, Slate);
            RuntimeUi.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1240, 930));
            RuntimeUi.VerticalLayout(card, 40, 16);

            var title = RuntimeUi.Label("Title", card.transform, "SESSION SUMMARY", 40, Teal,
                TextAlignmentOptions.Left, FontStyles.Bold);
            RuntimeUi.Size(title, 52);

            body = RuntimeUi.Label("Body", card.transform, "", 26, TextMain);
            body.enableAutoSizing = true;
            body.fontSizeMin = 14;
            body.fontSizeMax = 26;
            body.overflowMode = TextOverflowModes.Ellipsis;
            RuntimeUi.Size(body, 680);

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
