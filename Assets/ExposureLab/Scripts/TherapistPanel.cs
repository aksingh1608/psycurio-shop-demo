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
    /// separate from the patient view (the shop and the warm SUDS card). While it is open the shop
    /// camera draws right of it (<see cref="SplitView"/>), so it never hides the shop.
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
        private readonly List<Button> timerButtons = new();
        private TextMeshProUGUI sudsStatus;
        private Button aiToggle;
        private Button voiceToggle;
        private TextMeshProUGUI optionsStatus;
        private Image suggestionBox;
        private TextMeshProUGUI suggestionText;
        private Button applyButton;
        private Button dismissButton;
        private TooltipBox tooltip;
        private static readonly Color TooltipBg = new(0.05f, 0.08f, 0.10f, 0.97f);
        private static readonly Color Amber = new(0.89f, 0.70f, 0.25f, 1f);
        private static readonly Color SuggestionBg = new(0.30f, 0.26f, 0.14f, 1f);
        private static readonly ShopkeeperManner[] Manners =
            { ShopkeeperManner.Friendly, ShopkeeperManner.Neutral, ShopkeeperManner.Impatient };

        public bool IsOpen => panel != null && panel.gameObject.activeSelf;

        /// <summary>The shared hover help box (for tests and previews).</summary>
        public TooltipBox Tooltip => tooltip;

        /// <summary>Raised when the therapist presses "End session" (after the CSV is written).</summary>
        public event Action<SessionLog, string> EndSessionPressed;

        public void Init(ExposureModule owner)
        {
            module = owner;
            Build();
            RefreshQueueButtons();
            RefreshMannerButtons();
            module.SudsSchedule.Changed += RefreshSuds;
            module.Assistant.Changed += RefreshSuggestion;
            module.Dialogue.Changed += RefreshOptions;
            module.Voice.Changed += RefreshOptions;
            RefreshOptions();
            module.StressorsChanged += () => { RefreshQueueButtons(); RefreshMannerButtons(); };
            RefreshSuggestion();
            RefreshSuds();
            module.Logger.SessionStarted += _ => { statusLine.text = "Session running. Logging to CSV on end."; RefreshSessionInfo(); };
            RefreshSessionInfo();
            SetOpen(false);
        }

        public void SetOpen(bool open)
        {
            panel.gameObject.SetActive(open);
            toggleButton.gameObject.SetActive(!open); // the open panel has its own Hide button
            if (open) FitAboveBottomUi();
            else module.View.Restore();
        }

        private Vector2Int fittedFor;

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
                SetOpen(!IsOpen);
            if (IsOpen) RefreshLive();
        }

        // After the canvas scalers have run this frame: refit when the window size changes.
        private void LateUpdate()
        {
            if (IsOpen && fittedFor != new Vector2Int(Screen.width, Screen.height)) FitAboveBottomUi();
        }

        /// <summary>
        /// Ends the panel above any other screen UI docked to the bottom edge under it (the shop's
        /// hint bar), so the panel never covers it, at any resolution. The lab's own overlays are
        /// not counted.
        /// </summary>
        public void FitAboveBottomUi()
        {
            fittedFor = new Vector2Int(Screen.width, Screen.height);
            panel.offsetMin = new Vector2(0, RuntimeUi.BottomDockedHeight(canvas, transform, Width));

            // Split operator view: the shop camera draws right of the panel (accent bar included).
            var canvasRect = (RectTransform)canvas.transform;
            float share = canvasRect.rect.width > 0 ? Width / canvasRect.rect.width : 0f;
            Rect px = canvas.pixelRect;
            module.View.SetLeftEdge(share, px.height > 0 ? px.width / px.height : SplitView.ComposedAspect);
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
            sessionInfo.text = $"Session <b>{id}</b>  (random ID, no personal data)";
        }

        /// <summary>Sets queue pressure as the panel's buttons do (logged).</summary>
        public void SetQueue(int level)
        {
            module.SetQueue(level);
        }

        private void RefreshSuds()
        {
            int interval = module.SudsSchedule.IntervalSeconds;
            for (int i = 0; i < timerButtons.Count; i++)
                timerButtons[i].image.color = SudsScheduler.IntervalChoices[i] == interval ? Teal : SlateLight;
            sudsStatus.text = module.SudsSchedule.IsPending
                ? "<color=#E3B341>Waiting for a calm moment to ask...</color>"
                : interval > 0 ? $"Asks every {interval / 60} min at a calm moment." : "Asked after each purchase.";
        }

        private void RefreshOptions()
        {
            DialogueDirector d = module.Dialogue;
            RuntimeUi.SetButtonLabel(aiToggle, d.Enabled ? "AI dialogue: ON" : "AI dialogue: OFF");
            aiToggle.image.color = d.Enabled ? Teal : SlateLight;
            aiToggle.interactable = d.Available;
            SpokenLines v = module.Voice;
            RuntimeUi.SetButtonLabel(voiceToggle, v.Enabled ? "Voice: ON" : "Voice: OFF");
            voiceToggle.image.color = v.Enabled ? Teal : SlateLight;
            voiceToggle.interactable = v.Available;
            string ai = !d.Available ? "No API key found, using scripted lines."
                : d.Enabled ? $"AI small talk ({d.Model}), prices scripted." : "AI off: scripted lines.";
            optionsStatus.text = ai + (v.Available ? "" : "  No voice found.");
        }

        private void RefreshSuggestion()
        {
            bool open = module.Assistant.Current != null;
            suggestionBox.color = open ? SuggestionBg : SlateLight;
            suggestionText.color = open ? TextMain : TextMuted;
            suggestionText.text = module.Assistant.Describe();
            applyButton.interactable = open;
            dismissButton.interactable = open;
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
            panel.offsetMax = new Vector2(Width, 0);

            Image accent = RuntimeUi.Panel("AccentBar", panel, Teal, false);
            accent.rectTransform.anchorMin = new Vector2(1, 0);
            accent.rectTransform.anchorMax = new Vector2(1, 1);
            accent.rectTransform.pivot = new Vector2(1, 0.5f);
            accent.rectTransform.sizeDelta = new Vector2(6, 0);
            accent.rectTransform.anchoredPosition = Vector2.zero;

            content = RuntimeUi.Rect("Content", panel);
            RuntimeUi.Stretch(content, 0, 6, 0, 0);
            RuntimeUi.VerticalLayout(content, 20, 4);

            tooltip = TooltipBox.Create(canvas, panel, TooltipBg, TextMain);

            RectTransform hRow = Row(40);
            hRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var heading = RuntimeUi.Label("Heading", hRow, "THERAPIST CONTROLS", 24, Teal,
                TextAlignmentOptions.Left, FontStyles.Bold);
            RuntimeUi.Size(heading, -1, -1, 1);
            Button hide = RuntimeUi.MakeButton("HidePanel", hRow, "Hide  (T)", 17, SlateLight, TextMain, () => SetOpen(false));
            RuntimeUi.Size(hide, -1, 104, 0);
            Help(hide, "Hides this panel. The T key or the Therapist button shows it again.");
            Para("Operator view. Hover a control for help.", 15, TextMuted, 20);
            sessionInfo = Para("", 15, TextMuted, 20);

            Section("Live");
            liveInfo = Para("", 18, TextMain, 66);

            Section("SUDS");
            RectTransform askRow = Row(40);
            Help(RuntimeUi.MakeButton("AskSuds", askRow, "Ask SUDS now", 20, Teal, Color.white, () => module.SudsSchedule.RequestNow()),
                "Asks the user for a SUDS rating at the next calm moment: nothing flying, no receipt open, no wave.");
            RectTransform tRow = Row(34);
            var timerLabel = RuntimeUi.Label("TimerLabel", tRow, "Timer", 17, TextMuted);
            RuntimeUi.Size(timerLabel, -1, 60).flexibleWidth = 0;
            foreach (int seconds in SudsScheduler.IntervalChoices)
            {
                int s = seconds;
                Button b = RuntimeUi.MakeButton($"Timer{s}", tRow, s == 0 ? "Off" : $"{s / 60} min", 17,
                    SlateLight, TextMain, () => module.SudsSchedule.SetInterval(s));
                timerButtons.Add(b);
                Help(b, s == 0
                    ? "No timer. SUDS is asked after each purchase and when you press Ask SUDS now."
                    : $"Also asks for SUDS every {s / 60} min, at a calm moment.");
            }
            sudsStatus = Para("", 15, TextMuted, 20);

            Section("Suggestion");
            suggestionBox = RuntimeUi.Panel("SuggestionBox", content, SlateLight, false);
            RuntimeUi.Size(suggestionBox, 68);
            suggestionText = RuntimeUi.Label("SuggestionText", suggestionBox.transform, "", 16, TextMuted);
            RuntimeUi.Stretch(suggestionText.rectTransform, 10, 10, 6, 6);
            RectTransform gRow = Row(38);
            applyButton = RuntimeUi.MakeButton("Apply", gRow, "Apply", 19, Amber, Slate, () => module.Assistant.Apply());
            dismissButton = RuntimeUi.MakeButton("Dismiss", gRow, "Dismiss", 19, SlateLight, TextMain, () => module.Assistant.Dismiss());
            Help(applyButton, "Sets the suggested queue pressure and manner now. Logged as SuggestionApplied.");
            Help(dismissButton, "Keeps the current level and closes the suggestion. Logged as SuggestionDismissed.");
            Para("Suggestions only. Nothing changes until you apply it.", 15, TextMuted, 20);

            Section("Queue pressure");
            RectTransform qRow = Row(42);
            for (int i = 0; i <= QueueController.MaxCustomers; i++)
            {
                int level = i;
                Button b = RuntimeUi.MakeButton($"Queue{i}", qRow, i.ToString(), 28, SlateLight, TextMain,
                    () => SetQueue(level));
                queueButtons.Add(b);
                Help(b, level == 0 ? "No one waits behind the user." :
                    $"{level} customer{(level > 1 ? "s" : "")} wait{(level > 1 ? "" : "s")} in line behind the user.");
            }

            Section("Shopkeeper manner");
            RectTransform mRow = Row(40);
            foreach (ShopkeeperManner manner in Manners)
            {
                ShopkeeperManner m = manner;
                Button b = RuntimeUi.MakeButton($"Manner{m}", mRow, m.ToString(), 21, SlateLight, TextMain,
                    () => SetManner(m));
                mannerButtons.Add(b);
                Help(b, MannerHelp(m));
            }

            Section("Options");
            RectTransform oRow = Row(38);
            aiToggle = RuntimeUi.MakeButton("AiDialogue", oRow, "AI dialogue: OFF", 18, SlateLight, TextMain,
                () => module.Dialogue.SetEnabled(!module.Dialogue.Enabled));
            voiceToggle = RuntimeUi.MakeButton("Voice", oRow, "Voice: OFF", 18, SlateLight, TextMain,
                () => module.Voice.SetEnabled(!module.Voice.Enabled));
            Help(aiToggle, "Small talk written by Claude, off by default. Sends only the shop state, never SUDS, " +
                "the session ID or anything the user typed. Prices and the receipt stay scripted. " +
                "Needs ANTHROPIC_API_KEY; falls back to the scripted line after 2.5 s.");
            Help(voiceToggle, "Reads the shopkeeper's lines aloud with the system voice. Off by default; no effect on Android.");
            optionsStatus = Para("", 15, TextMuted, 20);

            Section("Session");
            RectTransform sRow = Row(44);
            Help(RuntimeUi.MakeButton("EndSession", sRow, "End session", 23, Danger, Color.white, EndSession),
                "Ends the session, saves the CSV and the chart on this device and shows the summary.");
            Help(RuntimeUi.MakeButton("NewSession", sRow, "New session", 23, SlateLight, TextMain, NewSession),
                "Saves the current session and starts a new one with a new random ID. Stressor levels stay.");
            statusLine = Para("Session running. Logging to CSV on end.", 15, TextMuted, 40);
        }

        private void Help(Component control, string text) => tooltip.Attach(control, text);

        private static string MannerHelp(ShopkeeperManner manner) => manner switch
        {
            ShopkeeperManner.Friendly => "Warm, patient lines (the core shop's texts).",
            ShopkeeperManner.Neutral => "Short, matter-of-fact lines.",
            _ => "Curt lines that hint at the waiting queue. Text only: prices and receipt stay the same.",
        };

        // Layout helpers -------------------------------------------------------

        private void Section(string title)
        {
            // A thin divider above every section title, so the blocks read as separate groups.
            Image divider = RuntimeUi.Panel("Divider", content, SlateLight, false);
            RuntimeUi.Size(divider, 1);
            var t = RuntimeUi.Label("Section", content, title.ToUpperInvariant(), 18, Teal,
                TextAlignmentOptions.Left, FontStyles.Bold);
            RuntimeUi.Size(t, 22);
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
