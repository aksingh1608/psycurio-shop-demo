using System.Collections.Generic;
using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Queue pressure stressor: spawns 0 to 3 idle customers waiting near the counter.
    /// Customers are copies of the shopkeeper model in the Idle state with their own outfit
    /// texture (only the clothing is recoloured), hair tint and height, so they read as
    /// different people; every collider and interaction script is removed so they cannot be
    /// clicked. The shopkeeper's own materials and animator are never changed.
    /// </summary>
    public class QueueController : MonoBehaviour
    {
        public const int MaxCustomers = 3;

        private static readonly Color[] HairTints =
        {
            new(0.55f, 0.42f, 0.32f),
            new(0.28f, 0.24f, 0.22f),
            new(0.85f, 0.80f, 0.72f),
        };

        /// <summary>Height relative to the shopkeeper, per queue position.</summary>
        private static readonly float[] HeightScales = { 1.03f, 0.96f, 1.0f };

        private readonly List<GameObject> customers = new();
        private GameObject source;
        private Vector3[] spots;
        private Vector3 lookAt;
        private Texture2D[] outfits;

        public int Level => customers.Count;

        /// <param name="template">Character to copy (the shopkeeper).</param>
        /// <param name="queueSpots">World positions of the waiting spots, first in line first.</param>
        /// <param name="facePoint">Point the customers look toward (the user's spot at the counter).</param>
        /// <param name="customerOutfits">Optional body textures, one per customer.</param>
        public void Init(GameObject template, Vector3[] queueSpots, Vector3 facePoint, Texture2D[] customerOutfits = null)
        {
            source = template;
            spots = queueSpots;
            lookAt = facePoint;
            outfits = customerOutfits;
        }

        public void SetLevel(int level)
        {
            level = Mathf.Clamp(level, 0, Mathf.Min(MaxCustomers, spots?.Length ?? 0));
            if (source == null) return;

            while (customers.Count > level)
            {
                int last = customers.Count - 1;
                if (customers[last] != null) Destroy(customers[last]);
                customers.RemoveAt(last);
            }
            while (customers.Count < level)
                customers.Add(SpawnCustomer(customers.Count));
        }

        private GameObject SpawnCustomer(int index)
        {
            Texture2D outfit = outfits != null && outfits.Length > 0 ? outfits[index % outfits.Length] : null;
            GameObject copy = CreateCustomer(source, index, spots[index], lookAt, outfit);
            copy.transform.SetParent(transform, true);
            return copy;
        }

        /// <summary>
        /// Creates one waiting customer from the template. Works in Play mode and in edit mode
        /// (the editor preview uses it), so it only uses immediate destruction on the inactive copy.
        /// </summary>
        public static GameObject CreateCustomer(GameObject template, int index, Vector3 position, Vector3 facePoint,
            Texture2D outfit = null)
        {
            // Copy under an inactive holder so no Awake/Start of the copied scripts ever runs.
            var holder = new GameObject("QueueSpawnHolder");
            holder.SetActive(false);
            GameObject copy = Instantiate(template, holder.transform);
            copy.name = $"QueueCustomer_{index + 1}";

            StripInteraction(copy);
            Dress(copy, outfit, HairTints[index % HairTints.Length]);

            Vector3 dir = facePoint - position;
            dir.y = 0;
            Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : copy.transform.rotation;

            copy.transform.SetParent(null, false);
            copy.transform.SetPositionAndRotation(position, rot);
            copy.transform.localScale = template.transform.lossyScale * HeightScales[index % HeightScales.Length];
            DestroyImmediate(holder);

            if (copy.TryGetComponent(out Animator animator))
                animator.speed = Random.Range(0.85f, 1.1f); // breathing out of sync looks more natural

            copy.SetActive(true);
            return copy;
        }

        private static void StripInteraction(GameObject go)
        {
            // Speech bubble and any other UI on the copy
            foreach (Canvas c in go.GetComponentsInChildren<Canvas>(true))
                if (c != null && c.gameObject != go) DestroyImmediate(c.gameObject);

            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb is IClickable || mb is IHoverInfo || mb is HoverHighlight || mb is Shopkeeper)
                    DestroyImmediate(mb);

            foreach (Collider col in go.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(col);
        }

        private static void Dress(GameObject go, Texture2D outfit, Color hairTint)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                // New material instances so the shopkeeper keeps hers (also safe in edit mode).
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = new Material(mats[i]) { name = mats[i].name + " (queue customer)" };
                    bool hair = mats[i].name.ToLowerInvariant().Contains("hair");
                    if (hair && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * hairTint);
                    else if (!hair && outfit != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", outfit);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        private void OnDestroy()
        {
            foreach (GameObject c in customers)
                if (c != null) Destroy(c);
        }
    }
}
