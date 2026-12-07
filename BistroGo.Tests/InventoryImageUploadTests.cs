using BistroGo.Core.Interfaces;
using BistroGo.Core.Models;
using BistroGo.Data.DataAccess;
using BistroGo.Web.Pages.Inventory;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace BistroGo.Tests;

public class InventoryImageUploadTests : IDisposable
{
    private readonly string _tempWebRoot;
    private readonly IMenuItemRepository _menuItemRepo = Substitute.For<IMenuItemRepository>();
    private readonly IMenuCategoryRepository _categoryRepo = Substitute.For<IMenuCategoryRepository>();
    private readonly IWebHostEnvironment _env = Substitute.For<IWebHostEnvironment>();

    public InventoryImageUploadTests()
    {
        _tempWebRoot = Path.Combine(Path.GetTempPath(), "BistroGoImageTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempWebRoot);
        _env.WebRootPath.Returns(_tempWebRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempWebRoot))
        {
            Directory.Delete(_tempWebRoot, recursive: true);
        }
    }

    private IndexModel CreateModel()
    {
        var httpContext = new DefaultHttpContext();
        var modelState = new ModelStateDictionary();
        var actionContext = new ActionContext(httpContext, new Microsoft.AspNetCore.Routing.RouteData(), new PageActionDescriptor(), modelState);
        var viewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), modelState);
        var tempData = new TempDataDictionary(httpContext, Substitute.For<ITempDataProvider>());

        return new IndexModel(_menuItemRepo, _categoryRepo, _env)
        {
            PageContext = new PageContext(actionContext) { ViewData = viewData },
            TempData = tempData
        };
    }

    private static IFormFile CreateFormFile(string fileName, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, content.Length, "ImageFile", fileName);
    }

    [Fact]
    public async Task OnPostAddItemAsync_CreatesDirectoryAndSavesImageUnderWebRoot()
    {
        var category = new MenuCategory { Id = 1, Name = "Appetizer" };
        _categoryRepo.GetByNameAsync("Appetizer").Returns(category);
        MenuItem? savedItem = null;
        _menuItemRepo.AddAsync(Arg.Do<MenuItem>(m => savedItem = m)).Returns(call => call.Arg<MenuItem>());

        var model = CreateModel();
        var payload = new byte[] { 0x89, 0x50, 0x4E, 0x47 };
        model.NewItem = new IndexModel.NewItemInput
        {
            Name = "Bruschetta",
            Description = "Grilled bread",
            Price = 8.50m,
            Category = "Appetizer",
            ImageFile = CreateFormFile("bruschetta.png", payload)
        };

        var result = await model.OnPostAddItemAsync();

        Assert.IsType<RedirectToPageResult>(result);
        await _menuItemRepo.Received(1).AddAsync(Arg.Any<MenuItem>());
        Assert.NotNull(savedItem);
        Assert.StartsWith("/images/menu/", savedItem!.ImageUrl);
        Assert.EndsWith(".png", savedItem.ImageUrl);

        var expectedDiskPath = Path.Combine(_tempWebRoot, savedItem.ImageUrl!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(expectedDiskPath));
        Assert.Equal(payload, await File.ReadAllBytesAsync(expectedDiskPath));
    }

    [Fact]
    public async Task OnPostEditItemAsync_ReplacesOldImageAndPreservesExistingWhenNoUpload()
    {
        var category = new MenuCategory { Id = 1, Name = "Appetizer" };
        _categoryRepo.GetByNameAsync("Appetizer").Returns(category);
        _menuItemRepo.UpdateAsync(Arg.Any<MenuItem>()).Returns(true);

        var menuDir = Path.Combine(_tempWebRoot, "images", "menu");
        Directory.CreateDirectory(menuDir);
        var oldFileName = "old-image.png";
        var oldDiskPath = Path.Combine(menuDir, oldFileName);
        await File.WriteAllBytesAsync(oldDiskPath, new byte[] { 1, 2, 3 });

        var existingItem = new MenuItem
        {
            Id = 5,
            Name = "Bruschetta",
            Description = "Grilled bread",
            Price = 8.50m,
            CategoryId = 1,
            ImageUrl = "/images/menu/" + oldFileName
        };
        _menuItemRepo.GetByIdAsync(5).Returns(existingItem);

        // 1. Edit without uploading a new image keeps existing ImageUrl
        var modelWithoutUpload = CreateModel();
        modelWithoutUpload.EditItem = new IndexModel.EditItemInput
        {
            Id = 5,
            Name = "Bruschetta Updated",
            Description = "Grilled bread",
            Price = 9.00m,
            Category = "Appetizer",
            ExistingImageUrl = existingItem.ImageUrl
        };
        await modelWithoutUpload.OnPostEditItemAsync();
        Assert.Equal("/images/menu/" + oldFileName, existingItem.ImageUrl);
        Assert.True(File.Exists(oldDiskPath));

        // 2. Edit with a new image replaces file and deletes old file
        var modelWithUpload = CreateModel();
        modelWithUpload.EditItem = new IndexModel.EditItemInput
        {
            Id = 5,
            Name = "Bruschetta Updated",
            Description = "Grilled bread",
            Price = 9.00m,
            Category = "Appetizer",
            ImageFile = CreateFormFile("new-bruschetta.jpg", new byte[] { 4, 5, 6 })
        };
        await modelWithUpload.OnPostEditItemAsync();

        Assert.False(File.Exists(oldDiskPath));
        Assert.StartsWith("/images/menu/", existingItem.ImageUrl);
        Assert.EndsWith(".jpg", existingItem.ImageUrl);
        var newDiskPath = Path.Combine(_tempWebRoot, existingItem.ImageUrl!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(newDiskPath));
    }

    [Fact]
    public void SeededMenuItems_HaveImageUrlsPointingToExistingWebRootFiles()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<BistroGoDBContext>()
            .UseSqlite(connection)
            .Options;

        using var db = new BistroGoDBContext(options);
        db.Database.Migrate();

        var webRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "BistroGo.Web", "wwwroot"));
        var items = db.MenuItems.OrderBy(i => i.Id).ToList();

        Assert.Equal(8, items.Count);
        foreach (var item in items)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.ImageUrl), $"Missing ImageUrl for {item.Name}");
            Assert.StartsWith("/images/menu/", item.ImageUrl);

            var diskPath = Path.Combine(webRoot, item.ImageUrl!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(diskPath), $"Image file missing for {item.Name}: {diskPath}");
        }
    }
}
