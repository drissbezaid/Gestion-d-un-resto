using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Helpers;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.ViewModels;

namespace Gestion_d_un_resto.Controllers;

// =====================================================================
//  Employés — cas « Gérer les employés » et « Attribuer les rôles »
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class EmployesController : BaseController
{
    private readonly IPasswordHasher<Employe> _hasher;

    public EmployesController(RestaurantContext db, IPasswordHasher<Employe> hasher) : base(db) => _hasher = hasher;

    public async Task<IActionResult> Index() =>
        View(await _db.Employes.Include(e => e.Role).OrderBy(e => e.Nom).ThenBy(e => e.Prenom).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Form(int? id)
    {
        await RemplirRolesAsync();
        if (id == null) return View(new EmployeFormViewModel());

        var e = await _db.Employes.FindAsync(id);
        if (e == null) return NotFound();
        return View(new EmployeFormViewModel
        {
            Id = e.Id, Nom = e.Nom, Prenom = e.Prenom, Telephone = e.Telephone, Email = e.Email,
            DateEmbauche = e.DateEmbauche, Salaire = e.Salaire, Login = e.Login, RoleId = e.RoleId
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Form(EmployeFormViewModel vm)
    {
        if (vm.Id == 0 && string.IsNullOrWhiteSpace(vm.MotDePasse))
            ModelState.AddModelError(nameof(vm.MotDePasse), "Le mot de passe est obligatoire pour un nouvel employé.");
        if (await _db.Employes.AnyAsync(e => e.Login == vm.Login && e.Id != vm.Id))
            ModelState.AddModelError(nameof(vm.Login), "Ce login est déjà utilisé.");
        if (!await _db.Roles.AnyAsync(r => r.Id == vm.RoleId))
            ModelState.AddModelError(nameof(vm.RoleId), "Choisissez un rôle.");

        Employe? employe = null;
        if (vm.Id != 0)
        {
            employe = await _db.Employes.Include(e => e.Role).FirstOrDefaultAsync(e => e.Id == vm.Id);
            if (employe == null) return NotFound();

            // On ne retire pas le rôle Gérant au dernier gérant (sinon plus personne ne peut administrer).
            if (employe.Role!.Libelle == Roles.Gerant && vm.RoleId != employe.RoleId
                && await _db.Employes.CountAsync(e => e.Role!.Libelle == Roles.Gerant) == 1)
                ModelState.AddModelError(nameof(vm.RoleId), "Impossible : c'est le dernier gérant.");
        }

        if (!ModelState.IsValid)
        {
            await RemplirRolesAsync();
            return View(vm);
        }

        if (employe == null)
        {
            employe = new Employe();
            _db.Employes.Add(employe);
        }

        employe.Nom = vm.Nom.Trim();
        employe.Prenom = vm.Prenom.Trim();
        employe.Telephone = vm.Telephone.Trim();
        employe.Email = vm.Email;
        employe.DateEmbauche = vm.DateEmbauche;
        employe.Salaire = vm.Salaire;
        employe.Login = vm.Login.Trim();
        employe.RoleId = vm.RoleId;
        if (!string.IsNullOrWhiteSpace(vm.MotDePasse))
            employe.DefinirMotDePasse(vm.MotDePasse, _hasher);

        await _db.SaveChangesAsync();
        Succes("Employé enregistré.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (id == User.EmployeId())
        {
            Erreur("Vous ne pouvez pas supprimer votre propre compte.");
            return RedirectToAction(nameof(Index));
        }
        await SupprimerAsync(await _db.Employes.FindAsync(id), "Employé");
        return RedirectToAction(nameof(Index));
    }

    private async Task RemplirRolesAsync() =>
        ViewBag.Roles = new SelectList(await _db.Roles.OrderBy(r => r.Libelle).ToListAsync(), "Id", "Libelle");
}

// =====================================================================
//  Rôles
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class RolesController : BaseController
{
    public RolesController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await _db.Roles.Include(r => r.Employes).OrderBy(r => r.Libelle).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Form(int? id)
    {
        if (id == null) return View(new Role());
        var role = await _db.Roles.FindAsync(id);
        return role == null ? NotFound() : View(role);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Libelle,Description")] Role saisie)
    {
        Role? role = null;
        if (saisie.Id != 0)
        {
            role = await _db.Roles.FindAsync(saisie.Id);
            if (role == null) return NotFound();
            // Les 4 rôles système servent aux autorisations : leur libellé est figé.
            if (role.EstRoleSysteme && role.Libelle != saisie.Libelle)
                ModelState.AddModelError(nameof(Role.Libelle), "Le libellé d'un rôle système ne peut pas être modifié.");
        }
        if (await _db.Roles.AnyAsync(r => r.Libelle == saisie.Libelle && r.Id != saisie.Id))
            ModelState.AddModelError(nameof(Role.Libelle), "Ce rôle existe déjà.");
        if (!ModelState.IsValid) return View(saisie);

        if (role == null)
        {
            role = new Role();
            _db.Roles.Add(role);
        }
        role.Libelle = saisie.Libelle.Trim();
        role.Description = saisie.Description;
        await _db.SaveChangesAsync();
        Succes("Rôle enregistré.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var role = await _db.Roles.FindAsync(id);
        if (role != null && role.EstRoleSysteme)
            Erreur("Un rôle système ne peut pas être supprimé.");
        else
            await SupprimerAsync(role, "Rôle");
        return RedirectToAction(nameof(Index));
    }
}

// =====================================================================
//  Planning — cas « Planifier les horaires »
// =====================================================================
[Authorize(Roles = Roles.Gerant)]
public class PlanningController : BaseController
{
    public PlanningController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index(DateTime? semaine)
    {
        var jour = (semaine ?? DateTime.Today).Date;
        var debut = jour.AddDays(-(((int)jour.DayOfWeek + 6) % 7)); // lundi
        var fin = debut.AddDays(7);

        return View(new PlanningViewModel
        {
            DebutSemaine = debut,
            Employes = await _db.Employes.Include(e => e.Role).OrderBy(e => e.Nom).ToListAsync(),
            Creneaux = await _db.CreneauxHoraires
                .Where(c => c.Date >= debut && c.Date < fin)
                .OrderBy(c => c.HeureDebut).ToListAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? employeId, DateTime? date)
    {
        await RemplirEmployesAsync();
        return View(new CreneauHoraire { EmployeId = employeId ?? 0, Date = (date ?? DateTime.Today).Date });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("EmployeId,Date,HeureDebut,HeureFin")] CreneauHoraire creneau)
    {
        creneau.Date = creneau.Date.Date;
        if (!await _db.Employes.AnyAsync(e => e.Id == creneau.EmployeId))
            ModelState.AddModelError(nameof(creneau.EmployeId), "Choisissez un employé.");

        // Pas de chevauchement de créneaux pour un même employé
        var chevauchement = await _db.CreneauxHoraires.AnyAsync(c =>
            c.EmployeId == creneau.EmployeId && c.Date == creneau.Date
            && c.HeureDebut < creneau.HeureFin && creneau.HeureDebut < c.HeureFin);
        if (chevauchement)
            ModelState.AddModelError(string.Empty, "Ce créneau chevauche un autre créneau de cet employé.");

        if (!ModelState.IsValid)
        {
            await RemplirEmployesAsync();
            return View(creneau);
        }

        _db.CreneauxHoraires.Add(creneau);
        await _db.SaveChangesAsync();
        Succes("Créneau ajouté.");
        return RedirectToAction(nameof(Index), new { semaine = creneau.Date.ToString("yyyy-MM-dd") });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var creneau = await _db.CreneauxHoraires.FindAsync(id);
        var semaine = creneau?.Date.ToString("yyyy-MM-dd");
        await SupprimerAsync(creneau, "Créneau");
        return RedirectToAction(nameof(Index), new { semaine });
    }

    private async Task RemplirEmployesAsync()
    {
        var employes = await _db.Employes.OrderBy(e => e.Nom).ToListAsync();
        ViewBag.Employes = new SelectList(employes, "Id", "NomComplet");
    }
}

// =====================================================================
//  Tâches — cas « Affecter les tâches »
// =====================================================================
[Authorize] // tout employé connecté (y compris un rôle créé par le gérant)
public class TachesController : BaseController
{
    public TachesController(RestaurantContext db) : base(db) { }

    [Authorize(Roles = Roles.Gerant)]
    public async Task<IActionResult> Index() =>
        View(await _db.Taches.Include(t => t.Employe)
            .OrderBy(t => t.Statut).ThenBy(t => t.DateEcheance).ToListAsync());

    [HttpGet, Authorize(Roles = Roles.Gerant)]
    public async Task<IActionResult> Form(int? id)
    {
        await RemplirEmployesAsync();
        if (id == null) return View(new Tache());
        var tache = await _db.Taches.FindAsync(id);
        return tache == null ? NotFound() : View(tache);
    }

    [HttpPost, Authorize(Roles = Roles.Gerant), ValidateAntiForgeryToken]
    public async Task<IActionResult> Form([Bind("Id,Libelle,Description,DateEcheance,Statut,EmployeId")] Tache tache)
    {
        if (!await _db.Employes.AnyAsync(e => e.Id == tache.EmployeId))
            ModelState.AddModelError(nameof(Tache.EmployeId), "Choisissez un employé.");
        if (!ModelState.IsValid)
        {
            await RemplirEmployesAsync();
            return View(tache);
        }
        if (tache.Id == 0) _db.Taches.Add(tache); else _db.Taches.Update(tache);
        await _db.SaveChangesAsync();
        Succes("Tâche enregistrée.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Gerant), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        await SupprimerAsync(await _db.Taches.FindAsync(id), "Tâche");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Un employé met à jour l'avancement de SES tâches (le gérant peut tout modifier).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangerStatut(int id, StatutTache statut, string? returnUrl)
    {
        var tache = await _db.Taches.FindAsync(id);
        if (tache == null) return NotFound();
        if (tache.EmployeId != User.EmployeId() && !User.IsInRole(Roles.Gerant)) return Forbid();

        tache.ChangerStatut(statut);
        await _db.SaveChangesAsync();
        Succes("Tâche mise à jour.");
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "MonEspace");
    }

    private async Task RemplirEmployesAsync()
    {
        var employes = await _db.Employes.OrderBy(e => e.Nom).ToListAsync();
        ViewBag.Employes = new SelectList(employes, "Id", "NomComplet");
    }
}

// =====================================================================
//  Espace employé — cas « Consulter son planning et ses tâches »
// =====================================================================
[Authorize] // tout employé connecté (y compris un rôle créé par le gérant)
public class MonEspaceController : BaseController
{
    public MonEspaceController(RestaurantContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var id = User.EmployeId();
        var employe = await _db.Employes
            .Include(e => e.Role)
            .Include(e => e.Creneaux)
            .Include(e => e.Taches)
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id);
        if (employe == null) return NotFound();

        return View(new MonEspaceViewModel
        {
            Employe = employe,
            Planning = employe.ConsulterPlanning(DateTime.Today, DateTime.Today.AddDays(13)),
            Taches = employe.Taches.OrderBy(t => t.Statut).ThenBy(t => t.DateEcheance).ToList()
        });
    }
}
