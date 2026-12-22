namespace Ecom.Application;

/// <summary>
/// Rules shared by the API and storage layers for uploaded product images.
/// </summary>
public static class ImageValidation
{
    /// <summary>
    /// Maximum size of a single uploaded image (5 MiB).
    /// </summary>
    public const long MaxImageSizeBytes = 5L * 1024 * 1024;

    /// <summary>
    /// Maximum size of the whole multipart request: enough for several maximum-size
    /// images plus form fields and boundaries, while still bounding request memory.
    /// </summary>
    public const long MaxRequestSizeBytes = 16L * 1024 * 1024;

    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Detects the canonical stored extension from the file's magic bytes.
    /// Returns null when the content is not a supported JPEG, PNG, or WebP image.
    /// </summary>
    public static string? DetectExtension(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith(JpegSignature))
            return ".jpg";

        if (content.StartsWith(PngSignature))
            return ".png";

        if (content.Length >= 12 &&
            content[..4].SequenceEqual("RIFF"u8) &&
            content[8..12].SequenceEqual("WEBP"u8))
            return ".webp";

        return null;
    }
}

/// <summary>
/// Raised when an uploaded file is not an acceptable image.
/// </summary>
public sealed class InvalidImageException : Exception
{
    public InvalidImageException(string message) : base(message) { }
}
