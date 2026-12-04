using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>Step 1.3: shelf-edge price strips (white plate, dark bold euro price, brand).</summary>
public static partial class VisualPass
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Fictional brand shown on the price strip, per ItemData name.</summary>
    private static readonly Dictionary<string, string> Brands = new()
    {
        { "Apple", "Sonnenapfel" },
        { "Bottle", "Bergquell Mineralwasser" },
        { "Box", "Hafergold Haferflocken" },
        { "Can", "Zitronella Limonade" },
    };

    // Step 1.3: price strips --------------------------------------------------

    static partial void PriceStrips()
    {
        // June tags sat on the wall behind the shelf; the strips replace them.
        foreach (string old in new[] { "Tag_Apple", "Tag_Bottle", "Tag_Box", "Tag_Can" })
        {
            GameObject go = FindInScene(old);
            if (go != null) go.SetActive(false);
        }

        Transform root = FindOrCreateChild(Root(), "PriceStrips");
        Material plateMat = LitMaterial("PriceStrip_White", new Color(0.97f, 0.97f, 0.95f), 0.2f);
        // TMP alignment: text centred vertically in its own rect, so rows never overlap.
        Material accentMat = LitMaterial("PriceStrip_Accent", new Color(0.85f, 0.18f, 0.15f), 0.3f);

        foreach (ShelfItem item in Object.FindObjectsByType<ShelfItem>(FindObjectsSortMode.None))
        {
            if (item.data == null) continue;
            Transform strip = FindOrCreateChild(root, "Strip_" + item.data.itemName);
            Bounds board = ShelfBoardBounds(item);
            // Hangs on the board's front edge, top flush with the board top.
            strip.position = new Vector3(item.transform.position.x, board.max.y - StripHeight * 0.5f + 0.005f,
                board.min.z - 0.008f);
            strip.rotation = Quaternion.identity;
            strip.localScale = Vector3.one;

            Box(strip, "Plate", Vector3.zero, new Vector3(StripWidth, StripHeight, 0.012f), plateMat);
            Box(strip, "Accent", new Vector3(0, StripHeight * 0.5f - 0.006f, -0.0065f),
                new Vector3(StripWidth, 0.012f, 0.002f), accentMat);

            string brand = Brands.TryGetValue(item.data.itemName, out string b2) ? b2 : item.data.itemName;
            Text3D(strip, "Brand", brand, new Vector3(0, 0.031f, -0.008f), 0.26f, FontStyles.Normal,
                new Vector2(StripWidth - 0.02f, 0.025f));
            Text3D(strip, "Price", item.data.price.ToString("0.00", German) + " €", new Vector3(0, -0.013f, -0.008f),
                0.72f, FontStyles.Bold, new Vector2(StripWidth - 0.02f, 0.07f));
        }
    }

    // Slim enough not to hide the tier below, large enough to read the price from the aisle.
    private const float StripWidth = 0.32f;
    private const float StripHeight = 0.11f;

    /// <summary>Bounds of the board the clickable items stand on.</summary>
    private static Bounds ShelfBoardBounds(ShelfItem item)
    {
        GameObject board = FindInScene(ClickableBoardName) ?? FindInScene("Board_Bottom");
        if (board != null && board.TryGetComponent(out Renderer r)) return r.bounds;
        Vector3 p = item.transform.position;
        return new Bounds(new Vector3(p.x, p.y - 0.2f, p.z), new Vector3(1, 0.05f, 0.6f));
    }

    private const string ClickableBoardName = "Gondola_Tier_Eye";
}
