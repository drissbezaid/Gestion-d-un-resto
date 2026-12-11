using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Controllers;

/// <summary>Cas « Consulter les commandes à préparer » (écran cuisine).</summary>
[Authorize(Roles = Roles.Gerant + "," + Roles.Cuisinier + "," + Roles.Serveur)]
public class CuisineController : BaseController
{
    public CuisineController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var commandes = await _db.Commandes
            .Where(c => c.Statut == StatutCommande.EnAttente
                     || c.Statut == StatutCommande.EnPreparation
                     || c.Statut == StatutCommande.Prete)
            .Include(c => ((CommandeSurPlace)c).Table)
            .Include(c => c.Client)
            .Include(c => c.Lignes).ThenInclude(l => l.Plat)
            .Include(c => c.Lignes).ThenInclude(l => l.Personnalisations).ThenInclude(p => p.Ingredient)
            .OrderBy(c => c.DateHeure)
            .AsSplitQuery()
            .ToListAsync();
        return View(commandes);
    }
}
