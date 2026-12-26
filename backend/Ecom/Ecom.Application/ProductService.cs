namespace Ecom.Application;

/// <summary>
/// Coordinates product CRUD operations and image lifecycle.
/// </summary>
public class ProductService : IProductService
{
    private readonly IApplicationDbContext _context;
    private readonly IImageStorage _imageStorage;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProductService"/> class.
    /// </summary>
    /// <param name="context">The application database context.</param>
    /// <param name="imageStorage">The image storage service.</param>
    public ProductService(IApplicationDbContext context, IImageStorage imageStorage)
    {
        _context = context;
        _imageStorage = imageStorage;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProductDTO>> GetAllAsync()
    {
        var products = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Photos)
            .AsNoTracking()
            .ToListAsync();

        return products.Select(ToDto).ToList();
    }

    /// <inheritdoc />
    public async Task<ProductDTO?> GetByIdAsync(int id)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Photos)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        return product is null ? null : ToDto(product);
    }

    /// <inheritdoc />
    public async Task<ProductDTO> AddAsync(AddProductDTO product, IReadOnlyList<ImageUpload> images)
    {
        // Validate and store images before touching the database so a rejected upload
        // or image I/O failure does not leave an orphan product row behind.
        var imagePaths = await _imageStorage.SaveAsync(images, product.Name);

        try
        {
            var entity = product.ToProduct();
            foreach (var imagePath in imagePaths)
                entity.AddPhoto(new Photo { ImageName = imagePath, ProductId = entity.Id });

            _context.Products.Add(entity);
            await _context.SaveChangesAsync();

            return await GetByIdAsync(entity.Id)
                ?? throw new InvalidOperationException($"Product id={entity.Id} was not found after creation.");
        }
        catch
        {
            DeleteStoredImages(imagePaths);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<ProductDTO?> UpdateAsync(int id, UpdateProductDTO product, IReadOnlyList<ImageUpload> images)
    {
        var entity = await _context.Products
            .Include(p => p.Photos)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (entity is null)
            return null;

        // Validate and store replacement images before deleting existing photos.
        // This keeps the old photos intact when the new upload is invalid.
        var newImagePaths = await _imageStorage.SaveAsync(images, product.Name);
        var oldImageNames = entity.Photos.Select(p => p.ImageName).ToList();

        try
        {
            entity.UpdateDetails(product.Name, product.Description)
                .UpdatePricing(product.OldPrice, product.NewPrice);

            _context.Photos.RemoveRange(entity.Photos);
            entity.ReplacePhotos(newImagePaths.Select(path => new Photo { ImageName = path, ProductId = entity.Id }));

            await _context.SaveChangesAsync();
        }
        catch
        {
            // DB failed after new files were written; remove the new files and keep old ones.
            DeleteStoredImages(newImagePaths);
            throw;
        }

        // Old files are deleted only after the database save succeeds.
        DeleteStoredImages(oldImageNames);

        return await GetByIdAsync(id);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(int id)
    {
        var entity = await _context.Products
            .Include(p => p.Photos)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (entity is null)
            return false;

        var imageNames = entity.Photos.Select(p => p.ImageName).ToList();

        _context.Products.Remove(entity);
        await _context.SaveChangesAsync();

        DeleteStoredImages(imageNames);

        return true;
    }

    private void DeleteStoredImages(IEnumerable<string> imagePaths)
    {
        foreach (var imagePath in imagePaths)
            _imageStorage.Delete(imagePath);
    }

    private static ProductDTO ToDto(Product product) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Description = product.Description,
        OldPrice = product.OldPrice,
        NewPrice = product.NewPrice,
        CategoryName = product.Category.Name,
        Photos = product.Photos
            .Select(p => new PhotoDTO { ImageName = p.ImageName, ProductId = p.ProductId })
            .ToList()
    };
}
