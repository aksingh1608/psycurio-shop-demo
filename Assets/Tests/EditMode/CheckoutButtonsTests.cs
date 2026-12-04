using NUnit.Framework;

namespace PsyCurio.Shop.Tests
{
    public class CheckoutButtonsTests
    {
        private Cart cart;

        [SetUp]
        public void SetUp() => cart = new Cart();

        [Test]
        public void Hidden_WithoutCart() => Assert.IsFalse(CheckoutButtons.Visible(null));

        [Test]
        public void Hidden_WhenCartIsEmpty() => Assert.IsFalse(CheckoutButtons.Visible(cart));

        [Test]
        public void Visible_WhenCartHasItems()
        {
            cart.TryAdd("Apple", 1.50m);
            Assert.IsTrue(CheckoutButtons.Visible(cart));
        }

        [Test]
        public void Hidden_AfterRemovingTheLastItem()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Can", 0.90m);
            cart.RemoveAt(1);
            Assert.IsTrue(CheckoutButtons.Visible(cart));
            cart.RemoveAt(0);
            Assert.IsFalse(CheckoutButtons.Visible(cart));
        }

        [Test]
        public void Hidden_AfterRemovingTheLastItemDuringCheckout()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.BeginCheckout();
            cart.RemoveAt(0);
            Assert.IsFalse(CheckoutButtons.Visible(cart));
        }

        [Test]
        public void Hidden_AfterReset()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.BeginCheckout();
            cart.Cancel();
            cart.Clear();
            Assert.IsFalse(CheckoutButtons.Visible(cart));
        }

        [Test]
        public void Hidden_AfterConfirmedCheckout()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.BeginCheckout();
            Assert.IsTrue(cart.Confirm());
            Assert.IsFalse(CheckoutButtons.Visible(cart));
        }

        [Test]
        public void StillVisible_WhenCheckoutIsCancelled()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.BeginCheckout();
            cart.Cancel();
            Assert.IsTrue(CheckoutButtons.Visible(cart));
        }
    }
}
