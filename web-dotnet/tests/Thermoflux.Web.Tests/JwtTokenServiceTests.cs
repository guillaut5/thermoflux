using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using Thermoflux.Web.Auth;

namespace Thermoflux.Web.Tests;

public class JwtTokenServiceTests
{
    private static Settings MakeSettings(string secretKey) =>
        new(ConnectionString: "Host=unused",
            WebUser: "admin",
            WebPasswordHash: "unused",
            SecretKey: secretKey,
            OfflineAfterS: 30, TempWarnC: 55, TempAlertC: 60, CookieSecure: false);

    private const string Secret = "une-cle-de-test-d-au-moins-32-caracteres";

    [Fact]
    public void GeneratedToken_IsAcceptedByValidation_AndContainsUsername()
    {
        var settings = MakeSettings(Secret);
        string token = new JwtTokenService(settings).GenerateToken("admin");

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(
            token, JwtTokenService.CreateValidationParameters(settings), out _);

        Assert.Equal("admin", principal.Identity!.Name);
    }

    [Fact]
    public void Token_SignedWithAnotherKey_IsRejected()
    {
        string token = new JwtTokenService(MakeSettings(Secret)).GenerateToken("admin");
        var otherSettings = MakeSettings("une-AUTRE-cle-de-test-de-32-caracteres!");

        var handler = new JwtSecurityTokenHandler();

        Assert.Throws<SecurityTokenSignatureKeyNotFoundException>(() =>
            handler.ValidateToken(token, JwtTokenService.CreateValidationParameters(otherSettings), out _));
    }

    [Fact]
    public void ExpiredToken_IsRejected()
    {
        var settings = MakeSettings(Secret);
        var parameters = JwtTokenService.CreateValidationParameters(settings);
        parameters.ClockSkew = TimeSpan.Zero;

        // On fabrique a la main un jeton deja expire (expire il y a une heure)
        var credentials = new SigningCredentials(parameters.IssuerSigningKey, SecurityAlgorithms.HmacSha256);
        var expired = new JwtSecurityToken(
            issuer: JwtTokenService.Issuer,
            audience: JwtTokenService.Audience,
            notBefore: DateTime.UtcNow.AddHours(-2),
            expires: DateTime.UtcNow.AddHours(-1),
            signingCredentials: credentials);
        string token = new JwtSecurityTokenHandler().WriteToken(expired);

        Assert.Throws<SecurityTokenExpiredException>(() =>
            new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _));
    }
}
