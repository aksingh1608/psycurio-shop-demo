using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class ClickManager : MonoBehaviour
{
    [SerializeField] private float maxDistance = 50f;
    private Camera cam;
    private HoverHighlight hovered;
    private Component hoveredInfoOwner;

    /// <summary>
    /// Optional, for a layer on top of the shop: returns true while the mouse is over that
    /// layer's UI, so hover and clicks do not also reach the shop behind it.
    /// </summary>
    public static Func<bool> WorldInputBlocked { get; set; }

    private void Awake() => cam = Camera.main;

    private void Update()
    {
        if (Mouse.current == null) return;

        if (WorldInputBlocked != null && WorldInputBlocked())
        {
            ClearHover();
            return;
        }

        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, maxDistance);

        // Scale highlight
        HoverHighlight newHover = hitSomething
            ? hit.collider.GetComponentInParent<HoverHighlight>() : null;
        if (newHover != hovered)
        {
            if (hovered != null) hovered.SetHovered(false);
            hovered = newHover;
            if (hovered != null) hovered.SetHovered(true);
        }

        // Tooltip
        IHoverInfo info = hitSomething
            ? hit.collider.GetComponentInParent<IHoverInfo>() : null;
        Component newInfoOwner = info as Component;
        if (newInfoOwner != hoveredInfoOwner)
        {
            hoveredInfoOwner = newInfoOwner;
            if (info != null) Tooltip.Instance.Show(info.HoverText);
            else Tooltip.Instance.Hide();
        }

        // Click
        if (hitSomething && Mouse.current.leftButton.wasPressedThisFrame)
            hit.collider.GetComponentInParent<IClickable>()?.OnClicked();
    }

    private void ClearHover()
    {
        if (hovered != null) hovered.SetHovered(false);
        hovered = null;
        if (hoveredInfoOwner != null)
        {
            hoveredInfoOwner = null;
            Tooltip.Instance.Hide();
        }
    }
}