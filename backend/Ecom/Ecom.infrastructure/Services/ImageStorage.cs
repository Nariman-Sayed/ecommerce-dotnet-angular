using Ecom.Application;
using Microsoft.Extensions.FileProviders;

namespace Ecom.infrastructure.Services;

public class ImageStorage : IImageStorage
{
    private readonly IFileProvider _fileProvider;

    public ImageStorage(IFileProvider fileProvider)
    {
        _fileProvider = fileProvider;
    }

    public async Task<IReadOnlyList<string>> SaveAsync(IEnumerable<ImageUpload> files, string folderName)
    {
        // Validate every upload before writing anything so an invalid file never
        // leaves partially saved images behind.
        var prepared = new List<(string ImagePath, byte[] Content)>();

        foreach (var file in files)
        {
            using var buffer = new MemoryStream();
            await file.Content.CopyToAsync(buffer);
            var content = buffer.ToArray();

            var extension = ImageValidation.DetectExtension(content)
                ?? throw new InvalidImageException("Only JPEG, PNG, and WebP images are allowed.");

            // Neither the client file name nor its extension is used in the stored path.
            var imagePath = $"/Images/{folderName}/{Guid.NewGuid():N}{extension}";
            prepared.Add((imagePath, content));
        }

        foreach (var (imagePath, content) in prepared)
        {
            var physicalPath = _fileProvider.GetFileInfo(imagePath).PhysicalPath!;

            Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);

            using var stream = new FileStream(physicalPath, FileMode.CreateNew);
            await stream.WriteAsync(content);
        }

        return prepared.Select(item => item.ImagePath).ToList();
    }

    public void Delete(string imagePath)
    {
        var info = _fileProvider.GetFileInfo(imagePath);
        if (info.Exists && info.PhysicalPath is not null)
            File.Delete(info.PhysicalPath);
    }
}
