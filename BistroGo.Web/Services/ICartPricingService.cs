using System.Security.Claims;
using BistroGo.Core.Models;

namespace BistroGo.Web.Services;

public class CartPricingResult
{
    public IReadOnlyList<OrderItem> Lines { get; set; } = Array.Empty<OrderItem>();
    public int ItemCount { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
}

public interface ICartPricingService
{
    Task RecalculateCartAsync(Order? cart, ClaimsPrincipal? userPrincipal);
    Task<CartPricingResult> CalculateCartAsync(Order? cart, ClaimsPrincipal? userPrincipal);
    object CreateCartResponse(CartPricingResult pricing);
}
