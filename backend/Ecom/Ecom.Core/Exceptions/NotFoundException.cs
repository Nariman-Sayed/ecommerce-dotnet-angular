namespace Ecom.Core.Exceptions;

/// <summary>
/// Raised when a requested catalogue resource cannot be found.
/// </summary>
public sealed class NotFoundException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NotFoundException"/> class.
    /// </summary>
    /// <param name="message">A client-safe description of the missing resource.</param>
    public NotFoundException(string message) : base(message) { }
}
