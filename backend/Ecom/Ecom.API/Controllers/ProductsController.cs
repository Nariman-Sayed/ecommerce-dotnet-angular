using Ecom.API.DTO;
using Ecom.Application;
using Ecom.Core.DTO;
using Ecom.Core.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ecom.API.Controllers;

/// <summary>
/// Manages catalogue products.
/// </summary>
[Route("api/[controller]")]
[ApiController]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProductsController"/> class.
    /// </summary>
    /// <param name="productService">The product application service.</param>
    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    /// <summary>
    /// Retrieves all products.
    /// </summary>
    /// <returns>Every product in the catalogue.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProductDTO>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var products = await _productService.GetAllAsync();
        return Ok(products);
    }

    /// <summary>
    /// Retrieves a single product by its identifier.
    /// </summary>
    /// <param name="id">The identifier of the product to retrieve.</param>
    /// <returns>The requested product, or a not-found response when it does not exist.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ProductDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var product = await _productService.GetByIdAsync(id);

        if (product is null)
            throw new NotFoundException($"Product id={id} not found");

        return Ok(product);
    }

    /// <summary>
    /// Creates a new product.
    /// </summary>
    /// <param name="request">The product fields and the uploaded photos.</param>
    /// <returns>A created response carrying the new product and a location pointing to it.</returns>
    [HttpPost]
    [Authorize(Policy = AuthPolicies.Admin)]
    [RequestSizeLimit(ImageValidation.MaxRequestSizeBytes)]
    [ProducesResponseType(typeof(ProductDTO), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Add([FromForm] AddProductRequest request)
    {
        var images = ToImageUploads(request.Photo);
        var product = await _productService.AddAsync(ToCoreAddDto(request), images);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    /// <summary>
    /// Updates an existing product.
    /// </summary>
    /// <param name="id">The identifier of the product to update.</param>
    /// <param name="request">The new product fields and any replacement photos.</param>
    /// <returns>The updated product, or a not-found response when the product does not exist.</returns>
    [HttpPut("{id}")]
    [Authorize(Policy = AuthPolicies.Admin)]
    [RequestSizeLimit(ImageValidation.MaxRequestSizeBytes)]
    [ProducesResponseType(typeof(ProductDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromForm] UpdateProductRequest request)
    {
        var images = ToImageUploads(request.Photo);
        var updated = await _productService.UpdateAsync(id, ToCoreUpdateDto(request), images);
        if (updated is null)
            throw new NotFoundException($"Product id={id} not found");

        return Ok(updated);
    }

    /// <summary>
    /// Deletes an existing product.
    /// </summary>
    /// <param name="id">The identifier of the product to delete.</param>
    /// <returns>No content when deleted, or a not-found response when the product does not exist.</returns>
    [HttpDelete("{id}")]
    [Authorize(Policy = AuthPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _productService.DeleteAsync(id);
        if (!deleted)
            throw new NotFoundException($"Product id={id} not found");

        return NoContent();
    }

    private static AddProductDTO ToCoreAddDto(AddProductRequest request) => new()
    {
        Name = request.Name,
        Description = request.Description,
        OldPrice = request.OldPrice,
        NewPrice = request.NewPrice,
        CategoryId = request.CategoryId
    };

    private static UpdateProductDTO ToCoreUpdateDto(UpdateProductRequest request) => new()
    {
        Name = request.Name,
        Description = request.Description,
        OldPrice = request.OldPrice,
        NewPrice = request.NewPrice,
        CategoryId = request.CategoryId
    };

    private static IReadOnlyList<ImageUpload> ToImageUploads(IFormFileCollection files)
    {
        if (files.Any(f => f.Length == 0))
            throw new InvalidImageException("An uploaded image file is empty.");

        return files
            .Select(f => new ImageUpload(f.FileName, f.OpenReadStream()))
            .ToList();
    }
}
