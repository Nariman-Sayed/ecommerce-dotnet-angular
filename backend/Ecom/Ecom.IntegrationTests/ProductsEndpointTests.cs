using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ecom.API;
using Ecom.Application;
using Ecom.Core.DTO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace Ecom.IntegrationTests;

public class ProductsEndpointTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HttpClient _client;
    private readonly string _imagesRoot;

    public ProductsEndpointTests(WebApplicationFactory<Program> factory)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _imagesRoot = Path.Combine(Path.GetTempPath(), "ecom-product-images", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_imagesRoot);

        using (var schema = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options))
        {
            schema.Database.EnsureCreated();
        }

        var configuredFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                RemoveAll<DbContextOptions<AppDbContext>>(services);
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));

                RemoveAll<IFileProvider>(services);
                services.AddSingleton<IFileProvider>(new PhysicalFileProvider(_imagesRoot));

                services.AddTestAuthentication();
            });
        });

        _client = configuredFactory.CreateClient();
        _client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeaderName, AuthPolicies.AdminRole);
    }

    [Fact]
    public async Task Add_WithImages_StoresProductAndImages()
    {
        var category = await CreateCategoryAsync("Phones");

        var created = await AddProductAsync("Pixel", "Phone", 900, 800, category.Id, ("front.png", TestImages.Png));

        var product = await GetProductAsync(created.Id);

        Assert.Equal("Pixel", created.Name);
        Assert.Equal(900, created.OldPrice);
        Assert.Equal(800, created.NewPrice);
        Assert.Equal("Pixel", product.Name);
        Assert.Equal("Phone", product.Description);
        Assert.Equal(900, product.OldPrice);
        Assert.Equal(800, product.NewPrice);
        Assert.Equal("Phones", product.CategoryName);

        var photo = Assert.Single(product.Photos);
        AssertGeneratedImagePath(photo.ImageName, "Pixel", ".png");
    }

    [Fact]
    public async Task Add_TwoSameNameProductsWithSameFileName_DoNotOverwriteEachOther()
    {
        var category = await CreateCategoryAsync("Phones");

        var first = await AddProductAsync("Pixel", "Phone", 900, 800, category.Id, ("front.png", TestImages.Png));
        var second = await AddProductAsync("Pixel", "Phone", 950, 850, category.Id, ("front.png", TestImages.Jpeg));

        var firstPath = Assert.Single(first.Photos).ImageName;
        var secondPath = Assert.Single(second.Photos).ImageName;
        Assert.NotEqual(firstPath, secondPath);
        Assert.DoesNotContain("front.png", firstPath);
        Assert.DoesNotContain("front.png", secondPath);
        AssertGeneratedImagePath(firstPath, "Pixel", ".png");
        AssertGeneratedImagePath(secondPath, "Pixel", ".jpg");

        var firstGet = await _client.GetAsync(firstPath);
        Assert.Equal(HttpStatusCode.OK, firstGet.StatusCode);
        Assert.Equal("image/png", firstGet.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TestImages.Png, await firstGet.Content.ReadAsByteArrayAsync());

        var secondGet = await _client.GetAsync(secondPath);
        Assert.Equal(HttpStatusCode.OK, secondGet.StatusCode);
        Assert.Equal("image/jpeg", secondGet.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TestImages.Jpeg, await secondGet.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("front.png", "image/png")]
    [InlineData("front.jpg", "image/jpeg")]
    [InlineData("front.webp", "image/webp")]
    public async Task Get_UploadedImage_ReturnsOkWithContentType(string fileName, string expectedContentType)
    {
        var category = await CreateCategoryAsync("Phones");
        var content = fileName switch
        {
            "front.png" => TestImages.Png,
            "front.jpg" => TestImages.Jpeg,
            _ => TestImages.Webp
        };

        var created = await AddProductAsync("Pixel", "Phone", 900, 800, category.Id, (fileName, content));
        var imageName = Assert.Single(created.Photos).ImageName;

        var response = await _client.GetAsync(imageName);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("evil.html", "text/html")]
    [InlineData("evil.jpg", "image/jpeg")]
    public async Task Add_WithNonImageContent_Returns400WithoutSavingProduct(string fileName, string contentType)
    {
        var category = await CreateCategoryAsync("Phones");

        using var form = CreateProductForm(
            "Bad Pixel", "Phone", 900, 800, category.Id,
            contentType: contentType,
            files: [(fileName, TestImages.Html)]);
        var response = await _client.PostAsync("/api/products", form);

        await AssertProblemErrorAsync(response, "JPEG");
        Assert.Empty((await _client.GetFromJsonAsync<List<ProductResponse>>("/api/products"))!);
        Assert.Empty(Directory.GetFiles(_imagesRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Add_WithJpegAndWebp_UsesContentDetectedExtensions()
    {
        var category = await CreateCategoryAsync("Cameras");

        var created = await AddProductAsync(
            "Lens", "Optics", 300, 250, category.Id,
            ("camera.txt", TestImages.Jpeg),
            ("misleading.png", TestImages.Webp));

        var product = await GetProductAsync(created.Id);
        var paths = product.Photos.Select(p => p.ImageName).ToList();
        Assert.Equal(new[] { ".jpg", ".webp" }, paths.Select(Path.GetExtension).OrderBy(e => e).ToArray());
        Assert.All(paths, p => AssertGeneratedImagePath(p, "Lens", Path.GetExtension(p)));
    }

    [Fact]
    public async Task Add_WithImageOver5Mb_Returns400WithoutSavingProduct()
    {
        var category = await CreateCategoryAsync("Phones");
        var oversized = new byte[ImageValidation.MaxImageSizeBytes + 1];
        TestImages.Png.CopyTo(oversized, 0);

        using var form = CreateProductForm(
            "Huge Pixel", "Phone", 900, 800, category.Id,
            files: [("huge.png", oversized)]);
        var response = await _client.PostAsync("/api/products", form);

        await AssertProblemErrorAsync(response, "5 MB");
        Assert.Empty((await _client.GetFromJsonAsync<List<ProductResponse>>("/api/products"))!);
        Assert.Empty(Directory.GetFiles(_imagesRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Add_WithImageAt5Mb_ReturnsCreated()
    {
        var category = await CreateCategoryAsync("Phones");
        var exactLimit = new byte[ImageValidation.MaxImageSizeBytes];
        TestImages.Png.CopyTo(exactLimit, 0);

        var created = await AddProductAsync("Limit Pixel", "Phone", 900, 800, category.Id, ("exact.png", exactLimit));

        AssertGeneratedImagePath(Assert.Single(created.Photos).ImageName, "Limit Pixel", ".png");
    }

    [Fact]
    public async Task GetAll_ReturnsStoredProducts()
    {
        var category = await CreateCategoryAsync("Books");
        await AddProductAsync("Novel", "Fiction", 30, 20, category.Id, ("cover.png", TestImages.Png));

        var products = await _client.GetFromJsonAsync<List<ProductResponse>>("/api/products");

        var product = Assert.Single(products!);
        Assert.True(product.Id > 0);
        Assert.Equal("Novel", product.Name);
        Assert.Equal("Books", product.CategoryName);
    }

    [Fact]
    public async Task GetById_ExistingProduct_ReturnsProduct()
    {
        var category = await CreateCategoryAsync("Games");
        var created = await AddProductAsync("Console", "Gaming", 500, 450, category.Id, ("box.png", TestImages.Png));

        var product = await GetProductAsync(created.Id);

        Assert.Equal(created.Id, product.Id);
        Assert.Equal("Console", product.Name);
        Assert.Equal("Games", product.CategoryName);
        Assert.Single(product.Photos);
    }

    [Fact]
    public async Task Update_ChangesValuesAndReplacesImages()
    {
        var category = await CreateCategoryAsync("Toys");
        var created = await AddProductAsync("Lego", "Blocks", 100, 90, category.Id, ("old.png", TestImages.Png));
        var oldImage = AssertGeneratedImagePath(Assert.Single(created.Photos).ImageName, "Lego", ".png");

        using var form = CreateProductForm("Lego Deluxe", "Big blocks", 120, 110, category.Id, files: [("new.png", TestImages.Png)]);
        var response = await _client.PutAsync($"/api/products/{created.Id}", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updatedBody = await response.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.NotNull(updatedBody);
        Assert.Equal(created.Id, updatedBody!.Id);
        Assert.Equal("Lego Deluxe", updatedBody.Name);
        Assert.Equal("Big blocks", updatedBody.Description);
        Assert.Equal(120, updatedBody.OldPrice);
        Assert.Equal(110, updatedBody.NewPrice);

        var updated = await GetProductAsync(created.Id);
        Assert.Equal("Lego Deluxe", updated.Name);
        Assert.Equal("Big blocks", updated.Description);
        Assert.Equal(120, updated.OldPrice);
        Assert.Equal(110, updated.NewPrice);

        var photo = Assert.Single(updated.Photos);
        AssertGeneratedImagePath(photo.ImageName, "Lego Deluxe", ".png");
        Assert.False(File.Exists(oldImage));
    }

    [Fact]
    public async Task Update_WithZeroLengthPhoto_Returns400AndKeepsOldPhotos()
    {
        var category = await CreateCategoryAsync("Toys2");
        var created = await AddProductAsync("Toy", "Blocks", 100, 90, category.Id, ("old.png", TestImages.Png));
        var oldImage = AssertGeneratedImagePath(Assert.Single(created.Photos).ImageName, "Toy", ".png");

        using var form = CreateProductForm("Toy Updated", "Big blocks", 120, 110, category.Id);
        var empty = new ByteArrayContent(Array.Empty<byte>());
        empty.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(empty, "Photo", "empty.png");

        var response = await _client.PutAsync($"/api/products/{created.Id}", form);

        await AssertProblemErrorAsync(response, "empty");

        var persisted = await GetProductAsync(created.Id);
        Assert.Equal("Toy", persisted.Name);
        var photo = Assert.Single(persisted.Photos);
        Assert.Equal(created.Photos[0].ImageName, photo.ImageName);
        Assert.True(File.Exists(oldImage));
    }

    [Fact]
    public async Task Update_WithInvalidPhotoContent_Returns400AndKeepsOldPhotos()
    {
        var category = await CreateCategoryAsync("Toys3");
        var created = await AddProductAsync("Toy", "Blocks", 100, 90, category.Id, ("old.png", TestImages.Png));
        var oldImage = AssertGeneratedImagePath(Assert.Single(created.Photos).ImageName, "Toy", ".png");

        using var form = CreateProductForm("Toy Updated", "Big blocks", 120, 110, category.Id, contentType: "text/html", files: [("evil.html", TestImages.Html)]);
        var response = await _client.PutAsync($"/api/products/{created.Id}", form);

        await AssertProblemErrorAsync(response, "JPEG");

        var persisted = await GetProductAsync(created.Id);
        Assert.Equal("Toy", persisted.Name);
        var photo = Assert.Single(persisted.Photos);
        Assert.Equal(created.Photos[0].ImageName, photo.ImageName);
        Assert.True(File.Exists(oldImage));
    }
    [Fact]
    public async Task Delete_RemovesProductAndImages()
    {
        var category = await CreateCategoryAsync("Music");
        var created = await AddProductAsync("Vinyl", "Record", 40, 35, category.Id, ("disc.png", TestImages.Png));
        var image = AssertGeneratedImagePath(Assert.Single(created.Photos).ImageName, "Vinyl", ".png");

        var response = await _client.DeleteAsync($"/api/products/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(File.Exists(image));

        var getResponse = await _client.GetAsync($"/api/products/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task GetById_NonExistingProduct_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/api/products/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("999999", body);
    }

    [Fact]
    public async Task Update_NonExistingProduct_ReturnsNotFound()
    {
        using var form = CreateProductForm("Ghost", "None", 1, 1, 1, files: [("ghost.png", TestImages.Png)]);

        var response = await _client.PutAsync("/api/products/999999", form);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_NonExistingProduct_ReturnsNotFound()
    {
        var response = await _client.DeleteAsync("/api/products/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _connection.Dispose();

        if (Directory.Exists(_imagesRoot))
            Directory.Delete(_imagesRoot, recursive: true);
    }

    private async Task<CategoryResponse> CreateCategoryAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/api/categories", new CategoryDTO(name, "Description"));
        response.EnsureSuccessStatusCode();

        var categories = await _client.GetFromJsonAsync<List<CategoryResponse>>("/api/categories");
        return categories!.Single(c => c.Name == name);
    }

    private async Task<ProductResponse> GetProductAsync(int id)
    {
        var product = await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{id}");
        return Assert.IsType<ProductResponse>(product);
    }

    private async Task<ProductResponse> AddProductAsync(
        string name,
        string description,
        decimal oldPrice,
        decimal newPrice,
        int categoryId,
        params (string FileName, byte[] Content)[] files)
    {
        using var form = CreateProductForm(name, description, oldPrice, newPrice, categoryId, files: files);

        var response = await _client.PostAsync("/api/products", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var location = response.Headers.Location;
        Assert.NotNull(location);

        var created = await response.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.NotNull(created);
        Assert.True(created!.Id > 0);
        Assert.Equal(name, created.Name);
        Assert.Equal(description, created.Description);
        Assert.Equal(oldPrice, created.OldPrice);
        Assert.Equal(newPrice, created.NewPrice);
        Assert.Equal(created.Id, int.Parse(location!.ToString().Split('/', StringSplitOptions.RemoveEmptyEntries)[^1], CultureInfo.InvariantCulture));

        return created;
    }

    private string AssertGeneratedImagePath(string imageName, string folderName, string extension)
    {
        Assert.StartsWith($"/Images/{folderName}/", imageName);
        Assert.EndsWith(extension, imageName);
        var fileName = Path.GetFileName(imageName);
        Assert.True(
            Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _),
            $"Expected a server-generated file name, got '{fileName}'.");

        var physicalPath = Path.Combine(
            _imagesRoot,
            imageName.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(physicalPath));
        return physicalPath;
    }

    private static MultipartFormDataContent CreateProductForm(
        string name,
        string description,
        decimal oldPrice,
        decimal newPrice,
        int categoryId,
        string contentType = "image/png",
        params (string FileName, byte[] Content)[] files)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(name), "Name" },
            { new StringContent(description), "Description" },
            { new StringContent(oldPrice.ToString(CultureInfo.InvariantCulture)), "OldPrice" },
            { new StringContent(newPrice.ToString(CultureInfo.InvariantCulture)), "NewPrice" },
            { new StringContent(categoryId.ToString(CultureInfo.InvariantCulture)), "CategoryId" }
        };

        foreach (var file in files)
        {
            var content = new ByteArrayContent(file.Content);
            content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(content, "Photo", file.FileName);
        }

        return form;
    }

    private static void RemoveAll<T>(IServiceCollection services)
    {
        foreach (var descriptor in services.Where(d => d.ServiceType == typeof(T)).ToList())
            services.Remove(descriptor);
    }

    private sealed record CategoryResponse(int Id, string Name, string Description);

    private sealed record ProductResponse(
        int Id,
        string Name,
        string Description,
        decimal OldPrice,
        decimal NewPrice,
        string CategoryName,
        List<PhotoResponse> Photos);

    private sealed record PhotoResponse(string ImageName, int ProductId);

    private static async Task<ProblemDetailsResponse> AssertProblemErrorAsync(
        HttpResponseMessage response,
        string expectedDetailFragment)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>();
        Assert.NotNull(body);
        Assert.Equal(400, body!.Status);
        Assert.Equal("Bad Request", body.Title);
        Assert.Contains(expectedDetailFragment, body.Detail);
        Assert.False(string.IsNullOrWhiteSpace(body.TraceId));
        return body;
    }

    private sealed record ProblemDetailsResponse(
        int Status,
        string Title,
        string? Detail,
        string? Type,
        string? Instance,
        string? TraceId);
}
