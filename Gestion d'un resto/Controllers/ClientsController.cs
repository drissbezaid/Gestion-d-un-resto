using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.Services;

namespace Gestion_d_un_resto.Controllers;

/// <summary>Gestion des clients : liste, recherche, fiche avec historique, création / modification.</summary>
[Authorize(Roles = Roles.Gerant + "," + Roles.Serveur)]
public class ClientsController : BaseController
{
    private readonly FideliteService _fidelite;

    public ClientsController(RestaurantContext db, FideliteService fidelite) : base(db) => _fidelite = fidelite;

    public async Task<IActionResult> Index(string? q)
    {
        var query = _db.Clients
            .Include(c => c.Reservations)
            .Include(c => c.Commandes).ThenInclude(c => c.Vente)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            query = query.Where(c => c.Nom.Contains(t) || c.Prenom.Contains(t) || c.Telephone.Contains(t)
                                     || (c.Email != null && c.Email.Contains(t)));
        }

        ViewBag.Q = q;
        return View(await query.OrderBy(c => c.Nom).ThenBy(c => c.Prenom).AsSplitQuery().ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var client = await _db.Clients
            .Include(c => c.Reservations).ThenInclude(r => r.Tables)
            .Include(c => c.Commandes).ThenInclude(c => c.Lignes).ThenInclude(l => l.Personnalisations)
            .Include(c => c.Commandes).ThenInclude(c => c.Vente)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id);
        if (client == null) return NotFound();
        ViewBag.Carte = await _fidelite.ChargerCarteAsync(client);
        return View(client);
    }

    [HttpGet]
    public async Task<IActionResult> Form(int? id)
    {
        if (id == null) return View(new Client());
        var client = await _db.Clients.FindAsync(id);
        return client == null ? NotFound() : View(client);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Nom,Prenom,Telephone,Email")] Client client)
    {
        client.Telephone = client.Telephone?.Trim() ?? string.Empty;
        if (await _db.Clients.AnyAsync(c => c.Telephone == client.Telephone && c.Id != client.Id))
            ModelState.AddModelError(nameof(Client.Telephone), "Un client avec ce téléphone existe déjà.");
        if (!ModelState.IsValid) return View(client);

        if (client.Id == 0) _db.Clients.Add(client); else _db.Clients.Update(client);
        await _db.SaveChangesAsync();
        Succes("Client enregistré.");
        return RedirectToAction(nameof(Details), new { id = client.Id });
    }

    [HttpPost, Authorize(Roles = Roles.Gerant), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Clients.FindAsync(id), "Client");
        return RedirectToAction(nameof(Index));
    }
}
