using Thermoflux.Web.Auth;

namespace Thermoflux.Web.Tests;

public class ScryptPasswordHasherTests
{
    // Hash genere par web/auth.py (Python) pour le mot de passe "motdepasse-test".
    // Si ce test passe, le C# lit bien le format du Python.
    public const string PythonHash =
        "scrypt:65536:8:2:b9737fc56f9f20b5a0c2985b966c288d:a61bf7f94808f8f4582c19ef52c2ea8c397ae9f665a43b7d477173df5ef38fb9";

    [Fact]
    public void Verify_AcceptsHashGeneratedByPython()
    {
        Assert.True(ScryptPasswordHasher.Verify("motdepasse-test", PythonHash));
    }

    [Fact]
    public void Verify_RejectsWrongPassword()
    {
        Assert.False(ScryptPasswordHasher.Verify("autre-mot-de-passe", PythonHash));
    }

    [Fact]
    public void Hash_ThenVerify_RoundTrips()
    {
        string hash = ScryptPasswordHasher.Hash("secret-12345");

        Assert.StartsWith("scrypt:65536:8:2:", hash);
        Assert.True(ScryptPasswordHasher.Verify("secret-12345", hash));
        Assert.False(ScryptPasswordHasher.Verify("secret-12346", hash));
    }

    [Fact]
    public void Hash_UsesARandomSalt()
    {
        // Deux hash du meme mot de passe doivent differer (sel aleatoire)
        Assert.NotEqual(ScryptPasswordHasher.Hash("meme-mdp"), ScryptPasswordHasher.Hash("meme-mdp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pas-un-hash")]
    [InlineData("bcrypt:65536:8:2:aa:bb")]           // mauvais algorithme
    [InlineData("scrypt:abc:8:2:aa:bb")]             // N n'est pas un nombre
    [InlineData("scrypt:65536:8:2:zz:bb")]           // sel pas en hexadecimal
    [InlineData("scrypt:65536:8:2:b9737fc5")]        // morceaux manquants
    public void Verify_ReturnsFalseOnMalformedHash_InsteadOfThrowing(string stored)
    {
        Assert.False(ScryptPasswordHasher.Verify("motdepasse-test", stored));
    }
}
