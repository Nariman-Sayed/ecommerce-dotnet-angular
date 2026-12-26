namespace Ecom.Application;

/// <summary>
/// Raised when a category cannot be deleted because products still reference it.
/// </summary>
public sealed class CategoryHasProductsException : Exception
{
    public CategoryHasProductsException(int categoryId)
        : base($"Category id={categoryId} cannot be deleted because it still has products.")
    {
        CategoryId = categoryId;
    }

    /// <summary>
    /// Gets the identifier of the category that could not be deleted.
    /// </summary>
    public int CategoryId { get; }
}
