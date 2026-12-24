using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ecom.API;
using Ecom.Application;
using Ecom.Core.DTO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace Ecom.IntegrationTests;

public class ErrorHandlingTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly SqliteConnection _connection;
    private readonly string _imagesRoot;
    private readonly HttpClient _client;

    public ErrorHandlingTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _imagesRoot = Path.Combine(Path.GetTempPath(), "ecom-error-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_imagesRoot);

        using (var schema = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options))
        {
            schema.Database.EnsureCreated();
        }

        _client = CreateFactory().CreateClient();
        _client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeaderName, AuthPolicies.AdminRole);
    }

    [Fact]
    public async Task NotFoundRoute_ReturnsFormattedErrorResponse()
    {
        var response = await _client.GetAsync("/api/categories/999999");

        var detail = await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound);
        Assert.Contains("999999", detail);
    }

    [Fact]
    public async Task AddProduct_WithNegativePrice_Returns400ProblemDetailsWithTraceId()
    {
        var categoryId = await CreateCategoryAsync("Phones");

        using var form = CreateProductForm("Pixel", "Phone", 900, -1, categoryId, ("front.png", TestImages.Png));

        var response = await _client.PostAsync("/api/products", form);

        var detail = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("negative", detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AddCategory_WithTooLongName_Returns400ProblemDetailsWithTraceId()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/categories",
            new CategoryDTO(new string('P', 31), "Description"));

        var detail = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("30", detail);
    }

    [Fact]
    public async Task AddProduct_WithInvalidImage_Returns400ProblemDetailsWithTraceId()
    {
        var categoryId = await CreateCategoryAsync("Phones");

        using var form = CreateProductForm("Bad Pixel", "Phone", 900, 800, categoryId, ("evil.png", TestImages.Html));

        var response = await _client.PostAsync("/api/products", form);

        var detail = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("JPEG", detail);
    }

    [Fact]
    public async Task GetById_MissingProduct_Returns404ProblemDetailsWithTraceId()
    {
        var response = await _client.GetAsync("/api/products/999999");

        var detail = await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound);
        Assert.Contains("999999", detail);
    }

    [Fact]
    public async Task UnknownRoute_Returns404ProblemDetailsWithTraceId()
    {
        var response = await _client.GetAsync("/api/does-not-exist");

        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UnexpectedException_Returns500GenericProblemDetailsAndLogsDetails()
    {
        var logger = new CapturingLoggerProvider();
        using var factory = CreateFactory(services =>
        {
            services.AddSingleton<ILoggerProvider>(logger);
            services.AddSingleton<IProductService>(
                new ThrowingProductService(new InvalidOperationException("SECRET_INTERNAL_DETAIL")));
        });
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products");

        var detail = await AssertProblemDetailsAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("SECRET_INTERNAL_DETAIL", detail);
        Assert.Contains("unexpected", detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(logger.Messages, m => m.Contains("SECRET_INTERNAL_DETAIL", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UnexpectedArgumentException_Returns500Not400()
    {
        using var factory = CreateFactory(services =>
            services.AddSingleton<IProductService>(
                new ThrowingProductService(new ArgumentException("programmer mistake"))));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products");

        var detail = await AssertProblemDetailsAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("programmer mistake", detail);
    }

    [Fact]
    public async Task UnauthenticatedWrite_Returns401ProblemDetailsWithTraceId()
    {
        using var client = CreateFactory().CreateClient();

        var response = await client.PostAsJsonAsync("/api/categories", new CategoryDTO("Phones", "Description"));

        await AssertProblemDetailsAsync(response, HttpStatusCode.Unauthorized);
    }

    public void Dispose()
    {
        _client.Dispose();
        _connection.Dispose();
        if (Directory.Exists(_imagesRoot))
            Directory.Delete(_imagesRoot, recursive: true);
    }

    private WebApplicationFactory<Program> CreateFactory(Action<IServiceCollection>? configure = null) =>
        _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                foreach (var descriptor in services
                    .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)).ToList())
                    services.Remove(descriptor);
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));

                foreach (var descriptor in services
                    .Where(d => d.ServiceType == typeof(IFileProvider)).ToList())
                    services.Remove(descriptor);
                services.AddSingleton<IFileProvider>(new PhysicalFileProvider(_imagesRoot));

                services.AddTestAuthentication();
                configure?.Invoke(services);
            });
        });

    private async Task<int> CreateCategoryAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/api/categories", new CategoryDTO(name, "Description"));
        response.EnsureSuccessStatusCode();

        var categories = await _client.GetFromJsonAsync<List<CategoryResponse>>("/api/categories");
        return categories!.Single(c => c.Name == name).Id;
    }

    private static MultipartFormDataContent CreateProductForm(
        string name,
        string description,
        decimal oldPrice,
        decimal newPrice,
        int categoryId,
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
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(content, "Photo", file.FileName);
        }

        return form;
    }

    private static async Task<string> AssertProblemDetailsAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("at Ecom.", body);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal((int)expectedStatus, root.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("type").GetString()));
        Assert.True(root.TryGetProperty("instance", out _), body);
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));

        return root.TryGetProperty("detail", out var detail) ? detail.GetString() ?? string.Empty : string.Empty;
    }

    private sealed record CategoryResponse(int Id, string Name, string Description);

    private sealed class ThrowingProductService(Exception exception) : IProductService
    {
        public Task<IReadOnlyList<ProductDTO>> GetAllAsync() => throw exception;
        public Task<ProductDTO?> GetByIdAsync(int id) => throw exception;
        public Task<ProductDTO> AddAsync(AddProductDTO product, IReadOnlyList<ImageUpload> images) => throw exception;
        public Task<ProductDTO?> UpdateAsync(int id, UpdateProductDTO product, IReadOnlyList<ImageUpload> images) => throw exception;
        public Task<bool> DeleteAsync(int id) => throw exception;
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);

        public void Dispose() { }

        private sealed class CapturingLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                messages.Enqueue(formatter(state, exception));
                if (exception is not null)
                    messages.Enqueue(exception.ToString());
            }
        }
    }
}
