using System;
using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Connects the <see cref="GradedExposureEngine"/> to the session: every SUDS rating goes in,
    /// a suggestion is shown to the therapist with its reason, and only the therapist applies or
    /// dismisses it. Nothing changes automatically. Shown, applied and dismissed are logged.
    /// </summary>
    public class ExposureAssistant : MonoBehaviour
    {
        private ExposureModule module;

        public GradedExposureEngine Engine { get; private set; }
        public Suggestion Current => Engine?.Current;

        public event Action Changed;

        public void Init(ExposureModule owner)
        {
            module = owner;
            Engine = new GradedExposureEngine(module.Rules);
            SyncLevel();
            module.StressorsChanged += () => { SyncLevel(); Changed?.Invoke(); };
            module.Logger.SudsRecorded += OnRating;
            module.Logger.SessionStarted += _ =>
            {
                Engine.SetLevel(-1); // a new session starts counting afresh
                SyncLevel();
                Changed?.Invoke();
            };
        }

        private void SyncLevel() => Engine.SetStressors(module.QueueLevel, module.Manner);

        private void OnRating(int rating)
        {
            Suggestion s = Engine.AddRating(rating);
            if (s != null) module.Logger.Log?.LogSuggestion(SessionEventType.SuggestionShown, s.LogDetail);
            Changed?.Invoke();
        }

        /// <summary>Sets the suggested stressor levels (logged as stressor changes) and closes the suggestion.</summary>
        public void Apply()
        {
            Suggestion s = Current;
            if (s == null) return;
            module.Logger.Log?.LogSuggestion(SessionEventType.SuggestionApplied, s.LogDetail);
            Engine.Dismiss();
            module.SetQueue(s.Target.queue);
            module.SetManner(s.Target.manner);
            Changed?.Invoke();
        }

        public void Dismiss()
        {
            Suggestion s = Current;
            if (s == null) return;
            module.Logger.Log?.LogSuggestion(SessionEventType.SuggestionDismissed, s.LogDetail);
            Engine.Dismiss();
            Changed?.Invoke();
        }

        /// <summary>Panel text: the suggestion with its reason, or why there is none yet.</summary>
        public string Describe()
        {
            if (Current != null) return Current.Reason;
            if (Engine.Level < 0) return "Current setting is not on the ladder, so there are no suggestions.";
            int have = Engine.RatingsAtLevel.Count, need = Engine.Rules.Window;
            return have < need
                ? $"No suggestion yet: {have} of {need} SUDS at {Engine.Rules.Ladder[Engine.Level].Label} for a step up. " +
                  $"Any SUDS above {Engine.Rules.High} suggests a step down at once."
                : "No suggestion: recent SUDS are in the working range.";
        }
    }
}
