using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PsyCurio.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PsyCurio.ExposureLab.Tests
{
    /// <summary>
    /// The lab scene end to end through its own controls: it loads the shop, the therapist changes
    /// queue pressure, the user rates SUDS at checkout and on request, the suggestion is applied,
    /// the manner changes, End session writes the CSV and the chart and shows the summary.
    /// Any warning, error or exception logged during the test fails it.
    /// </summary>
    public class ExposureLabSmokeTest
    {
        private readonly List<string> unexpectedLogs = new();
        private readonly List<string> writtenFiles = new();

        [SetUp]
        public void SetUp()
        {
            unexpectedLogs.Clear();
            writtenFiles.Clear();
            Application.logMessageReceived += Collect;
        }

        [TearDown]
        public void TearDown()
        {
            if (ExposureModule.Instance != null) UnityEngine.Object.Destroy(ExposureModule.Instance.gameObject);
            foreach (string file in writtenFiles)
                if (file != null && File.Exists(file)) File.Delete(file);
            Application.logMessageReceived -= Collect;
            LogAssert.NoUnexpectedReceived();
            Assert.IsEmpty(unexpectedLogs, "Unexpected warnings or errors:\n" + string.Join("\n", unexpectedLogs));
        }

        private void Collect(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Log) unexpectedLogs.Add($"{type}: {message}");
        }

        [UnityTest]
        public IEnumerator StressorsSudsSuggestionAndSessionEnd()
        {
            SceneManager.LoadScene("ShopScene_ExposureLab", LoadSceneMode.Single);
            yield return WaitUntil(() => ExposureModule.Instance != null && ExposureModule.Instance.Panel != null,
                "The lab did not attach to the shop");
            ExposureModule module = ExposureModule.Instance;
            ShopManager shop = module.Shop;
            Assert.AreEqual("ShopScene", SceneManager.GetActiveScene().name, "The core scene is loaded unchanged");
            Assert.IsTrue(module.Logger.IsRunning, "A session runs from the start");
            Assert.IsFalse(module.Dialogue.Enabled, "AI dialogue is off by default");
            Assert.IsFalse(module.Voice.Enabled, "Voice is off by default");
            Camera cam = Camera.main;
            Rect fullRect = cam.rect;
            float fullFov = cam.fieldOfView;
            module.Panel.SetOpen(true);
            yield return null;
            yield return SplitViewKeepsTheShopClickable(module, cam);
            module.Panel.SetOpen(false);
            Assert.AreEqual(fullRect, cam.rect, "Hiding the panel restores the full-screen view");
            Assert.AreEqual(fullFov, cam.fieldOfView, 0.01f);
            module.Panel.SetOpen(true);

            // Stressor: queue pressure 1 through the panel.
            Press(module, "Queue1");
            Assert.AreEqual(1, module.QueueLevel);
            Assert.AreEqual(1, Customers());
            Assert.AreEqual(1, module.Assistant.Engine.Level, "Queue 1, Friendly is ladder step 1");
            yield return null;

            // A purchase: the SUDS prompt comes between "pack it up" and the goodbye.
            ShelfItem item = UnityEngine.Object.FindObjectsByType<ShelfItem>(FindObjectsSortMode.InstanceID)[0];
            item.OnClicked();
            yield return WaitUntil(() => shop.IsIdle, "Item flight did not finish");
            PressCore("CheckoutButton");
            PressCore("CheckoutButton");
            yield return null;
            Assert.IsTrue(module.Suds.IsOpen, "SUDS prompt before the goodbye");
            Assert.IsFalse(Submit(module).interactable, "Submit locked until the slider is touched");
            yield return Rate(module, 20);
            StringAssert.Contains(shop.Shopkeeper.Lines.Goodbye, Bubble());

            // Two more ratings on request ("Ask SUDS now"), shown at the next calm moment.
            foreach (int rating in new[] { 15, 10 })
            {
                Press(module, "AskSuds");
                yield return WaitUntil(() => module.Suds.IsOpen, "SUDS on request did not open");
                yield return Rate(module, rating);
            }

            // Three ratings below 30 at queue 1: the assistant suggests one step up; Apply sets it.
            Suggestion suggestion = module.Assistant.Current;
            Assert.IsNotNull(suggestion, "Step-up suggestion after three calm ratings");
            Assert.AreEqual(SuggestionDirection.StepUp, suggestion.Direction);
            Assert.IsTrue(Find(module, "Apply").GetComponent<Button>().interactable);
            Press(module, "Apply");
            Assert.AreEqual(2, module.QueueLevel);
            Assert.AreEqual(2, Customers());
            Assert.IsNull(module.Assistant.Current);

            // Stressor: manner through the panel; only the lines change.
            Press(module, "MannerImpatient");
            Assert.AreEqual(ShopkeeperManner.Impatient, module.Manner);
            Assert.AreEqual(MannerLines.For(ShopkeeperManner.Impatient).Goodbye, shop.Shopkeeper.Lines.Goodbye);

            // End session: CSV and chart written, summary shown.
            Press(module, "EndSession");
            yield return null;
            string csv = module.Logger.LastCsvPath;
            writtenFiles.Add(csv);
            writtenFiles.Add(module.LastChartPath);
            Assert.IsFalse(module.Logger.IsRunning);
            Assert.IsTrue(File.Exists(csv), "Session CSV written");
            Assert.IsTrue(File.Exists(module.LastChartPath), "Session chart PNG written");
            Assert.IsTrue(module.Summary.IsOpen, "Summary shown");

            string text = File.ReadAllText(csv);
            Assert.AreEqual(3, Count(text, ",SudsRating,"));
            StringAssert.Contains("trigger=checkout", text);
            StringAssert.Contains("trigger=therapist", text);
            Assert.AreEqual(1, Count(text, ",SuggestionShown,"));
            Assert.AreEqual(1, Count(text, ",SuggestionApplied,"));
            StringAssert.Contains(",StressorChanged,", text);
            StringAssert.Contains("Impatient", text);
            StringAssert.Contains(",SessionEnd,", text);
            Assert.AreEqual(0, Count(text, "source=ai"), "Scripted lines only without AI dialogue");

            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>With the panel open the shop camera draws right of it, and every shelf item
        /// and the speech bubble lie in that view, where a click ray reaches the item.</summary>
        private static IEnumerator SplitViewKeepsTheShopClickable(ExposureModule module, Camera cam)
        {
            Assert.IsTrue(module.View.IsSplit, "Split view while the panel is open");
            var panel = (RectTransform)Find(module, "Panel").transform;
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float panelRight = RectTransformUtility.WorldToScreenPoint(null, corners[2]).x;
            Assert.GreaterOrEqual(cam.pixelRect.xMin, panelRight - 1f, "The shop view starts right of the panel");
            Assert.AreEqual(Screen.width, cam.pixelRect.xMax, 1f, "The shop view reaches the right edge");

            foreach (ShelfItem item in UnityEngine.Object.FindObjectsByType<ShelfItem>(FindObjectsSortMode.None))
            {
                Collider col = item.GetComponent<Collider>();
                Vector3 p = cam.WorldToScreenPoint(col.bounds.center);
                Assert.IsTrue(p.z > 0 && cam.pixelRect.Contains(p), $"{item.name} is in the shop view (screen {Screen.width}x{Screen.height}, view {cam.pixelRect}, item at {p}, fov {cam.fieldOfView})");
                Assert.IsTrue(Physics.Raycast(cam.ScreenPointToRay(p), out RaycastHit hit, 50f) && hit.collider == col,
                    $"A click on {item.name} reaches it");
            }
            var bubble = UnityEngine.Object.FindAnyObjectByType<SpeechBubble>(FindObjectsInactive.Include);
            Vector3 b = cam.WorldToScreenPoint(bubble.transform.position);
            Assert.IsTrue(cam.pixelRect.Contains(b), "The speech bubble stays in the shop view");
            yield return null;
        }

        private static IEnumerator Rate(ExposureModule module, int rating)
        {
            Slider slider = Find(module, "Slider").GetComponent<Slider>();
            slider.value = rating * slider.maxValue / 100f; // the user drags the slider
            Button submit = Submit(module);
            Assert.IsTrue(submit.interactable, "Submit enabled after touching the slider");
            submit.onClick.Invoke();
            yield return null;
            Assert.IsFalse(module.Suds.IsOpen, "Prompt closes on Submit");
            Assert.AreEqual(rating, module.Logger.Log.SudsRatings.Last().Rating);
        }

        private static Button Submit(ExposureModule module) => Find(module, "Submit").GetComponent<Button>();

        private static int Customers() =>
            UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Count(t => t.name.StartsWith("QueueCustomer_") && t.gameObject.activeInHierarchy);

        private static int Count(string text, string part)
        {
            int n = 0;
            for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + 1, StringComparison.Ordinal)) n++;
            return n;
        }

        private static string Bubble() =>
            UnityEngine.Object.FindAnyObjectByType<SpeechBubble>(FindObjectsInactive.Include)
                .GetComponentInChildren<TextMeshProUGUI>(true).text;

        private static GameObject Find(ExposureModule module, string name) =>
            module.GetComponentsInChildren<Transform>(true).First(t => t.name == name).gameObject;

        private static void Press(ExposureModule module, string name)
        {
            GameObject go = Find(module, name);
            Assert.IsTrue(go.activeInHierarchy, $"{name} is visible");
            go.GetComponent<Button>().onClick.Invoke();
        }

        private static void PressCore(string name)
        {
            GameObject go = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == name).gameObject;
            Assert.IsTrue(go.activeInHierarchy, $"{name} is visible");
            go.GetComponent<Button>().onClick.Invoke();
        }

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
