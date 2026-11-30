using BistroGo.Core.Interfaces;
using BistroGo.Core.Models;
using BistroGo.Web.Cart;
using BistroGo.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace BistroGo.Web.ViewComponents;

/// <summary>
/// Holds the data as a bundle needed to render a cart view component, either the badge or the modal.
/// </summary>
public record CartViewModel(
    List<OrderItem> Lines,
    int Count,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal Tax,
    decimal Total)
{
    public CartViewModel(List<OrderItem> lines, int count, decimal total)
        : this(lines, count, total, 0m, 0m, total) { }

    public CartTableViewModel CartTable => new()
    {
        Lines = Lines,
        Subtotal = Subtotal,
        DiscountAmount = DiscountAmount,
        Tax = Tax,
        Total = Total,
        IdPrefix = "cart"
    };
}

public class CartViewComponent : ViewComponent
{
    private readonly ICartService _cart;
    private readonly ICartPricingService _cartPricingService;

    public CartViewComponent(ICartService cart, ICartPricingService? cartPricingService = null)
    {
        _cart = cart;
        _cartPricingService = cartPricingService ?? new CartPricingService();
    }

    // part = "Badge" or "Modal": which view to render
    public async Task<IViewComponentResult> InvokeAsync(string part)
    {
        // Find (not FindOrCreate): just looking at a page must never create a cookie or a cart.
        var owner = CartOwnerResolver.Find(HttpContext);
        var cart = owner == null ? null : await _cart.GetCartAsync(owner);

        var pricing = await _cartPricingService.CalculateCartAsync(cart, HttpContext.User);

        var model = new CartViewModel(
            pricing.Lines.ToList(),
            pricing.ItemCount,
            pricing.Subtotal,
            pricing.DiscountAmount,
            pricing.Tax,
            pricing.Total);

        return View(part, model);
    }
}
