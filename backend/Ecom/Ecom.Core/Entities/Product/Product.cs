using Ecom.Core.Exceptions;

namespace Ecom.Core.Entities.Product;

public class Product : BaseEntity<int>
{
    private readonly List<Photo> _photos = new();

    private Product()
    {
        // EF Core materialization only.
    }

    public Product(string name, string description, int categoryId, decimal oldPrice, decimal newPrice)
    {
        UpdateDetails(name, description)
            .UpdatePricing(oldPrice, newPrice);
        CategoryId = categoryId;
    }

    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public decimal OldPrice { get; private set; }
    public decimal NewPrice { get; private set; }
    public IReadOnlyCollection<Photo> Photos => _photos;
    public int CategoryId { get; private set; }
    public Category Category { get; set; } = null!;

    // UpdateDetails and UpdatePricing touch unrelated groups of fields, so they
    // are deliberately independent and may be called in any order, or on their
    // own. Enforcing a sequence between them would encode a rule this domain
    // does not have.
    public Product UpdateDetails(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainValidationException("Product name is required.");

        if (string.IsNullOrWhiteSpace(description))
            throw new DomainValidationException("Product description is required.");

        Name = name;
        Description = description;
        return this;
    }

    public Product UpdatePricing(decimal oldPrice, decimal newPrice)
    {
        if (oldPrice < 0)
            throw new DomainValidationException("Old price cannot be negative.");

        if (newPrice < 0)
            throw new DomainValidationException("New price cannot be negative.");

        OldPrice = oldPrice;
        NewPrice = newPrice;
        return this;
    }

    public void AddPhoto(Photo photo)
    {
        ArgumentNullException.ThrowIfNull(photo);
        _photos.Add(photo);
    }

    public void RemovePhoto(Photo photo)
    {
        ArgumentNullException.ThrowIfNull(photo);
        _photos.Remove(photo);
    }

    /// <summary>
    /// Replaces the current photo collection with the provided photos.
    /// </summary>
    /// <param name="photos">The new photos for the product.</param>
    public void ReplacePhotos(IEnumerable<Photo> photos)
    {
        ArgumentNullException.ThrowIfNull(photos);
        _photos.Clear();
        foreach (var photo in photos)
        {
            ArgumentNullException.ThrowIfNull(photo);
            _photos.Add(photo);
        }
    }
}
