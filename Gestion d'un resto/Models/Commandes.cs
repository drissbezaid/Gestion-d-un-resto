using System.ComponentModel.DataAnnotations;

namespace Gestion_d_un_resto.Models;

public abstract class Commande
{
    public int Id { get; set; }

    [Display(Name = "Date et heure")]
    public DateTime DateHeure { get; set; } = DateTime.Now;

    public StatutCommande Statut { get; set; } = StatutCommande.EnAttente;

    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    /// <summary>Employé (serveur) qui a pris la commande. Null pour une commande passée en ligne.</summary>
    public int? EmployeId { get; set; }
    public Employe? Employe { get; set; }

    public ICollection<LigneCommande> Lignes { get; set; } = new List<LigneCommande>();

    public Vente? Vente { get; set; }

    /// <summary>Dernier statut avant encaissement : Servie (sur place) ou Retirée (à emporter).</summary>
    public abstract StatutCommande StatutFinal { get; }
    public abstract string TypeLibelle { get; }

    public bool EstModifiable => Statut == StatutCommande.EnAttente;
    public bool EstPayee => Vente != null;

    public decimal CalculerTotal() => Lignes.Sum(l => l.CalculerSousTotal());

    /// <summary>Nécessite que plat.Promotions soit chargé pour appliquer la meilleure promotion.</summary>
    public LigneCommande AjouterLigne(Plat plat, int quantite, DateTime date)
    {
        if (!EstModifiable)
            throw new InvalidOperationException("La commande n'est plus modifiable.");
        if (quantite <= 0)
            throw new InvalidOperationException("La quantité doit être positive.");

        var promotion = plat.MeilleurePromotion(date);
        var ligne = new LigneCommande
        {
            Plat = plat,
            PlatId = plat.Id,
            Quantite = quantite,
            PrixUnitaire = plat.PrixApresPromotion(date),
            Promotion = promotion,
            PromotionId = promotion?.Id
        };
        Lignes.Add(ligne);
        return ligne;
    }

    public void SupprimerLigne(LigneCommande ligne)
    {
        if (!EstModifiable)
            throw new InvalidOperationException("La commande n'est plus modifiable.");
        Lignes.Remove(ligne);
    }

    public bool PeutPasserA(StatutCommande nouveau) => (Statut, nouveau) switch
    {
        (StatutCommande.EnAttente, StatutCommande.EnPreparation) => true,
        (StatutCommande.EnAttente, StatutCommande.Annulee) => true,
        (StatutCommande.EnPreparation, StatutCommande.Prete) => true,
        (StatutCommande.Prete, _) when nouveau == StatutFinal => true,
        _ => false
    };

    public void ChangerStatut(StatutCommande nouveau)
    {
        if (!PeutPasserA(nouveau))
            throw new InvalidOperationException($"Passage impossible de « {Statut} » à « {nouveau} ».");
        if (nouveau == StatutCommande.EnPreparation && Lignes.Count == 0)
            throw new InvalidOperationException("Une commande vide ne peut pas être préparée.");
        Statut = nouveau;
    }
}

public class CommandeSurPlace : Commande
{
    public int TableId { get; set; }
    public Table? Table { get; set; }

    [Range(1, 50), Display(Name = "Nombre de couverts")]
    public int NbCouverts { get; set; } = 1;

    public override StatutCommande StatutFinal => StatutCommande.Servie;
    public override string TypeLibelle => "Sur place";
}

public class CommandeAEmporter : Commande
{
    [Display(Name = "Heure de retrait prévue")]
    public DateTime HeureRetraitPrevue { get; set; }

    public override StatutCommande StatutFinal => StatutCommande.Retiree;
    public override string TypeLibelle => "À emporter";
}

public class LigneCommande
{
    public int Id { get; set; }

    public int CommandeId { get; set; }
    public Commande? Commande { get; set; }

    public int PlatId { get; set; }
    public Plat? Plat { get; set; }

    [Range(1, 100), Display(Name = "Quantité")]
    public int Quantite { get; set; }

    /// <summary>Prix figé au moment de la commande (promotion déjà déduite).</summary>
    [Display(Name = "Prix unitaire")]
    public decimal PrixUnitaire { get; set; }

    [StringLength(200)]
    public string? Commentaire { get; set; }

    public int? PromotionId { get; set; }
    public Promotion? Promotion { get; set; }

    public ICollection<Personnalisation> Personnalisations { get; set; } = new List<Personnalisation>();

    public decimal CalculerSousTotal() =>
        Quantite * (PrixUnitaire + Personnalisations.Sum(p => p.SupplementPrix));
}

public class Personnalisation
{
    public int Id { get; set; }

    public TypePersonnalisation Type { get; set; }

    /// <summary>Quantité d'ingrédient ajoutée par plat (0 pour un retrait).</summary>
    [Range(0, 100000), Display(Name = "Quantité")]
    public decimal Quantite { get; set; }

    /// <summary>Supplément facturé par plat.</summary>
    [Range(0, 10000), Display(Name = "Supplément (DH)")]
    public decimal SupplementPrix { get; set; }

    public int LigneCommandeId { get; set; }
    public LigneCommande? LigneCommande { get; set; }

    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }

    public string Description =>
        Type == TypePersonnalisation.Retrait ? $"Sans {Ingredient?.Nom}" : $"+ {Ingredient?.Nom}";
}
