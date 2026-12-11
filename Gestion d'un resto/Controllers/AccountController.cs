using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.ViewModels;

namespace Gestion_d_un_resto.Controllers;

public class AccountController : BaseController
{
    private readonly IPasswordHasher<Employe> _hasher;

    public AccountController(RestaurantContext db, IPasswordHasher<Employe> hasher) : base(db) => _hasher = hasher;

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var employe = await _db.Employes.Include(e => e.Role).FirstOrDefaultAsync(e => e.Login == vm.Login);
        if (employe == null || !employe.SAuthentifier(vm.MotDePasse, _hasher))
        {
            ModelState.AddModelError(string.Empty, "Login ou mot de passe incorrect.");
            return View(vm);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, employe.Id.ToString()),
            new(ClaimTypes.Name, employe.NomComplet),
            new(ClaimTypes.Role, employe.Role!.Libelle)
        };
        var identite = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identite));

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            return LocalRedirect(vm.ReturnUrl);

        // Chaque rôle arrive sur son propre espace
        return employe.Role!.Libelle switch
        {
            Roles.Serveur => RedirectToAction("Index", "Commandes"),
            Roles.Cuisinier => RedirectToAction("Index", "Cuisine"),
            Roles.Caissier => RedirectToAction("Caisse", "Ventes"),
            _ => RedirectToAction("Index", "Home")
        };
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccesRefuse() => View();
}
