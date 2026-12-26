using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Helpers;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Controllers;

// =====================================================================
//  Catégories du menu
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class CategoriesController : BaseController
{
    public CategoriesController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await _db.Categories.Include(c => c.Plats).OrderBy(c => c.Libelle).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Form(int? id)
    {
        if (id == null) return View(new Categorie());
        var categorie = await _db.Categories.FindAsync(id);
        return categorie == null ? NotFound() : View(categorie);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Libelle")] Categorie categorie)
    {
        if (await _db.Categories.AnyAsync(c => c.Libelle == categorie.Libelle && c.Id != categorie.Id))
            ModelState.AddModelError(nameof(Categorie.Libelle), "Cette catégorie existe déjà.");
        if (!ModelState.IsValid) return View(categorie);

        if (categorie.Id == 0) _db.Categories.Add(categorie); else _db.Categories.Update(categorie);
        await _db.SaveChangesAsync();
        Succes("Catégorie enregistrée.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Categories.FindAsync(id), "Catégorie");
        return RedirectToAction(nameof(Index));
    }
}

// =====================================================================
//  Plats + composition (recette) — cas « Gérer les plats » inclut « Définir la composition »
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class PlatsController : BaseController
{
    private static readonly string[] ExtensionsPhoto = { ".jpg", ".jpeg", ".png", ".webp" };
    private readonly IWebHostEnvironment _env;

    public PlatsController(RestaurantContext db, IWebHostEnvironment env) : base(db) => _env = env;

    public async Task<IActionResult> Index() =>
        View(await _db.Plats
            .Include(p => p.Categorie)
            .Include(p => p.LignesRecette).ThenInclude(lr => lr.Ingredient)
            .Include(p => p.Promotions)
            .OrderBy(p => p.Categorie!.Libelle).ThenBy(p => p.Nom)
            .AsSplitQuery()
            .ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Form(int? id)
    {
        await RemplirCategoriesAsync();
        if (id == null) return View(new Plat());
        var plat = await _db.Plats.FindAsync(id);
        return plat == null ? NotFound() : View(plat);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Nom,Description,Prix,Actif,CategorieId,ImageUrl")] Plat plat, IFormFile? photo)
    {
        if (!await _db.Categories.AnyAsync(c => c.Id == plat.CategorieId))
            ModelState.AddModelError(nameof(Plat.CategorieId), "Choisissez une catégorie.");

        // Photo envoyée depuis l'ordinateur : enregistrée dans wwwroot/uploads/plats
        if (photo is { Length: > 0 })
        {
            var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
            if (!ExtensionsPhoto.Contains(extension))
                ModelState.AddModelError(nameof(Plat.ImageUrl), "Photo au format JPG, PNG ou WEBP uniquement.");
            else if (photo.Length > 5 * 1024 * 1024)
                ModelState.AddModelError(nameof(Plat.ImageUrl), "La photo ne doit pas dépasser 5 Mo.");
            else if (ModelState.IsValid)
            {
                var dossier = Path.Combine(_env.WebRootPath, "uploads", "plats");
                Directory.CreateDirectory(dossier);
                var nomFichier = $"{Guid.NewGuid():N}{extension}";
                await using (var flux = System.IO.File.Create(Path.Combine(dossier, nomFichier)))
                    await photo.CopyToAsync(flux);
                plat.ImageUrl = $"/uploads/plats/{nomFichier}";
            }
        }
        if (!ModelState.IsValid)
        {
            await RemplirCategoriesAsync();
            return View(plat);
        }

        var nouveau = plat.Id == 0;
        if (nouveau) _db.Plats.Add(plat); else _db.Plats.Update(plat);
        await _db.SaveChangesAsync();

        if (nouveau)
        {
            Succes("Plat créé. Définissez maintenant sa composition (ingrédients).");
            return RedirectToAction(nameof(Details), new { id = plat.Id });
        }
        Succes("Plat enregistré.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Plats.FindAsync(id), "Plat");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Détail du plat + gestion de sa recette.</summary>
    public async Task<IActionResult> Details(int id)
    {
        var plat = await _db.Plats
            .Include(p => p.Categorie)
            .Include(p => p.LignesRecette).ThenInclude(lr => lr.Ingredient)
            .Include(p => p.Promotions)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id);
        if (plat == null) return NotFound();

        var dejaUtilises = plat.LignesRecette.Select(lr => lr.IngredientId).ToList();
        var ingredients = await _db.Ingredients
            .Where(i => !dejaUtilises.Contains(i.Id))
            .OrderBy(i => i.Nom).ToListAsync();
        ViewBag.Ingredients = ingredients
            .Select(i => new SelectListItem($"{i.Nom} ({i.Unite.ToLabel()})", i.Id.ToString()))
            .ToList();
        return View(plat);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AjouterIngredient(int platId, int ingredientId, decimal quantiteNecessaire)
    {
        if (quantiteNecessaire <= 0)
        {
            Erreur("La quantité doit être positive.");
            return RedirectToAction(nameof(Details), new { id = platId });
        }
        if (!await _db.Plats.AnyAsync(p => p.Id == platId) || !await _db.Ingredients.AnyAsync(i => i.Id == ingredientId))
            return NotFound();

        var ligne = await _db.LignesRecette.FindAsync(platId, ingredientId);
        if (ligne == null)
            _db.LignesRecette.Add(new LigneRecette { PlatId = platId, IngredientId = ingredientId, QuantiteNecessaire = quantiteNecessaire });
        else
            ligne.QuantiteNecessaire = quantiteNecessaire;

        await _db.SaveChangesAsync();
        Succes("Composition mise à jour.");
        return RedirectToAction(nameof(Details), new { id = platId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RetirerIngredient(int platId, int ingredientId)
    {
        var ligne = await _db.LignesRecette.FindAsync(platId, ingredientId);
        if (ligne != null)
        {
            _db.LignesRecette.Remove(ligne);
            await _db.SaveChangesAsync();
            Succes("Ingrédient retiré de la recette.");
        }
        return RedirectToAction(nameof(Details), new { id = platId });
    }

    private async Task RemplirCategoriesAsync() =>
        ViewBag.Categories = new SelectList(await _db.Categories.OrderBy(c => c.Libelle).ToListAsync(), "Id", "Libelle");
}

// =====================================================================
//  Ingrédients (niveaux de stock + alertes)
// =====================================================================
// Plusieurs [Authorize] se cumulent (ET logique) : la classe autorise Gérant + Cuisinier,
// les actions de modification sont restreintes au Gérant.
[Authorize(Roles = Roles.Gerant + "," + Roles.Cuisinier)]
public class IngredientsController : BaseController
{
    public IngredientsController(RestaurantContext db) : base(db) { }

    /// <summary>Cas « Consulter les niveaux de stock » / « Consulter les alertes de rupture ».</summary>
    public async Task<IActionResult> Index(bool alertes = false)
    {
        var ingredients = await _db.Ingredients.OrderBy(i => i.Nom).ToListAsync();
        if (alertes) ingredients = ingredients.Where(i => i.EstSousSeuil()).ToList();
        ViewBag.Alertes = alertes;
        return View(ingredients);
    }

    [HttpGet, Authorize(Roles = Roles.Gerant)]
    public async Task<IActionResult> Form(int? id)
    {
        if (id == null) return View(new Ingredient());
        var ingredient = await _db.Ingredients.FindAsync(id);
        return ingredient == null ? NotFound() : View(ingredient);
    }

    [HttpPost, Authorize(Roles = Roles.Gerant), ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Nom,Unite,QuantiteEnStock,SeuilAlerte,PrixSupplement,QuantiteSupplement")] Ingredient ingredient)
    {
        if (ingredient.PrixSupplement.HasValue != (ingredient.QuantiteSupplement is > 0))
            ModelState.AddModelError(nameof(Ingredient.PrixSupplement), "Pour proposer un supplément, renseignez le prix ET la quantité par supplément (ou laissez les deux vides).");
        if (!ModelState.IsValid) return View(ingredient);
        if (ingredient.Id == 0) _db.Ingredients.Add(ingredient); else _db.Ingredients.Update(ingredient);
        await _db.SaveChangesAsync();
        Succes("Ingrédient enregistré.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Gerant), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Ingredients.FindAsync(id), "Ingrédient");
        return RedirectToAction(nameof(Index));
    }
}

// =====================================================================
//  Fournisseurs
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class FournisseursController : BaseController
{
    public FournisseursController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await _db.Fournisseurs.OrderBy(f => f.RaisonSociale).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Form(int? id)
    {
        if (id == null) return View(new Fournisseur());
        var fournisseur = await _db.Fournisseurs.FindAsync(id);
        return fournisseur == null ? NotFound() : View(fournisseur);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,RaisonSociale,Telephone,Email")] Fournisseur fournisseur)
    {
        if (!ModelState.IsValid) return View(fournisseur);
        if (fournisseur.Id == 0) _db.Fournisseurs.Add(fournisseur); else _db.Fournisseurs.Update(fournisseur);
        await _db.SaveChangesAsync();
        Succes("Fournisseur enregistré.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Fournisseurs.FindAsync(id), "Fournisseur");
        return RedirectToAction(nameof(Index));
    }
}

// =====================================================================
//  Approvisionnements — cas « Enregistrer un approvisionnement »
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class ApprovisionnementsController : BaseController
{
    public ApprovisionnementsController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await _db.Approvisionnements
            .Include(a => a.Ingredient).Include(a => a.Fournisseur).Include(a => a.Employe)
            .OrderByDescending(a => a.Date)
            .ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Create(int? ingredientId)
    {
        await RemplirListesAsync();
        return View(new Approvisionnement { IngredientId = ingredientId ?? 0 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("IngredientId,FournisseurId,Quantite,PrixAchatUnitaire")] Approvisionnement appro)
    {
        var ingredient = await _db.Ingredients.FindAsync(appro.IngredientId);
        if (ingredient == null) ModelState.AddModelError(nameof(appro.IngredientId), "Choisissez un ingrédient.");
        if (!await _db.Fournisseurs.AnyAsync(f => f.Id == appro.FournisseurId))
            ModelState.AddModelError(nameof(appro.FournisseurId), "Choisissez un fournisseur.");

        if (!ModelState.IsValid)
        {
            await RemplirListesAsync();
            return View(appro);
        }

        appro.Date = DateTime.Now;
        appro.EmployeId = User.EmployeId()!.Value;
        appro.Ingredient = ingredient;
        appro.Valider();               // augmente le stock de l'ingrédient
        _db.Approvisionnements.Add(appro);
        await _db.SaveChangesAsync();

        Succes($"Stock de {ingredient!.Nom} : {ingredient.QuantiteEnStock:0.###} {ingredient.Unite.ToLabel()}.");
        return RedirectToAction(nameof(Index));
    }

    private async Task RemplirListesAsync()
    {
        var ingredients = await _db.Ingredients.OrderBy(i => i.Nom).ToListAsync();
        ViewBag.Ingredients = ingredients
            .Select(i => new SelectListItem($"{i.Nom} ({i.Unite.ToLabel()}) – stock : {i.QuantiteEnStock:0.###}", i.Id.ToString()))
            .ToList();
        ViewBag.Fournisseurs = new SelectList(await _db.Fournisseurs.OrderBy(f => f.RaisonSociale).ToListAsync(), "Id", "RaisonSociale");
    }
}
