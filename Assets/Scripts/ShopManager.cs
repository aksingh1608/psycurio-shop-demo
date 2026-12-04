using System;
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

    /// <summary>True while a registered <see cref="CheckoutGate"/> runs; the shop ignores input meanwhile.</summary>
    private bool gateOpen;

    // Extension points for optional layers on top of the shop. The shop itself does not use them.

    /// <summary>Cart contents and checkout state (read them; change the cart through the shop).</summary>
    public Cart Cart => cart;
    public Shopkeeper Shopkeeper => shopkeeper;

    /// <summary>Items in flight and everything the shopkeeper says.</summary>
    public ShopActivity Activity { get; } = new ShopActivity();

    /// <summary>Nothing going on: browsing, no item flying, no gate running, no gesture.</summary>
    public bool IsIdle => cart != null &&
        Activity.IsIdle(cart.State, gateOpen, shopkeeper != null && shopkeeper.IsGesturing);

    /// <summary>Optional step between a confirmed purchase and the goodbye. Null: goodbye right away.</summary>
    public ICheckoutGate CheckoutGate { get; set; }

    public event Action<CartItem> ItemAdded;
    /// <summary>Removed item and the counter slot it had.</summary>
    public event Action<CartItem, int> ItemRemoved;
    /// <summary>The receipt question opened; true when the shop opened it itself because the counter is full.</summary>
    public event Action<bool> CheckoutOpened;
    /// <summary>A purchase was confirmed, with the cart contents at that moment.</summary>
    public event Action<CartSnapshot> CheckoutConfirmed;
    /// <summary>The receipt question closed without a purchase (Reset, or the counter emptied).</summary>
    public event Action CheckoutCancelled;
    /// <summary>Items were cleared from the counter without a purchase (number of items).</summary>
    public event Action<int> CartCleared;

    private void Awake()
    {
        Instance = this;
        cart = new Cart(maxItems);
        cart.Changed += UpdateButtons; // every add, remove, clear, confirm and state change
        cart.ItemAdded += item => ItemAdded?.Invoke(item);
        cart.ItemRemoved += (item, index) => ItemRemoved?.Invoke(item, index);
        cart.CheckoutConfirmed += snapshot => CheckoutConfirmed?.Invoke(snapshot);
        cart.CheckoutCancelled += () => CheckoutCancelled?.Invoke();
        cart.Cleared += count => CartCleared?.Invoke(count);
        if (shopkeeper != null) shopkeeper.Activity = Activity;
        UpdateButtons();
    }

    public void TryBuy(ShelfItem shelfItem)
    {
        if (gateOpen) return;
        if (cart.IsFull)
        {
            shopkeeper.Speak(shopkeeper.Lines.CounterFull);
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
            BeginCheckout(automatic: true);
    }

    /// <summary>Called by CounterItem when the user clicks an item on the counter.</summary>
    public void RemoveItem(GameObject counterObject)
    {
        if (gateOpen) return;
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
        if (gateOpen) return;
        if (cart.Count == 0)
        {
            shopkeeper.Speak(shopkeeper.Lines.NothingPicked);
            return;
        }
        if (cart.State == CheckoutState.Shopping) BeginCheckout();
    }

    /// <summary>Wired to the checkout UI button (both stages).</summary>
    public void OnCheckoutButtonPressed()
    {
        if (gateOpen) return;
        if (cart.Count == 0) return;

        if (cart.State == CheckoutState.Shopping)
            BeginCheckout();
        else
            CompletePurchase();
    }

    /// <summary>Wired to the Reset UI button.</summary>
    public void ResetCounter()
    {
        if (gateOpen) return;
        if (cart.Count == 0) return;
        cart.Cancel(); // only has an effect while the receipt question is open
        ClearCounter();
        shopkeeper.Speak(shopkeeper.Lines.Cleared, 3f);
    }

    /// <summary>Clears the counter without a remark from the shopkeeper, for a layer that starts over.</summary>
    public void ClearCounterQuietly()
    {
        if (gateOpen) return;
        cart.Cancel();
        ClearCounter();
    }

    private void BeginCheckout(bool automatic = false)
    {
        if (!cart.BeginCheckout()) return;
        if (checkoutLabel != null) checkoutLabel.text = "Yes, pack it up!";
        shopkeeper.SpeakPersistent(GetReceiptText() + "\n" + shopkeeper.Lines.PackQuestion);
        CheckoutOpened?.Invoke(automatic);
    }

    private void CompletePurchase()
    {
        string finalText = GetReceiptText() + "\n" + shopkeeper.Lines.Goodbye;
        if (!cart.Confirm()) return; // empties the cart, which also hides the buttons

        if (CheckoutGate == null)
        {
            Goodbye(finalText);
            return;
        }
        gateOpen = true;
        CheckoutGate.Run(() =>
        {
            if (!gateOpen) return; // proceed called twice
            gateOpen = false;
            Goodbye(finalText);
        });
    }

    private void Goodbye(string finalText)
    {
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
            shopkeeper.Speak(shopkeeper.Lines.EmptyAgain, 3f);
            return;
        }
        shopkeeper.SpeakPersistent(GetReceiptText() + "\n" + shopkeeper.Lines.PackQuestion);
    }

    private IEnumerator FlyToSlot(Transform item, Transform slot, Collider col)
    {
        if (whooshClip) audioSource.PlayOneShot(whooshClip);
        Activity.FlightStarted();

        Vector3 start = item.position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / flyDuration;
            float eased = Mathf.Clamp01(t);
            eased = eased * eased * (3f - 2f * eased);
            if (item == null) { Activity.FlightEnded(); yield break; }
            Vector3 pos = Vector3.Lerp(start, slot.position, eased);
            pos.y += arcHeight * 4f * eased * (1f - eased);
            item.position = pos;
            item.Rotate(Vector3.up, 360f * Time.deltaTime);
            yield return null;
        }
        Activity.FlightEnded();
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