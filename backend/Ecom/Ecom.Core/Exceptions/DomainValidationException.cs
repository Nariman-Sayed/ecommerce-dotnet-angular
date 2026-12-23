namespace Ecom.Core.Exceptions;

/// <summary>
/// Raised when input violates a domain business rule, such as a negative price
/// or a blank product name. Distinct from <see cref="ArgumentException"/> so
/// unexpected programmer errors are not silently treated as client mistakes.
/// </summary>
public sealed class DomainValidationException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DomainValidationException"/> class.
    /// </summary>
    /// <param name="message">A client-safe description of the violated rule.</param>
    public DomainValidationException(string message) : base(message) { }
}
