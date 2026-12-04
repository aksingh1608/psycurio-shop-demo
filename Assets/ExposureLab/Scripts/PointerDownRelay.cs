using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PsyCurio.ExposureLab
{
    /// <summary>Reports a pointer press on its GameObject (used to notice a first slider touch).</summary>
    public class PointerDownRelay : MonoBehaviour, IPointerDownHandler
    {
        public event Action Pressed;
        public void OnPointerDown(PointerEventData eventData) => Pressed?.Invoke();
    }
}
