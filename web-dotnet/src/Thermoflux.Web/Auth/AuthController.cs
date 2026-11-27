using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Thermoflux.Web.Auth;

/// <summary>
/// Corps de POST /api/auth/login. [Required] refuse l'absence ou la chaine vide (comme @Valid + @NotBlank en Spring).
/// Dans un record, l'attribut se pose sur le parametre du constructeur (pas "[property: ...]").
/// </summary>
public record LoginRequest(
    [Required] string Username,
    [Required] string Password);

public record LoginResponse(string Token, int ExpiresIn);

public record UserResponse(string Username);

/// <summary>
/// Equivalent de AuthController.java.
///   [ApiController]  ~ @RestController (validation automatique du corps, reponse 400 si invalide)
///   [Route(...)]     ~ @RequestMapping("/api/auth")
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly Settings _settings;
    private readonly JwtTokenService _tokens;
    private readonly ILogger<AuthController> _log;

    // Les parametres sont fournis par le conteneur d'injection (comme un constructeur Spring)
    public AuthController(Settings settings, JwtTokenService tokens, ILogger<AuthController> log)
    {
        _settings = settings;
        _tokens = tokens;
        _log = log;
    }

    [HttpPost("login")]
    public ActionResult<LoginResponse> Login([FromBody] LoginRequest request)
    {
        // On verifie toujours le mot de passe, meme si l'utilisateur est faux :
        // le temps de reponse ne revele pas si l'utilisateur existe (comme dans app.py).
        bool passwordOk = ScryptPasswordHasher.Verify(request.Password, _settings.WebPasswordHash);
        bool userOk = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(request.Username),
            Encoding.UTF8.GetBytes(_settings.WebUser));

        if (!passwordOk || !userOk)
        {
            // On ne logge pas plus de 50 caracteres de l'identifiant saisi (il vient de l'exterieur)
            string typed = request.Username.Length > 50 ? request.Username[..50] : request.Username;
            _log.LogWarning("Echec de connexion pour l'utilisateur {Username}", typed);

            // Le handler d'erreurs (ApiExceptionHandler) transforme cette exception en reponse 401 JSON
            throw new UnauthorizedAccessException("Identifiants incorrects.");
        }

        string token = _tokens.GenerateToken(_settings.WebUser);
        _log.LogInformation("Connexion de {Username}", _settings.WebUser);
        return Ok(new LoginResponse(token, JwtTokenService.ExpiresInSeconds));
    }

    /// <summary>Verifie le jeton envoye dans "Authorization: Bearer ...". [Authorize] ~ anyRequest().authenticated().</summary>
    [Authorize]
    [HttpGet("validate")]
    public ActionResult<UserResponse> Validate()
    {
        // User est rempli par le middleware JwtBearer a partir du jeton
        return Ok(new UserResponse(User.Identity!.Name!));
    }
}
