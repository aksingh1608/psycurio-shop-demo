using NUnit.Framework;

namespace PsyCurio.ExposureLab.Tests
{
    public class SessionChartDataTests
    {
        private double now;

        private SessionLog Log()
        {
            now = 0;
            var log = new SessionLog(() => now, "chart-test");
            log.SetInitialStressor(SessionLogger.QueueStressor, "1");
            log.SetInitialStressor(SessionLogger.MannerStressor, "Friendly");
            log.Start();
            return log;
        }

        [Test]
        public void SudsRatings_BecomePoints()
        {
            SessionLog log = Log();
            now = 10; log.LogSuds(20);
            now = 25; log.LogSuds(60);

            var data = SessionChartData.From(log, SuggestionRules.Default);

            Assert.AreEqual(2, data.Suds.Count);
            Assert.AreEqual(25, data.Suds[1].Time, 1e-9);
            Assert.AreEqual(60, data.Suds[1].Value);
        }

        [Test]
        public void StressorChanges_BecomeLevelSteps()
        {
            SessionLog log = Log();
            now = 30; log.LogStressor(SessionLogger.QueueStressor, "3");
            now = 40; log.LogStressor(SessionLogger.MannerStressor, "Impatient");

            var data = SessionChartData.From(log, SuggestionRules.Default);

            Assert.AreEqual(3, data.Levels.Count);
            Assert.AreEqual(1, data.Levels[0].Value);
            Assert.AreEqual(3, data.Levels[1].Value);
            Assert.AreEqual(5, data.Levels[2].Value);
            Assert.AreEqual(40, data.Levels[2].Time, 1e-9);
        }

        [Test]
        public void OffLadderSetting_IsMinusOne()
        {
            Assert.AreEqual(-1, SessionChartData.LevelOf("manner=Impatient;queue=0", SuggestionRules.Default));
            Assert.AreEqual(4, SessionChartData.LevelOf("manner=Neutral;queue=3", SuggestionRules.Default));
        }

        [Test]
        public void AppliedSuggestions_BecomeMarkers()
        {
            SessionLog log = Log();
            now = 50; log.LogSuggestion(SessionEventType.SuggestionShown, "x");
            now = 55; log.LogSuggestion(SessionEventType.SuggestionApplied, "x");
            now = 70; log.LogSuggestion(SessionEventType.SuggestionDismissed, "y");

            var data = SessionChartData.From(log, SuggestionRules.Default);

            Assert.AreEqual(1, data.AppliedSuggestions.Count);
            Assert.AreEqual(55, data.AppliedSuggestions[0], 1e-9);
        }
    }
}
