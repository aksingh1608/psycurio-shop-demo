using System.Collections;
using PsyCurio.Shop;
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

        [Header("Queue pressure")]
        [UnityEngine.Tooltip("World positions where waiting customers stand, first in line first. The line starts at the belt and runs back into the aisle, behind the user's spot.")]
        [SerializeField] private Vector3[] queueSpots = (Vector3[])DefaultQueueSpots.Clone();
        [UnityEngine.Tooltip("Point the waiting customers face: the user's spot in front of the counter.")]
        [SerializeField] private Vector3 queueFacePoint = DefaultQueueFacePoint;
        [UnityEngine.Tooltip("Body textures for the queue customers (clothing recoloured), one per customer.")]
        [SerializeField] private Texture2D[] customerOutfits;

        [Header("AI dialogue (optional, off by default)")]
        [UnityEngine.Tooltip("Anthropic model for the shopkeeper's small talk. The API key comes from the ANTHROPIC_API_KEY environment variable or ~/.config/psycurio-shop/anthropic_key, never from the project.")]
        [SerializeField] private string aiModel = AnthropicDialogueProvider.DefaultModel;

        [Header("Graded exposure")]
        [UnityEngine.Tooltip("Thresholds and ladder for the suggestions (placeholder defaults, not clinically validated).")]
        [SerializeField] private ExposureRules rules;

        public Texture2D[] CustomerOutfits => customerOutfits;

        /// <summary>The suggestion rules from the ExposureRules asset, or the placeholder defaults.</summary>
        public SuggestionRules Rules => rules != null ? rules.ToRules() : SuggestionRules.Default;

        /// <summary>Default waiting spots (also used by the editor preview renders).</summary>
        public static readonly Vector3[] DefaultQueueSpots =
        {
            new(0.55f, 0f, 0.95f),
            new(0.1f, 0f, 1.55f),
            new(-0.3f, 0f, 2.15f),
        };
        public static readonly Vector3 DefaultQueueFacePoint = new(2.0f, 0f, 0.4f);

        public SessionLogger Logger { get; private set; }
        public SudsPrompt Suds { get; private set; }
        public SudsScheduler SudsSchedule { get; private set; }
        public ExposureAssistant Assistant { get; private set; }
        public DialogueDirector Dialogue { get; private set; }
        public AttentionTracker Attention { get; private set; }
        public SpokenLines Voice { get; private set; }
        public SplitView View { get; private set; }
        public Vector3[] QueueSpots => queueSpots;
        /// <summary>Chart of the last ended session and its PNG path (null if not written).</summary>
        public Texture2D LastChart { get; private set; }
        public string LastChartPath { get; private set; }

        /// <summary>Queue length or shopkeeper manner changed (by the therapist or an applied suggestion).</summary>
        public event System.Action StressorsChanged;
        public int QueueLevel => Queue != null ? Queue.Level : 0;
        public QueueController Queue { get; private set; }
        public TherapistPanel Panel { get; private set; }
        public SessionSummary Summary { get; private set; }
        public ShopManager Shop { get; private set; }
        public ShopkeeperManner Manner { get; private set; } = ShopkeeperManner.Friendly;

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
            Logger.SessionEnded += SaveChart;

            Queue = gameObject.AddComponent<QueueController>();
            if (Shop.Shopkeeper != null)
                Queue.Init(Shop.Shopkeeper.gameObject, queueSpots, queueFacePoint, customerOutfits);
            Logger.SetStressor(SessionLogger.QueueStressor, "0");
            Logger.SetStressor(SessionLogger.MannerStressor, Manner.ToString());

            Logger.BeginSession();

            // SUDS rating between the confirmed purchase and the shopkeeper's goodbye.
            Suds = gameObject.AddComponent<SudsPrompt>();
            Suds.EnsureBuilt();
            Shop.CheckoutGate = this;
            SudsSchedule = gameObject.AddComponent<SudsScheduler>();
            SudsSchedule.Init(this);

            Dialogue = gameObject.AddComponent<DialogueDirector>();
            Dialogue.Init(this, aiModel);

            Voice = gameObject.AddComponent<SpokenLines>();
            Voice.Init(this);

            Attention = gameObject.AddComponent<AttentionTracker>();
            Attention.Init(this);

            View = gameObject.AddComponent<SplitView>();
            View.Init(Camera.main);

            Assistant = gameObject.AddComponent<ExposureAssistant>();
            Assistant.Init(this);

            Panel = gameObject.AddComponent<TherapistPanel>();
            Panel.Init(this);

            Summary = gameObject.AddComponent<SessionSummary>();
            Summary.EnsureBuilt();
            Panel.EndSessionPressed += (log, csvPath) =>
                Summary.Show(log, csvPath, LastChart, LastChartPath, AttentionNote(Attention.LastSession), StartNewSession);

            // No world clicks through the lab's panels, nor outside the shop view while it is split.
            ClickManager.WorldInputBlocked = () => BlocksWorldInput.IsPointerOverBlockingUi() || !View.ContainsPointer();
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
                Logger.RecordSuds(rating, "checkout");
                proceed();
            });
        }

        /// <summary>Summary text for the attention tally, with its exploratory label.</summary>
        public static string AttentionNote(AttentionTally tally) =>
            "\n<color=#2BB3A3><b>ATTENTION (HOVER TIME)</b></color>\n" + tally.Describe() +
            $"\n<size=85%><i>{AttentionTally.Disclaimer}</i></size>";

        /// <summary>Renders the chart of an ended session and saves it as a PNG next to its CSV.</summary>
        private void SaveChart(SessionLog log, string csvPath)
        {
            if (LastChart != null) Destroy(LastChart);
            LastChart = SessionChart.Render(SessionChartData.From(log, Rules));
            LastChartPath = null;
            if (csvPath == null) return;
            try
            {
                LastChartPath = SessionChart.SavePng(LastChart, System.IO.Path.GetDirectoryName(csvPath), log.SessionId);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[ExposureModule] Could not write the session chart: {e.Message}");
            }
        }

        /// <summary>Gives the shopkeeper the lines of a manner and logs the change.</summary>
        public void SetManner(ShopkeeperManner manner)
        {
            Manner = manner;
            ApplyLines();
            if (Logger != null) Logger.SetStressor(SessionLogger.MannerStressor, manner.ToString());
            StressorsChanged?.Invoke();
        }

        /// <summary>Gives the shopkeeper the manner's lines, with AI lines where the dialogue has them.</summary>
        public void ApplyLines()
        {
            if (Shop == null || Shop.Shopkeeper == null) return;
            ShopkeeperLines scripted = MannerLines.For(Manner);
            Shop.Shopkeeper.Lines = Dialogue != null ? Dialogue.Compose(scripted) : scripted;
        }

        /// <summary>Sets how many customers wait in line (0 to 3) and logs the change.</summary>
        public void SetQueue(int level)
        {
            if (Queue == null) return;
            Queue.SetLevel(level);
            Logger.SetStressor(SessionLogger.QueueStressor, Queue.Level.ToString());
            StressorsChanged?.Invoke();
        }

        /// <summary>Ends the running session (writing its CSV), clears the counter and starts a new one.
        /// Stressor levels stay as the therapist set them.</summary>
        public void StartNewSession()
        {
            if (Suds != null && Suds.IsOpen) return;
            if (Summary != null) Summary.Hide();
            if (Logger.IsRunning) Logger.EndSession();
            Shop.ClearCounterQuietly();
            if (Shop.Shopkeeper != null)
            {
                Shop.Shopkeeper.Wave();
                Shop.Shopkeeper.Speak(Shop.Shopkeeper.Lines.Welcome, 3.5f);
            }
            Logger.BeginSession();
        }

        private void OnDestroy()
        {
            if (Shop != null && ReferenceEquals(Shop.CheckoutGate, this)) Shop.CheckoutGate = null;
            if (Shop != null && Shop.Shopkeeper != null) Shop.Shopkeeper.Lines = PsyCurio.Shop.ShopkeeperLines.Default;
            if (Instance == this)
            {
                ClickManager.WorldInputBlocked = null;
                Instance = null;
            }
        }
    }
}
