using System.Globalization;
using Npgsql;

namespace Thermoflux.Web;

/// <summary>Configuration par variables d'environnement (memes noms que la version Python).</summary>
public sealed record Settings(
    string ConnectionString,
    string WebUser,
    string WebPasswordHash,
    string SecretKey,
    double OfflineAfterS,
    double TempWarnC,
    double TempAlertC,
    bool CookieSecure)
{
    public static Settings FromEnvironment()
    {
        var secretKey = Required("SECRET_KEY");
        if (secretKey.Length < 32)
            throw new InvalidOperationException("SECRET_KEY trop courte (32 caracteres minimum)");

        return new Settings(
            ConnectionString: ToConnectionString(Required("DATABASE_URL")),
            WebUser: Required("WEB_USER"),
            WebPasswordHash: Required("WEB_PASSWORD_HASH"),
            SecretKey: secretKey,
            OfflineAfterS: Number("OFFLINE_AFTER_S", 30),
            TempWarnC: Number("TEMP_WARN_C", 55),
            TempAlertC: Number("TEMP_ALERT_C", 60),
            CookieSecure: string.Equals(Environment.GetEnvironmentVariable("COOKIE_SECURE"),
                "true", StringComparison.OrdinalIgnoreCase));
    }

    private static string Required(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(value)
            ? throw new InvalidOperationException($"Variable d'environnement manquante : {name}")
            : value;
    }

    private static double Number(string name, double fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(value)
            ? fallback
            : double.Parse(value, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// DATABASE_URL est une URI libpq (postgresql://user:mdp@hote:port/base) ;
    /// Npgsql attend une chaine "Host=...;Username=...". On convertit.
    /// </summary>
    public static string ToConnectionString(string url)
    {
        var uri = new Uri(url);
        var userInfo = uri.UserInfo.Split(':', 2);
        return new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port < 0 ? 5432 : uri.Port,
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            Database = uri.AbsolutePath.TrimStart('/'),
            Timeout = 3, // connect_timeout=3 cote Python
        }.ConnectionString;
    }
}
