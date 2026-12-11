using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Services;

/// <summary>
/// Calcule et décrémente le stock consommé par une commande, à partir des recettes
/// (LigneRecette) et des personnalisations (retrait = ingrédient non consommé, ajout = consommation en plus).
/// </summary>
public static class StockService
{
    /// <summary>
    /// La commande doit être chargée avec :
    /// Lignes → Plat → LignesRecette → Ingredient, et Lignes → Personnalisations → Ingredient.
    /// </summary>
    public static Dictionary<int, (Ingredient Ingredient, decimal Quantite)> CalculerBesoins(Commande commande)
    {
        var besoins = new Dictionary<int, (Ingredient Ingredient, decimal Quantite)>();

        void Ajouter(Ingredient ingredient, decimal quantite)
        {
            if (quantite <= 0) return;
            besoins[ingredient.Id] = besoins.TryGetValue(ingredient.Id, out var existant)
                ? (ingredient, existant.Quantite + quantite)
                : (ingredient, quantite);
        }

        foreach (var ligne in commande.Lignes)
        {
            var retires = ligne.Personnalisations
                .Where(p => p.Type == TypePersonnalisation.Retrait)
                .Select(p => p.IngredientId)
                .ToHashSet();

            foreach (var lr in ligne.Plat!.LignesRecette)
            {
                if (retires.Contains(lr.IngredientId)) continue;
                Ajouter(lr.Ingredient!, lr.QuantiteNecessaire * ligne.Quantite);
            }

            foreach (var p in ligne.Personnalisations.Where(p => p.Type == TypePersonnalisation.Ajout))
                Ajouter(p.Ingredient!, p.Quantite * ligne.Quantite);
        }

        return besoins;
    }

    /// <summary>Vérifie tout le stock puis le décrémente. Lève une exception si un ingrédient manque.</summary>
    public static void ConsommerPourCommande(Commande commande)
    {
        var besoins = CalculerBesoins(commande);

        var manquants = besoins.Values
            .Where(b => b.Ingredient.QuantiteEnStock < b.Quantite)
            .Select(b => b.Ingredient.Nom)
            .ToList();
        if (manquants.Count > 0)
            throw new InvalidOperationException("Stock insuffisant pour : " + string.Join(", ", manquants) + ".");

        foreach (var (ingredient, quantite) in besoins.Values)
            ingredient.Consommer(quantite);
    }
}
