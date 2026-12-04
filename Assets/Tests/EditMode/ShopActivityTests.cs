using NUnit.Framework;
using PsyCurio.Shop;

namespace PsyCurio.Shop.Tests
{
    public class ShopActivityTests
    {
        [Test]
        public void Idle_WhenBrowsingWithNothingGoingOn()
        {
            Assert.IsTrue(new ShopActivity().IsIdle(CheckoutState.Shopping, false, false));
        }

        [Test]
        public void NotIdle_WhileAnItemFlies()
        {
            var activity = new ShopActivity();
            activity.FlightStarted();
            Assert.IsFalse(activity.IsIdle(CheckoutState.Shopping, false, false));
            activity.FlightEnded();
            Assert.IsTrue(activity.IsIdle(CheckoutState.Shopping, false, false));
        }

        [Test]
        public void TwoFlights_NeedTwoEnds()
        {
            var activity = new ShopActivity();
            activity.FlightStarted();
            activity.FlightStarted();
            activity.FlightEnded();
            Assert.AreEqual(1, activity.ItemsInFlight);
        }

        [Test]
        public void FlightEnded_NeverGoesBelowZero()
        {
            var activity = new ShopActivity();
            activity.FlightEnded();
            Assert.AreEqual(0, activity.ItemsInFlight);
        }

        [Test]
        public void NotIdle_WhileTheReceiptQuestionIsOpen()
        {
            Assert.IsFalse(ShopActivity.IsIdle(CheckoutState.Confirming, 0, false, false));
        }

        [Test]
        public void NotIdle_WhileTheCheckoutGateRuns()
        {
            Assert.IsFalse(ShopActivity.IsIdle(CheckoutState.Shopping, 0, true, false));
        }

        [Test]
        public void NotIdle_WhileTheShopkeeperGestures()
        {
            Assert.IsFalse(ShopActivity.IsIdle(CheckoutState.Shopping, 0, false, true));
        }

        [Test]
        public void Spoke_IsRaisedWithTheText_AndNotForEmptyText()
        {
            var activity = new ShopActivity();
            string heard = null;
            int calls = 0;
            activity.Spoke += t => { heard = t; calls++; };

            activity.ReportSpoken("Hey there!");
            activity.ReportSpoken("");

            Assert.AreEqual("Hey there!", heard);
            Assert.AreEqual(1, calls);
        }
    }
}
