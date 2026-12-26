using System.Security.Claims;
using Microsoft.AspNetCore.Routing;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Helpers;

/// <summary>Une page de la navigation (onglet d'une rubrique).</summary>
public record NavPage(string Libelle, string Icone, string Controleur, string Action, string Roles, string[]? ActionsActives = null)
{
    /// <summary>La page est-elle celle affichée ? (ActionsActives null = toutes les actions du contrôleur)</summary>
    public bool EstActive(string? controleur, string? action) =>
        string.Equals(controleur, Controleur, StringComparison.OrdinalIgnoreCase)
        && (ActionsActives == null || ActionsActives.Contains(action ?? "", StringComparer.OrdinalIgnoreCase));

    public bool EstVisible(ClaimsPrincipal user) => Roles.Split(',').Any(user.IsInRole);
}

/// <summary>Une rubrique de la barre latérale, qui regroupe plusieurs pages.</summary>
public record NavRubrique(string Libelle, string Icone, NavPage[] Pages)
{
    public NavPage[] PagesVisibles(ClaimsPrincipal user) => Pages.Where(p => p.EstVisible(user)).ToArray();
}

/// <summary>
/// Navigation de l'espace employé : 7 rubriques au lieu d'une vingtaine de liens.
/// Les pages d'une rubrique s'affichent en onglets en haut du contenu.
/// </summary>
public static class Navigation
{
    private const string G = Roles.Gerant, S = Roles.Serveur, C = Roles.Cuisinier, K = Roles.Caissier;

    public static readonly NavRubrique[] Rubriques =
    {
        new("Accueil", "house", new[]
        {
            new NavPage("Tableau de bord", "layout-dashboard", "Home", "Index", Roles.TousLesEmployes),
            new NavPage("Mon espace", "circle-user", "MonEspace", "Index", Roles.TousLesEmployes)
        }),
        new("Service", "concierge-bell", new[]
        {
            new NavPage("Commandes", "receipt", "Commandes", "Index", $"{G},{S},{C},{K}", new[] { "Index", "Details", "CreerSurPlace", "Emporter" }),
            new NavPage("Cuisine", "chef-hat", "Cuisine", "Index", $"{G},{S},{C}"),
            new NavPage("Caisse", "wallet", "Ventes", "Caisse", $"{G},{K}", new[] { "Caisse", "Encaisser", "Facture" })
        }),
        new("Salle", "armchair", new[]
        {
            new NavPage("Réservations", "calendar-days", "Reservations", "Index", $"{G},{S}", new[] { "Index", "Confirmer" }),
            new NavPage("Tables", "layout-grid", "Tables", "Index", $"{G},{S}"),
            new NavPage("Clients", "contact", "Clients", "Index", $"{G},{S}")
        }),
        new("Carte", "book-open", new[]
        {
            new NavPage("Plats", "utensils-crossed", "Plats", "Index", G),
            new NavPage("Catégories", "layers", "Categories", "Index", G),
            new NavPage("Promotions", "tag", "Promotions", "Index", G),
            new NavPage("Coupons", "ticket-percent", "Coupons", "Index", G)
        }),
        new("Stock", "package", new[]
        {
            new NavPage("Ingrédients", "carrot", "Ingredients", "Index", $"{G},{C}"),
            new NavPage("Approvisionnements", "truck", "Approvisionnements", "Index", G),
            new NavPage("Fournisseurs", "store", "Fournisseurs", "Index", G)
        }),
        new("Équipe", "users", new[]
        {
            new NavPage("Employés", "id-card", "Employes", "Index", G),
            new NavPage("Planning", "calendar-clock", "Planning", "Index", G),
            new NavPage("Tâches", "list-checks", "Taches", "Index", G),
            new NavPage("Rôles", "shield-check", "Roles", "Index", G)
        }),
        new("Ventes", "trending-up", new[]
        {
            new NavPage("Historique", "chart-line", "Ventes", "Index", G, new[] { "Index" })
        })
    };

    public static (string? Controleur, string? Action) PageCourante(RouteData route) =>
        (route.Values["controller"]?.ToString(), route.Values["action"]?.ToString());

    public static NavRubrique? RubriqueCourante(RouteData route)
    {
        var (controleur, action) = PageCourante(route);
        return Rubriques.FirstOrDefault(r => r.Pages.Any(p => p.EstActive(controleur, action)));
    }
}
