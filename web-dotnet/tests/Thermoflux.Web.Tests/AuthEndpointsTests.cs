using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Thermoflux.Web.Tests;

/// <summary>
/// Demarre tout le serveur en memoire (sans reseau) et lui envoie de vraies requetes HTTP.
/// Equivalent de @SpringBootTest + MockMvc. Aucune base n'est necessaire : /api/auth ne l'utilise pas.
/// </summary>
public class AuthEndpointsTests : IClassFixture<AuthEndpointsTests.ApiFactory>
{
    public class ApiFactory : WebApplicationFactory<Program>
    {
        public ApiFactory()
        {
            // Program.cs lit sa config dans les variables d'environnement : on les fixe avant le demarrage
            Environment.SetEnvironmentVariable("DATABASE_URL", "postgresql://u:p@localhost:1/db");
            Environment.SetEnvironmentVariable("WEB_USER", "admin");
            Environment.SetEnvironmentVariable("WEB_PASSWORD_HASH", ScryptPasswordHasherTests.PythonHash);
            Environment.SetEnvironmentVariable("SECRET_KEY", "une-cle-de-test-d-au-moins-32-caracteres");
        }
    }

    private readonly HttpClient _client;

    public AuthEndpointsTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> LoginAndGetTokenAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { username = "admin", password = "motdepasse-test" });
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task Login_WithCorrectCredentials_ReturnsToken()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new { username = "admin", password = "motdepasse-test" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("token").GetString()));
        Assert.Equal(3600, json.RootElement.GetProperty("expiresIn").GetInt32());
    }

    [Theory]
    [InlineData("admin", "mauvais-mot-de-passe")]
    [InlineData("intrus", "motdepasse-test")]
    public async Task Login_WithWrongCredentials_Returns401Json(string username, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { username, password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(401, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Identifiants incorrects.", json.RootElement.GetProperty("message").GetString());
        Assert.Equal("/api/auth/login", json.RootElement.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Login_WithMissingPassword_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { username = "admin" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Validate_WithoutToken_Returns401Json()
    {
        var response = await _client.GetAsync("/api/auth/validate");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(401, json.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Validate_WithGarbageToken_Returns401()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/validate");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "pas.un.jeton");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Validate_WithTokenFromLogin_ReturnsUsername()
    {
        string token = await LoginAndGetTokenAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/validate");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("admin", json.RootElement.GetProperty("username").GetString());
    }
}
