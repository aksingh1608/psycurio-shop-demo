using System;
using System.Collections.Generic;
using System.Linq;

namespace PsyCurio.ExposureLab
{
    /// <summary>One rung of the intensity ladder: queue length and shopkeeper manner.</summary>
    [Serializable]
    public struct LadderStep
    {
        public int queue;
        public ShopkeeperManner manner;

        public LadderStep(int queue, ShopkeeperManner manner)
        {
            this.queue = queue;
            this.manner = manner;
        }

        public string Label => $"queue {queue}, {manner}";
    }

    /// <summary>
    /// Thresholds and ladder for the graded exposure suggestions. The defaults are placeholders
    /// for the prototype, not clinically validated values; a therapist would set their own.
    /// </summary>
    public sealed class SuggestionRules
    {
        public int Low { get; }
        public int High { get; }
        public int Window { get; }
        public IReadOnlyList<LadderStep> Ladder { get; }

        public SuggestionRules(int low, int high, int window, IEnumerable<LadderStep> ladder)
        {
            if (low < 0 || high > 100 || low >= high) throw new ArgumentException("Need 0 <= low < high <= 100.");
            if (window < 1) throw new ArgumentException("The window needs at least one rating.", nameof(window));
            Ladder = (ladder ?? throw new ArgumentNullException(nameof(ladder))).ToArray();
            if (Ladder.Count == 0) throw new ArgumentException("The ladder needs at least one step.", nameof(ladder));
            Low = low;
            High = high;
            Window = window;
        }

        /// <summary>Queue 0 to 3 with a friendly shopkeeper, then Neutral and Impatient at queue 3.</summary>
        public static LadderStep[] DefaultLadder() => new[]
        {
            new LadderStep(0, ShopkeeperManner.Friendly),
            new LadderStep(1, ShopkeeperManner.Friendly),
            new LadderStep(2, ShopkeeperManner.Friendly),
            new LadderStep(3, ShopkeeperManner.Friendly),
            new LadderStep(3, ShopkeeperManner.Neutral),
            new LadderStep(3, ShopkeeperManner.Impatient),
        };

        /// <summary>Placeholder defaults: low 30, high 70, window 3.</summary>
        public static SuggestionRules Default => new SuggestionRules(30, 70, 3, DefaultLadder());

        /// <summary>Ladder index of these stressor levels, or -1 when the combination is not on the ladder.</summary>
        public int IndexOf(int queue, ShopkeeperManner manner)
        {
            for (int i = 0; i < Ladder.Count; i++)
                if (Ladder[i].queue == queue && Ladder[i].manner == manner) return i;
            return -1;
        }
    }

    public enum SuggestionDirection { StepUp, StepDown }

    public sealed class Suggestion
    {
        public SuggestionDirection Direction { get; }
        public int FromLevel { get; }
        public int ToLevel { get; }
        public LadderStep Target { get; }
        public string Reason { get; }

        public Suggestion(SuggestionDirection direction, int fromLevel, int toLevel, LadderStep target, string reason)
        {
            Direction = direction;
            FromLevel = fromLevel;
            ToLevel = toLevel;
            Target = target;
            Reason = reason;
        }

        /// <summary>Compact form for the log, e.g. "direction=StepUp;from=2;to=3;target=queue 3, Friendly".</summary>
        public string LogDetail => $"direction={Direction};from={FromLevel};to={ToLevel};target={Target.Label}";
    }

    /// <summary>
    /// Suggests the next step of a graded exposure from the SUDS ratings at the current ladder
    /// level. It only suggests; the therapist applies or dismisses. Rules:
    /// safety first, any single rating above High suggests one step down at once (priority);
    /// one step up needs <see cref="SuggestionRules.Window"/> ratings at the current level, the
    /// last Window all below Low; never past either end of the ladder; ratings reset when the
    /// level changes.
    /// Plain C# so it can be tested.
    /// </summary>
    public sealed class GradedExposureEngine
    {
        private readonly List<int> ratings = new List<int>();

        public GradedExposureEngine(SuggestionRules rules)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public SuggestionRules Rules { get; }
        /// <summary>Current ladder index; -1 when the stressors are set to a combination off the ladder.</summary>
        public int Level { get; private set; }
        public IReadOnlyList<int> RatingsAtLevel => ratings;
        /// <summary>The open suggestion, or null.</summary>
        public Suggestion Current { get; private set; }

        /// <summary>Moves to a ladder index (or -1). A change clears the ratings and the open suggestion.</summary>
        public void SetLevel(int level)
        {
            if (level < -1 || level >= Rules.Ladder.Count) throw new ArgumentOutOfRangeException(nameof(level));
            if (level == Level) return;
            Level = level;
            ratings.Clear();
            Current = null;
        }

        public void SetStressors(int queue, ShopkeeperManner manner) => SetLevel(Rules.IndexOf(queue, manner));

        /// <summary>Adds a rating at the current level and returns the resulting suggestion (or null).</summary>
        public Suggestion AddRating(int rating)
        {
            if (rating < 0 || rating > 100) throw new ArgumentOutOfRangeException(nameof(rating));
            if (Level < 0) return Current = null;
            ratings.Add(rating);
            return Current = Evaluate(Rules, Level, ratings);
        }

        /// <summary>Closes the open suggestion; the next rating is evaluated afresh.</summary>
        public void Dismiss() => Current = null;

        public static Suggestion Evaluate(SuggestionRules rules, int level, IReadOnlyList<int> ratingsAtLevel)
        {
            if (level < 0 || level >= rules.Ladder.Count) return null;
            if (ratingsAtLevel.Count == 0) return null;

            int latest = ratingsAtLevel[ratingsAtLevel.Count - 1];
            if (latest > rules.High)
            {
                if (level == 0) return null;
                LadderStep down = rules.Ladder[level - 1];
                return new Suggestion(SuggestionDirection.StepDown, level, level - 1, down,
                    $"Latest SUDS {latest} is above {rules.High}. Suggest one step down: {down.Label}.");
            }

            if (ratingsAtLevel.Count < rules.Window) return null;
            IEnumerable<int> recent = ratingsAtLevel.Skip(ratingsAtLevel.Count - rules.Window).ToArray();
            if (recent.All(r => r < rules.Low))
            {
                if (level == rules.Ladder.Count - 1) return null;
                LadderStep up = rules.Ladder[level + 1];
                return new Suggestion(SuggestionDirection.StepUp, level, level + 1, up,
                    $"Last {rules.Window} SUDS at {rules.Ladder[level].Label} were all below {rules.Low} " +
                    $"({string.Join(", ", recent)}). Suggest one step up: {up.Label}.");
            }
            return null;
        }
    }
}
