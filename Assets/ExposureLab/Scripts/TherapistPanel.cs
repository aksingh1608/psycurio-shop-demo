using System;
using System.Collections.Generic;
using PsyCurio.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Therapist control panel, built at runtime. Docked on the left, toggled with the
    /// "Therapist" button or the T key. Dark slate with a teal accent so it is clearly
    /// separate from the patient view (the shop and the warm SUDS card).
    /// </summary>
    public class TherapistPanel : MonoBehaviour
    {
        private const float Width = 470f;

        private static readonly Color Slate = new(0.11f, 0.15f, 0.19f, 0.97f);
        private static readonly Color SlateLight = new(0.18f, 0.23f, 0.28f, 1f);
        private static readonly Color Teal = new(0.17f, 0.70f, 0.64f, 1f);
        private static readonly Color TextMain = new(0.93f, 0.95f, 0.96f, 1f);
        private static readonly Color TextMuted = new(0.62f, 0.69f, 0.74f, 1f);
        private static readonly Color Danger = new(0.80f, 0.33f, 0.30f, 1f);

        private ExposureModule module;
        private Canvas canvas;
        private RectTransform panel;
        private Button toggleButton;
        private TextMeshProUGUI sessionInfo;
        private TextMeshProUGUI liveInfo;
        private TextMeshProUGUI statusLine;
        private RectTransform content;
        private readonly List<Button> queueButtons = new();
        private readonly List<Button> mannerButtons = new();
        private static readonly ShopkeeperManner[] Manners =
            { ShopkeeperManner.Friendly, ShopkeeperManner.Neutral, ShopkeeperManner.Impatient };

        public bool IsOpen => panel != null && panel.gameObject.activeSelf;

        /// <summary>Raised when the therapist presses "End session" (after the CSV is written).</summary>
        public event Action<SessionLog, string> EndSessionPressed;

        public void Init(ExposureModule owner)
        {
            module = owner;
            Build();
            RefreshQueueButtons();
            RefreshMannerButtons();
            module.Logger.SessionStarted += _ => { statusLine.text = "Session running. Logging to CSV on end."; RefreshSessionInfo(); };
            RefreshSessionInfo();
            SetOpen(false);
        }

        public void SetOpen(bool open)
        {
            panel.gameObject.SetActive(open);
            RuntimeUi.SetButtonLabel(toggleButton, open ? "Hide therapist panel  (T)" : "Therapist  (T)");
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
                SetOpen(!IsOpen);
            if (IsOpen) RefreshLive();
        }

        /// <summary>Updates the live block now (it also refreshes every frame while the panel is open).</summary>
        public void RefreshLive()
        {
            SessionLog log = module.Logger.Log;
            Cart cart = module.Shop.Cart; // null in the editor preview (the shop has not run Awake)
            string time = log != null ? FormatTime(log.Elapsed) : "--:--";
            string suds = "none yet";
            if (log != null && log.SudsRatings.Count > 0)
            {
                SudsEntry last = log.SudsRatings[log.SudsRatings.Count - 1];
                suds = $"<b>{last.Rating}</b> at {FormatTime(last.Time)}";
            }
            string state = log == null ? "" : log.HasEnded ? "  <color=#D9776F>(ended)</color>" : "";
            liveInfo.text =
                $"Session time   <b>{time}</b>{state}\n" +
                $"Items in cart   <b>{(cart != null ? cart.Count : 0)} / {(cart != null ? cart.Capacity : Cart.DefaultCapacity)}</b>\n" +
                $"Last SUDS   {suds}";
        }

        private void RefreshSessionInfo()
        {
            SessionLog log = module.Logger.Log;
            string id = log != null ? log.SessionId.Substring(0, 8) : "-";
            sessionInfo.text = $"Session <b>{id}</b>   (random ID, no personal data)";
        }

        /// <summary>Sets queue pressure as the panel's buttons do (logged).</summary>
        public void SetQueue(int level)
        {
            module.Queue.SetLevel(level);
            module.Logger.SetStressor(SessionLogger.QueueStressor, module.Queue.Level.ToString());
            RefreshQueueButtons();
        }

        private void RefreshQueueButtons()
        {
            for (int i = 0; i < queueButtons.Count; i++)
                queueButtons[i].image.color = i == module.Queue.Level ? Teal : SlateLight;
        }

        /// <summary>Sets the shopkeeper manner as the panel's buttons do (logged).</summary>
        public void SetManner(ShopkeeperManner manner)
        {
            module.SetManner(manner);
            RefreshMannerButtons();
        }

        private void RefreshMannerButtons()
        {
            for (int i = 0; i < mannerButtons.Count; i++)
                mannerButtons[i].image.color = Manners[i] == module.Manner ? Teal : SlateLight;
        }

        private void EndSession()
        {
            SessionLog log = module.Logger.Log;
            if (log == null || log.HasEnded)
            {
                statusLine.text = "Session already ended. Press \"New session\" to start another.";
                return;
            }
            string path = module.Logger.EndSession();
            statusLine.text = path != null
                ? "Session ended. CSV saved:\n<size=18>" + path + "</size>"
                : "<color=#D9776F>Session ended, but the CSV could not be written (see Console).</color>";
            EndSessionPressed?.Invoke(log, path);
        }

        private void NewSession()
        {
            module.StartNewSession();
        }

        private void Build()
        {
            canvas = RuntimeUi.CreateCanvas("Therapist Panel", 100);
            canvas.transform.SetParent(transform, false);

            toggleButton = RuntimeUi.MakeButton("TherapistToggle", canvas.transform, "Therapist  (T)", 24, Slate, Teal,
                () => SetOpen(!IsOpen));
            RuntimeUi.Place((RectTransform)toggleButton.transform, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(16, -16), new Vector2(380, 56));

            Image bg = RuntimeUi.Panel("Panel", canvas.transform, Slate);
            panel = bg.rectTransform;
            panel.anchorMin = new Vector2(0, 0);
            panel.anchorMax = new Vector2(0, 1);
            panel.pivot = new Vector2(0, 0.5f);
            panel.offsetMin = new Vector2(0, 0);
            panel.offsetMax = new Vector2(Width, -84);

            Image accent = RuntimeUi.Panel("AccentBar", panel, Teal, false);
            accent.rectTransform.anchorMin = new Vector2(1, 0);
            accent.rectTransform.anchorMax = new Vector2(1, 1);
            accent.rectTransform.pivot = new Vector2(1, 0.5f);
            accent.rectTransform.sizeDelta = new Vector2(6, 0);
            accent.rectTransform.anchoredPosition = Vector2.zero;

            content = RuntimeUi.Rect("Content", panel);
            RuntimeUi.Stretch(content, 0, 6, 0, 0);
            RuntimeUi.VerticalLayout(content, 24, 10);

            Heading("THERAPIST CONTROLS", 30, Teal);
            Para("Operator view for the session. In a VR setup this would run on the therapist's screen, not in the headset.",
                19, TextMuted, 76);
            sessionInfo = Para("", 20, TextMuted, 52);

            Section("Live");
            liveInfo = Para("", 24, TextMain, 100);

            Section("Queue pressure");
            Para("Customers waiting in line near the counter.", 19, TextMuted, 28);
            RectTransform qRow = Row(64);
            for (int i = 0; i <= QueueController.MaxCustomers; i++)
            {
                int level = i;
                Button b = RuntimeUi.MakeButton($"Queue{i}", qRow, i.ToString(), 30, SlateLight, TextMain,
                    () => SetQueue(level));
                queueButtons.Add(b);
            }

            Section("Shopkeeper manner");
            Para("Changes what the shopkeeper says (greeting, full counter, receipt, goodbye). Text only.",
                19, TextMuted, 52);
            RectTransform mRow = Row(64);
            foreach (ShopkeeperManner manner in Manners)
            {
                ShopkeeperManner m = manner;
                mannerButtons.Add(RuntimeUi.MakeButton($"Manner{m}", mRow, m.ToString(), 22, SlateLight, TextMain,
                    () => SetManner(m)));
            }

            Section("Session");
            RectTransform sRow = Row(64);
            RuntimeUi.MakeButton("EndSession", sRow, "End session", 24, Danger, Color.white, EndSession);
            RuntimeUi.MakeButton("NewSession", sRow, "New session", 24, SlateLight, TextMain, NewSession);
            statusLine = Para("Session running. Logging to CSV on end.", 19, TextMuted, 76);
        }

        // Layout helpers -------------------------------------------------------

        private void Heading(string text, float size, Color color)
        {
            var t = RuntimeUi.Label("Heading", content, text, size, color, TextAlignmentOptions.Left, FontStyles.Bold);
            RuntimeUi.Size(t, size + 12);
        }

        private void Section(string title)
        {
            var spacer = RuntimeUi.Rect("Spacer", content);
            RuntimeUi.Size(spacer, 6);
            var t = RuntimeUi.Label("Section", content, title.ToUpperInvariant(), 20, Teal,
                TextAlignmentOptions.Left, FontStyles.Bold);
            RuntimeUi.Size(t, 28);
        }

        private TextMeshProUGUI Para(string text, float size, Color color, float height)
        {
            var t = RuntimeUi.Label("Text", content, text, size, color);
            RuntimeUi.Size(t, height);
            return t;
        }

        private RectTransform Row(float height)
        {
            RectTransform row = RuntimeUi.Rect("Row", content);
            RuntimeUi.Size(row, height);
            RuntimeUi.HorizontalLayout(row, 10);
            return row;
        }

        private static string FormatTime(double seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt((float)seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
