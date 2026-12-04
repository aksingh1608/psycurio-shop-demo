using System;

namespace PsyCurio.Shop
{
    /// <summary>
    /// What the shop is busy with right now, for a layer on top of the shop that wants to act
    /// only at a quiet moment, and everything the shopkeeper says. The shop itself does not read it.
    /// </summary>
    public sealed class ShopActivity
    {
        private int itemsInFlight;

        public int ItemsInFlight => itemsInFlight;

        /// <summary>Raised with the full text each time the shopkeeper says something.</summary>
        public event Action<string> Spoke;

        public void FlightStarted() => itemsInFlight++;

        public void FlightEnded()
        {
            if (itemsInFlight > 0) itemsInFlight--;
        }

        public void ReportSpoken(string text)
        {
            if (!string.IsNullOrEmpty(text)) Spoke?.Invoke(text);
        }

        /// <summary>Idle: browsing (no receipt question open), nothing flying to the counter, no
        /// checkout gate running and the shopkeeper not in the middle of a gesture.</summary>
        public static bool IsIdle(CheckoutState state, int itemsInFlight, bool gateRunning, bool gesturing) =>
            state == CheckoutState.Shopping && itemsInFlight == 0 && !gateRunning && !gesturing;

        public bool IsIdle(CheckoutState state, bool gateRunning, bool gesturing) =>
            IsIdle(state, itemsInFlight, gateRunning, gesturing);
    }
}
