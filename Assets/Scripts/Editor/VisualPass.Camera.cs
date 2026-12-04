using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>Step 1.2: one fixed camera framing shelf, counter and shopkeeper.</summary>
public static partial class VisualPass
{
    // Step 1.2: camera --------------------------------------------------------

    private static readonly Vector3 CameraPosition = new(0.7f, 1.85f, -3.2f);
    private static readonly Vector3 CameraTarget = new(0.75f, 1.2f, 1.8f);
    private const float CameraFov = 50f;

    /// <summary>Shelf centre x: moved 0.7 m toward the counter so the scene fills the frame.</summary>
    private const float ShelfCenterX = -2.3f;
    private static readonly Dictionary<string, float> ItemX = new()
    {
        { "Item_Apple", -3.4f }, { "Item_Bottle", -2.6f }, { "Item_Box", -1.8f }, { "Item_Can", -1.05f },
    };

    static partial void CameraComposition()
    {
        GameObject shelf = FindInScene("Shelf");
        if (shelf != null)
        {
            Vector3 p = shelf.transform.position;
            shelf.transform.position = new Vector3(ShelfCenterX, p.y, p.z);
        }
        foreach (var kv in ItemX)
        {
            GameObject item = FindInScene(kv.Key);
            if (item == null) continue;
            Vector3 p = item.transform.position;
            item.transform.position = new Vector3(kv.Value, p.y, p.z);
        }

        Camera cam = Camera.main;
        cam.transform.position = CameraPosition;
        cam.transform.rotation = Quaternion.LookRotation(CameraTarget - CameraPosition);
        cam.fieldOfView = CameraFov;
        EditorUtility.SetDirty(cam.transform);
        EditorUtility.SetDirty(cam);
    }
}
