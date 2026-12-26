using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ecom.API;
using Ecom.Core.DTO;
using Ecom.Core.Entities.Product;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ecom.IntegrationTests;

public class CategoriesEndpointTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HttpClient _client;

    public CategoriesEndpointTests(WebApplicationFactory<Program> factory)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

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
                var descriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor is not null)
                    services.Remove(descriptor);

                services.AddDbContext<AppDbContext>(options =>
                    options.UseSqlite(_connection));

                services.AddTestAuthentication();
            });
        });

        _client = configuredFactory.CreateClient();
        _client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeaderName, AuthPolicies.AdminRole);
    }

    [Fact]
    public async Task Add_ReturnsCreatedWithLocationToNewCategory()
    {
        var response = await _client.PostAsJsonAsync("/api/categories", new CategoryDTO("Electronics", "Devices"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var location = response.Headers.Location;
        Assert.NotNull(location);

        var createdBody = await response.Content.ReadFromJsonAsync<CategoryResponse>();
        Assert.NotNull(createdBody);
        Assert.True(createdBody!.Id > 0);
        Assert.Equal("Electronics", createdBody.Name);
        Assert.Equal("Devices", createdBody.Description);
        Assert.Equal(createdBody.Id, int.Parse(location!.ToString().Split('/', StringSplitOptions.RemoveEmptyEntries)[^1], System.Globalization.CultureInfo.InvariantCulture));

        var created = await _client.GetFromJsonAsync<CategoryResponse>(location);

        Assert.NotNull(created);
        Assert.Equal(createdBody.Id, created!.Id);
        Assert.Equal("Electronics", created.Name);
        Assert.Equal("Devices", created.Description);
    }

    [Fact]
    public async Task GetById_ExistingCategory_ReturnsCategory()
    {
        await _client.PostAsJsonAsync("/api/categories", new CategoryDTO("Books", "Reading"));
        var created = await GetSingleCategoryAsync();

        var category = await _client.GetFromJsonAsync<CategoryResponse>($"/api/categories/{created.Id}");

        Assert.NotNull(category);
        Assert.Equal(created.Id, category!.Id);
        Assert.Equal("Books", category.Name);
        Assert.Equal("Reading", category.Description);
    }

    [Fact]
    public async Task Update_ChangesNameAndDescription()
    {
        await _client.PostAsJsonAsync("/api/categories", new CategoryDTO("Old name", "Old description"));
        var created = await GetSingleCategoryAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/categories/{created.Id}",
            new UpdateCategoryDTO("New name", "New description"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updatedBody = await response.Content.ReadFromJsonAsync<CategoryResponse>();
        Assert.NotNull(updatedBody);
        Assert.Equal(created.Id, updatedBody!.Id);
        Assert.Equal("New name", updatedBody.Name);
        Assert.Equal("New description", updatedBody.Description);

        var updated = await _client.GetFromJsonAsync<CategoryResponse>($"/api/categories/{created.Id}");

        Assert.NotNull(updated);
        Assert.Equal("New name", updated!.Name);
        Assert.Equal("New description", updated.Description);
    }

    [Fact]
    public async Task Delete_ReturnsNoContent_AndRemovesCategory()
    {
        await _client.PostAsJsonAsync("/api/categories", new CategoryDTO("Temporary", "To delete"));
        var created = await GetSingleCategoryAsync();

        var response = await _client.DeleteAsync($"/api/categories/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var getResponse = await _client.GetAsync($"/api/categories/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_CategoryWithProducts_ReturnsConflictAndPreservesData()
    {
        var category = await CreateCategoryAsync("Phones");

        await using (var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options))
        {
            context.Products.Add(new Product("Pixel", "Phone", category.Id, 900, 800));
            await context.SaveChangesAsync();
        }

        var response = await _client.DeleteAsync($"/api/categories/{category.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));

        var categoryResponse = await _client.GetAsync($"/api/categories/{category.Id}");
        Assert.Equal(HttpStatusCode.OK, categoryResponse.StatusCode);

        await using var verificationContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        Assert.True(await verificationContext.Products.AnyAsync(p => p.CategoryId == category.Id));
    }

    [Fact]
    public async Task GetById_NonExistingCategory_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/api/categories/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("999999", body);
    }

    [Fact]
    public async Task Update_NonExistingCategory_ReturnsNotFound()
    {
        var response = await _client.PutAsJsonAsync(
            "/api/categories/999999",
            new UpdateCategoryDTO("Name", "Description"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_NonExistingCategory_ReturnsNotFound()
    {
        var response = await _client.DeleteAsync("/api/categories/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<CategoryResponse> CreateCategoryAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/api/categories", new CategoryDTO(name, "Description"));
        response.EnsureSuccessStatusCode();
        var categories = await _client.GetFromJsonAsync<List<CategoryResponse>>("/api/categories");
        return categories!.Single(c => c.Name == name);
    }

    private async Task<CategoryResponse> GetSingleCategoryAsync()
    {
        var categories = await _client.GetFromJsonAsync<List<CategoryResponse>>("/api/categories");
        return Assert.Single(categories!);
    }

    public void Dispose()
    {
        _client.Dispose();
        _connection.Dispose();
    }

    private sealed record CategoryResponse(int Id, string Name, string Description);
}
