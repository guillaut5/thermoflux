using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Thermoflux.Web.Auth;

/// <summary>Cree les jetons JWT et fournit les regles pour les verifier.</summary>
public class JwtTokenService
{
    public const string Issuer = "thermoflux";
    public const string Audience = "thermoflux-api";

    /// <summary>Duree de vie d'un jeton, en secondes (1 heure).</summary>
    public const int ExpiresInSeconds = 3600;

    private readonly Settings _settings;

    public JwtTokenService(Settings settings)
    {
        _settings = settings;
    }

    /// <summary>Genere un jeton signe pour cet utilisateur.</summary>
    public string GenerateToken(string username)
    {
        var signingKey = CreateSigningKey(_settings.SecretKey);
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        // "sub" (subject) est le champ standard JWT qui designe l'utilisateur
        var claims = new[] { new Claim(JwtRegisteredClaimNames.Sub, username) };

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddSeconds(ExpiresInSeconds),
            signingCredentials: credentials);

        // Transforme l'objet en texte "xxxxx.yyyyy.zzzzz" (en-tete.contenu.signature)
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>Les regles de verification d'un jeton recu (signature, emetteur, expiration).</summary>
    public static TokenValidationParameters CreateValidationParameters(Settings settings)
    {
        return new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = CreateSigningKey(settings.SecretKey),

            ValidateIssuer = true,
            ValidIssuer = Issuer,

            ValidateAudience = true,
            ValidAudience = Audience,

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30), // tolerance d'horloge entre serveurs

            // Pour que User.Identity.Name renvoie la valeur du champ "sub"
            NameClaimType = JwtRegisteredClaimNames.Sub,
        };
    }

    private static SymmetricSecurityKey CreateSigningKey(string secret)
    {
        // SECRET_KEY fait au moins 32 caracteres (verifie dans Settings) = 256 bits minimum pour HMAC-SHA256
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }
}
