using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Controllers;

// =====================================================================
//  Tables de la salle
// =====================================================================
[Authorize(Roles = Roles.Gerant + "," + Roles.Serveur)]
public class TablesController : BaseController
{
    public TablesController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await _db.Tables.OrderBy(t => t.Numero).ToListAsync());

    [HttpGet, Authorize(Roles = Roles.Gerant)]
    public async Task<IActionResult> Form(int? id)
    {
        if (id == null) return View(new Table());
        var table = await _db.Tables.FindAsync(id);
        return table == null ? NotFound() : View(table);
    }

    [HttpPost, Authorize(Roles = Roles.Gerant), ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Numero,Capacite,Statut")] Table table)
    {
        if (await _db.Tables.AnyAsync(t => t.Numero == table.Numero && t.Id != table.Id))
            ModelState.AddModelError(nameof(Table.Numero), "Ce numéro de table existe déjà.");
        if (!ModelState.IsValid) return View(table);

        if (table.Id == 0) _db.Tables.Add(table); else _db.Tables.Update(table);
        await _db.SaveChangesAsync();
        Succes("Table enregistrée.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Le serveur peut changer l'état d'une table (libérer après départ des clients…).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangerStatut(int id, StatutTable statut)
    {
        var table = await _db.Tables.FindAsync(id);
        if (table == null) return NotFound();
        table.ChangerStatut(statut);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Gerant), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Tables.FindAsync(id), "Table");
        return RedirectToAction(nameof(Index));
    }
}

// =====================================================================
//  Promotions — cas « Gérer les promotions »
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class PromotionsController : BaseController
{
    public PromotionsController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await _db.Promotions.Include(p => p.Plats).OrderByDescending(p => p.DateDebut).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Form(int? id)
    {
        var promotion = id == null
            ? new Promotion()
            : await _db.Promotions.Include(p => p.Plats).FirstOrDefaultAsync(p => p.Id == id);
        if (promotion == null) return NotFound();

        await RemplirPlatsAsync(promotion.Plats.Select(p => p.Id));
        return View(promotion);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Libelle,Type,Valeur,DateDebut,DateFin")] Promotion saisie, int[] platIds)
    {
        if (platIds.Length == 0)
            ModelState.AddModelError(string.Empty, "Une promotion doit concerner au moins un plat.");
        if (!ModelState.IsValid)
        {
            await RemplirPlatsAsync(platIds);
            return View(saisie);
        }

        Promotion? promotion;
        if (saisie.Id == 0)
        {
            promotion = new Promotion();
            _db.Promotions.Add(promotion);
        }
        else
        {
            promotion = await _db.Promotions.Include(p => p.Plats).FirstOrDefaultAsync(p => p.Id == saisie.Id);
            if (promotion == null) return NotFound();
        }

        promotion.Libelle = saisie.Libelle;
        promotion.Type = saisie.Type;
        promotion.Valeur = saisie.Valeur;
        promotion.DateDebut = saisie.DateDebut.Date;
        promotion.DateFin = saisie.DateFin.Date;

        promotion.Plats.Clear();
        foreach (var plat in await _db.Plats.Where(p => platIds.Contains(p.Id)).ToListAsync())
            promotion.Plats.Add(plat);

        await _db.SaveChangesAsync();
        Succes("Promotion enregistrée.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Promotions.FindAsync(id), "Promotion");
        return RedirectToAction(nameof(Index));
    }

    private async Task RemplirPlatsAsync(IEnumerable<int> selection) =>
        ViewBag.Plats = new MultiSelectList(
            await _db.Plats.OrderBy(p => p.Nom).ToListAsync(), "Id", "Nom", selection);
}
