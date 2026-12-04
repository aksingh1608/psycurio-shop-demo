namespace PsyCurio.Shop
{
    /// <summary>
    /// When the Checkout and Reset buttons are shown (the June behaviour): only while the cart
    /// has items. Cart.Confirm empties the cart, so a confirmed checkout hides them as well.
    /// </summary>
    public static class CheckoutButtons
    {
        public static bool Visible(Cart cart) => cart != null && !cart.IsEmpty;
    }
}
