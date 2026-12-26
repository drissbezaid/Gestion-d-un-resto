using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Data;
using Gestion_d_un_resto.Models;
using Gestion_d_un_resto.Services;
using Gestion_d_un_resto.ViewModels;

namespace Gestion_d_un_resto.Controllers;

/// <summary>
/// Connexion en deux étapes : 1) login + mot de passe, 2) code à 6 chiffres reçu par email.
/// </summary>
public class AccountController : BaseController
{
    private const string CookieAttente = "FB.Verification";

    private readonly IPasswordHasher<Employe> _hasher;
    private readonly CodeVerificationService _codes;
    private readonly IEmailSender _email;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AccountController> _logger;
    private readonly bool _doubleAuthActive;

    public AccountController(RestaurantContext db, IPasswordHasher<Employe> hasher, CodeVerificationService codes,
        IEmailSender email, IWebHostEnvironment env, ILogger<AccountController> logger, IConfiguration config) : base(db)
    {
        _hasher = hasher;
        _codes = codes;
        _email = email;
        _env = env;
        _logger = logger;
        _doubleAuthActive = config.GetValue("DoubleAuthentification:Active", true);
    }

    // ===================== Étape 1 : login + mot de passe =====================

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

        if (!_doubleAuthActive) return await ConnecterAsync(employe, vm.ReturnUrl);

        var (jeton, code) = _codes.Creer(employe.Id, vm.ReturnUrl);
        if (!await EnvoyerCodeAsync(employe, code))
        {
            _codes.Supprimer(jeton);
            ModelState.AddModelError(string.Empty, "Impossible d'envoyer le code de vérification. Contactez le gérant.");
            return View(vm);
        }

        Response.Cookies.Append(CookieAttente, jeton, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            MaxAge = CodeVerificationService.Validite
        });
        return RedirectToAction(nameof(VerifierCode));
    }

    // ===================== Étape 2 : code reçu par email =====================

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> VerifierCode()
    {
        var attente = _codes.Trouver(Request.Cookies[CookieAttente]);
        if (attente == null) return RedirectToAction(nameof(Login));

        var employe = await _db.Employes.FindAsync(attente.EmployeId);
        return View(new VerificationCodeViewModel { EmailMasque = MasquerEmail(employe?.Email) });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifierCode(VerificationCodeViewModel vm)
    {
        var jeton = Request.Cookies[CookieAttente];
        var attente = _codes.Trouver(jeton);
        if (jeton == null || attente == null)
        {
            Erreur("Le code a expiré. Reconnectez-vous.");
            return RedirectToAction(nameof(Login));
        }

        var employe = await _db.Employes.Include(e => e.Role).FirstOrDefaultAsync(e => e.Id == attente.EmployeId);
        vm.EmailMasque = MasquerEmail(employe?.Email);
        if (employe == null) return RedirectToAction(nameof(Login));
        if (!ModelState.IsValid) return View(vm);

        switch (_codes.Verifier(jeton, vm.Code))
        {
            case ResultatVerification.Valide:
                Response.Cookies.Delete(CookieAttente);
                return await ConnecterAsync(employe, attente.ReturnUrl);

            case ResultatVerification.Incorrect:
                var restants = CodeVerificationService.TentativesMax - attente.Tentatives;
                ModelState.AddModelError(nameof(vm.Code), $"Code incorrect. Il vous reste {restants} essai(s).");
                return View(vm);

            case ResultatVerification.TropDEssais:
                _codes.Supprimer(jeton);
                Response.Cookies.Delete(CookieAttente);
                Erreur("Trop d'essais. Reconnectez-vous pour recevoir un nouveau code.");
                return RedirectToAction(nameof(Login));

            default:
                Response.Cookies.Delete(CookieAttente);
                Erreur("Le code a expiré. Reconnectez-vous.");
                return RedirectToAction(nameof(Login));
        }
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> RenvoyerCode()
    {
        var jeton = Request.Cookies[CookieAttente];
        var attente = _codes.Trouver(jeton);
        if (jeton == null || attente == null) return RedirectToAction(nameof(Login));

        var code = _codes.Renouveler(jeton);
        if (code == null)
        {
            Erreur($"Patientez {CodeVerificationService.DelaiRenvoi.TotalSeconds:0} secondes avant de demander un nouveau code.");
            return RedirectToAction(nameof(VerifierCode));
        }

        var employe = await _db.Employes.FindAsync(attente.EmployeId);
        if (employe != null && await EnvoyerCodeAsync(employe, code))
            Succes("Un nouveau code vous a été envoyé.");
        else
            Erreur("Impossible d'envoyer le code. Contactez le gérant.");
        return RedirectToAction(nameof(VerifierCode));
    }

    // ===================== Déconnexion / accès refusé =====================

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccesRefuse() => View();

    // ===================== Utilitaires =====================

    private async Task<IActionResult> ConnecterAsync(Employe employe, string? returnUrl)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, employe.Id.ToString()),
            new(ClaimTypes.Name, employe.NomComplet),
            new(ClaimTypes.Role, employe.Role!.Libelle)
        };
        var identite = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identite));

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        // Chaque rôle arrive sur son propre espace
        return employe.Role.Libelle switch
        {
            Roles.Serveur => RedirectToAction("Index", "Commandes"),
            Roles.Cuisinier => RedirectToAction("Index", "Cuisine"),
            Roles.Caissier => RedirectToAction("Caisse", "Ventes"),
            _ => RedirectToAction("Index", "Home")
        };
    }

    /// <summary>
    /// Envoie le code par email. En développement, si l'envoi n'est pas configuré ou échoue,
    /// le code est écrit dans la console de Visual Studio pour pouvoir se connecter quand même.
    /// </summary>
    private async Task<bool> EnvoyerCodeAsync(Employe employe, string code)
    {
        if (_email.EstConfigure && !string.IsNullOrWhiteSpace(employe.Email))
        {
            try
            {
                await _email.EnvoyerAsync(employe.Email, $"Votre code de connexion : {code}", ModeleEmailCode(employe.Prenom, code));
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Échec de l'envoi du code à {Email}", employe.Email);
                if (!_env.IsDevelopment()) return false;
            }
        }
        else if (!_env.IsDevelopment())
        {
            _logger.LogError("Code non envoyé : SMTP non configuré ou employé {Login} sans adresse email.", employe.Login);
            return false;
        }

        _logger.LogWarning("[DÉVELOPPEMENT] Email non envoyé. Code de connexion pour {Login} : {Code}", employe.Login, code);
        TempData["Erreur"] = "Mode développement : l'email n'a pas pu être envoyé (SMTP non configuré, adresse manquante ou erreur). "
                             + "Le code est affiché dans la fenêtre Sortie / la console de Visual Studio.";
        return true;
    }

    private static string MasquerEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return "votre adresse email";
        var (nom, domaine) = (email[..email.IndexOf('@')], email[email.IndexOf('@')..]);
        return (nom.Length <= 2 ? nom[..1] + "*" : nom[..2] + new string('*', Math.Min(nom.Length - 2, 6))) + domaine;
    }

    private static string ModeleEmailCode(string prenom, string code) => $@"
<div style=""font-family:Arial,Helvetica,sans-serif;background:#f6f1e7;padding:32px"">
  <div style=""max-width:480px;margin:auto;background:#fffdf8;border:1px solid #e4d9c6;border-radius:16px;padding:32px;text-align:center"">
    <div style=""font-family:Georgia,serif;font-size:26px;font-weight:bold;color:#17140f"">Fourchette Bistro</div>
    <div style=""width:40px;height:1px;background:#c2a15f;margin:12px auto 24px""></div>
    <p style=""color:#2b261e;font-size:15px"">Bonjour {System.Net.WebUtility.HtmlEncode(prenom)},</p>
    <p style=""color:#2b261e;font-size:15px"">Voici votre code pour accéder à l'espace employé :</p>
    <div style=""font-size:36px;letter-spacing:10px;font-weight:bold;color:#17140f;background:#f3ead6;border-radius:12px;padding:16px;margin:20px 0"">{code}</div>
    <p style=""color:#7b7163;font-size:13px"">Ce code est valable 10 minutes. Si vous n'avez pas essayé de vous connecter, ignorez cet email et prévenez le gérant.</p>
  </div>
</div>";
}
