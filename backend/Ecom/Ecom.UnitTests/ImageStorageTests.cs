using Ecom.Application;
using Ecom.infrastructure.Services;
using Microsoft.Extensions.FileProviders;
using Moq;

namespace Ecom.UnitTests;

public class ImageStorageTests
{
    [Fact]
    public void Delete_WhenFileDoesNotExist_DoesNotThrow()
    {
        var fileInfoMock = new Mock<IFileInfo>();
        fileInfoMock.Setup(f => f.Exists).Returns(false);

        var fileProviderMock = new Mock<IFileProvider>();
        fileProviderMock.Setup(f => f.GetFileInfo(It.IsAny<string>())).Returns(fileInfoMock.Object);

        var storage = new ImageStorage(fileProviderMock.Object);

        var exception = Record.Exception(() => storage.Delete("missing.jpg"));
        Assert.Null(exception);
    }
    [Fact]
    public async Task SaveAsync_TwoFilesWithSameName_GeneratesUniquePaths()
    {
        //create a unique temporary for this test
        var root = Path.Combine(Path.GetTempPath(), "ecom-image-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var fileProvider = new PhysicalFileProvider(root);
            var storage = new ImageStorage(fileProvider);
            byte[] pngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            using var firstContent = new MemoryStream([.. pngHeader, 1, 2, 3]);
            using var secondContent = new MemoryStream([.. pngHeader, 4, 5, 6]);
            var files = new[]
            {
                new ImageUpload("photo.png",firstContent),
                new ImageUpload("photo.png",secondContent)
            };
            var savedPaths = await storage.SaveAsync(files, "Phone");
            Assert.Equal(2, savedPaths.Count);
            Assert.NotEqual(savedPaths[0], savedPaths[1]);
            Assert.All(savedPaths, path => Assert.EndsWith(".png", path));

            // Assert: Both physical files must exist.
            Assert.All(savedPaths, path => Assert.True(fileProvider.GetFileInfo(path).Exists));
        }
        finally
        {
            // Cleanup: Remove the temporary test directory.
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("evil.html", "<html><script>alert(1)</script></html>")]
    [InlineData("evil.jpg", "<html><script>alert(1)</script></html>")]
    [InlineData("empty.png", "")]
    public async Task SaveAsync_NonImageContent_ThrowsAndWritesNothing(string fileName, string content)
    {
        var root = Path.Combine(Path.GetTempPath(), "ecom-image-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var fileProvider = new PhysicalFileProvider(root);
            var storage = new ImageStorage(fileProvider);
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content));

            await Assert.ThrowsAsync<InvalidImageException>(
                () => storage.SaveAsync([new ImageUpload(fileName, stream)], "Phone"));

            Assert.Empty(Directory.GetFiles(root, "*", SearchOption.AllDirectories));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_ImageOver5Mb_ThrowsAndWritesNothing()
    {
        var root = Path.Combine(Path.GetTempPath(), "ecom-image-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var fileProvider = new PhysicalFileProvider(root);
            var storage = new ImageStorage(fileProvider);
            var oversized = new byte[ImageValidation.MaxImageSizeBytes + 1];
            byte[] pngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            pngHeader.CopyTo(oversized, 0);
            using var stream = new MemoryStream(oversized);

            var exception = await Assert.ThrowsAsync<InvalidImageException>(
                () => storage.SaveAsync([new ImageUpload("big.png", stream)], "Phone"));
            Assert.Contains("5 MB", exception.Message);

            Assert.Empty(Directory.GetFiles(root, "*", SearchOption.AllDirectories));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("evil.html", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, ".jpg")]
    [InlineData("wrong.png", new byte[] { 0x52, 0x49, 0x46, 0x46, 0x00, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50 }, ".webp")]
    public async Task SaveAsync_ExtensionFollowsContentNotClientName(string fileName, byte[] content, string expectedExtension)
    {
        var root = Path.Combine(Path.GetTempPath(), "ecom-image-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var fileProvider = new PhysicalFileProvider(root);
            var storage = new ImageStorage(fileProvider);
            using var stream = new MemoryStream(content);

            var saved = await storage.SaveAsync([new ImageUpload(fileName, stream)], "Phone");

            var path = Assert.Single(saved);
            Assert.EndsWith(expectedExtension, path);
            Assert.DoesNotContain(fileName, path);
            Assert.True(fileProvider.GetFileInfo(path).Exists);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
