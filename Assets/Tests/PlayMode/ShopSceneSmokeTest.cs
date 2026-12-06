using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PsyCurio.Shop.Tests
{
    /// <summary>
    /// The whole brief in the real ShopScene: welcome, prices on hover, buying with the flight,
    /// removing from the counter, the full counter, the receipt question, packing up and Reset.
    /// Any warning, error or exception logged during the test fails it.
    /// </summary>
    public class ShopSceneSmokeTest
    {
        private readonly List<string> unexpectedLogs = new();

        [SetUp]
        public void SetUp()
        {
            unexpectedLogs.Clear();
            Application.logMessageReceived += Collect;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Collect;
            LogAssert.NoUnexpectedReceived();
            Assert.IsEmpty(unexpectedLogs, "Unexpected warnings or errors:\n" + string.Join("\n", unexpectedLogs));
        }

        private void Collect(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Log) unexpectedLogs.Add($"{type}: {message}");
        }

        [UnityTest]
        public IEnumerator FullBriefFlow()
        {
            SceneManager.LoadScene("ShopScene", LoadSceneMode.Single);
            yield return WaitUntil(() => ShopManager.Instance != null, "ShopScene did not load");
            yield return null;
            yield return null;

            ShopManager shop = ShopManager.Instance;
            ShopkeeperLines lines = shop.Shopkeeper.Lines;
            GameObject checkout = Find("CheckoutButton");
            GameObject reset = Find("Reset Counter");

            // Start: welcome line, no checkout or reset while the counter is empty.
            Assert.AreEqual(lines.Welcome, Bubble());
            Assert.IsFalse(checkout.activeSelf, "Checkout hidden on an empty counter");
            Assert.IsFalse(reset.activeSelf, "Reset hidden on an empty counter");

            // Shelf items show name and German price on hover.
            ShelfItem[] shelf = UnityEngine.Object.FindObjectsByType<ShelfItem>(FindObjectsSortMode.InstanceID);
            Assert.GreaterOrEqual(shelf.Length, 4, "At least four kinds of items on the shelf");
            foreach (ShelfItem item in shelf)
                Assert.AreEqual($"{item.data.itemName} – {Money.Format(item.data.price)}", item.HoverText);
            StringAssert.Contains(",", shelf[0].HoverText);
            StringAssert.EndsWith("€", shelf[0].HoverText);

            // Buy one: it flies to the counter, the buttons appear.
            shelf[0].OnClicked();
            Assert.AreEqual(1, shop.Cart.Count);
            yield return WaitUntil(() => shop.IsIdle, "Item flight did not finish");
            CounterItem[] onCounter = UnityEngine.Object.FindObjectsByType<CounterItem>(FindObjectsSortMode.None);
            Assert.AreEqual(1, onCounter.Length);
            Assert.IsTrue(checkout.activeSelf && reset.activeSelf, "Buttons shown with items on the counter");

            // Remove it again by clicking it on the counter.
            onCounter[0].OnClicked();
            yield return null;
            Assert.AreEqual(0, shop.Cart.Count);
            Assert.IsFalse(checkout.activeSelf, "Checkout hidden again on an empty counter");

            // Fill the counter: the fifth item opens the receipt question by itself.
            for (int i = 0; i < 5; i++)
            {
                shelf[i % shelf.Length].OnClicked();
                yield return null;
            }
            Assert.AreEqual(5, shop.Cart.Count);
            Assert.AreEqual(CheckoutState.Confirming, shop.Cart.State);
            StringAssert.Contains("Total: " + Money.Format(shop.Cart.Total), Bubble());
            StringAssert.Contains(lines.PackQuestion, Bubble());
            Assert.AreEqual("Yes, pack it up!", Label(checkout));
            yield return WaitUntil(Landed, "Item flights did not finish");

            // A sixth item is refused.
            shelf[0].OnClicked();
            Assert.AreEqual(5, shop.Cart.Count);
            Assert.AreEqual(lines.CounterFull, Bubble());

            // Reset clears everything.
            Press(reset);
            yield return null;
            Assert.AreEqual(0, shop.Cart.Count);
            Assert.AreEqual(CheckoutState.Shopping, shop.Cart.State);
            Assert.AreEqual(lines.Cleared, Bubble());
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<CounterItem>(FindObjectsSortMode.None).Length);

            // Two items, then the register opens the receipt; a click on her keeps it on screen.
            shelf[0].OnClicked();
            shelf[1].OnClicked();
            yield return WaitUntil(() => shop.IsIdle, "Item flights did not finish");
            UnityEngine.Object.FindAnyObjectByType<CashRegister>().OnClicked();
            string receipt = Bubble();
            StringAssert.StartsWith("Your purchase:", receipt);
            StringAssert.Contains(lines.PackQuestion, receipt);
            shop.Shopkeeper.OnClicked();
            Assert.AreEqual(receipt, Bubble(), "Saying hi does not wipe the receipt");

            // "Yes, pack it up!": final receipt with the goodbye, counter cleared, buttons hidden.
            Press(checkout);
            yield return null;
            StringAssert.Contains("Total:", Bubble());
            StringAssert.Contains(lines.Goodbye, Bubble());
            Assert.AreEqual(0, shop.Cart.Count);
            Assert.IsFalse(checkout.activeSelf || reset.activeSelf, "Buttons hidden after the purchase");
            Assert.AreEqual("Checkout", Label(checkout));

            yield return new WaitForSeconds(0.5f);
        }

        // Counter items get their collider back when they land.
        private static bool Landed() =>
            UnityEngine.Object.FindObjectsByType<CounterItem>(FindObjectsSortMode.None)
                .All(c => c.GetComponent<Collider>().enabled);

        private static string Bubble() =>
            UnityEngine.Object.FindAnyObjectByType<SpeechBubble>(FindObjectsInactive.Include)
                .GetComponentInChildren<TextMeshProUGUI>(true).text;

        private static string Label(GameObject button) => button.GetComponentInChildren<TextMeshProUGUI>(true).text;

        private static void Press(GameObject button)
        {
            Assert.IsTrue(button.activeInHierarchy, $"{button.name} is visible");
            button.GetComponent<Button>().onClick.Invoke();
        }

        private static GameObject Find(string name) =>
            SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .First(t => t.name == name).gameObject;

        private static IEnumerator WaitUntil(Func<bool> condition, string failure, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(failure);
                yield return null;
            }
        }
    }
}
