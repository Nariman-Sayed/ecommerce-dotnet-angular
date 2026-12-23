using System;
using Ecom.Core.Entities.Product;
using Ecom.Core.Exceptions;

namespace Ecom.UnitTests;

public class DomainValidationTests
{
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(-5, -10)]
    public void Product_UpdatePricing_WithNegativePrice_ThrowsDomainValidationException(decimal oldPrice, decimal newPrice)
    {
        var product = new Product("Phone", "Description", 1, 100, 90);

        var ex = Assert.Throws<DomainValidationException>(() => product.UpdatePricing(oldPrice, newPrice));

        Assert.IsNotAssignableFrom<ArgumentException>(ex);
        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
    }

    [Theory]
    [InlineData("", "Description")]
    [InlineData("   ", "Description")]
    [InlineData("Phone", "")]
    [InlineData("Phone", "   ")]
    public void Product_UpdateDetails_WithBlankField_ThrowsDomainValidationException(string name, string description)
    {
        var product = new Product("Phone", "Description", 1, 100, 90);

        Assert.Throws<DomainValidationException>(() => product.UpdateDetails(name, description));
    }

    [Theory]
    [InlineData("", "Description")]
    [InlineData("   ", "Description")]
    [InlineData("Phones", "")]
    [InlineData("Phones", "   ")]
    public void Category_UpdateDetails_WithBlankField_ThrowsDomainValidationException(string name, string description)
    {
        var category = new Category("Phones", "Description");

        Assert.Throws<DomainValidationException>(() => category.UpdateDetails(name, description));
    }

    [Fact]
    public void Category_UpdateDetails_WithTooLongName_ThrowsDomainValidationException()
    {
        var category = new Category("Phones", "Description");

        Assert.Throws<DomainValidationException>(() => category.UpdateDetails(new string('P', 31), "Description"));
    }

    [Fact]
    public void Category_UpdateDetails_WithMaxLengthName_Succeeds()
    {
        var category = new Category("Phones", "Description");
        var name = new string('P', 30);

        category.UpdateDetails(name, "Description");

        Assert.Equal(name, category.Name);
    }

    [Fact]
    public void Product_AddPhoto_WithNull_StillThrowsArgumentNullException()
    {
        var product = new Product("Phone", "Description", 1, 100, 90);

        Assert.Throws<ArgumentNullException>(() => product.AddPhoto(null!));
    }

    [Fact]
    public void Category_AddProduct_WithNull_StillThrowsArgumentNullException()
    {
        var category = new Category("Phones", "Description");

        Assert.Throws<ArgumentNullException>(() => category.AddProduct(null!));
    }
}
