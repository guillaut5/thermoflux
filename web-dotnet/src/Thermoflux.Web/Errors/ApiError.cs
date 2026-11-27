namespace Thermoflux.Web.Errors;

/// <summary>
/// Ecrit une erreur JSON toujours au meme format, comme AgspGlobalExceptionHandler.base() en Java :
/// { timestamp, status, error, message, path, correlationId? }
/// </summary>
public static class ApiError
{
    public static async Task WriteAsync(
        HttpContext context, int status, string error, string message, CancellationToken cancellationToken = default)
    {
        var body = new Dictionary<string, object>
        {
            ["timestamp"] = DateTimeOffset.UtcNow.ToString("o"),
            ["status"] = status,
            ["error"] = error,
            ["message"] = message,
            ["path"] = context.Request.Path.Value ?? "",
        };

        // Si le client envoie un identifiant de correlation, on le renvoie pour retrouver la requete dans les logs
        string? correlationId = context.Request.Headers["X-Request-Id"];
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            body["correlationId"] = correlationId;
        }

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(body, cancellationToken);
    }
}
