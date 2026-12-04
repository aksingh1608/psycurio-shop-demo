using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Entry point of the Exposure Lab, an optional layer on top of the shop. It lives in
    /// ShopScene_ExposureLab, which holds nothing else: on Play it keeps itself alive and loads
    /// the unchanged core ShopScene, then attaches to the shop only through the shop's neutral
    /// extension points. The core scene and code know nothing about it.
    /// </summary>
    public class ExposureModule : MonoBehaviour, ICheckoutGate
    {
        public const string ShopSceneName = "ShopScene";

        public static ExposureModule Instance { get; private set; }

        public SessionLogger Logger { get; private set; }
        public SudsPrompt Suds { get; private set; }
        public ShopManager Shop { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            // The lab scene only holds this module; the shop is the core scene, loaded unchanged.
            if (!SceneManager.GetSceneByName(ShopSceneName).isLoaded)
                SceneManager.LoadScene(ShopSceneName, LoadSceneMode.Single);
        }

        private IEnumerator Start()
        {
            float timeout = Time.realtimeSinceStartup + 10f;
            while (ShopManager.Instance == null)
            {
                if (Time.realtimeSinceStartup > timeout)
                {
                    Debug.LogWarning("[ExposureModule] ShopScene did not load; the lab stays off.");
                    yield break;
                }
                yield return null;
            }
            Initialize(ShopManager.Instance);
        }

        /// <summary>Attaches the lab to a shop. Also used by the editor preview, outside Play mode.</summary>
        public void Initialize(ShopManager shop)
        {
            Shop = shop;

            Logger = gameObject.AddComponent<SessionLogger>();
            Logger.Bind(Shop);


            Logger.BeginSession();

            // SUDS rating between the confirmed purchase and the shopkeeper's goodbye.
            Suds = gameObject.AddComponent<SudsPrompt>();
            Suds.EnsureBuilt();
            Shop.CheckoutGate = this;

            ClickManager.WorldInputBlocked = BlocksWorldInput.IsPointerOverBlockingUi;
        }

        /// <summary>Shows the SUDS prompt before the goodbye. No prompt without a running session
        /// (after End session), because the rating would be lost.</summary>
        void ICheckoutGate.Run(System.Action proceed)
        {
            if (Logger == null || !Logger.IsRunning)
            {
                proceed();
                return;
            }
            Suds.Show(rating =>
            {
                Logger.RecordSuds(rating);
                proceed();
            });
        }

        private void OnDestroy()
        {
            if (Shop != null && ReferenceEquals(Shop.CheckoutGate, this)) Shop.CheckoutGate = null;
            if (Instance == this)
            {
                ClickManager.WorldInputBlocked = null;
                Instance = null;
            }
        }
    }
}
