using BistroGo.Core.Models;

namespace BistroGo.Web.Cart;

/// <summary>
/// Model for rendering the shared cart/checkout table containing line items and totals.
/// </summary>
public class CartTableViewModel
{
    public IReadOnlyList<OrderItem> Lines { get; set; } = Array.Empty<OrderItem>();
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public string IdPrefix { get; set; } = "cart";

    public string TableId => $"{IdPrefix}Table";
    public string TableBodyId => $"{IdPrefix}TableBody";
    public string SubtotalId => $"{IdPrefix}Subtotal";
    public string DiscountRowId => $"{IdPrefix}DiscountRow";
    public string DiscountId => $"{IdPrefix}Discount";
    public string TaxId => $"{IdPrefix}Tax";
    public string TotalId => $"{IdPrefix}Total";
}
