using Npgsql;
using Thermoflux.Web;

namespace Thermoflux.Web.Tests;

public class SettingsTests
{
    [Fact]
    public void ToConnectionString_ParsesLibpqUrl()
    {
        var cs = new NpgsqlConnectionStringBuilder(
            Settings.ToConnectionString("postgresql://thermoflux:secret@postgres:5432/thermoflux"));

        Assert.Equal("postgres", cs.Host);
        Assert.Equal(5432, cs.Port);
        Assert.Equal("thermoflux", cs.Username);
        Assert.Equal("secret", cs.Password);
        Assert.Equal("thermoflux", cs.Database);
    }

    [Fact]
    public void ToConnectionString_DecodesSpecialCharactersInPassword()
    {
        // '@' ':' '/' doivent etre encodes dans l'URL (%40 %3A %2F)
        var cs = new NpgsqlConnectionStringBuilder(
            Settings.ToConnectionString("postgresql://u:p%40ss%3A%2Fw@db:5433/base"));

        Assert.Equal("p@ss:/w", cs.Password);
        Assert.Equal(5433, cs.Port);
    }

    [Fact]
    public void ToConnectionString_DefaultsToPort5432()
    {
        var cs = new NpgsqlConnectionStringBuilder(
            Settings.ToConnectionString("postgresql://u:p@db/base"));

        Assert.Equal(5432, cs.Port);
    }
}
