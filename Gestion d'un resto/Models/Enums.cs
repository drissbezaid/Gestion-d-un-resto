using System.ComponentModel.DataAnnotations;

namespace Gestion_d_un_resto.Models;

public enum StatutTable
{
    [Display(Name = "Libre")] Libre,
    [Display(Name = "Réservée")] Reservee,
    [Display(Name = "Occupée")] Occupee
}

public enum StatutReservation
{
    [Display(Name = "En attente")] EnAttente,
    [Display(Name = "Confirmée")] Confirmee,
    [Display(Name = "Annulée")] Annulee,
    [Display(Name = "Honorée")] Honoree
}

public enum StatutCommande
{
    [Display(Name = "En attente")] EnAttente,
    [Display(Name = "En préparation")] EnPreparation,
    [Display(Name = "Prête")] Prete,
    [Display(Name = "Servie")] Servie,
    [Display(Name = "Retirée")] Retiree,
    [Display(Name = "Annulée")] Annulee
}

public enum TypePersonnalisation
{
    [Display(Name = "Ajout")] Ajout,
    [Display(Name = "Retrait")] Retrait
}

public enum Unite
{
    [Display(Name = "kg")] Kg,
    [Display(Name = "g")] G,
    [Display(Name = "L")] L,
    [Display(Name = "mL")] Ml,
    [Display(Name = "pièce(s)")] Piece
}

public enum TypePromotion
{
    [Display(Name = "Pourcentage (%)")] Pourcentage,
    [Display(Name = "Montant fixe (DH)")] MontantFixe
}

public enum ModePaiement
{
    [Display(Name = "Espèces")] Especes,
    [Display(Name = "Carte bancaire")] CarteBancaire,
    [Display(Name = "Paiement mobile")] PaiementMobile
}

public enum OrigineCoupon
{
    [Display(Name = "Créé par le gérant")] Manuel,
    [Display(Name = "Carte de fidélité")] Fidelite
}

public enum StatutTache
{
    [Display(Name = "À faire")] AFaire,
    [Display(Name = "En cours")] EnCours,
    [Display(Name = "Terminée")] Terminee
}

/// <summary>Libellés des rôles utilisés pour l'autorisation ([Authorize(Roles = ...)]).</summary>
public static class Roles
{
    public const string Gerant = "Gerant";
    public const string Serveur = "Serveur";
    public const string Cuisinier = "Cuisinier";
    public const string Caissier = "Caissier";

    public const string TousLesEmployes = Gerant + "," + Serveur + "," + Cuisinier + "," + Caissier;
    public static readonly string[] RolesSysteme = { Gerant, Serveur, Cuisinier, Caissier };
}
