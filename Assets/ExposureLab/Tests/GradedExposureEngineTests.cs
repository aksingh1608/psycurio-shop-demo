using System;
using NUnit.Framework;

namespace PsyCurio.ExposureLab.Tests
{
    public class GradedExposureEngineTests
    {
        private static GradedExposureEngine EngineAt(int level)
        {
            var engine = new GradedExposureEngine(SuggestionRules.Default);
            engine.SetLevel(level);
            return engine;
        }

        private static Suggestion Rate(GradedExposureEngine engine, params int[] ratings)
        {
            Suggestion last = null;
            foreach (int r in ratings) last = engine.AddRating(r);
            return last;
        }

        [Test]
        public void Defaults_AreLow30High70Window3()
        {
            SuggestionRules rules = SuggestionRules.Default;
            Assert.AreEqual(30, rules.Low);
            Assert.AreEqual(70, rules.High);
            Assert.AreEqual(3, rules.Window);
        }

        [Test]
        public void DefaultLadder_QueueFirstThenManner()
        {
            SuggestionRules rules = SuggestionRules.Default;
            Assert.AreEqual(6, rules.Ladder.Count);
            Assert.AreEqual(0, rules.IndexOf(0, ShopkeeperManner.Friendly));
            Assert.AreEqual(3, rules.IndexOf(3, ShopkeeperManner.Friendly));
            Assert.AreEqual(4, rules.IndexOf(3, ShopkeeperManner.Neutral));
            Assert.AreEqual(5, rules.IndexOf(3, ShopkeeperManner.Impatient));
            Assert.AreEqual(-1, rules.IndexOf(1, ShopkeeperManner.Impatient));
        }

        [Test]
        public void StepUp_NeedsWindowRatings()
        {
            var engine = EngineAt(1);
            Assert.IsNull(Rate(engine, 10, 10));
            Assert.IsNull(engine.Current);
        }

        [Test]
        public void SingleHighRating_SuggestsStepDownAtOnce()
        {
            Suggestion s = EngineAt(3).AddRating(85);

            Assert.IsNotNull(s);
            Assert.AreEqual(SuggestionDirection.StepDown, s.Direction);
            Assert.AreEqual(2, s.ToLevel);
        }

        [Test]
        public void HighRatingRightAfterALevelChange_StillStepsDown()
        {
            var engine = EngineAt(2);
            Rate(engine, 10, 10);
            engine.SetLevel(3);
            Assert.AreEqual(SuggestionDirection.StepDown, engine.AddRating(90).Direction);
        }

        [Test]
        public void ThreeLowRatings_SuggestOneStepUp()
        {
            Suggestion s = Rate(EngineAt(1), 20, 25, 10);

            Assert.AreEqual(SuggestionDirection.StepUp, s.Direction);
            Assert.AreEqual(2, s.ToLevel);
            Assert.AreEqual(2, s.Target.queue);
            StringAssert.Contains("below 30", s.Reason);
        }

        [Test]
        public void OneRatingNotLow_NoSuggestion()
        {
            Assert.IsNull(Rate(EngineAt(1), 20, 45, 10));
        }

        [Test]
        public void RatingEqualToLow_DoesNotCountAsLow()
        {
            Assert.IsNull(Rate(EngineAt(1), 20, 30, 10));
        }

        [Test]
        public void OnlyTheLastWindowRatingsCount()
        {
            Suggestion s = Rate(EngineAt(1), 60, 20, 20, 20);
            Assert.AreEqual(SuggestionDirection.StepUp, s.Direction);
        }

        [Test]
        public void LatestAboveHigh_SuggestsOneStepDown()
        {
            Suggestion s = Rate(EngineAt(3), 40, 50, 80);

            Assert.AreEqual(SuggestionDirection.StepDown, s.Direction);
            Assert.AreEqual(2, s.ToLevel);
            StringAssert.Contains("above 70", s.Reason);
        }

        [Test]
        public void StepDown_HasPriorityOverLowRatings()
        {
            // Window 1: the single latest rating is both the low streak and the high check.
            var rules = new SuggestionRules(30, 70, 1, SuggestionRules.DefaultLadder());
            var engine = new GradedExposureEngine(rules);
            engine.SetLevel(2);
            Assert.AreEqual(SuggestionDirection.StepDown, engine.AddRating(90).Direction);
        }

        [Test]
        public void RatingEqualToHigh_DoesNotStepDown()
        {
            Assert.IsNull(Rate(EngineAt(3), 40, 50, 70));
        }

        [Test]
        public void TopOfLadder_NeverSuggestsUp()
        {
            Assert.IsNull(Rate(EngineAt(5), 5, 5, 5));
        }

        [Test]
        public void BottomOfLadder_NeverSuggestsDown()
        {
            Assert.IsNull(Rate(EngineAt(0), 80));
            Assert.IsNull(Rate(EngineAt(0), 80, 90, 95));
        }

        [Test]
        public void LevelChange_ResetsRatingsAndSuggestion()
        {
            var engine = EngineAt(1);
            Rate(engine, 10, 10, 10);
            Assert.IsNotNull(engine.Current);

            engine.SetLevel(2);

            Assert.IsNull(engine.Current);
            Assert.AreEqual(0, engine.RatingsAtLevel.Count);
            Assert.IsNull(Rate(engine, 10, 10)); // a step up needs 3 new ratings at the new level
        }

        [Test]
        public void SettingTheSameLevel_KeepsRatings()
        {
            var engine = EngineAt(1);
            Rate(engine, 10, 10);
            engine.SetLevel(1);
            Assert.AreEqual(2, engine.RatingsAtLevel.Count);
        }

        [Test]
        public void Dismiss_ClosesUntilTheNextRating()
        {
            var engine = EngineAt(1);
            Rate(engine, 10, 10, 10);
            engine.Dismiss();
            Assert.IsNull(engine.Current);

            Assert.IsNotNull(engine.AddRating(10));
        }

        [Test]
        public void OffLadderStressors_NeverSuggest()
        {
            var engine = new GradedExposureEngine(SuggestionRules.Default);
            engine.SetStressors(1, ShopkeeperManner.Impatient);
            Assert.AreEqual(-1, engine.Level);
            Assert.IsNull(Rate(engine, 10, 10, 10));
        }

        [Test]
        public void SetStressors_FindsTheLadderIndex()
        {
            var engine = new GradedExposureEngine(SuggestionRules.Default);
            engine.SetStressors(3, ShopkeeperManner.Neutral);
            Assert.AreEqual(4, engine.Level);
        }

        [Test]
        public void InvalidRules_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => new SuggestionRules(70, 30, 3, SuggestionRules.DefaultLadder()));
            Assert.Throws<ArgumentException>(() => new SuggestionRules(30, 70, 0, SuggestionRules.DefaultLadder()));
            Assert.Throws<ArgumentException>(() => new SuggestionRules(30, 70, 3, new LadderStep[0]));
        }

        [Test]
        public void RatingOutOfRange_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => EngineAt(1).AddRating(101));
        }
    }
}
