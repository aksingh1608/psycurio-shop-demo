using System.IO;
using PsyCurio.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PsyCurio.ExposureLab.EditorTools
{
    /// <summary>
    /// Renders the Exposure Lab views of the fixed camera to docs/screens/exposure-lab, without
    /// entering Play mode (no -nographics: the GPU must render):
    /// -executeMethod PsyCurio.ExposureLab.EditorTools.ExposureLabPreviewCapture.Capture
    /// It opens the core ShopScene, attaches a temporary ExposureModule as Play mode would and
    /// renders: therapist panel open with queue pressure 3 and a suggestion (panel_queue3.png), the SUDS prompt
    /// (suds.png) and the summary of a sample session (summary.png). The scene is reopened
    /// afterwards and never saved.
    /// </summary>
    public static class ExposureLabPreviewCapture
    {
        private const string ShopScenePath = "Assets/Scenes/ShopScene.unity";
        private const string OutFolder = "docs/screens/exposure-lab";

        [MenuItem("Tools/PsyCurio/Exposure Lab/Capture Preview Screens")]
        public static void Capture() => CaptureTo(OutFolder, false);

        /// <summary>
        /// The same views at 1920x1080 and 1280x720 into docs/screens/tmp/&lt;size&gt;/exposure-lab,
        /// plus the panel with a tooltip open, with the UI layout check (exit code 1 on any issue):
        /// -executeMethod PsyCurio.ExposureLab.EditorTools.ExposureLabPreviewCapture.CaptureReview
        /// </summary>
        [MenuItem("Tools/PsyCurio/Exposure Lab/Capture Review Screens (1080p and 720p)")]
        public static void CaptureReview()
        {
            UiLayoutCheck.Reset();
            try
            {
                foreach (Vector2Int size in PreviewCapture.ReviewSizes)
                {
                    PreviewCapture.SetResolution(size.x, size.y);
                    CaptureTo(Path.Combine(PreviewCapture.ReviewFolder, $"{size.x}x{size.y}", "exposure-lab"), true);
                }
            }
            finally
            {
                PreviewCapture.SetResolution(1920, 1080);
            }
            UiLayoutCheck.Finish();
        }

        private static void CaptureTo(string outFolder, bool review)
        {
            var scene = EditorSceneManager.OpenScene(ShopScenePath, OpenSceneMode.Single);
            GameObject temp = null;
            try
            {
                Directory.CreateDirectory(outFolder);
                Camera main = Camera.main;
                var shop = Object.FindAnyObjectByType<ShopManager>();
                if (main == null || shop == null) throw new System.Exception("ShopScene needs a Main Camera and a ShopManager");

                // The module as the lab scene configures it, attached without Play mode.
                temp = new GameObject("ExposureLab (preview)");
                var module = temp.AddComponent<ExposureModule>();
                var so = new SerializedObject(module);
                Texture2D[] outfits = ExposureLabInstaller.LoadOutfits();
                SerializedProperty prop = so.FindProperty("customerOutfits");
                prop.arraySize = outfits.Length;
                for (int i = 0; i < outfits.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = outfits[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                module.Initialize(shop);

                PreviewCapture.SetButtons(false);
                PreviewCapture.SetBubble(main, null);
                module.Panel.SetQueue(QueueController.MaxCustomers);
                // Three calm ratings at queue 3, Friendly: the assistant suggests one step up.
                foreach (int rating in new[] { 25, 20, 15 }) module.Logger.RecordSuds(rating, "therapist");
                module.Panel.SetOpen(true);
                module.Panel.RefreshLive();
                PreviewCapture.ShowOverlayInRenders(main); // after the lab canvases exist
                module.Panel.FitAboveBottomUi(); // measured on the render target, as at runtime

                // 1. Therapist panel, queue pressure 3, a step-up suggestion waiting for Apply or Dismiss.
                PreviewCapture.RenderPosed(main, Path.Combine(outFolder, "panel_queue3.png"));

                if (review)
                {
                    // Hover help of the longest tooltip, beside the panel.
                    var help = module.Panel.GetComponentsInChildren<UiTooltip>(true);
                    UiTooltip longest = help[0];
                    foreach (UiTooltip t in help) if (t.Text.Length > longest.Text.Length) longest = t;
                    module.Panel.Tooltip.Show(longest);
                    PreviewCapture.RenderPosed(main, Path.Combine(outFolder, "panel_tooltip.png"));
                    module.Panel.Tooltip.Hide(longest);
                }

                // 2. SUDS prompt as the user first sees it (Submit locked until the slider is touched).
                module.Panel.SetOpen(false);
                module.Suds.Show(_ => { });
                PreviewCapture.RenderPosed(main, Path.Combine(outFolder, "suds.png"));
                module.Suds.Hide();

                // 3. Summary of a sample session (fixed clock and ID, so the image is reproducible).
                // A neutral path: the real one would show this machine's user and folders in the image.
                SessionLog sample = SampleSession();
                Texture2D chart = SessionChart.Render(SessionChartData.From(sample, module.Rules));
                string folder = "[persistentDataPath]/sessions";
                module.Summary.Show(sample, $"{folder}/session_{sample.SessionId}.csv", chart,
                    $"{folder}/session_{sample.SessionId}_chart.png", ExposureModule.AttentionNote(SampleAttention()), null);
                PreviewCapture.RenderPosed(main, Path.Combine(outFolder, "summary.png"));

                Debug.Log($"[ExposureLabPreviewCapture] Wrote screens to {Path.GetFullPath(outFolder)}");
            }
            finally
            {
                ClickManager.WorldInputBlocked = null;
                PreviewCapture.EndOverlay();
                if (temp != null) Object.DestroyImmediate(temp);
                foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (go != null && go.name.StartsWith("QueueCustomer_")) Object.DestroyImmediate(go);
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single); // discard every preview change
            }
        }

        private static AttentionTally SampleAttention()
        {
            var t = new AttentionTally();
            t.Add(AttentionRegion.Shelf, 121);
            t.Add(AttentionRegion.Counter, 64);
            t.Add(AttentionRegion.Shopkeeper, 38);
            t.Add(AttentionRegion.Queue, 47);
            t.Add(AttentionRegion.Elsewhere, 39);
            return t;
        }

        private static SessionLog SampleSession()
        {
            double now = 0;
            var log = new SessionLog(() => now, "3f2a9c1e5b7d4e0f8a6c2b9d1e4f7a3c");
            log.SetInitialStressor(SessionLogger.QueueStressor, "1");
            log.SetInitialStressor(SessionLogger.MannerStressor, "Friendly");
            log.Start();

            var cart = new Cart();
            cart.CheckoutConfirmed += log.LogCheckoutConfirmed;
            void Add(string name, decimal price) { now += 4.2; cart.TryAdd(name, price); log.LogItemAdded(name, price); }
            void Buy(double hesitation, int suds)
            {
                now += hesitation; cart.BeginCheckout(); log.LogCheckoutOpened(cart.Count);
                now += 2.0; cart.Confirm();
                now += 5.0; log.LogSuds(suds, "checkout");
            }
            void Step(string queue, string manner)
            {
                now += 4; log.LogSuggestion(SessionEventType.SuggestionShown, "sample");
                now += 6; log.LogSuggestion(SessionEventType.SuggestionApplied, "sample");
                if (queue != null) log.LogStressor(SessionLogger.QueueStressor, queue);
                if (manner != null) log.LogStressor(SessionLogger.MannerStressor, manner);
            }

            Add("Apple", 1.50m); Buy(6.8, 25);
            now += 20; log.LogSuds(20, "therapist");
            now += 25; log.LogSuds(15, "timer");
            Step("2", null);
            Add("Bottle", 2.20m); Add("Can", 0.90m); Buy(9.5, 35);
            now += 30; log.LogSuds(25, "timer");
            now += 30; log.LogSuds(20, "timer");
            now += 25; log.LogSuds(15, "therapist");
            Step("3", null);
            Add("Box", 4.00m); Buy(14.0, 55);
            now += 30; log.LogSuds(75, "timer");
            now += 4; log.LogSuggestion(SessionEventType.SuggestionShown, "sample");
            now += 8; log.LogSuggestion(SessionEventType.SuggestionDismissed, "sample");
            now += 40; log.LogSuds(50, "timer");
            now += 9.0; log.End();
            return log;
        }
    }
}
