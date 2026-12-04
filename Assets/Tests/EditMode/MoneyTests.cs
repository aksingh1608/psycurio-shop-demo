using System.Globalization;
using System.Threading;
using NUnit.Framework;

namespace PsyCurio.Shop.Tests
{
    public class MoneyTests
    {
        private CultureInfo previous;

        [SetUp]
        public void SetUp() => previous = Thread.CurrentThread.CurrentCulture;

        [TearDown]
        public void TearDown() => Thread.CurrentThread.CurrentCulture = previous;

        [TestCase(3, "3,00 €")]
        [TestCase(0, "0,00 €")]
        public void WholeEuros(int euros, string expected) => Assert.AreEqual(expected, Money.Format((decimal)euros));

        [Test]
        public void CentsUseCommaAndTwoDigits()
        {
            Assert.AreEqual("1,50 €", Money.Format(1.5m));
            Assert.AreEqual("0,90 €", Money.Format(0.9m));
            Assert.AreEqual("10,10 €", Money.Format(10.1m));
        }

        [Test]
        public void ThousandsUseDot() => Assert.AreEqual("1.234,50 €", Money.Format(1234.5m));

        [Test]
        public void RoundsHalfAwayFromZero()
        {
            Assert.AreEqual("2,35 €", Money.Format(2.345m));
            Assert.AreEqual("2,34 €", Money.Format(2.344m));
        }

        [Test]
        public void NegativeAmount() => Assert.AreEqual("-1,50 €", Money.Format(-1.5m));

        [Test]
        public void FloatPricesFromItemData()
        {
            Assert.AreEqual("2,20 €", Money.Format(2.2f));
            Assert.AreEqual("0,90 €", Money.Format(0.9f));
        }

        [TestCase("en-US")]
        [TestCase("de-DE")]
        [TestCase("")]
        public void SameResultInAnyCulture(string culture)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            Assert.AreEqual("1.234,50 €", Money.Format(1234.5m));
        }

        [Test]
        public void CartTotalFormatsLikeTheReceipt()
        {
            var cart = new Cart();
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Can", 0.90m);
            Assert.AreEqual("3,90 €", Money.Format(cart.Total));
        }
    }
}
