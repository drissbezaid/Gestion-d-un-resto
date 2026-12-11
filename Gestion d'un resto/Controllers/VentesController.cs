using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Helpers;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.ViewModels;

namespace Gestion_d_un_resto.Controllers;

[Authorize(Roles = Roles.Gerant + "," + Roles.Caissier)]
public class VentesController : BaseController
{
    public VentesController(RestaurantContext db) : base(db) { }

    /// <summary>Caisse : commandes à encaisser + ventes du jour.</summary>
    public async Task<IActionResult> Caisse()
    {
        var aEncaisser = await _db.Commandes
            .Where(c => c.Vente == null && c.Statut != StatutCommande.Annulee
                        && (c is CommandeAEmporter || c.Statut == StatutCommande.Servie))
            .Include(c => c.Client)
            .Include(c => ((CommandeSurPlace)c).Table)
            .Include(c => c.Lignes).ThenInclude(l => l.Personnalisations)
            .OrderBy(c => c.DateHeure)
            .AsSplitQuery()
            .ToListAsync();

        var aujourdhui = DateTime.Today;
        var ventesDuJour = await _db.Ventes
            .Where(v => v.DateHeure >= aujourdhui)
            .Include(v => v.Facture)
            .Include(v => v.Employe)
            .OrderByDescending(v => v.DateHeure)
            .ToListAsync();

        return View(new CaisseViewModel { AEncaisser = aEncaisser, VentesDuJour = ventesDuJour });
    }

    /// <summary>Cas « Consulter l'historique des ventes » (gérant).</summary>
    [Authorize(Roles = Roles.Gerant)]
    public async Task<IActionResult> Index(DateTime? du, DateTime? au)
    {
        var debut = (du ?? DateTime.Today).Date;
        var fin = (au ?? DateTime.Today).Date;
        if (fin < debut) (debut, fin) = (fin, debut);

        var ventes = await _db.Ventes
            .Where(v => v.DateHeure >= debut && v.DateHeure < fin.AddDays(1))
            .Include(v => v.Facture)
            .Include(v => v.Employe)
            .Include(v => v.Commande).ThenInclude(c => c!.Client)
            .OrderByDescending(v => v.DateHeure)
            .ToListAsync();

        return View(new HistoriqueVentesViewModel { Du = debut, Au = fin, Ventes = ventes });
    }

    /// <summary>Cas « Encaisser une commande » (inclut « Générer la facture », étendu par « Appliquer une remise »).</summary>
    [HttpGet]
    public async Task<IActionResult> Encaisser(int commandeId)
    {
        var commande = await ChargerCommandeAsync(commandeId);
        if (commande == null) return NotFound();
        if (commande.Vente != null) return RedirectToAction(nameof(Facture), new { id = commande.Vente.Id });

        return View(new EncaissementViewModel { CommandeId = commandeId, Commande = commande });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Encaisser(EncaissementViewModel vm)
    {
        var commande = await ChargerCommandeAsync(vm.CommandeId);
        if (commande == null) return NotFound();
        vm.Commande = commande;

        if (!DroitsCommande.PeutEncaisser(User, commande))
            ModelState.AddModelError(string.Empty, commande.EstPayee
                ? "Cette commande est déjà payée."
                : "Cette commande ne peut pas être encaissée maintenant (annulée, vide, ou sur place pas encore servie).");

        var montantBrut = commande.CalculerTotal();
        if (vm.RemiseExceptionnelle > montantBrut)
            ModelState.AddModelError(nameof(vm.RemiseExceptionnelle), "La remise ne peut pas dépasser le montant de la commande.");

        if (!ModelState.IsValid) return View(vm);

        var vente = new Vente
        {
            DateHeure = DateTime.Now,
            CommandeId = commande.Id,
            Commande = commande,
            EmployeId = User.EmployeId()!.Value,
            ModePaiement = vm.ModePaiement,
            MontantBrut = montantBrut,
            RemiseExceptionnelle = vm.RemiseExceptionnelle
        };
        vente.GenererFacture(vm.TauxTVA);
        _db.Ventes.Add(vente);

        if (commande is CommandeSurPlace surPlace)
            await LibererTableSiPossibleAsync(surPlace);

        // À emporter déjà prête : le client paie et repart avec sa commande
        if (commande is CommandeAEmporter && commande.PeutPasserA(StatutCommande.Retiree))
            commande.ChangerStatut(StatutCommande.Retiree);

        await _db.SaveChangesAsync();
        Succes($"Commande n°{commande.Id} encaissée : {vente.MontantNet.ToDh()}.");
        return RedirectToAction(nameof(Facture), new { id = vente.Id });
    }

    /// <summary>Facture imprimable (id = id de la vente).</summary>
    public async Task<IActionResult> Facture(int id)
    {
        var vente = await _db.Ventes
            .Include(v => v.Facture)
            .Include(v => v.Employe)
            .Include(v => v.Commande).ThenInclude(c => c!.Client)
            .Include(v => v.Commande).ThenInclude(c => c!.Lignes).ThenInclude(l => l.Plat)
            .Include(v => v.Commande).ThenInclude(c => c!.Lignes).ThenInclude(l => l.Promotion)
            .Include(v => v.Commande).ThenInclude(c => c!.Lignes).ThenInclude(l => l.Personnalisations).ThenInclude(p => p.Ingredient)
            .AsSplitQuery()
            .FirstOrDefaultAsync(v => v.Id == id);
        return vente?.Facture == null ? NotFound() : View(vente);
    }

    private Task<Commande?> ChargerCommandeAsync(int id) =>
        _db.Commandes
            .Include(c => c.Client)
            .Include(c => ((CommandeSurPlace)c).Table)
            .Include(c => c.Lignes).ThenInclude(l => l.Plat)
            .Include(c => c.Lignes).ThenInclude(l => l.Promotion)
            .Include(c => c.Lignes).ThenInclude(l => l.Personnalisations).ThenInclude(p => p.Ingredient)
            .Include(c => c.Vente)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id);
}
