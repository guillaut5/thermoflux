using Npgsql;
using Thermoflux.Web;

var builder = WebApplication.CreateBuilder(args);

// Config lue une seule fois au demarrage ; echec immediat si une variable manque
// (equivalent du sys.exit() de app.py).
var settings = Settings.FromEnvironment();
builder.Services.AddSingleton(settings);

// NpgsqlDataSource = pool de connexions, partage par toute l'appli (Singleton).
// Different du Python, ou l'on ouvre une connexion par requete.
builder.Services.AddNpgsqlDataSource(settings.ConnectionString);

var app = builder.Build();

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
