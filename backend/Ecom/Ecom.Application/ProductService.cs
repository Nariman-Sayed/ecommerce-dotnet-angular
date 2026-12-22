namespace Ecom.Application;

public class ProductService : IProductService
{
    private readonly IApplicationDbContext _context;
    private readonly IImageStorage _imageStorage;

    public ProductService(IApplicationDbContext context, IImageStorage imageStorage)
    {
        _context = context;
        _imageStorage = imageStorage;
    }

    public async Task<IReadOnlyList<ProductDTO>> GetAllAsync()
    {
        var products = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Photos)
            .AsNoTracking()
            .ToListAsync();

        return products.Select(ToDto).ToList();
    }

    public async Task<ProductDTO?> GetByIdAsync(int id)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Photos)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        return product is null ? null : ToDto(product);
    }

    public async Task<ProductDTO> AddAsync(AddProductDTO product, IReadOnlyList<ImageUpload> images)
    {
        // Validate and store images before creating the product so a rejected
        // upload does not leave an orphan product behind.
        var imagePaths = await _imageStorage.SaveAsync(images, product.Name);

        var entity = product.ToProduct();
        _context.Products.Add(entity);
        await _context.SaveChangesAsync();

        foreach (var imagePath in imagePaths)
            entity.AddPhoto(new Photo { ImageName = imagePath, ProductId = entity.Id });

        await _context.SaveChangesAsync();

        return await GetByIdAsync(entity.Id)
            ?? throw new InvalidOperationException($"Product id={entity.Id} was not found after creation.");
    }

    public async Task<ProductDTO?> UpdateAsync(int id, UpdateProductDTO product, IReadOnlyList<ImageUpload> images)
    {
        var entity = await _context.Products
            .Include(p => p.Photos)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (entity is null)
            return null;

        var imagePaths = await _imageStorage.SaveAsync(images, product.Name);

        entity.UpdateDetails(product.Name, product.Description)
            .UpdatePricing(product.OldPrice, product.NewPrice);

        var oldImageNames = entity.Photos.Select(p => p.ImageName).ToList();
        _context.Photos.RemoveRange(entity.Photos);

        foreach (var imagePath in imagePaths)
            entity.AddPhoto(new Photo { ImageName = imagePath, ProductId = entity.Id });

        await _context.SaveChangesAsync();

        foreach (var imageName in oldImageNames)
            _imageStorage.Delete(imageName);

        return await GetByIdAsync(id);
    }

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

        foreach (var imageName in imageNames)
            _imageStorage.Delete(imageName);

        return true;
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
