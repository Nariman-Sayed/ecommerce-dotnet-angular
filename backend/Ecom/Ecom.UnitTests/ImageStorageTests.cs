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
            using var firstContent = new MemoryStream(new byte[] { 1, 2, 3 });
            using var secondContent = new MemoryStream(new byte[] { 4, 5, 6 });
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
}
