using Microsoft.AspNetCore.Diagnostics;

namespace Thermoflux.Web.Errors;

/// <summary>
/// Equivalent de AgspGlobalExceptionHandler (@RestControllerAdvice) :
/// toute exception non attrapee dans un controleur arrive ici et devient une reponse JSON.
/// </summary>
public class ApiExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ApiExceptionHandler> _log;

    public ApiExceptionHandler(ILogger<ApiExceptionHandler> log)
    {
        _log = log;
    }

    /// <returns>true = exception traitee, la reponse est ecrite.</returns>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        int status;
        string error;
        string message;

        // Choix du code HTTP selon le type d'exception (comme les @ExceptionHandler de Java)
        switch (exception)
        {
            case UnauthorizedAccessException:
                status = StatusCodes.Status401Unauthorized;
                error = "Non authentifie";
                message = exception.Message;
                break;

            case KeyNotFoundException:
                status = StatusCodes.Status404NotFound;
                error = "Ressource non trouvee";
                message = exception.Message;
                break;

            case ArgumentException:
                status = StatusCodes.Status400BadRequest;
                error = "Requete invalide";
                message = exception.Message;
                break;

            default:
                // Erreur inattendue : on ne montre JAMAIS le detail au client
                status = StatusCodes.Status500InternalServerError;
                error = "Erreur interne";
                message = "Une erreur interne est survenue";
                break;
        }

        // Les erreurs 5xx sont des bugs : on garde la trace complete. Les 4xx sont des erreurs du client : un simple avertissement.
        if (status >= 500)
        {
            _log.LogError(exception, "[{Status}] {Method} {Path}", status, context.Request.Method, context.Request.Path);
        }
        else
        {
            _log.LogWarning("[{Status}] {Method} {Path} -> {Message}",
                status, context.Request.Method, context.Request.Path, exception.Message);
        }

        await ApiError.WriteAsync(context, status, error, message, cancellationToken);
        return true;
    }
}
