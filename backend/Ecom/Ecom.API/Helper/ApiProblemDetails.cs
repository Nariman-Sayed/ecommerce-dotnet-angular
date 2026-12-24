using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Ecom.API.Helper;

/// <summary>
/// Builds and writes the uniform RFC 7807 problem body used by every API error.
/// </summary>
public static class ApiProblemDetails
{
    /// <summary>
    /// Creates a problem carrying the status, standard title, client-safe detail,
    /// request path and trace identifier for the current request.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="statusCode">The HTTP status code of the error.</param>
    /// <param name="detail">An optional client-safe explanation.</param>
    /// <returns>The populated <see cref="ProblemDetails"/>.</returns>
    public static ProblemDetails Create(HttpContext context, int statusCode, string? detail = null)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode switch
            {
                StatusCodes.Status400BadRequest => "Bad Request",
                StatusCodes.Status401Unauthorized => "Unauthorized",
                StatusCodes.Status403Forbidden => "Forbidden",
                StatusCodes.Status404NotFound => "Not Found",
                StatusCodes.Status409Conflict => "Conflict",
                StatusCodes.Status500InternalServerError => "Internal Server Error",
                _ => "Error"
            },
            Detail = detail,
            Type = $"https://httpstatuses.io/{statusCode}",
            Instance = context.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath
                ?? context.Request.Path
        };

        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        return problem;
    }

    /// <summary>
    /// Writes the problem as <c>application/problem+json</c>.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="problem">The problem to write.</param>
    /// <param name="cancellationToken">Cancels the write operation.</param>
    /// <returns>A task representing the asynchronous write.</returns>
    public static Task WriteAsync(
        HttpContext context,
        ProblemDetails problem,
        CancellationToken cancellationToken = default)
    {
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        return context.Response.WriteAsync(
            JsonSerializer.Serialize(problem, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            cancellationToken);
    }
}
