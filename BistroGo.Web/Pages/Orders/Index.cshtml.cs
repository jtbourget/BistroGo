using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using BistroGo.Data.Identity;
using BistroGo.Core.Interfaces;
using BistroGo.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BistroGo.Web.Pages.Orders;

[Authorize(Roles = Roles.Manager + "," + Roles.KitchenStaff)]
public class IndexModel : PageModel
{
    private readonly IOrderRepository _orderRepo;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<IndexModel> _logger;

    public IndexModel(
        IOrderRepository orderRepo,
        UserManager<ApplicationUser> userManager,
        ILogger<IndexModel>? logger = null)
    {
        _orderRepo = orderRepo;
        _userManager = userManager;
        _logger = logger ?? NullLogger<IndexModel>.Instance;
    }

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter { get; set; }

    public List<OrderSummaryDto> CurrentOrders { get; set; } = new();

    public int AllCount { get; set; }
    public int ReceivedCount { get; set; }
    public int PreparingCount { get; set; }
    public int ReadyCount { get; set; }
    public int PickedUpCount { get; set; }
    public int CancelledCount { get; set; }

    public async Task OnGetAsync()
    {
        _logger.LogInformation("Kitchen/Manager orders dashboard loaded with filter: {StatusFilter}", StatusFilter ?? "All");
        try
        {
            await LoadDataAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while loading orders dashboard");
            throw;
        }
    }

    // Completes an order — sets status to PickedUp/Served
    public async Task<IActionResult> OnPostCompleteAsync(int id)
    {
        _logger.LogInformation("Marking order {OrderId} as completed (PickedUp)", id);
        try
        {
            var order = await _orderRepo.GetByIdAsync(id);
            if (order != null)
            {
                order.StatusId = OrderStatusIds.PickedUp;
                await _orderRepo.UpdateAsync(order);
                _logger.LogInformation("Order {OrderId} successfully marked as PickedUp", id);
                TempData["Message"] = $"Order #{order.Id} marked as Picked Up / Completed.";
            }
            else
            {
                _logger.LogWarning("Complete order failed: order {OrderId} not found", id);
            }
            return RedirectToPage(new { statusFilter = StatusFilter });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error completing order {OrderId}", id);
            throw;
        }
    }

    // Changes status to a specific value (Received, Preparing, Ready, PickedUp, Cancelled)
    public async Task<IActionResult> OnPostSetStatusAsync(int id, string status)
    {
        _logger.LogInformation("Setting status of order {OrderId} to '{Status}'", id, status);
        try
        {
            var order = await _orderRepo.GetByIdAsync(id);
            if (order != null && !string.IsNullOrWhiteSpace(status))
            {
                if (status.Equals("Preparing", StringComparison.OrdinalIgnoreCase))
                    order.StatusId = OrderStatusIds.Preparing;
                else if (status.Equals("Ready", StringComparison.OrdinalIgnoreCase))
                    order.StatusId = OrderStatusIds.Ready;
                else if (status.Equals("Waiting", StringComparison.OrdinalIgnoreCase) || status.Equals("Received", StringComparison.OrdinalIgnoreCase))
                    order.StatusId = OrderStatusIds.Received;
                else if (status.Equals("PickedUp", StringComparison.OrdinalIgnoreCase) || status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
                    order.StatusId = OrderStatusIds.PickedUp;
                else if (status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) || status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
                    order.StatusId = OrderStatusIds.Cancelled;

                await _orderRepo.UpdateAsync(order);
                _logger.LogInformation("Successfully updated order {OrderId} status to '{Status}'", id, status);
                TempData["Message"] = $"Order #{order.Id} set to {status}.";
            }
            else
            {
                _logger.LogWarning("SetStatus failed: order {OrderId} not found or invalid status '{Status}'", id, status);
            }
            return RedirectToPage(new { statusFilter = StatusFilter });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting status for order {OrderId}", id);
            throw;
        }
    }

    private async Task LoadDataAsync()
    {
        var allOrders = await _orderRepo.GetAllAsync();
        var finalizedOrders = allOrders.Where(o => o.IsFinalized).ToList();

        var summaries = new List<OrderSummaryDto>();

        foreach (var o in finalizedOrders)
        {
            string customerName = "Customer";
            if (!string.IsNullOrWhiteSpace(o.GuestName))
            {
                customerName = o.GuestName;
            }
            else if (!string.IsNullOrWhiteSpace(o.UserId))
            {
                var user = await _userManager.FindByIdAsync(o.UserId);
                if (user != null)
                {
                    var fullName = $"{user.FirstName} {user.LastName}".Trim();
                    customerName = !string.IsNullOrWhiteSpace(fullName) ? fullName : user.UserName ?? "Customer";
                }
            }

            summaries.Add(new OrderSummaryDto
            {
                Id = o.Id,
                CustomerName = customerName,
                CustomerPhone = o.GuestPhone,
                CustomerEmail = o.GuestEmail,
                PickupSlotId = o.PickupSlotId,
                PickupTime = o.PickupSlot?.StartTime.ToString("h:mm tt"),
                PlacedAt = o.LocalPlacedAt,
                Status = o.Status?.Name ?? "Received",
                Total = o.Total,
                ConfirmationCode = o.ConfirmationCode,
                Items = o.Items.Select(i => new OrderItemSummaryDto
                {
                    Id = i.Id,
                    MenuItemId = i.MenuItemId,
                    MenuItemName = i.MenuItem?.Name ?? $"Item #{i.MenuItemId}",
                    Quantity = i.Quantity,
                    UnitPrice = i.UnitPrice,
                    SpecialInstructions = i.SpecialInstructions
                }).ToList()
            });
        }

        AllCount = summaries.Count;
        ReceivedCount = summaries.Count(s => s.Status.Equals("Received", StringComparison.OrdinalIgnoreCase));
        PreparingCount = summaries.Count(s => s.Status.Equals("Preparing", StringComparison.OrdinalIgnoreCase));
        ReadyCount = summaries.Count(s => s.Status.Equals("Ready", StringComparison.OrdinalIgnoreCase));
        PickedUpCount = summaries.Count(s => s.Status.Equals("PickedUp", StringComparison.OrdinalIgnoreCase));
        CancelledCount = summaries.Count(s => s.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(StatusFilter) && !StatusFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            CurrentOrders = summaries
                .Where(s => s.Status.Equals(StatusFilter, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        else
        {
            CurrentOrders = summaries;
        }

        _logger.LogDebug("Loaded {Count} orders for dashboard view", CurrentOrders.Count);
    }

    public class OrderSummaryDto
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = "";
        public string? CustomerPhone { get; set; }
        public string? CustomerEmail { get; set; }
        public int? PickupSlotId { get; set; }
        public string? PickupTime { get; set; }
        public DateTime PlacedAt { get; set; }
        public string Status { get; set; } = "";
        public decimal Total { get; set; }
        public string? ConfirmationCode { get; set; }
        public List<OrderItemSummaryDto> Items { get; set; } = new();
    }

    public class OrderItemSummaryDto
    {
        public int Id { get; set; }
        public int MenuItemId { get; set; }
        public string MenuItemName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public string? SpecialInstructions { get; set; }
    }
}
