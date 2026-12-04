using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PsyCurio.Shop;

namespace PsyCurio.ExposureLab
{
    public enum SessionEventType
    {
        SessionStart,
        ItemAdded,
        ItemRemoved,
        CartReset,
        CheckoutOpened,
        CheckoutConfirmed,
        CheckoutCancelled,
        StressorChanged,
        SudsRating,
        SessionEnd,
        SudsRequested,
        SuggestionShown,
        SuggestionApplied,
        SuggestionDismissed,
        ShopkeeperLine,
        SettingChanged,
        AttentionDwell
    }

    /// <summary>One logged event. Time is seconds since the session started.</summary>
    public sealed class SessionEvent
    {
        public double Time { get; }
        public SessionEventType Type { get; }
        public string Detail { get; }
        /// <summary>Stressor levels active when the event happened, e.g. "queue=2;manner=Neutral".</summary>
        public string Stressors { get; }

        public SessionEvent(double time, SessionEventType type, string detail, string stressors)
        {
            Time = time;
            Type = type;
            Detail = detail ?? string.Empty;
            Stressors = stressors ?? string.Empty;
        }
    }

    public readonly struct SudsEntry
    {
        public readonly double Time;
        public readonly int Rating;
        public readonly string Stressors;

        public SudsEntry(double time, int rating, string stressors)
        {
            Time = time;
            Rating = rating;
            Stressors = stressors;
        }
    }

    public readonly struct PurchaseEntry
    {
        public readonly double Time;
        public readonly CartSnapshot Snapshot;

        public PurchaseEntry(double time, CartSnapshot snapshot)
        {
            Time = time;
            Snapshot = snapshot;
        }
    }

    /// <summary>
    /// Records what happens during one exposure session. Plain C# so it can be tested.
    /// Privacy by design: the only identifier is a random session ID; no names or personal data.
    /// </summary>
    public sealed class SessionLog
    {
        public const string CsvHeader = "session_id,time_s,event,detail,stressors";

        private readonly Func<double> clock;
        private readonly double startClock;
        private readonly List<SessionEvent> events = new List<SessionEvent>();
        private readonly List<SudsEntry> suds = new List<SudsEntry>();
        private readonly List<PurchaseEntry> purchases = new List<PurchaseEntry>();
        private readonly List<double> hesitations = new List<double>();
        private readonly SortedDictionary<string, string> stressors =
            new SortedDictionary<string, string>(StringComparer.Ordinal);

        private double lastCartChange;

        /// <param name="clock">Monotonic time source in seconds (injected for tests).</param>
        /// <param name="sessionId">Optional fixed ID; a random GUID is used when null.</param>
        /// <param name="startedUtc">Wall clock start, only used for display and the file.</param>
        public SessionLog(Func<double> clock, string sessionId = null, DateTime? startedUtc = null)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            startClock = clock();
            SessionId = sessionId ?? Guid.NewGuid().ToString("N");
            StartedUtc = startedUtc ?? DateTime.UtcNow;
        }

        public string SessionId { get; }
        public DateTime StartedUtc { get; }
        public bool HasStarted { get; private set; }
        public bool HasEnded { get; private set; }

        public IReadOnlyList<SessionEvent> Events => events;
        public IReadOnlyList<SudsEntry> SudsRatings => suds;
        public IReadOnlyList<PurchaseEntry> Purchases => purchases;
        /// <summary>Seconds between the last cart change and each opening of the checkout.</summary>
        public IReadOnlyList<double> Hesitations => hesitations;

        /// <summary>Seconds since the session started (frozen at the end once ended).</summary>
        public double Elapsed => HasEnded && events.Count > 0 ? events[events.Count - 1].Time : Now;

        private double Now => Math.Max(0, clock() - startClock);

        public string StressorSummary
        {
            get
            {
                var sb = new StringBuilder();
                foreach (var kv in stressors)
                {
                    if (sb.Length > 0) sb.Append(';');
                    sb.Append(kv.Key).Append('=').Append(kv.Value);
                }
                return sb.ToString();
            }
        }

        public string GetStressor(string name) =>
            stressors.TryGetValue(name, out string value) ? value : null;

        /// <summary>Sets a stressor level without logging, for the levels active before the session starts.</summary>
        public void SetInitialStressor(string name, string value)
        {
            if (HasStarted) throw new InvalidOperationException("Use LogStressor once the session has started.");
            stressors[name] = value;
        }

        public void Start()
        {
            if (HasStarted) return;
            HasStarted = true;
            lastCartChange = Now;
            Record(SessionEventType.SessionStart, string.Empty);
        }

        public void End()
        {
            if (!HasStarted || HasEnded) return;
            Record(SessionEventType.SessionEnd,
                $"duration_s={Format(Now)};purchases={purchases.Count};suds_ratings={suds.Count}");
            HasEnded = true;
        }

        public void LogItemAdded(string name, decimal price)
        {
            lastCartChange = Now;
            Record(SessionEventType.ItemAdded, $"item={name};price={price.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        public void LogItemRemoved(string name, int slot)
        {
            lastCartChange = Now;
            Record(SessionEventType.ItemRemoved, $"item={name};slot={slot}");
        }

        public void LogCartReset(int itemsRemoved)
        {
            lastCartChange = Now;
            Record(SessionEventType.CartReset, $"items_removed={itemsRemoved}");
        }

        /// <summary>Logs the checkout opening and returns the hesitation in seconds.</summary>
        /// <param name="automatic">True when the shop opened it (full counter): no user decision,
        /// so it is logged as opened=auto and left out of <see cref="Hesitations"/>.</param>
        public double LogCheckoutOpened(int itemCount, bool automatic = false)
        {
            double hesitation = Math.Max(0, Now - lastCartChange);
            if (automatic)
            {
                Record(SessionEventType.CheckoutOpened, $"items={itemCount};opened=auto");
                return hesitation;
            }
            hesitations.Add(hesitation);
            Record(SessionEventType.CheckoutOpened, $"items={itemCount};hesitation_s={Format(hesitation)}");
            return hesitation;
        }

        public void LogCheckoutConfirmed(CartSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            lastCartChange = Now;
            purchases.Add(new PurchaseEntry(Now, snapshot));
            var items = new StringBuilder();
            foreach (CartLine line in snapshot.Lines)
            {
                if (items.Length > 0) items.Append('|');
                items.Append(line.Quantity).Append("x ").Append(line.Name);
            }
            Record(SessionEventType.CheckoutConfirmed,
                $"items={items};total={snapshot.Total.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        public void LogCheckoutCancelled() => Record(SessionEventType.CheckoutCancelled, string.Empty);

        public void LogStressor(string name, string value)
        {
            stressors.TryGetValue(name, out string old);
            if (old == value) return;
            stressors[name] = value;
            Record(SessionEventType.StressorChanged, $"{name}={value};previous={old ?? "none"}");
        }

        /// <param name="trigger">What asked for the rating: checkout, therapist or timer (optional).</param>
        public void LogSuds(int rating, string trigger = null)
        {
            if (rating < 0 || rating > 100) throw new ArgumentOutOfRangeException(nameof(rating));
            suds.Add(new SudsEntry(Now, rating, StressorSummary));
            Record(SessionEventType.SudsRating,
                string.IsNullOrEmpty(trigger) ? $"rating={rating}" : $"rating={rating};trigger={trigger}");
        }

        /// <summary>A rating was requested outside the checkout; the prompt follows at a calm moment.</summary>
        public void LogSudsRequested(string trigger) => Record(SessionEventType.SudsRequested, $"trigger={trigger}");

        public void LogSuggestion(SessionEventType type, string detail)
        {
            if (type != SessionEventType.SuggestionShown && type != SessionEventType.SuggestionApplied &&
                type != SessionEventType.SuggestionDismissed)
                throw new ArgumentException("Not a suggestion event.", nameof(type));
            Record(type, detail);
        }

        /// <summary>Which kind of line the shopkeeper said and its source (ai or script); never the text.</summary>
        public void LogShopkeeperLine(string kind, string source) =>
            Record(SessionEventType.ShopkeeperLine, $"kind={kind};source={source}");

        /// <summary>Exploratory hover dwell time of one region (see AttentionTally.Detail).</summary>
        public void LogAttention(string detail) => Record(SessionEventType.AttentionDwell, detail);

        /// <summary>A lab option changed, e.g. ai_dialogue=on.</summary>
        public void LogSetting(string name, string value) => Record(SessionEventType.SettingChanged, $"{name}={value}");

        public string ToCsv()
        {
            var sb = new StringBuilder();
            sb.Append(CsvHeader).Append('\n');
            foreach (SessionEvent e in events)
            {
                sb.Append(CsvEscape(SessionId)).Append(',')
                  .Append(Format(e.Time)).Append(',')
                  .Append(e.Type.ToString()).Append(',')
                  .Append(CsvEscape(e.Detail)).Append(',')
                  .Append(CsvEscape(e.Stressors)).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Writes the CSV into the given folder and returns the full file path.</summary>
        public string WriteCsv(string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"session_{SessionId}.csv");
            File.WriteAllText(path, ToCsv(), new UTF8Encoding(false));
            return path;
        }

        /// <summary>RFC 4180 style: quote fields containing comma, quote or line break; double inner quotes.</summary>
        public static string CsvEscape(string field)
        {
            if (string.IsNullOrEmpty(field)) return string.Empty;
            bool needsQuotes = field.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
            if (!needsQuotes) return field;
            return "\"" + field.Replace("\"", "\"\"") + "\"";
        }

        public static string Format(double seconds) =>
            seconds.ToString("0.00", CultureInfo.InvariantCulture);

        private void Record(SessionEventType type, string detail)
        {
            if (HasEnded) return;
            events.Add(new SessionEvent(Now, type, detail, StressorSummary));
        }
    }
}
