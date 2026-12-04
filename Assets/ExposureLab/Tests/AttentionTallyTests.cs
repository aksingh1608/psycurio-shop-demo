using NUnit.Framework;

namespace PsyCurio.ExposureLab.Tests
{
    public class AttentionTallyTests
    {
        [Test]
        public void Add_SumsPerRegion()
        {
            var t = new AttentionTally();
            t.Add(AttentionRegion.Shelf, 2);
            t.Add(AttentionRegion.Shelf, 3);
            t.Add(AttentionRegion.Queue, 5);

            Assert.AreEqual(5, t.Seconds(AttentionRegion.Shelf), 1e-9);
            Assert.AreEqual(10, t.Total, 1e-9);
        }

        [Test]
        public void Percentages_SumToHundred()
        {
            var t = new AttentionTally();
            t.Add(AttentionRegion.Shelf, 1);
            t.Add(AttentionRegion.Counter, 2);
            t.Add(AttentionRegion.Shopkeeper, 3);
            t.Add(AttentionRegion.Elsewhere, 4);

            double sum = 0;
            foreach (AttentionRegion r in AttentionTally.Regions) sum += t.Percent(r);
            Assert.AreEqual(100, sum, 1e-9);
            Assert.AreEqual(40, t.Percent(AttentionRegion.Elsewhere), 1e-9);
        }

        [Test]
        public void NothingTracked_ZeroPercent()
        {
            var t = new AttentionTally();
            Assert.AreEqual(0, t.Percent(AttentionRegion.Shelf));
            Assert.AreEqual("No hover time recorded.", t.Describe());
        }

        [Test]
        public void InvalidTime_IsIgnored()
        {
            var t = new AttentionTally();
            t.Add(AttentionRegion.Shelf, -1);
            t.Add(AttentionRegion.Shelf, double.NaN);
            t.Add(AttentionRegion.Shelf, 0);
            Assert.AreEqual(0, t.Total);
        }

        [Test]
        public void Reset_ClearsEverything()
        {
            var t = new AttentionTally();
            t.Add(AttentionRegion.Shelf, 4);
            t.Reset();
            Assert.AreEqual(0, t.Total);
            Assert.AreEqual(0, t.Seconds(AttentionRegion.Shelf));
        }

        [Test]
        public void Detail_IsTheCsvForm()
        {
            var t = new AttentionTally();
            t.Add(AttentionRegion.Counter, 3);
            t.Add(AttentionRegion.Elsewhere, 1);
            Assert.AreEqual("region=counter;seconds=3.00;percent=75.0", t.Detail(AttentionRegion.Counter));
        }

        [Test]
        public void AttentionDwell_GoesIntoTheCsvBeforeTheEnd()
        {
            double now = 0;
            var log = new SessionLog(() => now, "att");
            log.Start();
            now = 5;
            log.LogAttention("region=shelf;seconds=5.00;percent=100.0");
            log.End();

            StringAssert.Contains("AttentionDwell,region=shelf;seconds=5.00;percent=100.0", log.ToCsv());
        }
    }
}
