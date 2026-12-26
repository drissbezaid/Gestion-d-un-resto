using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Services;

/// <summary>Réglages de la carte de fidélité (section « Fidelite » de appsettings.json).</summary>
public class FideliteOptions
{
    /// <summary>Nombre de repas payés pour gagner un coupon (5 → le 6e repas bénéficie du coupon).</summary>
    public int RepasRequis { get; set; } = 5;
    public TypePromotion TypeCoupon { get; set; } = TypePromotion.MontantFixe;
    public decimal ValeurCoupon { get; set; } = 50;
    public int ValiditeJours { get; set; } = 60;
}

/// <summary>État de la carte de fidélité d'un client.</summary>
public class CarteFidelite
{
    public Client Client { get; set; } = null!;
    public int RepasPayes { get; set; }
    public int RepasRequis { get; set; }
    public int Tampons => RepasRequis <= 0 ? 0 : RepasPayes % RepasRequis;
    public int RestantAvantCoupon => RepasRequis - Tampons;
    public List<Coupon> CouponsActifs { get; set; } = new();
    public List<Coupon> CouponsPasses { get; set; } = new();
    public string RecompenseLibelle { get; set; } = string.Empty;
}

/// <summary>
/// Carte de fidélité : chaque commande payée par un client identifié compte comme un repas.
/// Tous les N repas, un coupon est généré automatiquement pour ce client.
/// </summary>
public class FideliteService
{
    private readonly RestaurantContext _db;
    private readonly FideliteOptions _options;

    public FideliteService(RestaurantContext db, IOptions<FideliteOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public int RepasRequis => _options.RepasRequis;

    public string RecompenseLibelle => _options.TypeCoupon == TypePromotion.Pourcentage
        ? $"un coupon de -{_options.ValeurCoupon:0.##} %"
        : $"un coupon de {_options.ValeurCoupon:0.##} DH";

    public async Task<CarteFidelite> ChargerCarteAsync(Client client)
    {
        var maintenant = DateTime.Now;
        var coupons = await _db.Coupons.Include(c => c.Vente)
            .Where(c => c.ClientId == client.Id)
            .OrderByDescending(c => c.DateCreation)
            .ToListAsync();

        return new CarteFidelite
        {
            Client = client,
            RepasRequis = _options.RepasRequis,
            RepasPayes = await _db.Ventes.CountAsync(v => v.Commande!.ClientId == client.Id),
            CouponsActifs = coupons.Where(c => c.VerifierUtilisable(client.Id, maintenant) == null).ToList(),
            CouponsPasses = coupons.Where(c => c.VerifierUtilisable(client.Id, maintenant) != null).ToList(),
            RecompenseLibelle = RecompenseLibelle
        };
    }

    /// <summary>
    /// À appeler à l'encaissement, AVANT SaveChanges (la vente en cours n'est pas encore en base).
    /// Renvoie le coupon gagné, ou null.
    /// </summary>
    public async Task<Coupon?> EnregistrerRepasAsync(Client client)
    {
        if (_options.RepasRequis <= 0) return null;

        // Un client tout juste créé (Id = 0) n'a encore aucun repas en base
        var dejaPayes = client.Id == 0 ? 0 : await _db.Ventes.CountAsync(v => v.Commande!.ClientId == client.Id);
        var repas = dejaPayes + 1;
        if (repas % _options.RepasRequis != 0) return null;

        string code;
        do { code = Coupon.GenererCode("FID"); }
        while (await _db.Coupons.AnyAsync(c => c.Code == code));

        var coupon = new Coupon
        {
            Code = code,
            Type = _options.TypeCoupon,
            Valeur = _options.ValeurCoupon,
            DateCreation = DateTime.Now,
            DateExpiration = DateTime.Today.AddDays(_options.ValiditeJours),
            Origine = OrigineCoupon.Fidelite,
            Client = client
        };
        _db.Coupons.Add(coupon);
        return coupon;
    }
}
