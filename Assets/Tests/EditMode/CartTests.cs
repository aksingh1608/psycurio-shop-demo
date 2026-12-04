using System.Collections.Generic;
using NUnit.Framework;

namespace PsyCurio.Shop.Tests
{
    public class CartTests
    {
        private Cart cart;

        [SetUp]
        public void SetUp() => cart = new Cart();

        [Test]
        public void TryAdd_AddsItem()
        {
            bool added = cart.TryAdd("Apple", 1.50m);

            Assert.IsTrue(added);
            Assert.AreEqual(1, cart.Count);
            Assert.AreEqual("Apple", cart.Items[0].Name);
            Assert.AreEqual(1.50m, cart.Items[0].Price);
        }

        [Test]
        public void DefaultCapacity_IsFive()
        {
            Assert.AreEqual(5, cart.Capacity);
        }

        [Test]
        public void TryAdd_SixthItemIsRejected()
        {
            for (int i = 0; i < 5; i++)
                Assert.IsTrue(cart.TryAdd("Can", 0.90m), $"add {i + 1} should succeed");

            Assert.IsTrue(cart.IsFull);
            Assert.IsFalse(cart.TryAdd("Apple", 1.50m));
            Assert.AreEqual(5, cart.Count);
        }

        [Test]
        public void TryAdd_RejectedItemRaisesNoEvent()
        {
            for (int i = 0; i < 5; i++) cart.TryAdd("Can", 0.90m);
            int added = 0, changed = 0;
            cart.ItemAdded += _ => added++;
            cart.Changed += () => changed++;

            cart.TryAdd("Apple", 1.50m);

            Assert.AreEqual(0, added);
            Assert.AreEqual(0, changed);
        }

        [Test]
        public void TryAdd_DuplicatesAreAllowed()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Apple", 1.50m);

            Assert.AreEqual(3, cart.Count);
        }

        [Test]
        public void RemoveAt_ShiftsLaterItemsUp()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Bottle", 2.20m);
            cart.TryAdd("Box", 4.00m);

            cart.RemoveAt(0);

            Assert.AreEqual(2, cart.Count);
            Assert.AreEqual("Bottle", cart.Items[0].Name);
            Assert.AreEqual("Box", cart.Items[1].Name);
        }

        [Test]
        public void RemoveAt_RaisesItemRemovedWithIndex()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Bottle", 2.20m);
            CartItem removed = default;
            int removedIndex = -1;
            cart.ItemRemoved += (item, index) => { removed = item; removedIndex = index; };

            cart.RemoveAt(1);

            Assert.AreEqual("Bottle", removed.Name);
            Assert.AreEqual(1, removedIndex);
        }

        [Test]
        public void RemoveAt_InvalidIndexThrows()
        {
            cart.TryAdd("Apple", 1.50m);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => cart.RemoveAt(1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => cart.RemoveAt(-1));
        }

        [Test]
        public void Total_SumsMixedItems()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Bottle", 2.20m);
            cart.TryAdd("Can", 0.90m);
            cart.TryAdd("Apple", 1.50m);

            Assert.AreEqual(6.10m, cart.Total);
        }

        [Test]
        public void Total_OfEmptyCartIsZero()
        {
            Assert.AreEqual(0m, cart.Total);
        }

        [Test]
        public void Lines_GroupByNameInOrderOfFirstAppearance()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Can", 0.90m);
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Box", 4.00m);
            cart.TryAdd("Can", 0.90m);

            IReadOnlyList<CartLine> lines = cart.Lines;

            Assert.AreEqual(3, lines.Count);
            AssertLine(lines[0], "Apple", 2, 1.50m, 3.00m);
            AssertLine(lines[1], "Can", 2, 0.90m, 1.80m);
            AssertLine(lines[2], "Box", 1, 4.00m, 4.00m);
        }

        [Test]
        public void Lines_UpdateAfterRemoval()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Apple", 1.50m);
            cart.RemoveAt(0);

            Assert.AreEqual(1, cart.Lines.Count);
            AssertLine(cart.Lines[0], "Apple", 1, 1.50m, 1.50m);
        }

        [Test]
        public void StateTransitions_FollowTheCheckoutFlow()
        {
            cart.TryAdd("Apple", 1.50m);
            Assert.AreEqual(CheckoutState.Shopping, cart.State);

            Assert.IsTrue(cart.BeginCheckout());
            Assert.AreEqual(CheckoutState.Confirming, cart.State);

            Assert.IsFalse(cart.BeginCheckout(), "already confirming");

            Assert.IsTrue(cart.Cancel());
            Assert.AreEqual(CheckoutState.Shopping, cart.State);
            Assert.AreEqual(1, cart.Count, "cancel keeps the items");

            Assert.IsTrue(cart.BeginCheckout());
            Assert.IsTrue(cart.Confirm());
            Assert.AreEqual(CheckoutState.Shopping, cart.State);
            Assert.AreEqual(0, cart.Count, "confirm empties the cart");
        }

        [Test]
        public void ConfirmAndCancel_AreRejectedWhileShopping()
        {
            cart.TryAdd("Apple", 1.50m);

            Assert.IsFalse(cart.Confirm());
            Assert.IsFalse(cart.Cancel());
            Assert.AreEqual(1, cart.Count);
            Assert.AreEqual(CheckoutState.Shopping, cart.State);
        }

        [Test]
        public void BeginCheckout_OnEmptyCartIsRejected()
        {
            int opened = 0;
            cart.CheckoutOpened += () => opened++;

            Assert.IsFalse(cart.BeginCheckout());
            Assert.AreEqual(CheckoutState.Shopping, cart.State);
            Assert.AreEqual(0, opened);
        }

        [Test]
        public void Confirm_RaisesSnapshotBeforeClearing()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Box", 4.00m);
            cart.BeginCheckout();
            CartSnapshot snapshot = null;
            cart.CheckoutConfirmed += s => snapshot = s;

            cart.Confirm();

            Assert.IsNotNull(snapshot);
            Assert.AreEqual(7.00m, snapshot.Total);
            Assert.AreEqual(3, snapshot.ItemCount);
            Assert.AreEqual(2, snapshot.Lines.Count);
        }

        [Test]
        public void Clear_ResetsItemsAndState()
        {
            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Can", 0.90m);
            cart.BeginCheckout();
            int clearedCount = 0;
            cart.Cleared += n => clearedCount = n;

            cart.Clear();

            Assert.AreEqual(0, cart.Count);
            Assert.AreEqual(0m, cart.Total);
            Assert.IsFalse(cart.IsFull);
            Assert.AreEqual(CheckoutState.Shopping, cart.State);
            Assert.AreEqual(2, clearedCount);
        }

        [Test]
        public void Events_RaisedInExpectedOrder()
        {
            var log = new List<string>();
            cart.ItemAdded += i => log.Add("added " + i.Name);
            cart.ItemRemoved += (i, _) => log.Add("removed " + i.Name);
            cart.CheckoutOpened += () => log.Add("opened");
            cart.CheckoutCancelled += () => log.Add("cancelled");
            cart.CheckoutConfirmed += _ => log.Add("confirmed");

            cart.TryAdd("Apple", 1.50m);
            cart.TryAdd("Can", 0.90m);
            cart.BeginCheckout();
            cart.Cancel();
            cart.RemoveAt(0);
            cart.BeginCheckout();
            cart.Confirm();

            CollectionAssert.AreEqual(new[]
            {
                "added Apple", "added Can", "opened", "cancelled",
                "removed Apple", "opened", "confirmed"
            }, log);
        }

        [Test]
        public void CustomCapacity_IsRespected()
        {
            var small = new Cart(2);
            Assert.IsTrue(small.TryAdd("A", 1m));
            Assert.IsTrue(small.TryAdd("B", 1m));
            Assert.IsFalse(small.TryAdd("C", 1m));
        }

        private static void AssertLine(CartLine line, string name, int qty, decimal unit, decimal total)
        {
            Assert.AreEqual(name, line.Name);
            Assert.AreEqual(qty, line.Quantity);
            Assert.AreEqual(unit, line.UnitPrice);
            Assert.AreEqual(total, line.LineTotal);
        }
    }
}
