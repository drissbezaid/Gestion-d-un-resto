using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;

namespace Gestion_d_un_resto.Controllers;

/// <summary>Cas d'utilisation « Consulter le menu » (public).</summary>
public class MenuController : BaseController
{
    public MenuController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var categories = await _db.Categories
            .Include(c => c.Plats.Where(p => p.Actif)).ThenInclude(p => p.LignesRecette).ThenInclude(lr => lr.Ingredient)
            .Include(c => c.Plats.Where(p => p.Actif)).ThenInclude(p => p.Promotions)
            .OrderBy(c => c.Libelle)
            .AsSplitQuery()
            .ToListAsync();
        return View(categories);
    }
}
