using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.ViewModels;

// ======================= Authentification =======================
public class LoginViewModel
{
    [Required(ErrorMessage = "Le login est obligatoire.")]
    public string Login { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le mot de passe est obligatoire."), DataType(DataType.Password), Display(Name = "Mot de passe")]
    public string MotDePasse { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class VerificationCodeViewModel
{
    [Required(ErrorMessage = "Saisissez le code reçu par email."),
     RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Le code contient 6 chiffres."),
     Display(Name = "Code de vérification")]
    public string Code { get; set; } = string.Empty;

    [ValidateNever] public string EmailMasque { get; set; } = string.Empty;
}

// ======================= Tableau de bord =======================
public class DashboardViewModel
{
    public int CommandesEnCours { get; set; }
    public int ReservationsDuJour { get; set; }
    public decimal ChiffreAffairesDuJour { get; set; }
    public int TablesLibres { get; set; }
    public List<Ingredient> AlertesStock { get; set; } = new();
    public List<Tache> MesTaches { get; set; } = new();
}

// ======================= Réservations =======================
public class ReservationFormViewModel
{
    [Required(ErrorMessage = "Le nom est obligatoire."), StringLength(50)]
    public string Nom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le prénom est obligatoire."), StringLength(50), Display(Name = "Prénom")]
    public string Prenom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le téléphone est obligatoire."), Phone, StringLength(20), Display(Name = "Téléphone")]
    public string Telephone { get; set; } = string.Empty;

    [EmailAddress, StringLength(100)]
    public string? Email { get; set; }

    [Display(Name = "Date et heure")]
    public DateTime DateHeure { get; set; } = DateTime.Today.AddDays(1).AddHours(20);

    [Range(1, 50, ErrorMessage = "Entre 1 et 50 personnes."), Display(Name = "Nombre de personnes")]
    public int NbPersonnes { get; set; } = 2;
}

public class AnnulationReservationViewModel
{
    [Required(ErrorMessage = "Le numéro est obligatoire."), Display(Name = "Numéro de réservation")]
    public int? NumeroReservation { get; set; }

    [Required(ErrorMessage = "Le téléphone est obligatoire."), Display(Name = "Téléphone utilisé lors de la réservation")]
    public string Telephone { get; set; } = string.Empty;
}

public class ConfirmerReservationViewModel
{
    public Reservation Reservation { get; set; } = null!;
    public List<Table> TablesDisponibles { get; set; } = new();
}

// ======================= Commandes =======================
public class CommandeFormViewModel : IValidatableObject
{
    public bool SurPlace { get; set; }

    [Display(Name = "Table")]
    public int? TableId { get; set; }

    [Range(1, 50), Display(Name = "Nombre de couverts")]
    public int NbCouverts { get; set; } = 1;

    [Display(Name = "Heure de retrait")]
    public DateTime? HeureRetraitPrevue { get; set; }

    [StringLength(50)] public string? Nom { get; set; }
    [StringLength(50), Display(Name = "Prénom")] public string? Prenom { get; set; }
    [Phone, StringLength(20), Display(Name = "Téléphone")] public string? Telephone { get; set; }
    [EmailAddress, StringLength(100)] public string? Email { get; set; }

    public List<LignePanierViewModel> Lignes { get; set; } = new();

    [ValidateNever] public List<SelectListItem> Tables { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Lignes.Any(l => l.Quantite > 0))
            yield return new ValidationResult("Choisissez au moins un plat.");

        if (SurPlace)
        {
            if (TableId == null)
                yield return new ValidationResult("Choisissez une table.", new[] { nameof(TableId) });
        }
        else
        {
            if (HeureRetraitPrevue == null || HeureRetraitPrevue <= DateTime.Now)
                yield return new ValidationResult("L'heure de retrait doit être dans le futur.", new[] { nameof(HeureRetraitPrevue) });
            if (string.IsNullOrWhiteSpace(Nom) || string.IsNullOrWhiteSpace(Prenom) || string.IsNullOrWhiteSpace(Telephone))
                yield return new ValidationResult("Nom, prénom et téléphone sont obligatoires pour une commande à emporter.");
        }
    }
}

public class LignePanierViewModel
{
    public int PlatId { get; set; }

    [Range(0, 100)]
    public int Quantite { get; set; }

    [StringLength(200)]
    public string? Commentaire { get; set; }

    /// <summary>Ingrédients de la recette que le client ne veut pas.</summary>
    public List<int> IngredientsRetires { get; set; } = new();

    /// <summary>Ingrédients ajoutés en supplément (payants).</summary>
    public List<int> SupplementsAjoutes { get; set; } = new();

    // Affichage uniquement
    [ValidateNever] public string PlatNom { get; set; } = string.Empty;
    [ValidateNever] public string Categorie { get; set; } = string.Empty;
    [ValidateNever] public decimal Prix { get; set; }
    [ValidateNever] public decimal PrixPromo { get; set; }
    [ValidateNever] public List<SelectListItem> IngredientsRecette { get; set; } = new();
    [ValidateNever] public List<SelectListItem> Supplements { get; set; } = new();
    [ValidateNever] public Dictionary<string, decimal> PrixSupplements { get; set; } = new();
    [ValidateNever] public string? Description { get; set; }
    [ValidateNever] public string Image { get; set; } = Plat.ImageParDefaut;
}

public class PersonnalisationFormViewModel
{
    public int LigneCommandeId { get; set; }

    public TypePersonnalisation Type { get; set; }

    [Display(Name = "Ingrédient")]
    public int IngredientId { get; set; }

    [Range(0, 100000), Display(Name = "Quantité ajoutée")]
    public decimal Quantite { get; set; }

    [Range(0, 10000), Display(Name = "Supplément (DH)")]
    public decimal SupplementPrix { get; set; }
}

// ======================= Ventes =======================
public class EncaissementViewModel
{
    public int CommandeId { get; set; }

    [ValidateNever] public Commande Commande { get; set; } = null!;

    [Range(0, 1000000), Display(Name = "Remise exceptionnelle (DH)")]
    public decimal RemiseExceptionnelle { get; set; }

    [Display(Name = "Mode de paiement")]
    public ModePaiement ModePaiement { get; set; }

    [Range(0, 100), Display(Name = "Taux de TVA (%)")]
    public decimal TauxTVA { get; set; } = 10;

    [StringLength(20), Display(Name = "Code coupon")]
    public string? CodeCoupon { get; set; }

    // Pour rattacher un client (carte de fidélité) à une commande anonyme
    [Phone, StringLength(20), Display(Name = "Téléphone du client")]
    public string? TelephoneClient { get; set; }
    [StringLength(50), Display(Name = "Nom")] public string? NomClient { get; set; }
    [StringLength(50), Display(Name = "Prénom")] public string? PrenomClient { get; set; }

    [ValidateNever] public Gestion_d_un_resto.Services.CarteFidelite? Carte { get; set; }
}

public class CaisseViewModel
{
    public List<Commande> AEncaisser { get; set; } = new();
    public List<Vente> VentesDuJour { get; set; } = new();
    public decimal TotalDuJour => VentesDuJour.Sum(v => v.MontantNet);
}

public class HistoriqueVentesViewModel
{
    [DataType(DataType.Date)] public DateTime Du { get; set; }
    [DataType(DataType.Date)] public DateTime Au { get; set; }
    public List<Vente> Ventes { get; set; } = new();
    public decimal Total => Ventes.Sum(v => v.MontantNet);
}

// ======================= Personnel =======================
public class EmployeFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire."), StringLength(50)]
    public string Nom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le prénom est obligatoire."), StringLength(50), Display(Name = "Prénom")]
    public string Prenom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le téléphone est obligatoire."), Phone, StringLength(20), Display(Name = "Téléphone")]
    public string Telephone { get; set; } = string.Empty;

    /// <summary>Obligatoire : le code de connexion y est envoyé.</summary>
    [Required(ErrorMessage = "L'email est obligatoire : le code de connexion y est envoyé."), EmailAddress, StringLength(100)]
    public string? Email { get; set; }

    [DataType(DataType.Date), Display(Name = "Date d'embauche")]
    public DateTime DateEmbauche { get; set; } = DateTime.Today;

    [Range(0, 1000000)]
    public decimal Salaire { get; set; }

    [Required(ErrorMessage = "Le login est obligatoire."), StringLength(50)]
    public string Login { get; set; } = string.Empty;

    /// <summary>Obligatoire à la création ; laisser vide en modification pour garder l'ancien.</summary>
    [DataType(DataType.Password), StringLength(100, MinimumLength = 6, ErrorMessage = "6 caractères minimum."), Display(Name = "Mot de passe")]
    public string? MotDePasse { get; set; }

    [Display(Name = "Rôle")]
    public int RoleId { get; set; }
}

public class PlanningViewModel
{
    public DateTime DebutSemaine { get; set; }
    public List<Employe> Employes { get; set; } = new();
    public List<CreneauHoraire> Creneaux { get; set; } = new();
    public IEnumerable<DateTime> Jours => Enumerable.Range(0, 7).Select(i => DebutSemaine.AddDays(i));
}

public class MonEspaceViewModel
{
    public Employe Employe { get; set; } = null!;
    public List<CreneauHoraire> Planning { get; set; } = new();
    public List<Tache> Taches { get; set; } = new();
}
