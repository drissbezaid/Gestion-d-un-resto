using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.ViewModels;

namespace Gestion_d_un_resto.Controllers;

public class ReservationsController : BaseController
{
    public ReservationsController(RestaurantContext db) : base(db) { }

    // ===================== Côté client (public) =====================

    /// <summary>Cas « Réserver une table ».</summary>
    [HttpGet, AllowAnonymous]
    public IActionResult Create() => View(new ReservationFormViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReservationFormViewModel vm)
    {
        if (vm.DateHeure <= DateTime.Now)
            ModelState.AddModelError(nameof(vm.DateHeure), "La date doit être dans le futur.");
        if (!ModelState.IsValid) return View(vm);

        var client = await TrouverOuCreerClientAsync(vm.Nom, vm.Prenom, vm.Telephone, vm.Email);
        var reservation = client.Reserver(vm.DateHeure, vm.NbPersonnes);
        await _db.SaveChangesAsync();

        TempData["ReservationId"] = reservation.Id;
        return RedirectToAction(nameof(Confirmation));
    }

    [AllowAnonymous]
    public async Task<IActionResult> Confirmation()
    {
        if (TempData["ReservationId"] is not int id) return RedirectToAction("Index", "Home");
        var reservation = await _db.Reservations.Include(r => r.Client).FirstOrDefaultAsync(r => r.Id == id);
        return reservation == null ? RedirectToAction("Index", "Home") : View(reservation);
    }

    /// <summary>Cas « Annuler sa réservation » : le client donne son numéro et son téléphone.</summary>
    [HttpGet, AllowAnonymous]
    public IActionResult Annuler() => View(new AnnulationReservationViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Annuler(AnnulationReservationViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var reservation = await _db.Reservations
            .Include(r => r.Client).Include(r => r.Tables)
            .FirstOrDefaultAsync(r => r.Id == vm.NumeroReservation && r.Client!.Telephone == vm.Telephone);

        if (reservation == null)
        {
            ModelState.AddModelError(string.Empty, "Aucune réservation ne correspond à ce numéro et ce téléphone.");
            return View(vm);
        }
        try
        {
            reservation.Client!.AnnulerReservation(reservation);
            await _db.SaveChangesAsync();
            Succes($"La réservation n°{reservation.Id} a été annulée.");
            return RedirectToAction("Index", "Home");
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(vm);
        }
    }

    // ===================== Côté personnel =====================

    /// <summary>Cas « Gérer les réservations ».</summary>
    [Authorize(Roles = Roles.Gerant + "," + Roles.Serveur)]
    public async Task<IActionResult> Index(DateTime? date)
    {
        var query = _db.Reservations.Include(r => r.Client).Include(r => r.Tables).AsQueryable();
        if (date.HasValue)
        {
            var debut = date.Value.Date;
            var fin = debut.AddDays(1);
            query = query.Where(r => r.DateHeure >= debut && r.DateHeure < fin);
        }
        else
        {
            query = query.Where(r => r.DateHeure >= DateTime.Today);
        }
        ViewBag.Date = date?.ToString("yyyy-MM-dd");
        return View(await query.OrderBy(r => r.DateHeure).ToListAsync());
    }

    [HttpGet, Authorize(Roles = Roles.Gerant + "," + Roles.Serveur)]
    public async Task<IActionResult> Confirmer(int id)
    {
        var reservation = await _db.Reservations.Include(r => r.Client).FirstOrDefaultAsync(r => r.Id == id);
        if (reservation == null) return NotFound();

        var tables = await _db.Tables.Include(t => t.Reservations).OrderBy(t => t.Numero).ToListAsync();
        return View(new ConfirmerReservationViewModel
        {
            Reservation = reservation,
            TablesDisponibles = tables.Where(t => t.EstDisponible(reservation.DateHeure, reservation.Id)).ToList()
        });
    }

    [HttpPost, Authorize(Roles = Roles.Gerant + "," + Roles.Serveur), ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirmer(int id, int[] tableIds)
    {
        var reservation = await _db.Reservations.Include(r => r.Tables).FirstOrDefaultAsync(r => r.Id == id);
        if (reservation == null) return NotFound();

        var tables = await _db.Tables.Include(t => t.Reservations)
            .Where(t => tableIds.Contains(t.Id)).ToListAsync();

        if (tables.Any(t => !t.EstDisponible(reservation.DateHeure, reservation.Id)))
        {
            Erreur("Une des tables choisies est déjà réservée à cette heure.");
            return RedirectToAction(nameof(Confirmer), new { id });
        }
        try
        {
            reservation.Confirmer(tables);
            await _db.SaveChangesAsync();
            Succes($"Réservation n°{id} confirmée.");
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            Erreur(ex.Message);
            return RedirectToAction(nameof(Confirmer), new { id });
        }
    }

    [HttpPost, Authorize(Roles = Roles.Gerant + "," + Roles.Serveur), ValidateAntiForgeryToken]
    public async Task<IActionResult> AnnulerParPersonnel(int id) =>
        await ChangerAsync(id, r => r.Annuler(), "annulée");

    [HttpPost, Authorize(Roles = Roles.Gerant + "," + Roles.Serveur), ValidateAntiForgeryToken]
    public async Task<IActionResult> Honorer(int id) =>
        await ChangerAsync(id, r => r.Honorer(), "honorée (client installé)");

    // ===================== Utilitaires =====================

    private async Task<IActionResult> ChangerAsync(int id, Action<Reservation> action, string libelle)
    {
        var reservation = await _db.Reservations.Include(r => r.Tables).FirstOrDefaultAsync(r => r.Id == id);
        if (reservation == null) return NotFound();
        try
        {
            action(reservation);
            await _db.SaveChangesAsync();
            Succes($"Réservation n°{id} {libelle}.");
        }
        catch (InvalidOperationException ex)
        {
            Erreur(ex.Message);
        }
        return RedirectToAction(nameof(Index));
    }
}
