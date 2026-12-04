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
        public static void Capture()
        {
            var scene = EditorSceneManager.OpenScene(ShopScenePath, OpenSceneMode.Single);
            GameObject temp = null;
            try
            {
                Directory.CreateDirectory(OutFolder);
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

                // 1. Therapist panel, queue pressure 3, a step-up suggestion waiting for Apply or Dismiss.
                PreviewCapture.RenderPosed(main, Path.Combine(OutFolder, "panel_queue3.png"));

                // 2. SUDS prompt as the user first sees it (Submit locked until the slider is touched).
                module.Panel.SetOpen(false);
                module.Suds.Show(_ => { });
                PreviewCapture.RenderPosed(main, Path.Combine(OutFolder, "suds.png"));
                module.Suds.Hide();

                // 3. Summary of a sample session (fixed clock and ID, so the image is reproducible).
                // A neutral path: the real one would show this machine's user and folders in the image.
                SessionLog sample = SampleSession();
                module.Summary.Show(sample, $"[persistentDataPath]/sessions/session_{sample.SessionId}.csv", null);
                PreviewCapture.RenderPosed(main, Path.Combine(OutFolder, "summary.png"));

                Debug.Log($"[ExposureLabPreviewCapture] Wrote screens to {Path.GetFullPath(OutFolder)}");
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

        private static SessionLog SampleSession()
        {
            double now = 0;
            var log = new SessionLog(() => now, "3f2a9c1e5b7d4e0f8a6c2b9d1e4f7a3c");
            log.SetInitialStressor(SessionLogger.QueueStressor, "0");
            log.SetInitialStressor(SessionLogger.MannerStressor, "Friendly");
            log.Start();

            var cart = new Cart();
            cart.CheckoutConfirmed += log.LogCheckoutConfirmed;
            void Add(string name, decimal price) { now += 4.2; cart.TryAdd(name, price); log.LogItemAdded(name, price); }

            Add("Apple", 1.50m); Add("Bottle", 2.20m);
            now += 6.8; cart.BeginCheckout(); log.LogCheckoutOpened(cart.Count);
            now += 2.0; cart.Confirm();
            now += 5.0; log.LogSuds(30);

            now += 20; log.LogStressor(SessionLogger.QueueStressor, "3");
            now += 3; log.LogStressor(SessionLogger.MannerStressor, "Impatient");
            Add("Box", 4.00m); Add("Can", 0.90m); Add("Can", 0.90m);
            now += 11.5; cart.BeginCheckout(); log.LogCheckoutOpened(cart.Count);
            now += 2.0; cart.Confirm();
            now += 6.0; log.LogSuds(65);
            now += 9.0; log.End();
            return log;
        }
    }
}
