using System;
using System.Collections.Generic;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// What the session chart shows, taken from a <see cref="SessionLog"/>: the SUDS ratings, the
    /// ladder level over time (a step line) and the moments a suggestion was applied. Plain C#.
    /// </summary>
    public sealed class SessionChartData
    {
        public readonly struct Point
        {
            public readonly double Time;
            public readonly int Value;

            public Point(double time, int value)
            {
                Time = time;
                Value = value;
            }
        }

        public double Duration { get; }
        public IReadOnlyList<Point> Suds { get; }
        /// <summary>Ladder level from each time on; -1 while the setting is off the ladder.</summary>
        public IReadOnlyList<Point> Levels { get; }
        public IReadOnlyList<double> AppliedSuggestions { get; }
        public IReadOnlyList<LadderStep> Ladder { get; }
        public int Low { get; }
        public int High { get; }

        private SessionChartData(double duration, List<Point> suds, List<Point> levels, List<double> applied,
            SuggestionRules rules)
        {
            Duration = duration;
            Suds = suds;
            Levels = levels;
            AppliedSuggestions = applied;
            Ladder = rules.Ladder;
            Low = rules.Low;
            High = rules.High;
        }

        public static SessionChartData From(SessionLog log, SuggestionRules rules)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            if (rules == null) throw new ArgumentNullException(nameof(rules));

            var suds = new List<Point>();
            foreach (SudsEntry s in log.SudsRatings) suds.Add(new Point(s.Time, s.Rating));

            var levels = new List<Point>();
            var applied = new List<double>();
            foreach (SessionEvent e in log.Events)
            {
                if (e.Type == SessionEventType.SessionStart || e.Type == SessionEventType.StressorChanged)
                {
                    int level = LevelOf(e.Stressors, rules);
                    if (levels.Count == 0 || levels[levels.Count - 1].Value != level)
                        levels.Add(new Point(e.Time, level));
                }
                else if (e.Type == SessionEventType.SuggestionApplied)
                {
                    applied.Add(e.Time);
                }
            }
            return new SessionChartData(Math.Max(1.0, log.Elapsed), suds, levels, applied, rules);
        }

        /// <summary>Ladder index of a stressor summary such as "manner=Friendly;queue=2", or -1.</summary>
        public static int LevelOf(string stressors, SuggestionRules rules)
        {
            int queue = 0;
            ShopkeeperManner manner = ShopkeeperManner.Friendly;
            if (!string.IsNullOrEmpty(stressors))
            {
                foreach (string part in stressors.Split(';'))
                {
                    string[] kv = part.Split('=');
                    if (kv.Length != 2) continue;
                    if (kv[0] == SessionLogger.QueueStressor && int.TryParse(kv[1], out int q)) queue = q;
                    else if (kv[0] == SessionLogger.MannerStressor && Enum.TryParse(kv[1], out ShopkeeperManner m)) manner = m;
                }
            }
            return rules.IndexOf(queue, manner);
        }
    }
}
