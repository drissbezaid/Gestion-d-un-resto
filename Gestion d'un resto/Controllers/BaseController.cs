using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Controllers;

/// <summary>Contrôleur de base : accès à la base et messages flash (TempData).</summary>
public abstract class BaseController : Controller
{
    protected readonly RestaurantContext _db;

    protected BaseController(RestaurantContext db) => _db = db;

    protected void Succes(string message) => TempData["Succes"] = message;
    protected void Erreur(string message) => TempData["Erreur"] = message;

    /// <summary>Supprime une entité ; affiche un message si elle est encore utilisée ailleurs.</summary>
    protected async Task<bool> SupprimerAsync<T>(T? entite, string libelle) where T : class
    {
        if (entite == null)
        {
            Erreur($"{libelle} introuvable.");
            return false;
        }
        try
        {
            _db.Remove(entite);
            await _db.SaveChangesAsync();
            Succes($"{libelle} supprimé(e).");
            return true;
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            Erreur($"Impossible de supprimer : {libelle.ToLower()} est utilisé(e) ailleurs (commandes, ventes…).");
            return false;
        }
    }

    /// <summary>Un client est identifié par son téléphone : on le retrouve ou on le crée.</summary>
    protected async Task<Client> TrouverOuCreerClientAsync(string nom, string prenom, string telephone, string? email)
    {
        telephone = telephone.Trim();
        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Telephone == telephone);
        if (client == null)
        {
            client = new Client { Telephone = telephone };
            _db.Clients.Add(client);
        }
        client.Nom = nom.Trim();
        client.Prenom = prenom.Trim();
        if (!string.IsNullOrWhiteSpace(email)) client.Email = email.Trim();
        return client;
    }

    /// <summary>Remet la table à « Libre » si plus aucune commande active non payée ne l'occupe.</summary>
    protected async Task LibererTableSiPossibleAsync(CommandeSurPlace commande)
    {
        var autreCommandeActive = await _db.CommandesSurPlace.AnyAsync(c =>
            c.TableId == commande.TableId && c.Id != commande.Id
            && c.Statut != StatutCommande.Annulee && c.Vente == null);
        if (autreCommandeActive) return;

        var table = commande.Table ?? await _db.Tables.FindAsync(commande.TableId);
        table?.ChangerStatut(StatutTable.Libre);
    }

    protected IActionResult RetourOu(string? returnUrl, string action, object? routeValues = null) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(action, routeValues);
}
