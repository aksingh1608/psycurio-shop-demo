using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Marks a canvas whose UI should swallow mouse input, so a click on a panel does not
    /// also click the shelf item behind it. ExposureModule registers
    /// <see cref="IsPointerOverBlockingUi"/> as ClickManager.WorldInputBlocked.
    /// Only canvases with this marker block; the shop's own UI keeps its behavior.
    /// </summary>
    public class BlocksWorldInput : MonoBehaviour
    {
        private static readonly List<RaycastResult> Results = new();
        private static PointerEventData pointerData;
        private static EventSystem pointerDataOwner;

        public static bool IsPointerOverBlockingUi()
        {
            EventSystem es = EventSystem.current;
            if (es == null || Mouse.current == null) return false;

            if (pointerData == null || pointerDataOwner != es)
            {
                pointerData = new PointerEventData(es);
                pointerDataOwner = es;
            }
            pointerData.position = Mouse.current.position.ReadValue();
            Results.Clear();
            es.RaycastAll(pointerData, Results);
            foreach (RaycastResult r in Results)
                if (r.gameObject != null && r.gameObject.GetComponentInParent<BlocksWorldInput>() != null)
                    return true;
            return false;
        }
    }
}
