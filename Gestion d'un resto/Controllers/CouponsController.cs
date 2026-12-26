using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.Services;

namespace Gestion_d_un_resto.Controllers;

/// <summary>Codes promo (créés par le gérant) et coupons gagnés avec la carte de fidélité.</summary>
[Authorize(Roles = Roles.Gerant)]
public class CouponsController : BaseController
{
    public CouponsController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index(string? filtre)
    {
        var coupons = await _db.Coupons
            .Include(c => c.Client)
            .Include(c => c.Vente)
            .OrderByDescending(c => c.DateCreation)
            .ToListAsync();

        var maintenant = DateTime.Now;
        coupons = filtre switch
        {
            "actifs" => coupons.Where(c => !c.EstUtilise && !c.EstExpire(maintenant)).ToList(),
            "utilises" => coupons.Where(c => c.EstUtilise).ToList(),
            "fidelite" => coupons.Where(c => c.Origine == OrigineCoupon.Fidelite).ToList(),
            _ => coupons
        };
        ViewBag.Filtre = filtre;
        return View(coupons);
    }

    [HttpGet]
    public IActionResult Create() => View(new Coupon { Code = Coupon.GenererCode("PROMO") });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Code,Type,Valeur,DateExpiration")] Coupon coupon, string? telephoneClient)
    {
        coupon.Code = (coupon.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(coupon.Code, "^[A-Z0-9-]{4,20}$"))
            ModelState.AddModelError(nameof(Coupon.Code), "Lettres, chiffres et tirets uniquement (4 à 20 caractères).");
        if (await _db.Coupons.AnyAsync(c => c.Code == coupon.Code))
            ModelState.AddModelError(nameof(Coupon.Code), "Ce code existe déjà.");
        if (coupon.DateExpiration.Date < DateTime.Today)
            ModelState.AddModelError(nameof(Coupon.DateExpiration), "La date d'expiration est déjà passée.");

        if (!string.IsNullOrWhiteSpace(telephoneClient))
        {
            var client = await _db.Clients.FirstOrDefaultAsync(c => c.Telephone == telephoneClient.Trim());
            if (client == null) ModelState.AddModelError(string.Empty, "Aucun client avec ce téléphone.");
            else coupon.ClientId = client.Id;
        }
        ViewBag.TelephoneClient = telephoneClient;
        if (!ModelState.IsValid) return View(coupon);

        coupon.Origine = OrigineCoupon.Manuel;
        coupon.DateCreation = DateTime.Now;
        coupon.DateExpiration = coupon.DateExpiration.Date;
        _db.Coupons.Add(coupon);
        await _db.SaveChangesAsync();
        Succes($"Coupon {coupon.Code} créé ({coupon.Libelle}).");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var coupon = await _db.Coupons.Include(c => c.Vente).FirstOrDefaultAsync(c => c.Id == id);
        if (coupon?.EstUtilise == true)
        {
            Erreur("Un coupon déjà utilisé reste dans l'historique des ventes : il ne peut pas être supprimé.");
            return RedirectToAction(nameof(Index));
        }
        await SupprimerAsync(coupon, "Coupon");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>Page publique : le client consulte sa carte de fidélité avec son numéro de téléphone.</summary>
[AllowAnonymous]
public class FideliteController : BaseController
{
    private readonly FideliteService _fidelite;

    public FideliteController(RestaurantContext db, FideliteService fidelite) : base(db) => _fidelite = fidelite;

    public async Task<IActionResult> Index(string? telephone)
    {
        ViewBag.Telephone = telephone;
        ViewBag.Recompense = _fidelite.RecompenseLibelle;
        ViewBag.RepasRequis = _fidelite.RepasRequis;
        if (string.IsNullOrWhiteSpace(telephone)) return View(model: null);

        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Telephone == telephone.Trim());
        if (client == null)
        {
            ViewBag.Introuvable = true;
            return View(model: null);
        }
        return View(await _fidelite.ChargerCarteAsync(client));
    }
}
