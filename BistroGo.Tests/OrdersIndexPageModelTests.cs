using System.Reflection;
using System.Security.Claims;
using BistroGo.Core.Interfaces;
using BistroGo.Core.Models;
using BistroGo.Core.Scheduling;
using BistroGo.Data.Identity;
using BistroGo.Web.Pages.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Xunit;

namespace BistroGo.Tests;

public class OrdersIndexPageModelTests
{
    private readonly IOrderRepository _orderRepo = Substitute.For<IOrderRepository>();
    private readonly IUserStore<ApplicationUser> _userStore = Substitute.For<IUserStore<ApplicationUser>>();
    private readonly UserManager<ApplicationUser> _userManager;

    public OrdersIndexPageModelTests()
    {
        _userManager = Substitute.For<UserManager<ApplicationUser>>(
            _userStore, null, null, null, null, null, null, null, null);
    }

    private IndexModel CreateModel(ClaimsPrincipal? user = null, TimeProvider? time = null)
    {
        user ??= new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "cook-1"),
            new Claim(ClaimTypes.Name, "cook@bistrogo.com"),
            new Claim(ClaimTypes.Role, Roles.KitchenStaff)
        }, "TestAuth"));

        var httpContext = new DefaultHttpContext { User = user };
        var modelState = new ModelStateDictionary();
        var actionContext = new ActionContext(httpContext, new Microsoft.AspNetCore.Routing.RouteData(), new PageActionDescriptor(), modelState);
        var modelMetadataProvider = new EmptyModelMetadataProvider();
        var viewData = new ViewDataDictionary(modelMetadataProvider, modelState);
        var tempData = new TempDataDictionary(httpContext, Substitute.For<ITempDataProvider>());
        var pageContext = new PageContext(actionContext)
        {
            ViewData = viewData
        };

        return new IndexModel(_orderRepo, _userManager, time)
        {
            PageContext = pageContext,
            TempData = tempData
        };
    }

    [Fact]
    public void IndexModel_HasAuthorizeAttributeForManagerAndKitchenStaff()
    {
        // Assert
        var authAttr = typeof(IndexModel).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Contains(Roles.Manager, authAttr.Roles);
        Assert.Contains(Roles.KitchenStaff, authAttr.Roles);
    }

    [Fact]
    public async Task OnGetAsync_RetrievesFinalizedOrdersWithItemsAndCustomizations()
    {
        // Arrange
        var orders = new List<Order>
        {
            new()
            {
                Id = 1,
                IsFinalized = true,
                GuestName = "Bob Smith",
                GuestPhone = "555-1111",
                PickupSlotId = 2,
                PickupSlot = new PickupTimeSlot
                {
                    Id = 2,
                    SlotDate = DateOnly.FromDateTime(DateTime.Today),
                    StartTime = new TimeOnly(11, 30),
                    EndTime = new TimeOnly(11, 45)
                },
                ConfirmationCode = "BG-ABC123",
                StatusId = OrderStatusIds.Received,
                Status = new OrderStatus { Id = OrderStatusIds.Received, Name = "Received" },
                Total = 28.00m,
                CreatedAt = DateTime.UtcNow.AddMinutes(-10),
                FinalizedAt = DateTime.UtcNow.AddMinutes(-5),
                Items = new List<OrderItem>
                {
                    new()
                    {
                        Id = 101,
                        MenuItemId = 5,
                        Quantity = 1,
                        UnitPrice = 28.00m,
                        SpecialInstructions = "Medium Rare",
                        MenuItem = new MenuItem { Id = 5, Name = "Ribeye Steak" }
                    }
                }
            },
            new()
            {
                Id = 2,
                IsFinalized = false // Cart that is not finalized should not appear
            }
        };

        _orderRepo.GetAllAsync().Returns(orders);
        var model = CreateModel();

        // Act
        await model.OnGetAsync();

        // Assert
        Assert.Single(model.CurrentOrders);
        var orderDto = model.CurrentOrders[0];
        Assert.Equal(1, orderDto.Id);
        Assert.Equal("Bob Smith", orderDto.CustomerName);
        Assert.Equal("Received", orderDto.Status);
        Assert.Equal("BG-ABC123", orderDto.ConfirmationCode);
        Assert.Equal(2, orderDto.PickupSlotId);
        Assert.Equal("11:30 AM", orderDto.PickupTime);
        Assert.Equal(orders[0].LocalPlacedAt, orderDto.PlacedAt);
        Assert.Equal(DateTimeKind.Local, orderDto.PlacedAt.Kind);
        Assert.Equal(28.00m, orderDto.Total);

        // Verify Order Items and Customizations
        Assert.Single(orderDto.Items);
        var itemDto = orderDto.Items[0];
        Assert.Equal(5, itemDto.MenuItemId);
        Assert.Equal("Ribeye Steak", itemDto.MenuItemName);
        Assert.Equal(1, itemDto.Quantity);
        Assert.Equal(28.00m, itemDto.UnitPrice);
        Assert.Equal("Medium Rare", itemDto.SpecialInstructions);
    }

    [Fact]
    public async Task OnGetAsync_DistinguishesOrderStatusesAndCounters()
    {
        // Arrange
        var orders = new List<Order>
        {
            new() { Id = 1, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.Received, Name = "Received" } },
            new() { Id = 2, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.Preparing, Name = "Preparing" } },
            new() { Id = 3, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.Ready, Name = "Ready" } },
            new() { Id = 4, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.PickedUp, Name = "PickedUp" } },
            new() { Id = 5, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.Cancelled, Name = "Cancelled" } }
        };

        _orderRepo.GetAllAsync().Returns(orders);
        var model = CreateModel();

        // Act
        await model.OnGetAsync();

        // Assert
        Assert.Equal(5, model.AllCount);
        Assert.Equal(1, model.ReceivedCount);
        Assert.Equal(1, model.PreparingCount);
        Assert.Equal(1, model.ReadyCount);
        Assert.Equal(1, model.PickedUpCount);
        Assert.Equal(1, model.CancelledCount);
    }

    [Fact]
    public async Task OnGetAsync_WithStatusFilter_FiltersOrdersCorrectly()
    {
        // Arrange
        var orders = new List<Order>
        {
            new() { Id = 1, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.Received, Name = "Received" } },
            new() { Id = 2, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.Preparing, Name = "Preparing" } },
            new() { Id = 3, IsFinalized = true, Status = new OrderStatus { Id = OrderStatusIds.Preparing, Name = "Preparing" } }
        };

        _orderRepo.GetAllAsync().Returns(orders);
        var model = CreateModel();
        model.StatusFilter = "Preparing";

        // Act
        await model.OnGetAsync();

        // Assert
        Assert.Equal(2, model.CurrentOrders.Count);
        Assert.All(model.CurrentOrders, o => Assert.Equal("Preparing", o.Status));
    }

    [Theory]
    [InlineData("Preparing", OrderStatusIds.Preparing)]
    [InlineData("Ready", OrderStatusIds.Ready)]
    [InlineData("Received", OrderStatusIds.Received)]
    [InlineData("PickedUp", OrderStatusIds.PickedUp)]
    [InlineData("Completed", OrderStatusIds.PickedUp)]
    [InlineData("Cancelled", OrderStatusIds.Cancelled)]
    public async Task OnPostSetStatusAsync_UpdatesStatusCorrectly(string requestedStatus, int expectedStatusId)
    {
        // Arrange
        var order = new Order { Id = 10, StatusId = OrderStatusIds.Received };
        _orderRepo.GetByIdAsync(10).Returns(order);
        _orderRepo.UpdateAsync(order).Returns(true);
        var model = CreateModel();

        // Act
        var result = await model.OnPostSetStatusAsync(10, requestedStatus);

        // Assert
        Assert.Equal(expectedStatusId, order.StatusId);
        await _orderRepo.Received(1).UpdateAsync(order);
        Assert.IsType<RedirectToPageResult>(result);
    }

    [Fact]
    public async Task OnPostCompleteAsync_SetsStatusToPickedUp()
    {
        // Arrange
        var order = new Order { Id = 15, StatusId = OrderStatusIds.Ready };
        _orderRepo.GetByIdAsync(15).Returns(order);
        _orderRepo.UpdateAsync(order).Returns(true);
        var model = CreateModel();

        // Act
        var result = await model.OnPostCompleteAsync(15);

        // Assert
        Assert.Equal(OrderStatusIds.PickedUp, order.StatusId);
        await _orderRepo.Received(1).UpdateAsync(order);
        Assert.IsType<RedirectToPageResult>(result);
    }

    [Fact]
    public void IndexModel_TablesAndCustomersViewsAndDtos_AreRemoved()
    {
        // Assert that Tables and Customers properties are removed from IndexModel
        Assert.Null(typeof(IndexModel).GetProperty("Tables"));
        Assert.Null(typeof(IndexModel).GetProperty("Customers"));

        // Assert that TableDto and CustomerDto nested types are removed
        Assert.Null(typeof(IndexModel).GetNestedType("TableDto"));
        Assert.Null(typeof(IndexModel).GetNestedType("CustomerDto"));

        // Assert that OrderSummaryDto does not have TableNumber
        var orderSummaryType = typeof(IndexModel).GetNestedType("OrderSummaryDto");
        Assert.NotNull(orderSummaryType);
        Assert.Null(orderSummaryType.GetProperty("TableNumber"));
        Assert.NotNull(orderSummaryType.GetProperty("PickupSlotId"));
        Assert.NotNull(orderSummaryType.GetProperty("PickupTime"));
    }

    [Fact]
    public void Order_LocalPlacedAt_ConvertsUtcAndUnspecifiedCorrectly()
    {
        var utcNow = DateTime.UtcNow;
        var orderWithUtc = new Order
        {
            CreatedAt = utcNow.AddMinutes(-10),
            FinalizedAt = utcNow
        };

        Assert.Equal(DateTimeKind.Local, orderWithUtc.LocalPlacedAt.Kind);
        Assert.Equal(utcNow.ToLocalTime(), orderWithUtc.LocalPlacedAt);
        Assert.Equal(utcNow.ToLocalTime(), orderWithUtc.LocalFinalizedAt);

        // SQLite returns Unspecified DateTimeKind
        var unspecifiedTime = new DateTime(2026, 11, 19, 14, 0, 0, DateTimeKind.Unspecified);
        var orderWithUnspecified = new Order
        {
            CreatedAt = unspecifiedTime,
            FinalizedAt = unspecifiedTime
        };

        var expectedLocal = DateTime.SpecifyKind(unspecifiedTime, DateTimeKind.Utc).ToLocalTime();
        Assert.Equal(DateTimeKind.Local, orderWithUnspecified.LocalPlacedAt.Kind);
        Assert.Equal(expectedLocal, orderWithUnspecified.LocalPlacedAt);
        Assert.Equal(expectedLocal, orderWithUnspecified.LocalFinalizedAt);

        // When FinalizedAt is null, falls back to LocalCreatedAt
        var orderNotFinalized = new Order
        {
            CreatedAt = unspecifiedTime,
            FinalizedAt = null
        };
        Assert.Null(orderNotFinalized.LocalFinalizedAt);
        Assert.Equal(expectedLocal, orderNotFinalized.LocalPlacedAt);

        // When already Local kind
        var localTime = DateTime.Now;
        var orderWithLocal = new Order
        {
            CreatedAt = localTime,
            FinalizedAt = localTime
        };
        Assert.Equal(DateTimeKind.Local, orderWithLocal.LocalPlacedAt.Kind);
        Assert.Equal(localTime, orderWithLocal.LocalPlacedAt);
    }

    [Fact]
    public async Task OnGetAsync_ConvertsPlacedAtToConfiguredRestaurantTimeZone()
    {
        var chicagoTz = RestaurantTimeProvider.ResolveTimeZone("America/Chicago");
        var restaurantClock = new RestaurantTimeProvider(chicagoTz);

        // 18:52 UTC on Dec 7, 2026 is 12:52 PM CST (UTC-6) in America/Chicago.
        // SQLite returns DateTimeKind.Unspecified for stored UTC timestamps.
        var orders = new List<Order>
        {
            new()
            {
                Id = 42,
                IsFinalized = true,
                GuestName = "Alice",
                Status = new OrderStatus { Id = OrderStatusIds.Received, Name = "Received" },
                CreatedAt = new DateTime(2026, 12, 7, 18, 45, 0, DateTimeKind.Unspecified),
                FinalizedAt = new DateTime(2026, 12, 7, 18, 52, 0, DateTimeKind.Unspecified),
                Items = new List<OrderItem>()
            }
        };

        _orderRepo.GetAllAsync().Returns(orders);
        var model = CreateModel(time: restaurantClock);

        await model.OnGetAsync();

        var dto = Assert.Single(model.CurrentOrders);
        Assert.Equal(new DateTime(2026, 12, 7, 12, 52, 0), dto.PlacedAt);
        Assert.Equal("12:52 PM", dto.PlacedAt.ToString("h:mm tt"));
    }

    [Fact]
    public void Order_GetLocalPlacedAt_ConvertsUtcAndUnspecifiedIntoTargetTimeZone()
    {
        var chicagoTz = RestaurantTimeProvider.ResolveTimeZone("America/Chicago");

        var winterOrder = new Order
        {
            CreatedAt = new DateTime(2026, 12, 7, 18, 0, 0, DateTimeKind.Utc),
            FinalizedAt = new DateTime(2026, 12, 7, 18, 30, 0, DateTimeKind.Unspecified)
        };
        Assert.Equal(new DateTime(2026, 12, 7, 12, 30, 0), winterOrder.GetLocalPlacedAt(chicagoTz));

        // When FinalizedAt is null, falls back to CreatedAt
        var draftOrder = new Order
        {
            CreatedAt = new DateTime(2026, 7, 7, 18, 0, 0, DateTimeKind.Utc),
            FinalizedAt = null
        };
        Assert.Equal(new DateTime(2026, 7, 7, 13, 0, 0), draftOrder.GetLocalPlacedAt(chicagoTz));
    }
}
