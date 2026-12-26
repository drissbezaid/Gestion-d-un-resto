using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Helpers;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.ViewModels;

namespace Gestion_d_un_resto.Controllers;

public class HomeController : BaseController
{
    public HomeController(RestaurantContext db) : base(db) { }

    /// <summary>Visiteur : page d'accueil publique. Employé connecté : tableau de bord.</summary>
    public async Task<IActionResult> Index()
    {
        var employeId = User.EmployeId();
        if (employeId == null)
        {
            // Accueil public : quelques plats avec photo, les promotions en premier
            var maintenant = DateTime.Now;
            var plats = await _db.Plats
                .Where(p => p.Actif && p.ImageUrl != null)
                .Include(p => p.Categorie)
                .Include(p => p.Promotions)
                .Include(p => p.LignesRecette).ThenInclude(lr => lr.Ingredient)
                .AsSplitQuery()
                .ToListAsync();
            var selection = plats
                .Where(p => p.EstDisponible())
                .OrderByDescending(p => p.MeilleurePromotion(maintenant) != null)
                .ThenByDescending(p => p.Categorie?.Libelle == "Plats")
                .ThenByDescending(p => p.Prix)
                .Take(6)
                .ToList();
            return View(selection);
        }

        var aujourdhui = DateTime.Today;
        var demain = aujourdhui.AddDays(1);

        var ingredients = await _db.Ingredients.OrderBy(i => i.Nom).ToListAsync();

        var vm = new DashboardViewModel
        {
            CommandesEnCours = await _db.Commandes.CountAsync(c =>
                c.Statut == StatutCommande.EnAttente || c.Statut == StatutCommande.EnPreparation || c.Statut == StatutCommande.Prete),
            ReservationsDuJour = await _db.Reservations.CountAsync(r =>
                r.DateHeure >= aujourdhui && r.DateHeure < demain
                && (r.Statut == StatutReservation.EnAttente || r.Statut == StatutReservation.Confirmee)),
            ChiffreAffairesDuJour = (await _db.Ventes
                .Where(v => v.DateHeure >= aujourdhui && v.DateHeure < demain)
                .Select(v => v.MontantNet).ToListAsync()).Sum(),
            TablesLibres = await _db.Tables.CountAsync(t => t.Statut == StatutTable.Libre),
            AlertesStock = ingredients.Where(i => i.EstSousSeuil()).ToList(),
            MesTaches = await _db.Taches
                .Where(t => t.EmployeId == employeId && t.Statut != StatutTache.Terminee)
                .OrderBy(t => t.DateEcheance).ToListAsync()
        };
        return View("Dashboard", vm);
    }

    /// <summary>Crédits des photos (Wikimedia Commons, licences libres).</summary>
    public async Task<IActionResult> Credits() =>
        View(await _db.Plats.Where(p => p.ImageUrl != null).OrderBy(p => p.Nom).ToListAsync());

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
