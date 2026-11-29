using System.Security.Claims;
using BistroGo.Core.Models;
using BistroGo.Core.Pricing;
using BistroGo.Data.Identity;
using Microsoft.AspNetCore.Identity;

namespace BistroGo.Web.Services;

public class CartPricingService : ICartPricingService
{
    private readonly UserManager<ApplicationUser>? _userManager;
    private readonly TaxRateApiClient? _taxRateApiClient;

    public CartPricingService(
        UserManager<ApplicationUser>? userManager = null,
        TaxRateApiClient? taxRateApiClient = null)
    {
        _userManager = userManager;
        _taxRateApiClient = taxRateApiClient;
    }

    public async Task<decimal?> GetCurrentTaxRateAsync()
    {
        if (_taxRateApiClient == null) return null;
        try
        {
            return await _taxRateApiClient.GetCurrentRateAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching tax rate from API: {ex.Message}. Using in-memory fallback.");
            return null;
        }
    }

    public async Task RecalculateCartAsync(Order? cart, ClaimsPrincipal? userPrincipal)
    {
        if (cart == null) return;

        var taxRate = await GetCurrentTaxRateAsync();
        IList<string>? userRoles = null;

        if (userPrincipal?.Identity?.IsAuthenticated == true && _userManager != null)
        {
            var user = await _userManager.GetUserAsync(userPrincipal);
            if (user != null)
            {
                userRoles = await _userManager.GetRolesAsync(user);
            }
        }

        OrderPricing.Recalculate(cart, userRoles, taxRate);
    }

    public async Task<CartPricingResult> CalculateCartAsync(Order? cart, ClaimsPrincipal? userPrincipal)
    {
        if (cart == null)
        {
            return new CartPricingResult();
        }

        await RecalculateCartAsync(cart, userPrincipal);

        var lines = (cart.Items ?? new List<OrderItem>())
            .Where(i => !i.IsArchived)
            .OrderBy(i => i.MenuItem?.Name ?? "")
            .ToList();

        return new CartPricingResult
        {
            Lines = lines,
            ItemCount = lines.Sum(i => i.Quantity),
            Subtotal = cart.Subtotal,
            DiscountAmount = cart.DiscountAmount,
            Tax = cart.Tax,
            Total = cart.Total
        };
    }

    public object CreateCartResponse(CartPricingResult pricing)
    {
        return new
        {
            lines = pricing.Lines.Select(l => new
            {
                menuItemId = l.MenuItemId,
                itemName = l.MenuItem?.Name ?? "",
                unitPrice = l.UnitPrice,
                quantity = l.Quantity,
                total = l.UnitPrice * l.Quantity
            }),
            itemCount = pricing.ItemCount,
            subtotal = pricing.Subtotal,
            discountAmount = pricing.DiscountAmount,
            tax = pricing.Tax,
            total = pricing.Total
        };
    }
}
