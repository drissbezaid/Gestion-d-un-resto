using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Helpers;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.Services;
using Gestion_d_un_resto.ViewModels;

namespace Gestion_d_un_resto.Controllers;

[Authorize(Roles = Roles.TousLesEmployes)]
public class CommandesController : BaseController
{
    private const string RolesPriseCommande = Roles.Gerant + "," + Roles.Serveur;

    public CommandesController(RestaurantContext db) : base(db) { }

    // ===================== Liste / détail =====================

    public async Task<IActionResult> Index(StatutCommande? statut, bool toutes = false)
    {
        var query = _db.Commandes
            .Include(c => c.Client)
            .Include(c => c.Employe)
            .Include(c => ((CommandeSurPlace)c).Table)
            .Include(c => c.Lignes).ThenInclude(l => l.Personnalisations)
            .Include(c => c.Vente)
            .AsQueryable();

        if (statut.HasValue)
            query = query.Where(c => c.Statut == statut.Value);
        else if (!toutes)
            query = query.Where(c => c.DateHeure >= DateTime.Today);

        ViewBag.Statut = statut;
        ViewBag.Toutes = toutes;
        return View(await query.OrderByDescending(c => c.DateHeure).AsSplitQuery().ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var commande = await ChargerCommandeCompleteAsync(id);
        if (commande == null) return NotFound();

        if (commande.EstModifiable)
        {
            var plats = await ChargerPlatsAsync();
            ViewBag.Plats = plats.Where(p => p.EstDisponible())
                .Select(p => new SelectListItem($"{p.Nom} – {p.PrixApresPromotion(DateTime.Now).ToDh()}", p.Id.ToString()))
                .ToList();
            ViewBag.Ingredients = await _db.Ingredients.OrderBy(i => i.Nom)
                .Select(i => new SelectListItem(i.Nom, i.Id.ToString())).ToListAsync();
        }
        return View(commande);
    }

    // ===================== Prise de commande =====================

    /// <summary>Cas « Prendre une commande sur place » (serveur).</summary>
    [HttpGet, Authorize(Roles = RolesPriseCommande)]
    public async Task<IActionResult> CreerSurPlace()
    {
        var vm = new CommandeFormViewModel { SurPlace = true };
        await PreparerFormulaireAsync(vm, await ChargerPlatsAsync());
        return View("Form", vm);
    }

    [HttpPost, Authorize(Roles = RolesPriseCommande), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreerSurPlace(CommandeFormViewModel vm)
    {
        if (!vm.SurPlace) return BadRequest();
        return await EnregistrerAsync(vm);
    }

    /// <summary>Cas « Passer une commande à emporter » (client en ligne, ou serveur au comptoir).</summary>
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Emporter()
    {
        var dans30Min = DateTime.Now.AddMinutes(30);
        var vm = new CommandeFormViewModel
        {
            SurPlace = false,
            HeureRetraitPrevue = new DateTime(dans30Min.Year, dans30Min.Month, dans30Min.Day, dans30Min.Hour, dans30Min.Minute, 0)
        };
        await PreparerFormulaireAsync(vm, await ChargerPlatsAsync());
        return View("Form", vm);
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Emporter(CommandeFormViewModel vm)
    {
        if (vm.SurPlace) return BadRequest();
        return await EnregistrerAsync(vm);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Confirmation()
    {
        if (TempData["CommandeId"] is not int id) return RedirectToAction("Index", "Home");
        var commande = await ChargerCommandeCompleteAsync(id);
        return commande == null ? RedirectToAction("Index", "Home") : View(commande);
    }

    private async Task<IActionResult> EnregistrerAsync(CommandeFormViewModel vm)
    {
        var plats = await ChargerPlatsAsync();
        if (!ModelState.IsValid)
            return await RetournerFormulaireAsync(vm, plats);

        Commande commande;
        if (vm.SurPlace)
        {
            var table = await _db.Tables.FindAsync(vm.TableId);
            if (table == null)
            {
                ModelState.AddModelError(nameof(vm.TableId), "Table introuvable.");
                return await RetournerFormulaireAsync(vm, plats);
            }
            var surPlace = new CommandeSurPlace { Table = table, TableId = table.Id, NbCouverts = vm.NbCouverts };
            table.ChangerStatut(StatutTable.Occupee);

            // Client facultatif sur place
            if (!string.IsNullOrWhiteSpace(vm.Telephone) && !string.IsNullOrWhiteSpace(vm.Nom) && !string.IsNullOrWhiteSpace(vm.Prenom))
                surPlace.Client = await TrouverOuCreerClientAsync(vm.Nom, vm.Prenom, vm.Telephone, vm.Email);
            commande = surPlace;
        }
        else
        {
            commande = new CommandeAEmporter
            {
                HeureRetraitPrevue = vm.HeureRetraitPrevue!.Value,
                Client = await TrouverOuCreerClientAsync(vm.Nom!, vm.Prenom!, vm.Telephone!, vm.Email)
            };
        }

        commande.EmployeId = User.EmployeId();
        var maintenant = DateTime.Now;
        var supplements = await ChargerSupplementsAsync();

        foreach (var l in vm.Lignes.Where(l => l.Quantite > 0))
        {
            var plat = plats.FirstOrDefault(p => p.Id == l.PlatId);
            if (plat == null || !plat.EstDisponible())
            {
                ModelState.AddModelError(string.Empty, $"Le plat « {plat?.Nom ?? "inconnu"} » n'est plus disponible.");
                return await RetournerFormulaireAsync(vm, plats);
            }

            var ligne = commande.AjouterLigne(plat, l.Quantite, maintenant);
            ligne.Commentaire = string.IsNullOrWhiteSpace(l.Commentaire) ? null : l.Commentaire.Trim();

            // Personnalisation : retrait d'ingrédients de la recette
            var idsRecette = plat.LignesRecette.Select(lr => lr.IngredientId).ToHashSet();
            var retires = l.IngredientsRetires.Distinct().Where(idsRecette.Contains).ToHashSet();
            foreach (var ingredientId in retires)
                ligne.Personnalisations.Add(new Personnalisation { Type = TypePersonnalisation.Retrait, IngredientId = ingredientId });

            // Personnalisation : suppléments payants (prix et quantité définis sur l'ingrédient)
            foreach (var ingredientId in l.SupplementsAjoutes.Distinct().Where(id => !retires.Contains(id)))
            {
                var ingredient = supplements.FirstOrDefault(i => i.Id == ingredientId);
                if (ingredient == null || !ingredient.EstSupplementDisponible()) continue;
                ligne.Personnalisations.Add(new Personnalisation
                {
                    Type = TypePersonnalisation.Ajout,
                    IngredientId = ingredient.Id,
                    Quantite = ingredient.QuantiteSupplement!.Value,
                    SupplementPrix = ingredient.PrixSupplement!.Value
                });
            }
        }

        _db.Commandes.Add(commande);
        await _db.SaveChangesAsync();

        if (User.EmployeId() != null)
        {
            Succes($"Commande n°{commande.Id} enregistrée.");
            return RedirectToAction(nameof(Details), new { id = commande.Id });
        }
        TempData["CommandeId"] = commande.Id;
        return RedirectToAction(nameof(Confirmation));
    }

    // ===================== Modification (tant que « En attente ») =====================

    [HttpPost, Authorize(Roles = RolesPriseCommande), ValidateAntiForgeryToken]
    public async Task<IActionResult> AjouterLigne(int id, int platId, int quantite, string? commentaire)
    {
        var commande = await _db.Commandes.Include(c => c.Lignes).FirstOrDefaultAsync(c => c.Id == id);
        var plat = (await ChargerPlatsAsync()).FirstOrDefault(p => p.Id == platId);
        if (commande == null || plat == null) return NotFound();

        try
        {
            if (!plat.EstDisponible()) throw new InvalidOperationException($"« {plat.Nom} » n'est pas disponible.");
            var ligne = commande.AjouterLigne(plat, quantite, DateTime.Now);
            ligne.Commentaire = string.IsNullOrWhiteSpace(commentaire) ? null : commentaire.Trim();
            await _db.SaveChangesAsync();
            Succes("Plat ajouté.");
        }
        catch (InvalidOperationException ex)
        {
            Erreur(ex.Message);
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = RolesPriseCommande), ValidateAntiForgeryToken]
    public async Task<IActionResult> SupprimerLigne(int ligneId)
    {
        var ligne = await _db.LignesCommande
            .Include(l => l.Commande).ThenInclude(c => c!.Lignes)
            .FirstOrDefaultAsync(l => l.Id == ligneId);
        if (ligne == null) return NotFound();

        try
        {
            ligne.Commande!.SupprimerLigne(ligne);
            _db.LignesCommande.Remove(ligne);
            await _db.SaveChangesAsync();
            Succes("Ligne supprimée.");
        }
        catch (InvalidOperationException ex)
        {
            Erreur(ex.Message);
        }
        return RedirectToAction(nameof(Details), new { id = ligne.CommandeId });
    }

    /// <summary>Cas « Personnaliser la commande » (ajout ou retrait d'un ingrédient sur une ligne).</summary>
    [HttpPost, Authorize(Roles = RolesPriseCommande), ValidateAntiForgeryToken]
    public async Task<IActionResult> Personnaliser(PersonnalisationFormViewModel vm)
    {
        var ligne = await _db.LignesCommande
            .Include(l => l.Commande)
            .Include(l => l.Personnalisations)
            .Include(l => l.Plat).ThenInclude(p => p!.LignesRecette)
            .FirstOrDefaultAsync(l => l.Id == vm.LigneCommandeId);
        if (ligne == null) return NotFound();

        var retour = RedirectToAction(nameof(Details), new { id = ligne.CommandeId });

        if (!ModelState.IsValid) { Erreur("Valeurs de personnalisation invalides."); return retour; }
        if (!ligne.Commande!.EstModifiable) { Erreur("La commande n'est plus modifiable."); return retour; }
        var ingredientChoisi = await _db.Ingredients.FindAsync(vm.IngredientId);
        if (ingredientChoisi == null) { Erreur("Ingrédient introuvable."); return retour; }

        // Ajout sans quantité saisie : on reprend le supplément défini sur l'ingrédient
        if (vm.Type == TypePersonnalisation.Ajout && vm.Quantite <= 0 && ingredientChoisi.QuantiteSupplement is > 0)
        {
            vm.Quantite = ingredientChoisi.QuantiteSupplement.Value;
            if (vm.SupplementPrix <= 0) vm.SupplementPrix = ingredientChoisi.PrixSupplement ?? 0;
        }

        var dansRecette = ligne.Plat!.LignesRecette.Any(lr => lr.IngredientId == vm.IngredientId);
        if (vm.Type == TypePersonnalisation.Retrait && !dansRecette)
        {
            Erreur("On ne peut retirer qu'un ingrédient de la recette du plat.");
            return retour;
        }
        if (vm.Type == TypePersonnalisation.Ajout && vm.Quantite <= 0)
        {
            Erreur("Indiquez la quantité d'ingrédient ajoutée.");
            return retour;
        }
        if (ligne.Personnalisations.Any(p => p.IngredientId == vm.IngredientId))
        {
            Erreur("Cet ingrédient est déjà personnalisé sur cette ligne.");
            return retour;
        }

        ligne.Personnalisations.Add(new Personnalisation
        {
            Type = vm.Type,
            IngredientId = vm.IngredientId,
            Quantite = vm.Type == TypePersonnalisation.Ajout ? vm.Quantite : 0,
            SupplementPrix = vm.Type == TypePersonnalisation.Ajout ? vm.SupplementPrix : 0
        });
        await _db.SaveChangesAsync();
        Succes("Personnalisation ajoutée.");
        return retour;
    }

    [HttpPost, Authorize(Roles = RolesPriseCommande), ValidateAntiForgeryToken]
    public async Task<IActionResult> SupprimerPersonnalisation(int id)
    {
        var perso = await _db.Personnalisations
            .Include(p => p.LigneCommande).ThenInclude(l => l!.Commande)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (perso == null) return NotFound();

        if (perso.LigneCommande!.Commande!.EstModifiable)
        {
            _db.Personnalisations.Remove(perso);
            await _db.SaveChangesAsync();
            Succes("Personnalisation supprimée.");
        }
        else Erreur("La commande n'est plus modifiable.");

        return RedirectToAction(nameof(Details), new { id = perso.LigneCommande.CommandeId });
    }

    // ===================== Suivi de l'état =====================

    /// <summary>
    /// Cas « Mettre à jour l'état d'une commande ».
    /// Le passage en préparation décrémente le stock selon les recettes et personnalisations.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangerStatut(int id, StatutCommande statut, string? returnUrl)
    {
        var commande = await ChargerCommandeCompleteAsync(id);
        if (commande == null) return NotFound();

        try
        {
            if (commande.EstPayee && statut == StatutCommande.Annulee)
                throw new InvalidOperationException("Une commande payée ne peut pas être annulée.");
            if (commande.PeutPasserA(statut) && !DroitsCommande.PeutChangerStatut(User, commande, statut))
                throw new InvalidOperationException($"Votre rôle ne permet pas de passer la commande à « {statut.ToLabel()} ».");

            commande.ChangerStatut(statut);

            if (statut == StatutCommande.EnPreparation)
                StockService.ConsommerPourCommande(commande);

            if (statut == StatutCommande.Annulee && commande is CommandeSurPlace surPlace)
                await LibererTableSiPossibleAsync(surPlace);

            await _db.SaveChangesAsync();
            Succes($"Commande n°{id} : {statut.ToLabel()}.");
        }
        catch (InvalidOperationException ex)
        {
            Erreur(ex.Message);
        }
        return RetourOu(returnUrl, nameof(Details), new { id });
    }

    // ===================== Utilitaires =====================

    private Task<Commande?> ChargerCommandeCompleteAsync(int id) =>
        _db.Commandes
            .Include(c => c.Client)
            .Include(c => c.Employe)
            .Include(c => ((CommandeSurPlace)c).Table)
            .Include(c => c.Lignes).ThenInclude(l => l.Plat).ThenInclude(p => p!.LignesRecette).ThenInclude(lr => lr.Ingredient)
            .Include(c => c.Lignes).ThenInclude(l => l.Personnalisations).ThenInclude(p => p.Ingredient)
            .Include(c => c.Lignes).ThenInclude(l => l.Promotion)
            .Include(c => c.Vente).ThenInclude(v => v!.Facture)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id);

    private Task<List<Plat>> ChargerPlatsAsync() =>
        _db.Plats
            .Where(p => p.Actif)
            .Include(p => p.Categorie)
            .Include(p => p.LignesRecette).ThenInclude(lr => lr.Ingredient)
            .Include(p => p.Promotions)
            .OrderBy(p => p.Categorie!.Libelle).ThenBy(p => p.Nom)
            .AsSplitQuery()
            .ToListAsync();

    private async Task<IActionResult> RetournerFormulaireAsync(CommandeFormViewModel vm, List<Plat> plats)
    {
        await PreparerFormulaireAsync(vm, plats);
        return View("Form", vm);
    }

    private async Task<List<Ingredient>> ChargerSupplementsAsync() =>
        (await _db.Ingredients.Where(i => i.PrixSupplement != null).OrderBy(i => i.Nom).ToListAsync())
            .Where(i => i.EstSupplementDisponible())
            .ToList();

    private async Task PreparerFormulaireAsync(CommandeFormViewModel vm, List<Plat> plats)
    {
        var saisies = vm.Lignes.GroupBy(l => l.PlatId).ToDictionary(g => g.Key, g => g.First());
        var maintenant = DateTime.Now;
        var supplements = await ChargerSupplementsAsync();

        vm.Lignes = plats.Where(p => p.EstDisponible()).Select(p =>
        {
            saisies.TryGetValue(p.Id, out var saisie);
            return new LignePanierViewModel
            {
                PlatId = p.Id,
                PlatNom = p.Nom,
                Categorie = p.Categorie?.Libelle ?? string.Empty,
                Prix = p.Prix,
                PrixPromo = p.PrixApresPromotion(maintenant),
                Quantite = saisie?.Quantite ?? 0,
                Commentaire = saisie?.Commentaire,
                IngredientsRetires = saisie?.IngredientsRetires ?? new List<int>(),
                SupplementsAjoutes = saisie?.SupplementsAjoutes ?? new List<int>(),
                Supplements = supplements
                    .Select(i => new SelectListItem($"{i.Nom} (+{i.PrixSupplement!.Value.ToDh()})", i.Id.ToString()))
                    .ToList(),
                PrixSupplements = supplements.ToDictionary(i => i.Id.ToString(), i => i.PrixSupplement!.Value),
                Description = p.Description,
                Image = p.ImageAffichee,
                IngredientsRecette = p.LignesRecette
                    .Select(lr => new SelectListItem(lr.Ingredient!.Nom, lr.IngredientId.ToString()))
                    .ToList()
            };
        }).ToList();

        if (vm.SurPlace)
        {
            var tables = await _db.Tables.OrderBy(t => t.Numero).ToListAsync();
            vm.Tables = tables
                .Select(t => new SelectListItem($"Table {t.Numero} – {t.Capacite} pers. – {t.Statut.ToLabel()}", t.Id.ToString()))
                .ToList();
        }
    }
}
