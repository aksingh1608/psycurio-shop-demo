using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// SUDS (Subjective Units of Distress) rating overlay, built at runtime. Asks
    /// "How tense do you feel right now?" on a 0 to 100 scale in steps of 5. Submit stays
    /// disabled until the slider has been touched, so a rating is never sent by accident
    /// and the starting position does not count as an answer.
    /// </summary>
    public class SudsPrompt : MonoBehaviour
    {
        private const int Step = 5;

        private static readonly Color Dim = new(0f, 0f, 0f, 0.6f);
        private static readonly Color Card = new(0.98f, 0.97f, 0.94f, 1f);
        private static readonly Color Ink = new(0.13f, 0.14f, 0.16f, 1f);
        private static readonly Color Muted = new(0.38f, 0.40f, 0.43f, 1f);
        private static readonly Color Track = new(0.82f, 0.82f, 0.80f, 1f);
        private static readonly Color Accent = new(0.20f, 0.45f, 0.75f, 1f);

        private Canvas canvas;
        private Slider slider;
        private TextMeshProUGUI valueLabel;
        private TextMeshProUGUI hintLabel;
        private Button submitButton;
        private bool touched;
        private Action<int> onSubmit;

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        /// <summary>Builds the overlay once (hidden). Called by Show; the editor preview calls it directly.</summary>
        public void EnsureBuilt()
        {
            if (canvas == null) Build();
        }

        /// <summary>Shows the prompt; the callback receives the rating (0 to 100).</summary>
        public void Show(Action<int> submitted)
        {
            EnsureBuilt();
            onSubmit = submitted;
            touched = false;
            slider.SetValueWithoutNotify(50 / Step);
            valueLabel.text = "–";
            hintLabel.text = "Click or drag the slider, then press Submit.";
            submitButton.interactable = false;
            canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        private int Rating => Mathf.RoundToInt(slider.value) * Step;

        private void MarkTouched()
        {
            touched = true;
            valueLabel.text = Rating.ToString();
            hintLabel.text = "Press Submit when this matches how you feel.";
            submitButton.interactable = true;
        }

        private void Submit()
        {
            if (!touched) return;
            int rating = Rating;
            Action<int> callback = onSubmit;
            onSubmit = null;
            Hide();
            callback?.Invoke(rating);
        }

        private void Build()
        {
            canvas = RuntimeUi.CreateCanvas("SUDS Prompt", 200);
            canvas.transform.SetParent(transform, false);

            Image dim = RuntimeUi.Panel("Dim", canvas.transform, Dim);
            RuntimeUi.Stretch(dim.rectTransform);

            Image card = RuntimeUi.Panel("Card", canvas.transform, Card);
            RuntimeUi.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1000, 620));
            RuntimeUi.VerticalLayout(card, 48, 18, TextAnchor.UpperCenter);

            var title = RuntimeUi.Label("Question", card.transform, "How tense do you feel right now?",
                50, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUi.Size(title, 70);

            hintLabel = RuntimeUi.Label("Hint", card.transform, "", 28, Muted, TextAlignmentOptions.Center);
            RuntimeUi.Size(hintLabel, 40);

            valueLabel = RuntimeUi.Label("Value", card.transform, "–", 96, Accent,
                TextAlignmentOptions.Center, FontStyles.Bold);
            RuntimeUi.Size(valueLabel, 120);

            slider = RuntimeUi.MakeSlider("Slider", card.transform, Track, Accent, Ink);
            slider.minValue = 0;
            slider.maxValue = 100 / Step;
            slider.wholeNumbers = true;
            RuntimeUi.Size(slider, 64);
            slider.onValueChanged.AddListener(_ => MarkTouched());
            slider.gameObject.AddComponent<PointerDownRelay>().Pressed += MarkTouched;

            RectTransform anchors = RuntimeUi.Rect("Anchors", card.transform);
            RuntimeUi.Size(anchors, 44);
            var row = RuntimeUi.HorizontalLayout(anchors, 0);
            row.childForceExpandWidth = true;
            RuntimeUi.Label("Calm", anchors, "0 = calm", 30, Ink, TextAlignmentOptions.Left);
            RuntimeUi.Label("Extreme", anchors, "100 = extreme tension", 30, Ink, TextAlignmentOptions.Right);

            RectTransform buttonRow = RuntimeUi.Rect("ButtonRow", card.transform);
            RuntimeUi.Size(buttonRow, 96);
            var buttonLayout = buttonRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            buttonLayout.childAlignment = TextAnchor.MiddleCenter;
            buttonLayout.childControlWidth = true;
            buttonLayout.childControlHeight = true;
            buttonLayout.childForceExpandWidth = false;
            buttonLayout.childForceExpandHeight = false;
            buttonLayout.padding = new RectOffset(0, 0, 12, 0);

            submitButton = RuntimeUi.MakeButton("Submit", buttonRow, "Submit", 38, Accent, Color.white, Submit);
            RuntimeUi.Size(submitButton, 80, 340);

            canvas.gameObject.SetActive(false);
        }
    }
}
