using System;
using System.Collections.Generic;
using System.IO;
using PsyCurio.Shop;
using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Thin Unity wrapper around <see cref="SessionLog"/>: listens to the shop's events, keeps the
    /// current stressor levels across sessions and writes the CSV when a session ends or the
    /// application quits. Files stay on this device; nothing is sent over the network.
    /// </summary>
    public class SessionLogger : MonoBehaviour
    {
        public const string QueueStressor = "queue";
        public const string MannerStressor = "manner";

        private readonly Dictionary<string, string> stressors = new();
        private ShopManager shop;

        public SessionLog Log { get; private set; }
        public string LastCsvPath { get; private set; }

        /// <summary>Folder the CSV files are written to.</summary>
        public static string SessionsFolder => Path.Combine(Application.persistentDataPath, "sessions");

        public event Action<SessionLog> SessionStarted;
        /// <summary>The session is about to end: last chance to add events to its log.</summary>
        public event Action<SessionLog> SessionEnding;
        /// <summary>Ended log and the CSV path (null if writing failed).</summary>
        public event Action<SessionLog, string> SessionEnded;
        public event Action<int> SudsRecorded;

        public void Bind(ShopManager newShop)
        {
            if (shop != null)
            {
                shop.ItemAdded -= OnItemAdded;
                shop.ItemRemoved -= OnItemRemoved;
                shop.CartCleared -= OnCleared;
                shop.CheckoutOpened -= OnCheckoutOpened;
                shop.CheckoutConfirmed -= OnCheckoutConfirmed;
                shop.CheckoutCancelled -= OnCheckoutCancelled;
            }
            shop = newShop;
            if (shop == null) return;
            shop.ItemAdded += OnItemAdded;
            shop.ItemRemoved += OnItemRemoved;
            shop.CartCleared += OnCleared;
            shop.CheckoutOpened += OnCheckoutOpened;
            shop.CheckoutConfirmed += OnCheckoutConfirmed;
            shop.CheckoutCancelled += OnCheckoutCancelled;
        }

        private void OnDestroy() => Bind(null);

        /// <summary>Starts a fresh session with a new random ID. Ends the current one first.</summary>
        public void BeginSession()
        {
            if (Log != null && !Log.HasEnded) EndSession();

            Log = new SessionLog(() => Time.realtimeSinceStartupAsDouble);
            foreach (var kv in stressors) Log.SetInitialStressor(kv.Key, kv.Value);
            Log.Start();
            LastCsvPath = null;
            SessionStarted?.Invoke(Log);
        }

        /// <summary>Ends the session and writes the CSV. Returns the file path, or null on failure.</summary>
        public string EndSession()
        {
            if (Log == null || Log.HasEnded) return LastCsvPath;
            SessionEnding?.Invoke(Log);
            Log.End();
            try
            {
                LastCsvPath = Log.WriteCsv(SessionsFolder);
                Debug.Log($"[SessionLogger] Session {Log.SessionId} saved to {LastCsvPath}");
            }
            catch (Exception e)
            {
                LastCsvPath = null;
                Debug.LogError($"[SessionLogger] Could not write session CSV: {e.Message}");
            }
            SessionEnded?.Invoke(Log, LastCsvPath);
            return LastCsvPath;
        }

        public bool IsRunning => Log != null && !Log.HasEnded;

        public string GetStressor(string name) =>
            stressors.TryGetValue(name, out string value) ? value : null;

        /// <summary>Sets a stressor level; logged as StressorChanged while a session runs.</summary>
        public void SetStressor(string name, string value)
        {
            stressors[name] = value;
            if (IsRunning) Log.LogStressor(name, value);
        }

        public void RecordSuds(int rating, string trigger = null)
        {
            if (!IsRunning) return;
            Log.LogSuds(rating, trigger);
            SudsRecorded?.Invoke(rating);
        }

        private void OnApplicationQuit()
        {
            if (IsRunning) EndSession();
        }

        private void OnItemAdded(CartItem item) => Log?.LogItemAdded(item.Name, item.Price);
        private void OnItemRemoved(CartItem item, int index) => Log?.LogItemRemoved(item.Name, index);
        private void OnCleared(int count) => Log?.LogCartReset(count);
        // automatic: the shop opened the receipt itself because the counter filled up.
        private void OnCheckoutOpened(bool automatic) => Log?.LogCheckoutOpened(shop.Cart.Count, automatic);
        private void OnCheckoutConfirmed(CartSnapshot snapshot) => Log?.LogCheckoutConfirmed(snapshot);
        private void OnCheckoutCancelled() => Log?.LogCheckoutCancelled();
    }
}
