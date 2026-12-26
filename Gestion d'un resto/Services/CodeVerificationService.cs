using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace Gestion_d_un_resto.Services;

/// <summary>Connexion en attente : mot de passe correct, code email pas encore saisi.</summary>
public class ConnexionEnAttente
{
    public int EmployeId { get; init; }
    public string? ReturnUrl { get; init; }
    public string CodeHache { get; set; } = string.Empty;
    public DateTime Expiration { get; set; }
    public DateTime DernierEnvoi { get; set; }
    public int Tentatives { get; set; }
}

/// <summary>
/// Vérification en deux étapes : code à 6 chiffres envoyé par email, valable 10 minutes,
/// 5 essais maximum, renvoi possible après 60 secondes. Le code n'est jamais stocké en clair.
/// </summary>
public class CodeVerificationService
{
    public static readonly TimeSpan Validite = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan DelaiRenvoi = TimeSpan.FromSeconds(60);
    public const int TentativesMax = 5;

    private readonly IMemoryCache _cache;

    public CodeVerificationService(IMemoryCache cache) => _cache = cache;

    /// <summary>Crée une connexion en attente. Renvoie son identifiant (à mettre dans un cookie) et le code à envoyer.</summary>
    public (string Jeton, string Code) Creer(int employeId, string? returnUrl)
    {
        var jeton = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var attente = new ConnexionEnAttente { EmployeId = employeId, ReturnUrl = returnUrl };
        var code = NouveauCode(attente);
        _cache.Set(Cle(jeton), attente, Validite);
        return (jeton, code);
    }

    public ConnexionEnAttente? Trouver(string? jeton) =>
        string.IsNullOrEmpty(jeton) ? null : _cache.Get<ConnexionEnAttente>(Cle(jeton));

    /// <summary>Nouveau code pour la même connexion (bouton « Renvoyer »). Null si trop tôt.</summary>
    public string? Renouveler(string jeton)
    {
        var attente = Trouver(jeton);
        if (attente == null || DateTime.UtcNow - attente.DernierEnvoi < DelaiRenvoi) return null;
        var code = NouveauCode(attente);
        _cache.Set(Cle(jeton), attente, Validite);
        return code;
    }

    public ResultatVerification Verifier(string jeton, string codeSaisi)
    {
        var attente = Trouver(jeton);
        if (attente == null || DateTime.UtcNow > attente.Expiration) return ResultatVerification.Expire;
        if (attente.Tentatives >= TentativesMax) return ResultatVerification.TropDEssais;

        attente.Tentatives++;
        var saisi = Hacher((codeSaisi ?? string.Empty).Trim());
        var ok = CryptographicOperations.FixedTimeEquals(Convert.FromHexString(saisi), Convert.FromHexString(attente.CodeHache));
        if (!ok)
            return attente.Tentatives >= TentativesMax ? ResultatVerification.TropDEssais : ResultatVerification.Incorrect;

        _cache.Remove(Cle(jeton));
        return ResultatVerification.Valide;
    }

    public void Supprimer(string jeton) => _cache.Remove(Cle(jeton));

    private static string NouveauCode(ConnexionEnAttente attente)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        attente.CodeHache = Hacher(code);
        attente.Expiration = DateTime.UtcNow.Add(Validite);
        attente.DernierEnvoi = DateTime.UtcNow;
        attente.Tentatives = 0;
        return code;
    }

    private static string Hacher(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
    private static string Cle(string jeton) => "connexion2fa:" + jeton;
}

public enum ResultatVerification { Valide, Incorrect, Expire, TropDEssais }
