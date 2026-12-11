using System.Security.Claims;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Helpers;

/// <summary>
/// Qui peut faire avancer une commande, d'après le diagramme de cas d'utilisation :
/// - Cuisinier : « Mettre à jour l'état » côté cuisine (En préparation, Prête)
/// - Serveur   : sert la commande (Servie / Retirée) et peut l'annuler (« Modifier / annuler une commande »)
/// - Caissier  : remet la commande à emporter au client (Retirée)
/// - Gérant    : tout
/// </summary>
public static class DroitsCommande
{
    public static bool PeutChangerStatut(ClaimsPrincipal user, Commande commande, StatutCommande nouveau)
    {
        if (!commande.PeutPasserA(nouveau)) return false;
        if (nouveau == StatutCommande.Annulee && commande.EstPayee) return false;
        if (user.IsInRole(Roles.Gerant)) return true;

        return nouveau switch
        {
            StatutCommande.EnPreparation or StatutCommande.Prete => user.IsInRole(Roles.Cuisinier),
            StatutCommande.Servie => user.IsInRole(Roles.Serveur),
            StatutCommande.Retiree => user.IsInRole(Roles.Serveur) || user.IsInRole(Roles.Caissier),
            StatutCommande.Annulee => user.IsInRole(Roles.Serveur),
            _ => false
        };
    }

    /// <summary>Statuts vers lesquels l'utilisateur peut faire passer la commande (pour afficher les boutons).</summary>
    public static IEnumerable<StatutCommande> StatutsPossibles(ClaimsPrincipal user, Commande commande) =>
        Enum.GetValues<StatutCommande>().Where(s => PeutChangerStatut(user, commande, s));

    /// <summary>Encaisser : caissier ou gérant ; sur place une fois servie, à emporter dès qu'elle n'est pas annulée.</summary>
    public static bool PeutEncaisser(ClaimsPrincipal user, Commande commande) =>
        (user.IsInRole(Roles.Gerant) || user.IsInRole(Roles.Caissier))
        && !commande.EstPayee
        && commande.Statut != StatutCommande.Annulee
        && commande.Lignes.Count > 0
        && (commande is CommandeAEmporter || commande.Statut == StatutCommande.Servie);
}
