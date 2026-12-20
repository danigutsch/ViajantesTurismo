using Microsoft.Net.Http.Headers;

namespace ViajantesTurismo.Management.Web;

/// <summary>
/// Answers a refused request with 403, and tells a person who opened the page why it is not shown.
/// </summary>
internal static class ManagementAccessDeniedResponse
{
    private const string Page = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1.0" />
            <title>Access denied</title>
            <link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css" />
        </head>
        <body>
            <main class="container text-center mt-5">
                <h1>Access denied</h1>
                <p class="lead">Your role does not allow this page.</p>
                <a class="btn btn-primary" href="/">Back to Dashboard</a>
            </main>
        </body>
        </html>
        """;

    /// <summary>
    /// Writes the refusal. Requests that do not ask for a page get the status alone.
    /// </summary>
    internal static async Task Write(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        if (!HttpMethods.IsGet(context.Request.Method)
            || !context.Request.Headers[HeaderNames.Accept].ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(Page, context.RequestAborted);
    }
}
