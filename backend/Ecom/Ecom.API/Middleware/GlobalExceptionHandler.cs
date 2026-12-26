using Ecom.API.Helper;
using Ecom.Application;
using Ecom.Core.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

namespace Ecom.API.Middleware;

/// <summary>
/// Converts unhandled exceptions into ProblemDetails responses and logs the
/// full failure without exposing internal details to the caller.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="GlobalExceptionHandler"/> class.
    /// </summary>
    /// <param name="logger">The logger used to record unhandled failures.</param>
    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var statusCode = exception switch
        {
            DomainValidationException or InvalidImageException => StatusCodes.Status400BadRequest,
            NotFoundException => StatusCodes.Status404NotFound,
            CategoryHasProductsException => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning(
                exception,
                "Request rejected for {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);
        }

        // Domain validation and image validation messages are written for clients;
        // unexpected exception messages may leak internals and are never returned.
        var detail = statusCode == StatusCodes.Status500InternalServerError
            ? "An unexpected error occurred."
            : exception.Message;

        var problem = ApiProblemDetails.Create(httpContext, statusCode, detail);
        await ApiProblemDetails.WriteAsync(httpContext, problem, cancellationToken);
        return true;
    }
}
