using System;
using System.Globalization;
using System.Text;

namespace PsyCurio.ExposureLab
{
    public enum AttentionRegion { Shelf, Counter, Shopkeeper, Queue, Elsewhere }

    /// <summary>
    /// Hover dwell time per region of the shop. EXPLORATORY: mouse hover as a stand-in for gaze
    /// in VR, not a validated measure. Plain C#.
    /// </summary>
    public sealed class AttentionTally
    {
        public const string Disclaimer = "Exploratory: mouse hover as a stand-in for gaze in VR. Not a validated measure.";

        public static readonly AttentionRegion[] Regions =
            (AttentionRegion[])Enum.GetValues(typeof(AttentionRegion));

        private readonly double[] seconds = new double[Regions.Length];

        public double Total { get; private set; }

        public void Add(AttentionRegion region, double dt)
        {
            if (dt <= 0 || double.IsNaN(dt) || double.IsInfinity(dt)) return;
            seconds[(int)region] += dt;
            Total += dt;
        }

        public double Seconds(AttentionRegion region) => seconds[(int)region];

        /// <summary>Share of all tracked time in percent (0 when nothing was tracked).</summary>
        public double Percent(AttentionRegion region) => Total > 0 ? 100.0 * seconds[(int)region] / Total : 0;

        public void Reset()
        {
            Array.Clear(seconds, 0, seconds.Length);
            Total = 0;
        }

        public static string Key(AttentionRegion region) => region.ToString().ToLowerInvariant();

        /// <summary>Log detail for one region, e.g. "region=shelf;seconds=12.30;percent=41.0".</summary>
        public string Detail(AttentionRegion region) =>
            $"region={Key(region)};seconds={Seconds(region).ToString("0.00", CultureInfo.InvariantCulture)};" +
            $"percent={Percent(region).ToString("0.0", CultureInfo.InvariantCulture)}";

        /// <summary>One line per region for the summary, e.g. "Shelf  41 %  (12 s)".</summary>
        public string Describe()
        {
            if (Total <= 0) return "No hover time recorded.";
            var sb = new StringBuilder();
            foreach (AttentionRegion r in Regions)
                sb.Append($"{Label(r)}   <b>{Percent(r):0} %</b>   ({Seconds(r):0} s)\n");
            return sb.ToString().TrimEnd('\n');
        }

        public static string Label(AttentionRegion region) => region switch
        {
            AttentionRegion.Counter => "Counter and register",
            AttentionRegion.Queue => "Queue area",
            AttentionRegion.Elsewhere => "Elsewhere",
            _ => region.ToString(),
        };
    }
}
