using System;

/// <summary>
/// Optional step between a confirmed purchase and the shopkeeper's goodbye, for a layer on
/// top of the shop (for example a short question to the user). With no gate registered on
/// <see cref="ShopManager.CheckoutGate"/>, the goodbye follows the confirmation directly.
/// </summary>
public interface ICheckoutGate
{
    /// <summary>Called once per confirmed purchase. Must call <paramref name="proceed"/> exactly once.</summary>
    void Run(Action proceed);
}
