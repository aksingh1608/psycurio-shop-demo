using System;
using System.Collections.Generic;

namespace PsyCurio.Shop
{
    /// <summary>The two steps of the conversational checkout.</summary>
    public enum CheckoutState
    {
        /// <summary>Picking items. The receipt question is not open.</summary>
        Shopping,
        /// <summary>The receipt is shown and the shopkeeper asks to pack everything.</summary>
        Confirming
    }

    /// <summary>One purchasable item: a display name and a unit price.</summary>
    public readonly struct CartItem
    {
        public readonly string Name;
        public readonly decimal Price;

        public CartItem(string name, decimal price)
        {
            Name = name ?? string.Empty;
            Price = price;
        }

        public override string ToString() => $"{Name} ({Money.Format(Price)})";
    }

    /// <summary>One receipt line: items with the same name grouped together.</summary>
    public readonly struct CartLine
    {
        public readonly string Name;
        public readonly int Quantity;
        public readonly decimal UnitPrice;
        public readonly decimal LineTotal;

        public CartLine(string name, int quantity, decimal unitPrice, decimal lineTotal)
        {
            Name = name;
            Quantity = quantity;
            UnitPrice = unitPrice;
            LineTotal = lineTotal;
        }
    }

    /// <summary>Read-only copy of a cart at the moment a checkout was confirmed.</summary>
    public sealed class CartSnapshot
    {
        public IReadOnlyList<CartLine> Lines { get; }
        public decimal Total { get; }
        public int ItemCount { get; }

        public CartSnapshot(IReadOnlyList<CartLine> lines, decimal total, int itemCount)
        {
            Lines = lines;
            Total = total;
            ItemCount = itemCount;
        }
    }

    /// <summary>
    /// Cart and checkout logic of the shop, free of Unity types so it can be unit tested.
    /// Items are kept in the order they were added, which is also their counter slot order.
    /// </summary>
    public sealed class Cart
    {
        public const int DefaultCapacity = 5;

        private readonly List<CartItem> items = new List<CartItem>();

        public Cart(int capacity = DefaultCapacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            Capacity = capacity;
        }

        public int Capacity { get; }
        public int Count => items.Count;
        public bool IsEmpty => items.Count == 0;
        public bool IsFull => items.Count >= Capacity;
        public CheckoutState State { get; private set; } = CheckoutState.Shopping;
        public IReadOnlyList<CartItem> Items => items;

        /// <summary>Any change of items or state.</summary>
        public event Action Changed;
        public event Action<CartItem> ItemAdded;
        /// <summary>Removed item and the index it had.</summary>
        public event Action<CartItem, int> ItemRemoved;
        public event Action CheckoutOpened;
        /// <summary>Raised with the cart contents just before they are cleared.</summary>
        public event Action<CartSnapshot> CheckoutConfirmed;
        public event Action CheckoutCancelled;
        /// <summary>Raised by Clear() when it removed at least one item (number removed).</summary>
        public event Action<int> Cleared;

        public decimal Total
        {
            get
            {
                decimal total = 0m;
                foreach (CartItem item in items) total += item.Price;
                return total;
            }
        }

        /// <summary>Receipt lines grouped by item name, in order of first appearance.</summary>
        public IReadOnlyList<CartLine> Lines
        {
            get
            {
                var order = new List<string>();
                var counts = new Dictionary<string, (int count, decimal price)>();
                foreach (CartItem item in items)
                {
                    if (counts.TryGetValue(item.Name, out var c))
                    {
                        counts[item.Name] = (c.count + 1, item.Price);
                    }
                    else
                    {
                        counts[item.Name] = (1, item.Price);
                        order.Add(item.Name);
                    }
                }

                var lines = new List<CartLine>(order.Count);
                foreach (string name in order)
                {
                    var c = counts[name];
                    lines.Add(new CartLine(name, c.count, c.price, c.count * c.price));
                }
                return lines;
            }
        }

        /// <summary>Adds an item unless the cart is full. Allowed in both states.</summary>
        public bool TryAdd(CartItem item)
        {
            if (IsFull) return false;
            items.Add(item);
            ItemAdded?.Invoke(item);
            Changed?.Invoke();
            return true;
        }

        public bool TryAdd(string name, decimal price) => TryAdd(new CartItem(name, price));

        /// <summary>Removes the item at index; later items move up one position.</summary>
        public void RemoveAt(int index)
        {
            if (index < 0 || index >= items.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            CartItem removed = items[index];
            items.RemoveAt(index);
            ItemRemoved?.Invoke(removed, index);
            Changed?.Invoke();
        }

        /// <summary>Empties the cart and returns to Shopping without confirming or cancelling.</summary>
        public void Clear()
        {
            int removed = items.Count;
            items.Clear();
            if (removed > 0) Cleared?.Invoke(removed);
            State = CheckoutState.Shopping;
            Changed?.Invoke();
        }

        /// <summary>Shopping to Confirming. Rejected when the cart is empty or already confirming.</summary>
        public bool BeginCheckout()
        {
            if (IsEmpty || State != CheckoutState.Shopping) return false;
            State = CheckoutState.Confirming;
            CheckoutOpened?.Invoke();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Confirming to Shopping with the purchase completed: the cart is emptied.</summary>
        public bool Confirm()
        {
            if (IsEmpty || State != CheckoutState.Confirming) return false;
            var snapshot = new CartSnapshot(Lines, Total, Count);
            CheckoutConfirmed?.Invoke(snapshot);
            items.Clear();
            State = CheckoutState.Shopping;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Confirming to Shopping without buying: the items stay in the cart.</summary>
        public bool Cancel()
        {
            if (State != CheckoutState.Confirming) return false;
            State = CheckoutState.Shopping;
            CheckoutCancelled?.Invoke();
            Changed?.Invoke();
            return true;
        }
    }
}
