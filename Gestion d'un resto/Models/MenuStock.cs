using System.ComponentModel.DataAnnotations;

namespace Gestion_d_un_resto.Models;

public class Categorie
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le libellé est obligatoire."), StringLength(50), Display(Name = "Libellé")]
    public string Libelle { get; set; } = string.Empty;

    public ICollection<Plat> Plats { get; set; } = new List<Plat>();
}

public class Plat
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire."), StringLength(100)]
    public string Nom { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(0.01, 10000, ErrorMessage = "Le prix doit être compris entre 0,01 et 10 000 DH."), Display(Name = "Prix (DH)")]
    public decimal Prix { get; set; }

    [Display(Name = "Actif (affiché au menu)")]
    public bool Actif { get; set; } = true;

    /// <summary>Photo du plat : adresse web ou fichier envoyé (/uploads/plats/…).</summary>
    [StringLength(500), Display(Name = "Photo (adresse web)")]
    public string? ImageUrl { get; set; }

    public const string ImageParDefaut = "/images/plat-defaut.svg";
    public string ImageAffichee => string.IsNullOrWhiteSpace(ImageUrl) ? ImageParDefaut : ImageUrl;

    /// <summary>Adresse d'une photo libre de droits de Wikimedia Commons (vignette redimensionnée).</summary>
    public static string PhotoCommons(string nomFichier, int largeur = 800) =>
        $"https://commons.wikimedia.org/wiki/Special:FilePath/{Uri.EscapeDataString(nomFichier)}?width={largeur}";

    [Display(Name = "Catégorie")]
    public int CategorieId { get; set; }
    public Categorie? Categorie { get; set; }

    public ICollection<LigneRecette> LignesRecette { get; set; } = new List<LigneRecette>();
    public ICollection<LigneCommande> LignesCommande { get; set; } = new List<LigneCommande>();
    public ICollection<Promotion> Promotions { get; set; } = new List<Promotion>();

    /// <summary>Nécessite LignesRecette + Ingredient chargés. Un plat sans recette n'est pas disponible.</summary>
    public bool EstDisponible() =>
        Actif
        && LignesRecette.Count > 0
        && LignesRecette.All(lr => lr.Ingredient != null && lr.Ingredient.QuantiteEnStock >= lr.QuantiteNecessaire);

    /// <summary>Nécessite Promotions chargé.</summary>
    public Promotion? MeilleurePromotion(DateTime date) =>
        Promotions.Where(p => p.EstValide(date))
                  .OrderByDescending(p => p.CalculerRemise(Prix))
                  .FirstOrDefault();

    public decimal PrixApresPromotion(DateTime date)
    {
        var promotion = MeilleurePromotion(date);
        return promotion == null ? Prix : Prix - promotion.CalculerRemise(Prix);
    }
}

/// <summary>Classe-association Plat / Ingredient : quantité d'ingrédient nécessaire pour un plat.</summary>
public class LigneRecette
{
    public int PlatId { get; set; }
    public Plat? Plat { get; set; }

    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }

    [Range(0.001, 100000), Display(Name = "Quantité nécessaire")]
    public decimal QuantiteNecessaire { get; set; }
}

public class Ingredient
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire."), StringLength(100)]
    public string Nom { get; set; } = string.Empty;

    [Display(Name = "Unité")]
    public Unite Unite { get; set; }

    [Range(0, 1000000), Display(Name = "Quantité en stock")]
    public decimal QuantiteEnStock { get; set; }

    [Range(0, 1000000), Display(Name = "Seuil d'alerte")]
    public decimal SeuilAlerte { get; set; }

    /// <summary>Prix facturé quand le client ajoute cet ingrédient en supplément (vide = pas proposé en supplément).</summary>
    [Range(0, 10000), Display(Name = "Prix du supplément (DH)")]
    public decimal? PrixSupplement { get; set; }

    /// <summary>Quantité d'ingrédient consommée par supplément (ex. 0,05 kg de mozzarella).</summary>
    [Range(0, 100000), Display(Name = "Quantité par supplément")]
    public decimal? QuantiteSupplement { get; set; }

    public ICollection<LigneRecette> LignesRecette { get; set; } = new List<LigneRecette>();
    public ICollection<Approvisionnement> Approvisionnements { get; set; } = new List<Approvisionnement>();
    public ICollection<Personnalisation> Personnalisations { get; set; } = new List<Personnalisation>();

    public bool EstSousSeuil() => QuantiteEnStock <= SeuilAlerte;

    /// <summary>Proposé en supplément au client : prix et quantité définis, et assez de stock pour une portion.</summary>
    public bool EstSupplementDisponible() =>
        PrixSupplement.HasValue && QuantiteSupplement is > 0 && QuantiteEnStock >= QuantiteSupplement.Value;

    public void Approvisionner(decimal quantite)
    {
        if (quantite <= 0) throw new InvalidOperationException("La quantité doit être positive.");
        QuantiteEnStock += quantite;
    }

    public void Consommer(decimal quantite)
    {
        if (quantite < 0) throw new InvalidOperationException("La quantité ne peut pas être négative.");
        if (quantite > QuantiteEnStock) throw new InvalidOperationException($"Stock insuffisant pour {Nom}.");
        QuantiteEnStock -= quantite;
    }
}

public class Fournisseur
{
    public int Id { get; set; }

    [Required(ErrorMessage = "La raison sociale est obligatoire."), StringLength(100), Display(Name = "Raison sociale")]
    public string RaisonSociale { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le téléphone est obligatoire."), Phone, StringLength(20), Display(Name = "Téléphone")]
    public string Telephone { get; set; } = string.Empty;

    [EmailAddress, StringLength(100)]
    public string? Email { get; set; }

    public ICollection<Approvisionnement> Approvisionnements { get; set; } = new List<Approvisionnement>();
}

public class Approvisionnement
{
    public int Id { get; set; }

    public DateTime Date { get; set; } = DateTime.Now;

    [Range(0.001, 1000000, ErrorMessage = "La quantité doit être positive."), Display(Name = "Quantité")]
    public decimal Quantite { get; set; }

    [Range(0, 1000000), Display(Name = "Prix d'achat unitaire (DH)")]
    public decimal PrixAchatUnitaire { get; set; }

    [Display(Name = "Ingrédient")]
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }

    [Display(Name = "Fournisseur")]
    public int FournisseurId { get; set; }
    public Fournisseur? Fournisseur { get; set; }

    public int EmployeId { get; set; }
    public Employe? Employe { get; set; }

    public decimal CoutTotal => Quantite * PrixAchatUnitaire;

    /// <summary>Augmente le stock de l'ingrédient (Ingredient doit être chargé).</summary>
    public void Valider()
    {
        if (Ingredient == null) throw new InvalidOperationException("Ingrédient non chargé.");
        Ingredient.Approvisionner(Quantite);
    }
}
