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
        var savedImagePaths = new List<string>();

        foreach (var file in files)
        {
            var extension = ImageValidation.GetAllowedExtension(file.FileName)
                ?? throw new InvalidImageException("Only JPEG, PNG, and WebP images are allowed.");

            // The client-supplied file name is never used in the stored path.
            var imagePath = $"/Images/{folderName}/{Guid.NewGuid():N}{extension}";
            var physicalPath = _fileProvider.GetFileInfo(imagePath).PhysicalPath!;

            Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);

            using var stream = new FileStream(physicalPath, FileMode.CreateNew);
            await file.Content.CopyToAsync(stream);

            savedImagePaths.Add(imagePath);
        }

        return savedImagePaths;
    }

    public void Delete(string imagePath)
    {
        var info = _fileProvider.GetFileInfo(imagePath);
        if (info.Exists && info.PhysicalPath is not null)
            File.Delete(info.PhysicalPath);
    }
}
