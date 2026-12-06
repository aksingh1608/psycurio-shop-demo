using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// EXPLORATORY attention distribution: each frame, which region of the shop the mouse is over
    /// (Shelf, Counter and register, Shopkeeper, Queue area, or elsewhere), summed per session.
    /// The regions are trigger boxes on the built-in Ignore Raycast layer, which the shop's own
    /// click raycast skips, so they are never clickable and never block a click. Time with the
    /// mouse over lab UI or with a lab overlay open is not counted. Dwell times go into the CSV
    /// when the session ends.
    /// </summary>
    public class AttentionTracker : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        private ExposureModule module;
        private Camera cam;
        private readonly List<GameObject> queueAreas = new();

        public AttentionTally Tally { get; } = new AttentionTally();
        /// <summary>The tally of the last ended session (copied when it ends).</summary>
        public AttentionTally LastSession { get; private set; } = new AttentionTally();

        public void Init(ExposureModule owner)
        {
            module = owner;
            cam = Camera.main;
            BuildAreas();
            module.Logger.SessionStarted += _ => Tally.Reset();
            module.Logger.SessionEnding += log =>
            {
                foreach (AttentionRegion r in AttentionTally.Regions) log.LogAttention(Tally.Detail(r));
                LastSession = Copy(Tally);
            };
        }

        private static AttentionTally Copy(AttentionTally source)
        {
            var copy = new AttentionTally();
            foreach (AttentionRegion r in AttentionTally.Regions) copy.Add(r, source.Seconds(r));
            return copy;
        }

        private void Update()
        {
            if (module == null || cam == null || Mouse.current == null || !module.Logger.IsRunning) return;
            if (module.Suds.IsOpen || (module.Summary != null && module.Summary.IsOpen)) return;
            if (BlocksWorldInput.IsPointerOverBlockingUi() || !module.View.ContainsPointer()) return;

            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            AttentionRegion region = AttentionRegion.Elsewhere;
            if (Physics.Raycast(ray, out RaycastHit hit, 50f, 1 << IgnoreRaycastLayer, QueryTriggerInteraction.Collide) &&
                hit.collider.TryGetComponent(out AttentionArea area))
                region = area.Region;
            Tally.Add(region, Time.unscaledDeltaTime);
        }

        private void BuildAreas()
        {
            // The shelf unit the visual pass builds ("Gondola"), the original shelf if active, and the items.
            Bounds shelf = Grow(BoundsOf(GameObject.Find("Gondola")), BoundsOf(GameObject.Find("Shelf")));
            foreach (ShelfItem item in FindObjectsByType<ShelfItem>(FindObjectsSortMode.None))
                shelf = Grow(shelf, BoundsOf(item.gameObject));
            AddArea(AttentionRegion.Shelf, shelf, 0.05f);

            AddArea(AttentionRegion.Counter, BoundsOf(GameObject.Find("Counter")), 0.02f);
            var register = FindAnyObjectByType<CashRegister>();
            if (register != null) AddArea(AttentionRegion.Counter, BoundsOf(register.gameObject), 0.02f);

            if (module.Shop != null && module.Shop.Shopkeeper != null)
                AddArea(AttentionRegion.Shopkeeper, BoundsOf(module.Shop.Shopkeeper.gameObject), 0.05f);

            // One box per waiting customer, active only while that customer stands there.
            Vector3[] spots = module.QueueSpots ?? new Vector3[0];
            foreach (Vector3 spot in spots)
                queueAreas.Add(AddArea(AttentionRegion.Queue, new Bounds(spot + Vector3.up * 0.9f, new Vector3(0.55f, 1.8f, 0.5f)), 0f));
            UpdateQueueAreas();
            module.StressorsChanged += UpdateQueueAreas;
        }

        private void UpdateQueueAreas()
        {
            for (int i = 0; i < queueAreas.Count; i++)
                if (queueAreas[i] != null) queueAreas[i].SetActive(i < module.QueueLevel);
        }

        private static Bounds Grow(Bounds a, Bounds b)
        {
            if (a.size == Vector3.zero) return b;
            if (b.size != Vector3.zero) a.Encapsulate(b);
            return a;
        }

        private static Bounds BoundsOf(GameObject go)
        {
            if (go == null) return new Bounds();
            // Visible renderers only: some original placeholder meshes are switched off by the visual pass.
            var b = new Bounds();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                if (r.enabled) b = Grow(b, r.bounds);
            return b;
        }

        private GameObject AddArea(AttentionRegion region, Bounds bounds, float margin)
        {
            if (bounds.size == Vector3.zero) return null;
            var go = new GameObject("AttentionArea_" + region) { layer = IgnoreRaycastLayer };
            go.transform.SetParent(transform, false);
            go.transform.position = bounds.center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = bounds.size + Vector3.one * margin * 2f;
            go.AddComponent<AttentionArea>().Region = region;
            return go;
        }
    }
}
