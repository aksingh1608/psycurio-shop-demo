using System;
using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// SUDS ratings outside the checkout: on the therapist's request ("Ask SUDS now") or on an
    /// optional timer (off by default). The prompt waits for the next calm moment: the shop idle
    /// (nothing flying, no receipt question, no wave) and no other lab overlay open.
    /// </summary>
    public class SudsScheduler : MonoBehaviour
    {
        /// <summary>Timer choices in seconds; 0 = off.</summary>
        public static readonly int[] IntervalChoices = { 0, 60, 120, 180 };

        private ExposureModule module;
        private float sinceLastPrompt;
        private string pendingTrigger;

        public bool IsPending => pendingTrigger != null;
        /// <summary>Seconds between automatic prompts; 0 = off (the default).</summary>
        public int IntervalSeconds { get; private set; }

        public event Action Changed;

        public void Init(ExposureModule owner)
        {
            module = owner;
            // Any rating (also the one at checkout) restarts the timer and answers a pending request.
            module.Logger.SudsRecorded += _ => { sinceLastPrompt = 0f; pendingTrigger = null; Changed?.Invoke(); };
            module.Logger.SessionStarted += _ => { sinceLastPrompt = 0f; pendingTrigger = null; Changed?.Invoke(); };
        }

        /// <summary>Asks for a rating at the next calm moment.</summary>
        public void RequestNow() => Request("therapist");

        public void SetInterval(int seconds)
        {
            IntervalSeconds = Mathf.Max(0, seconds);
            sinceLastPrompt = 0f;
            Changed?.Invoke();
        }

        private void Request(string trigger)
        {
            if (module == null || !module.Logger.IsRunning || IsPending) return;
            pendingTrigger = trigger;
            module.Logger.Log.LogSudsRequested(trigger);
            Changed?.Invoke();
        }

        private void Update()
        {
            if (module == null || !module.Logger.IsRunning) return;

            if (IntervalSeconds > 0 && !IsPending && !module.Suds.IsOpen)
            {
                sinceLastPrompt += Time.unscaledDeltaTime;
                if (sinceLastPrompt >= IntervalSeconds) Request("timer");
            }

            if (IsPending && IsCalmMoment()) Show();
        }

        private bool IsCalmMoment() =>
            module.Shop != null && module.Shop.IsIdle && !module.Suds.IsOpen &&
            (module.Summary == null || !module.Summary.IsOpen);

        private void Show()
        {
            string trigger = pendingTrigger;
            pendingTrigger = null;
            sinceLastPrompt = 0f;
            Changed?.Invoke();
            module.Suds.Show(rating => module.Logger.RecordSuds(rating, trigger));
        }
    }
}
