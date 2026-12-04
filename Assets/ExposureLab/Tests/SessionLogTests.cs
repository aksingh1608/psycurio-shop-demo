using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PsyCurio.Shop;

namespace PsyCurio.ExposureLab.Tests
{
    public class SessionLogTests
    {
        private double now;
        private SessionLog log;

        [SetUp]
        public void SetUp()
        {
            now = 100.0; // arbitrary clock origin: times must be relative to the start
            log = new SessionLog(() => now, "test-session");
        }

        [Test]
        public void SessionId_IsRandomGuidWhenNotGiven()
        {
            var a = new SessionLog(() => 0);
            var b = new SessionLog(() => 0);

            Assert.AreNotEqual(a.SessionId, b.SessionId);
            Assert.IsTrue(Guid.TryParseExact(a.SessionId, "N", out _));
        }

        [Test]
        public void Events_AreRecordedInOrderWithRelativeTimes()
        {
            log.Start();
            now += 2.5;
            log.LogItemAdded("Apple", 1.50m);
            now += 1.0;
            log.LogItemRemoved("Apple", 0);
            now += 0.5;
            log.End();

            var types = log.Events.Select(e => e.Type).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                SessionEventType.SessionStart, SessionEventType.ItemAdded,
                SessionEventType.ItemRemoved, SessionEventType.SessionEnd
            }, types);

            var times = log.Events.Select(e => e.Time).ToArray();
            CollectionAssert.AreEqual(new[] { 0.0, 2.5, 3.5, 4.0 }, times);
            Assert.AreEqual("item=Apple;price=1.50", log.Events[1].Detail);
        }

        [Test]
        public void NothingIsRecordedAfterEnd()
        {
            log.Start();
            log.End();
            log.LogItemAdded("Apple", 1.50m);
            log.End();

            Assert.AreEqual(2, log.Events.Count);
            Assert.IsTrue(log.HasEnded);
        }

        [Test]
        public void Csv_HasHeaderAndOneRowPerEvent()
        {
            log.Start();
            now += 1.25;
            log.LogSuds(40);

            string[] rows = log.ToCsv().TrimEnd('\n').Split('\n');

            Assert.AreEqual(SessionLog.CsvHeader, rows[0]);
            Assert.AreEqual("session_id,time_s,event,detail,stressors", rows[0]);
            Assert.AreEqual(3, rows.Length);
            Assert.AreEqual("test-session,0.00,SessionStart,,", rows[1]);
            Assert.AreEqual("test-session,1.25,SudsRating,rating=40,", rows[2]);
        }

        [Test]
        public void CsvEscape_QuotesCommasQuotesAndNewlines()
        {
            Assert.AreEqual("plain", SessionLog.CsvEscape("plain"));
            Assert.AreEqual("", SessionLog.CsvEscape(null));
            Assert.AreEqual("\"a,b\"", SessionLog.CsvEscape("a,b"));
            Assert.AreEqual("\"say \"\"hi\"\"\"", SessionLog.CsvEscape("say \"hi\""));
            Assert.AreEqual("\"line1\nline2\"", SessionLog.CsvEscape("line1\nline2"));
        }

        [Test]
        public void Csv_EscapesItemNamesWithCommas()
        {
            log.Start();
            log.LogItemAdded("Milk, 1 L", 1.10m);

            string row = log.ToCsv().Split('\n')[2];

            Assert.AreEqual("test-session,0.00,ItemAdded,\"item=Milk, 1 L;price=1.10\",", row);
        }

        [Test]
        public void Hesitation_IsTimeFromLastCartChangeToCheckout()
        {
            log.Start();
            now += 3;
            log.LogItemAdded("Apple", 1.50m);
            now += 2;
            log.LogItemAdded("Can", 0.90m);
            now += 7.5; // user waits before opening the checkout
            double hesitation = log.LogCheckoutOpened(2);

            Assert.AreEqual(7.5, hesitation, 1e-9);
            Assert.AreEqual(1, log.Hesitations.Count);
            StringAssert.Contains("hesitation_s=7.50", log.Events.Last().Detail);
        }

        [Test]
        public void Hesitation_CountsRemovalsAndResetsAsCartChanges()
        {
            log.Start();
            log.LogItemAdded("Apple", 1.50m);
            now += 4;
            log.LogItemRemoved("Apple", 0);
            now += 1;
            log.LogItemAdded("Can", 0.90m);
            now += 2;
            log.LogCartReset(1);
            now += 0.5;
            log.LogItemAdded("Box", 4.00m);
            now += 3;

            Assert.AreEqual(3.0, log.LogCheckoutOpened(1), 1e-9);
        }

        [Test]
        public void AutomaticCheckoutOpen_IsNotCountedAsHesitation()
        {
            log.Start();
            log.LogItemAdded("Can", 0.90m);
            log.LogCheckoutOpened(5, automatic: true);

            Assert.AreEqual(0, log.Hesitations.Count);
            Assert.AreEqual("items=5;opened=auto", log.Events.Last().Detail);
        }

        [Test]
        public void Hesitation_WithoutCartChangeCountsFromSessionStart()
        {
            log.Start();
            now += 6;
            Assert.AreEqual(6.0, log.LogCheckoutOpened(0), 1e-9);
        }

        [Test]
        public void StressorChanges_AreLoggedAndAttachedToLaterEvents()
        {
            log.SetInitialStressor("queue", "0");
            log.Start();
            log.LogStressor("queue", "2");
            log.LogStressor("queue", "2"); // unchanged: not logged again
            log.LogStressor("manner", "Impatient");
            log.LogSuds(55);

            var changes = log.Events.Where(e => e.Type == SessionEventType.StressorChanged).ToArray();
            Assert.AreEqual(2, changes.Length);
            Assert.AreEqual("queue=2;previous=0", changes[0].Detail);
            Assert.AreEqual("queue=0", log.Events[0].Stressors);

            Assert.AreEqual(1, log.SudsRatings.Count);
            Assert.AreEqual(55, log.SudsRatings[0].Rating);
            Assert.AreEqual("manner=Impatient;queue=2", log.SudsRatings[0].Stressors);
        }

        [Test]
        public void Suds_OutOfRangeIsRejected()
        {
            log.Start();
            Assert.Throws<ArgumentOutOfRangeException>(() => log.LogSuds(-5));
            Assert.Throws<ArgumentOutOfRangeException>(() => log.LogSuds(105));
        }

        [Test]
        public void CheckoutConfirmed_RecordsPurchase()
        {
            var cart = new Cart();
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Can", 0.90m);
            cart.BeginCheckout();
            cart.CheckoutConfirmed += log.LogCheckoutConfirmed;
            log.Start();

            cart.Confirm();

            Assert.AreEqual(1, log.Purchases.Count);
            Assert.AreEqual(3.90m, log.Purchases[0].Snapshot.Total);
            Assert.AreEqual("items=2x Apple|1x Can;total=3.90", log.Events.Last().Detail);
        }

        [Test]
        public void WriteCsv_CreatesFileNamedAfterSession()
        {
            string folder = Path.Combine(Path.GetTempPath(), "psycurio-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                log.Start();
                log.End();
                string path = log.WriteCsv(folder);

                Assert.AreEqual(Path.Combine(folder, "session_test-session.csv"), path);
                Assert.IsTrue(File.Exists(path));
                StringAssert.StartsWith(SessionLog.CsvHeader, File.ReadAllText(path));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
