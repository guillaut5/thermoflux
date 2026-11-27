using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;

namespace Thermoflux.Web.Auth;

/// <summary>
/// Hachage et verification de mot de passe, compatible avec web/auth.py (Python).
///
/// Format stocke : scrypt:N:r:p:sel_hex:hash_hex
/// Exemple       : scrypt:65536:8:2:b9737f...:a61bf7...
///
/// .NET n'a pas scrypt dans son framework : on utilise celui de BouncyCastle.
/// </summary>
public static class ScryptPasswordHasher
{
    // Memes parametres que auth.py (recommandation OWASP) : ~64 Mio de memoire par calcul
    private const int N = 65536;
    private const int R = 8;
    private const int P = 2;
    private const int SaltLength = 16;
    private const int HashLength = 32;

    /// <summary>Calcule le hash d'un mot de passe (utilise par les tests ; en prod le hash vient du .env).</summary>
    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltLength);
        byte[] hash = SCrypt.Generate(Encoding.UTF8.GetBytes(password), salt, N, R, P, HashLength);
        return $"scrypt:{N}:{R}:{P}:{Convert.ToHexString(salt).ToLowerInvariant()}:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    /// <summary>True si le mot de passe correspond au hash stocke. Ne leve jamais d'exception.</summary>
    public static bool Verify(string password, string stored)
    {
        // 1. Decouper "scrypt:N:r:p:sel:hash" en 6 morceaux
        string[] parts = stored.Split(':');
        if (parts.Length != 6 || parts[0] != "scrypt")
        {
            return false;
        }

        // 2. Lire les parametres ; un format invalide = mot de passe refuse
        if (!int.TryParse(parts[1], out int n) ||
            !int.TryParse(parts[2], out int r) ||
            !int.TryParse(parts[3], out int p))
        {
            return false;
        }

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromHexString(parts[4]);
            expected = Convert.FromHexString(parts[5]);
        }
        catch (FormatException)
        {
            return false; // pas de l'hexadecimal valide
        }

        // 3. Recalculer le hash avec le meme sel et les memes parametres
        byte[] computed = SCrypt.Generate(Encoding.UTF8.GetBytes(password), salt, n, r, p, expected.Length);

        // 4. Comparer a temps constant (comme hmac.compare_digest en Python) :
        //    un == normal s'arrete au premier octet different et revele donc des informations par le temps de reponse.
        return CryptographicOperations.FixedTimeEquals(computed, expected);
    }
}
