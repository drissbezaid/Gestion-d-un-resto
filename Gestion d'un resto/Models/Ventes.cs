using System.ComponentModel.DataAnnotations;

namespace Gestion_d_un_resto.Models;

public class Promotion : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le libellé est obligatoire."), StringLength(100), Display(Name = "Libellé")]
    public string Libelle { get; set; } = string.Empty;

    public TypePromotion Type { get; set; }

    [Range(0.01, 100000, ErrorMessage = "La valeur doit être positive.")]
    public decimal Valeur { get; set; }

    [DataType(DataType.Date), Display(Name = "Date de début")]
    public DateTime DateDebut { get; set; } = DateTime.Today;

    [DataType(DataType.Date), Display(Name = "Date de fin")]
    public DateTime DateFin { get; set; } = DateTime.Today.AddDays(7);

    public ICollection<Plat> Plats { get; set; } = new List<Plat>();
    public ICollection<LigneCommande> LignesCommande { get; set; } = new List<LigneCommande>();

    public bool EstValide(DateTime date) => date.Date >= DateDebut.Date && date.Date <= DateFin.Date;

    public decimal CalculerRemise(decimal montant) => Type == TypePromotion.Pourcentage
        ? Math.Round(montant * Valeur / 100m, 2)
        : Math.Min(Valeur, montant);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DateFin.Date < DateDebut.Date)
            yield return new ValidationResult("La date de fin doit être postérieure à la date de début.", new[] { nameof(DateFin) });
        if (Type == TypePromotion.Pourcentage && Valeur > 100)
            yield return new ValidationResult("Un pourcentage ne peut pas dépasser 100.", new[] { nameof(Valeur) });
    }
}

/// <summary>
/// Code de réduction utilisable une seule fois à l'encaissement.
/// Créé par le gérant (code promo) ou gagné automatiquement avec la carte de fidélité.
/// </summary>
public class Coupon : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le code est obligatoire."), StringLength(20, MinimumLength = 4)]
    public string Code { get; set; } = string.Empty;

    public TypePromotion Type { get; set; } = TypePromotion.MontantFixe;

    [Range(0.01, 100000, ErrorMessage = "La valeur doit être positive.")]
    public decimal Valeur { get; set; }

    [Display(Name = "Créé le")]
    public DateTime DateCreation { get; set; } = DateTime.Now;

    [DataType(DataType.Date), Display(Name = "Valable jusqu'au")]
    public DateTime DateExpiration { get; set; } = DateTime.Today.AddDays(30);

    public OrigineCoupon Origine { get; set; } = OrigineCoupon.Manuel;

    /// <summary>Client à qui le coupon est réservé (null = utilisable par tout le monde).</summary>
    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    /// <summary>Vente sur laquelle le coupon a été utilisé (null = pas encore utilisé).</summary>
    public Vente? Vente { get; set; }

    public bool EstUtilise => Vente != null;
    public bool EstExpire(DateTime date) => date.Date > DateExpiration.Date;

    public string Libelle => Type == TypePromotion.Pourcentage ? $"-{Valeur:0.##} %" : $"-{Valeur:0.##} DH";

    /// <summary>Vente doit être chargé. Renvoie null si le coupon est utilisable, sinon la raison du refus.</summary>
    public string? VerifierUtilisable(int? clientId, DateTime date)
    {
        if (EstUtilise) return "Ce coupon a déjà été utilisé.";
        if (EstExpire(date)) return $"Ce coupon a expiré le {DateExpiration:dd/MM/yyyy}.";
        if (ClientId != null && ClientId != clientId) return "Ce coupon est réservé à un autre client.";
        return null;
    }

    public decimal CalculerRemise(decimal montant) => Type == TypePromotion.Pourcentage
        ? Math.Round(montant * Valeur / 100m, 2)
        : Math.Min(Valeur, montant);

    /// <summary>Génère un code lisible (sans 0/O ni 1/I pour éviter les confusions).</summary>
    public static string GenererCode(string prefixe)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var suffixe = new string(Enumerable.Range(0, 6)
            .Select(_ => alphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(alphabet.Length)])
            .ToArray());
        return $"{prefixe}-{suffixe}";
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Type == TypePromotion.Pourcentage && Valeur > 100)
            yield return new ValidationResult("Un pourcentage ne peut pas dépasser 100.", new[] { nameof(Valeur) });
    }
}

public class Vente
{
    public int Id { get; set; }

    public DateTime DateHeure { get; set; } = DateTime.Now;

    [Display(Name = "Montant brut")]
    public decimal MontantBrut { get; set; }

    [Display(Name = "Remise exceptionnelle")]
    public decimal RemiseExceptionnelle { get; set; }

    /// <summary>Réduction apportée par le coupon (0 sans coupon).</summary>
    [Display(Name = "Remise coupon")]
    public decimal RemiseCoupon { get; set; }

    public int? CouponId { get; set; }
    public Coupon? Coupon { get; set; }

    [Display(Name = "Montant net")]
    public decimal MontantNet { get; set; }

    [Display(Name = "Mode de paiement")]
    public ModePaiement ModePaiement { get; set; }

    public int CommandeId { get; set; }
    public Commande? Commande { get; set; }

    /// <summary>Caissier qui a encaissé.</summary>
    public int EmployeId { get; set; }
    public Employe? Employe { get; set; }

    public Facture? Facture { get; set; }

    public decimal CalculerMontantNet() => Math.Max(0, MontantBrut - RemiseExceptionnelle - RemiseCoupon);

    /// <summary>Applique un coupon sur le montant restant après la remise exceptionnelle.</summary>
    public void AppliquerCoupon(Coupon coupon)
    {
        Coupon = coupon;
        CouponId = coupon.Id;
        RemiseCoupon = coupon.CalculerRemise(Math.Max(0, MontantBrut - RemiseExceptionnelle));
    }

    public Facture GenererFacture(decimal tauxTva)
    {
        MontantNet = CalculerMontantNet();
        var facture = new Facture
        {
            Numero = $"FAC-{DateHeure:yyyyMMdd}-{CommandeId:D6}",
            DateEmission = DateTime.Now,
            TauxTVA = tauxTva,
            MontantTTC = MontantNet,
            MontantHT = Math.Round(MontantNet / (1 + tauxTva / 100m), 2),
            Vente = this
        };
        Facture = facture;
        return facture;
    }
}

public class Facture
{
    public int Id { get; set; }

    [Required, StringLength(30), Display(Name = "Numéro")]
    public string Numero { get; set; } = string.Empty;

    [Display(Name = "Date d'émission")]
    public DateTime DateEmission { get; set; } = DateTime.Now;

    [Display(Name = "Montant HT")]
    public decimal MontantHT { get; set; }

    [Display(Name = "Taux de TVA (%)")]
    public decimal TauxTVA { get; set; }

    [Display(Name = "Montant TTC")]
    public decimal MontantTTC { get; set; }

    public int VenteId { get; set; }
    public Vente? Vente { get; set; }

    public decimal MontantTVA => MontantTTC - MontantHT;

    public decimal CalculerTTC() => MontantHT + MontantTVA;
}
