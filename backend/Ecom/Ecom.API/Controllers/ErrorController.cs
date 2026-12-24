using Ecom.API.Helper;

namespace Ecom.API.Controllers;

/// <summary>
/// Serves the standard error response for re-executed status code pages.
/// </summary>
[Route("errors/{statusCode}")]
[ApiController]
public class ErrorController : ControllerBase
{
    /// <summary>
    /// Writes a ProblemDetails response for the given HTTP status code,
    /// including status code pages re-executed from non-GET requests.
    /// </summary>
    /// <param name="statusCode">The HTTP status code that triggered the re-execution.</param>
    /// <returns>A task representing the asynchronous write.</returns>
    [AcceptVerbs("GET", "POST", "PUT", "PATCH", "DELETE")]
    public async Task Error(int statusCode)
    {
        var problem = ApiProblemDetails.Create(HttpContext, statusCode);
        await ApiProblemDetails.WriteAsync(HttpContext, problem);
    }
}
