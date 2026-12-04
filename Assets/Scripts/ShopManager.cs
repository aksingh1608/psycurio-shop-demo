using System.Collections;
using System.Collections.Generic;
using System.Text;
using PsyCurio.Shop;
using TMPro;
using UnityEngine;

public class ShopManager : MonoBehaviour
{
    public static ShopManager Instance { get; private set; }

    [SerializeField] private Transform[] counterSlots;
    [SerializeField] private int maxItems = 5;
    [SerializeField] private Shopkeeper shopkeeper;
    [SerializeField] private GameObject checkoutButton;
    [SerializeField] private TextMeshProUGUI checkoutLabel;
    [SerializeField] private GameObject resetButton;

    [Header("Fly Effect")]
    [SerializeField] private float flyDuration = 0.6f;
    [SerializeField] private float arcHeight = 0.8f;
    [SerializeField] private ParticleSystem landingParticlesPrefab;
    [SerializeField] private AudioClip whooshClip;
    [SerializeField] private AudioClip popClip;
    [SerializeField] private AudioSource audioSource;

    private Cart cart;
    private readonly List<GameObject> spawnedItems = new();

    private void Awake()
    {
        Instance = this;
        cart = new Cart(maxItems);
        cart.Changed += UpdateButtons; // every add, remove, clear, confirm and state change
        UpdateButtons();
    }

    public void TryBuy(ShelfItem shelfItem)
    {
        if (cart.IsFull)
        {
            shopkeeper.Speak("My counter is full!\nClick an item on the counter to remove it,\nreset, or check out.");
            return;
        }

        Transform slot = counterSlots[cart.Count];
        cart.TryAdd(shelfItem.data.itemName, (decimal)shelfItem.data.price);

        GameObject copy = Instantiate(shelfItem.gameObject,
                                      shelfItem.transform.position,
                                      shelfItem.transform.rotation);
        Destroy(copy.GetComponent<ShelfItem>());
        copy.AddComponent<CounterItem>().Init(shelfItem.data);
        Collider col = copy.GetComponent<Collider>();
        col.enabled = false;
        copy.name = shelfItem.data.itemName + "_OnCounter";
        spawnedItems.Add(copy);
        StartCoroutine(FlyToSlot(copy.transform, slot, col));

        UpdateButtons();
        RefreshSpeech();

        // Counter just became full -> move straight to the question
        if (cart.IsFull && cart.State == CheckoutState.Shopping)
            BeginCheckout();
    }

    /// <summary>Called by CounterItem when the user clicks an item on the counter.</summary>
    public void RemoveItem(GameObject counterObject)
    {
        int index = spawnedItems.IndexOf(counterObject);
        if (index < 0 || index >= cart.Count) return;

        cart.RemoveAt(index);
        spawnedItems.RemoveAt(index);
        Destroy(counterObject);
        if (popClip) audioSource.PlayOneShot(popClip);

        for (int i = 0; i < spawnedItems.Count; i++)
            if (spawnedItems[i] != null)
                spawnedItems[i].transform.SetPositionAndRotation(
                    counterSlots[i].position, counterSlots[i].rotation);

        UpdateButtons();
        RefreshSpeech();
    }

    /// <summary>Register click behaves like the checkout button.</summary>
    public void OnRegisterClicked()
    {
        if (cart.Count == 0)
        {
            shopkeeper.Speak("You haven't picked anything yet!\nClick an item on the shelf.");
            return;
        }
        if (cart.State == CheckoutState.Shopping) BeginCheckout();
    }

    /// <summary>Wired to the checkout UI button (both stages).</summary>
    public void OnCheckoutButtonPressed()
    {
        if (cart.Count == 0) return;

        if (cart.State == CheckoutState.Shopping)
            BeginCheckout();
        else
            CompletePurchase();
    }

    /// <summary>Wired to the Reset UI button.</summary>
    public void ResetCounter()
    {
        if (cart.Count == 0) return;
        cart.Cancel(); // only has an effect while the receipt question is open
        ClearCounter();
        shopkeeper.Speak("All cleared!\nStart fresh whenever you like.", 3f);
    }

    private void BeginCheckout()
    {
        if (!cart.BeginCheckout()) return;
        if (checkoutLabel != null) checkoutLabel.text = "Yes, pack it up!";
        shopkeeper.SpeakPersistent(GetReceiptText() + "\nShall I pack everything up for you?");
    }

    private void CompletePurchase()
    {
        string finalText = GetReceiptText() + "\nAll packed! Thank you —\nnext customer, please!";
        if (!cart.Confirm()) return;
        ClearCounter();
        shopkeeper.Wave();
        shopkeeper.Speak(finalText, 5f);
    }

    private void ClearCounter()
    {
        foreach (GameObject go in spawnedItems)
            if (go != null) Destroy(go);
        spawnedItems.Clear();
        cart.Clear();
        if (checkoutLabel != null) checkoutLabel.text = "Checkout";
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool visible = CheckoutButtons.Visible(cart);
        if (checkoutButton != null) checkoutButton.SetActive(visible);
        if (resetButton != null) resetButton.SetActive(visible);
    }

    private void RefreshSpeech()
    {
        if (cart.State != CheckoutState.Confirming) return;

        if (cart.Count == 0)
        {
            cart.Cancel();
            if (checkoutLabel != null) checkoutLabel.text = "Checkout";
            shopkeeper.Speak("Your counter is empty again —\npick something from the shelf!", 3f);
            return;
        }
        shopkeeper.SpeakPersistent(GetReceiptText() + "\nShall I pack everything up for you?");
    }

    private IEnumerator FlyToSlot(Transform item, Transform slot, Collider col)
    {
        if (whooshClip) audioSource.PlayOneShot(whooshClip);

        Vector3 start = item.position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / flyDuration;
            float eased = Mathf.Clamp01(t);
            eased = eased * eased * (3f - 2f * eased);
            if (item == null) yield break;
            Vector3 pos = Vector3.Lerp(start, slot.position, eased);
            pos.y += arcHeight * 4f * eased * (1f - eased);
            item.position = pos;
            item.Rotate(Vector3.up, 360f * Time.deltaTime);
            yield return null;
        }
        if (item == null) yield break;
        item.SetPositionAndRotation(slot.position, slot.rotation);
        if (col != null) col.enabled = true;

        if (popClip) audioSource.PlayOneShot(popClip);
        if (landingParticlesPrefab)
            Instantiate(landingParticlesPrefab, slot.position, Quaternion.identity);
    }

    private string GetReceiptText()
    {
        var sb = new StringBuilder("Your purchase:\n");
        foreach (CartLine line in cart.Lines)
        {
            sb.AppendLine(line.Quantity > 1
                ? $"{line.Quantity}x {line.Name} – {Money.Format(line.LineTotal)}"
                : $"{line.Name} – {Money.Format(line.LineTotal)}");
        }
        sb.Append($"<b>Total: {Money.Format(cart.Total)}</b>");
        return sb.ToString();
    }
}