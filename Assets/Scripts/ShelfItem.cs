using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ShelfItem : MonoBehaviour, IClickable, IHoverInfo
{
    public ItemData data;

    public string HoverText => $"{data.itemName} – {PsyCurio.Shop.Money.Format(data.price)}";

    public void OnClicked() => ShopManager.Instance.TryBuy(this);
}