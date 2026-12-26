using Ecom.Application;
using Ecom.Core.DTO;
using Ecom.Core.Entities.Product;
using Ecom.infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Ecom.UnitTests;

/// <summary>
/// Verifies product service consistency around image I/O and database ordering.
/// </summary>
public class ProductServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;

    public ProductServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task AddAsync_WhenSaveChangesFails_DeletesStoredImagesAndDoesNotPersistProduct()
    {
        var category = new Category("Phones", "Desc");
        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        var storageMock = new Mock<IImageStorage>();
        storageMock.Setup(s => s.SaveAsync(It.IsAny<IEnumerable<ImageUpload>>(), It.IsAny<string>()))
            .ReturnsAsync(new List<string> { "/Images/Phone/a.png" });

        var failingContext = new SaveFailingDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options, failOnSaveCount: 1);
        var service = new ProductService(failingContext, storageMock.Object);
        var dto = new AddProductDTO { Name = "Phone", Description = "Desc", OldPrice = 10, NewPrice = 8, CategoryId = category.Id };
        using var stream = new MemoryStream([1, 2, 3]);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AddAsync(dto, [new ImageUpload("a.png", stream)]));

        Assert.Empty(_context.Products.ToList());
        storageMock.Verify(s => s.Delete("/Images/Phone/a.png"), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_WhenDbSaveFails_DeletesNewFilesAndKeepsOldFiles()
    {
        var category = new Category("Phones", "Desc");
        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        var product = new Product("Old", "Old desc", category.Id, 10, 9);
        product.AddPhoto(new Photo { ImageName = "/Images/Old/old.png", ProductId = product.Id });
        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        var storageMock = new Mock<IImageStorage>();
        storageMock.Setup(s => s.SaveAsync(It.IsAny<IEnumerable<ImageUpload>>(), It.IsAny<string>()))
            .ReturnsAsync(new List<string> { "/Images/New/new.png" });

        var failingContext = new SaveFailingDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options, failOnSaveCount: 1);
        var service = new ProductService(failingContext, storageMock.Object);
        var dto = new UpdateProductDTO { Name = "New", Description = "New desc", OldPrice = 12, NewPrice = 11, CategoryId = category.Id };
        using var stream = new MemoryStream([1, 2, 3]);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateAsync(product.Id, dto, [new ImageUpload("new.png", stream)]));

        storageMock.Verify(s => s.SaveAsync(It.IsAny<IEnumerable<ImageUpload>>(), "New"), Times.Once);
        storageMock.Verify(s => s.Delete("/Images/Old/old.png"), Times.Never);
        storageMock.Verify(s => s.Delete("/Images/New/new.png"), Times.Once);

        // Old photo row and product remain unchanged in DB.
        var persisted = await _context.Products.Include(p => p.Photos).SingleAsync(p => p.Id == product.Id);
        Assert.Equal("Old", persisted.Name);
        Assert.Equal("/Images/Old/old.png", Assert.Single(persisted.Photos).ImageName);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private sealed class SaveFailingDbContext : AppDbContext
    {
        private int _remainingFailures;

        public SaveFailingDbContext(DbContextOptions<AppDbContext> options, int failOnSaveCount) : base(options)
        {
            _remainingFailures = failOnSaveCount;
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (_remainingFailures > 0)
            {
                _remainingFailures--;
                throw new InvalidOperationException("Simulated DB failure.");
            }

            return base.SaveChangesAsync(cancellationToken);
        }
    }
}
