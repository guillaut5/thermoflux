using Microsoft.AspNetCore.Authentication.JwtBearer;
using Npgsql;
using Thermoflux.Web;
using Thermoflux.Web.Auth;
using Thermoflux.Web.Errors;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------
// 1. Services (le "conteneur d'injection" : ce que Spring appelle le contexte de beans)
// ---------------------------------------------------------------

// Config lue une seule fois au demarrage ; echec immediat si une variable manque
// (equivalent du sys.exit() de app.py).
var settings = Settings.FromEnvironment();
builder.Services.AddSingleton(settings);

// NpgsqlDataSource = pool de connexions, partage par toute l'appli (Singleton).
// Different du Python, ou l'on ouvre une connexion par requete.
builder.Services.AddNpgsqlDataSource(settings.ConnectionString);

builder.Services.AddSingleton<JwtTokenService>();

// Active les controleurs (classes avec [ApiController], comme les @RestController)
builder.Services.AddControllers();

// Gestion globale des erreurs (voir ApiExceptionHandler) ; AddProblemDetails est requis par UseExceptionHandler()
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();

// Authentification par jeton JWT ("Authorization: Bearer ...")
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Garde les noms de champs du jeton tels quels ("sub" reste "sub")
        options.MapInboundClaims = false;
        options.TokenValidationParameters = JwtTokenService.CreateValidationParameters(settings);

        // Reponses d'erreur JSON (equivalent de JwtAuthenticationEntryPoint en Java)
        options.Events = new JwtBearerEvents
        {
            // Appele quand l'acces est refuse faute de jeton valide : on repond 401 en JSON
            OnChallenge = async context =>
            {
                context.HandleResponse(); // empeche la reponse 401 vide par defaut
                await ApiError.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized,
                    "Non authentifie", "Jeton manquant, invalide ou expire");
            },
            // Appele quand l'utilisateur est connu mais n'a pas les droits
            OnForbidden = async context =>
            {
                await ApiError.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden,
                    "Acces interdit", "Droits insuffisants");
            },
        };
    });
builder.Services.AddAuthorization();

// ---------------------------------------------------------------
// 2. Pipeline HTTP : l'ORDRE compte, chaque requete traverse ces etapes de haut en bas
//    (comme la chaine de filtres de Spring Security)
// ---------------------------------------------------------------
var app = builder.Build();

app.UseExceptionHandler();   // en premier : attrape les exceptions de tout ce qui suit
app.UseAuthentication();     // lit le jeton et remplit "User"
app.UseAuthorization();      // applique les regles [Authorize]

app.MapControllers();        // branche les routes des controleurs (AuthController...)

// Une route "minimale", sans controleur : plus courte pour les cas simples.
// Sans authentification (sondes Docker) : 200 si l'appli joint la base, sinon 503.
app.MapGet("/health", async (NpgsqlDataSource db, ILogger<Program> log) =>
{
    try
    {
        await using var cmd = db.CreateCommand("SELECT 1");
        await cmd.ExecuteScalarAsync();
        return Results.Json(new { status = "ok" });
    }
    catch (NpgsqlException ex)
    {
        log.LogError("Health : base injoignable ({Message})", ex.Message);
        return Results.Json(new { status = "degraded" }, statusCode: 503);
    }
});

app.Run();

// Rend Program visible aux tests (WebApplicationFactory<Program>) et au logger generique.
public partial class Program;
