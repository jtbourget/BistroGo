using System.Security.Claims;
using BistroGo.Core.Identity;
using BistroGo.Core.Models;
using BistroGo.Core.Pricing;
using BistroGo.Data.Identity;
using BistroGo.Web.Cart;
using BistroGo.Web.Services;
using BistroGo.Web.ViewComponents;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using Xunit;

namespace BistroGo.Tests;

public class CartPricingServiceTests
{
    private readonly IUserStore<ApplicationUser> _userStore = Substitute.For<IUserStore<ApplicationUser>>();
    private readonly UserManager<ApplicationUser> _userManager;

    public CartPricingServiceTests()
    {
        _userManager = Substitute.For<UserManager<ApplicationUser>>(
            _userStore, null, null, null, null, null, null, null, null);
    }

    [Fact]
    public async Task CalculateCartAsync_WhenCartIsNull_ReturnsEmptyResult()
    {
        var service = new CartPricingService(_userManager, null);
        var result = await service.CalculateCartAsync(null, null);

        Assert.NotNull(result);
        Assert.Empty(result.Lines);
        Assert.Equal(0, result.ItemCount);
        Assert.Equal(0m, result.Subtotal);
        Assert.Equal(0m, result.DiscountAmount);
        Assert.Equal(0m, result.Tax);
        Assert.Equal(0m, result.Total);
    }

    [Fact]
    public async Task CalculateCartAsync_GuestUser_CalculatesSubtotalAndTaxWithoutDiscount()
    {
        var service = new CartPricingService(_userManager, null);
        var cart = new Order
        {
            Id = 1,
            Items = new List<OrderItem>
            {
                new() { Id = 1, MenuItemId = 10, Quantity = 2, UnitPrice = 10.00m, MenuItem = new MenuItem { Name = "Burger" } },
                new() { Id = 2, MenuItemId = 20, Quantity = 1, UnitPrice = 5.00m, MenuItem = new MenuItem { Name = "Fries" } }
            }
        };

        var result = await service.CalculateCartAsync(cart, null);

        Assert.Equal(25.00m, result.Subtotal);
        Assert.Equal(0m, result.DiscountAmount);
        Assert.Equal(3, result.ItemCount);
        // Default tax rate is 0.08
        Assert.Equal(2.00m, result.Tax);
        Assert.Equal(27.00m, result.Total);
    }

    [Fact]
    public async Task CalculateCartAsync_EmployeeUser_AppliesEmployeeDiscountAndCalculatesTax()
    {
        var userId = "emp-1";
        var userClaims = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Role, RoleNames.KitchenStaff)
        }, "TestAuth"));

        var user = new ApplicationUser { Id = userId };
        _userManager.GetUserAsync(userClaims).Returns(user);
        _userManager.GetRolesAsync(user).Returns(new List<string> { RoleNames.KitchenStaff });

        var service = new CartPricingService(_userManager, null);
        var cart = new Order
        {
            Id = 2,
            Items = new List<OrderItem>
            {
                new() { Id = 1, MenuItemId = 10, Quantity = 1, UnitPrice = 50.00m, MenuItem = new MenuItem { Name = "Steak" } }
            }
        };

        var result = await service.CalculateCartAsync(cart, userClaims);

        Assert.Equal(50.00m, result.Subtotal);
        // 20% employee discount on 50 = 10.00
        Assert.Equal(10.00m, result.DiscountAmount);
        // Discounted subtotal = 40.00, Tax = 40.00 * 0.08 = 3.20
        Assert.Equal(3.20m, result.Tax);
        Assert.Equal(43.20m, result.Total);
    }

    [Fact]
    public async Task CalculateCartAsync_FiltersOutArchivedItems()
    {
        var service = new CartPricingService(_userManager, null);
        var cart = new Order
        {
            Id = 3,
            Items = new List<OrderItem>
            {
                new() { Id = 1, MenuItemId = 1, Quantity = 1, UnitPrice = 10.00m, IsArchived = false, MenuItem = new MenuItem { Name = "Soup" } },
                new() { Id = 2, MenuItemId = 2, Quantity = 2, UnitPrice = 15.00m, IsArchived = true, MenuItem = new MenuItem { Name = "Salad" } }
            }
        };

        var result = await service.CalculateCartAsync(cart, null);

        Assert.Single(result.Lines);
        Assert.Equal(1, result.ItemCount);
        Assert.Equal(10.00m, result.Subtotal);
    }

    [Fact]
    public void CreateCartResponse_FormatsCorrectShape()
    {
        var service = new CartPricingService(_userManager, null);
        var pricing = new CartPricingResult
        {
            Lines = new List<OrderItem>
            {
                new() { MenuItemId = 5, Quantity = 2, UnitPrice = 12.50m, MenuItem = new MenuItem { Name = "Pasta" } }
            },
            ItemCount = 2,
            Subtotal = 25.00m,
            DiscountAmount = 5.00m,
            Tax = 1.60m,
            Total = 21.60m
        };

        var response = service.CreateCartResponse(pricing);
        Assert.NotNull(response);

        var subtotal = response.GetType().GetProperty("subtotal")?.GetValue(response);
        var discountAmount = response.GetType().GetProperty("discountAmount")?.GetValue(response);
        var tax = response.GetType().GetProperty("tax")?.GetValue(response);
        var total = response.GetType().GetProperty("total")?.GetValue(response);
        var itemCount = response.GetType().GetProperty("itemCount")?.GetValue(response);

        Assert.Equal(25.00m, subtotal);
        Assert.Equal(5.00m, discountAmount);
        Assert.Equal(1.60m, tax);
        Assert.Equal(21.60m, total);
        Assert.Equal(2, itemCount);
    }

    [Fact]
    public void CartTableViewModel_ProducesCorrectIds()
    {
        var cartModel = new CartTableViewModel
        {
            IdPrefix = "cart",
            Subtotal = 10m,
            DiscountAmount = 2m,
            Tax = 0.64m,
            Total = 8.64m
        };

        Assert.Equal("cartTable", cartModel.TableId);
        Assert.Equal("cartTableBody", cartModel.TableBodyId);
        Assert.Equal("cartSubtotal", cartModel.SubtotalId);
        Assert.Equal("cartDiscountRow", cartModel.DiscountRowId);
        Assert.Equal("cartDiscount", cartModel.DiscountId);
        Assert.Equal("cartTax", cartModel.TaxId);
        Assert.Equal("cartTotal", cartModel.TotalId);

        var checkoutModel = new CartTableViewModel
        {
            IdPrefix = "checkout"
        };

        Assert.Equal("checkoutTable", checkoutModel.TableId);
        Assert.Equal("checkoutTableBody", checkoutModel.TableBodyId);
        Assert.Equal("checkoutSubtotal", checkoutModel.SubtotalId);
        Assert.Equal("checkoutDiscountRow", checkoutModel.DiscountRowId);
        Assert.Equal("checkoutDiscount", checkoutModel.DiscountId);
        Assert.Equal("checkoutTax", checkoutModel.TaxId);
        Assert.Equal("checkoutTotal", checkoutModel.TotalId);
    }

    [Fact]
    public void CartViewModel_CreatesCartTableViewModelCorrectly()
    {
        var lines = new List<OrderItem>
        {
            new() { MenuItemId = 1, Quantity = 2, UnitPrice = 5.00m }
        };
        var vm = new CartViewModel(lines, 2, 10.00m, 2.00m, 0.64m, 8.64m);

        var tableVm = vm.CartTable;
        Assert.Equal("cart", tableVm.IdPrefix);
        Assert.Equal(10.00m, tableVm.Subtotal);
        Assert.Equal(2.00m, tableVm.DiscountAmount);
        Assert.Equal(0.64m, tableVm.Tax);
        Assert.Equal(8.64m, tableVm.Total);
        Assert.Same(lines, tableVm.Lines);
    }
}
