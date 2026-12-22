namespace Ecom.Application;

/// <summary>
/// Rules shared by the API and storage layers for uploaded product images.
/// </summary>
public static class ImageValidation
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>
    /// Maps a client-supplied extension to the canonical extension stored on disk,
    /// or returns null when the extension is not allowed.
    /// </summary>
    public static string? GetAllowedExtension(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension, StringComparer.Ordinal))
            return null;

        return extension == ".jpeg" ? ".jpg" : extension;
    }
}

/// <summary>
/// Raised when an uploaded file is not an acceptable image.
/// </summary>
public sealed class InvalidImageException : Exception
{
    public InvalidImageException(string message) : base(message) { }
}
