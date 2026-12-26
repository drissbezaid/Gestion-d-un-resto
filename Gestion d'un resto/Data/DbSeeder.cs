using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Data;

/// <summary>Remplit la base avec des données de départ si elle est vide.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(RestaurantContext db, IPasswordHasher<Employe> hasher)
    {
        // ----- Rôles -----
        if (!await db.Roles.AnyAsync())
        {
            db.Roles.AddRange(
                new Role { Libelle = Roles.Gerant, Description = "Gère le menu, les stocks, les ventes et le personnel" },
                new Role { Libelle = Roles.Serveur, Description = "Prend les commandes et gère les réservations" },
                new Role { Libelle = Roles.Cuisinier, Description = "Prépare les commandes" },
                new Role { Libelle = Roles.Caissier, Description = "Encaisse les commandes" });
            await db.SaveChangesAsync();
        }

        // ----- Un compte par rôle (créé s'il n'existe pas encore, même sur une base existante) -----
        var comptes = new[]
        {
            (Login: "admin",     MotDePasse: "Admin123!",     Role: Roles.Gerant,    Prenom: "Gérant",    Telephone: "0600000000", Salaire: 10000m),
            (Login: "serveur",   MotDePasse: "Serveur123!",   Role: Roles.Serveur,   Prenom: "Serveur",   Telephone: "0600000001", Salaire: 4000m),
            (Login: "cuisinier", MotDePasse: "Cuisinier123!", Role: Roles.Cuisinier, Prenom: "Cuisinier", Telephone: "0600000002", Salaire: 5000m),
            (Login: "caissier",  MotDePasse: "Caissier123!",  Role: Roles.Caissier,  Prenom: "Caissier",  Telephone: "0600000003", Salaire: 4000m),
        };
        foreach (var c in comptes)
        {
            if (await db.Employes.AnyAsync(e => e.Login == c.Login)) continue;

            var role = await db.Roles.FirstAsync(r => r.Libelle == c.Role);
            var employe = new Employe
            {
                Nom = "Démo",
                Prenom = c.Prenom,
                Telephone = c.Telephone,
                Email = $"{c.Login}@lesdeuxb.ma",
                DateEmbauche = DateTime.Today,
                Salaire = c.Salaire,
                Login = c.Login,
                RoleId = role.Id
            };
            employe.DefinirMotDePasse(c.MotDePasse, hasher);
            db.Employes.Add(employe);
        }
        await db.SaveChangesAsync();

        // ----- Code promo de bienvenue -----
        if (!await db.Coupons.AnyAsync())
        {
            db.Coupons.Add(new Coupon
            {
                Code = "BIENVENUE",
                Type = TypePromotion.Pourcentage,
                Valeur = 10,
                DateCreation = DateTime.Now,
                DateExpiration = DateTime.Today.AddYears(1),
                Origine = OrigineCoupon.Manuel
            });
            await db.SaveChangesAsync();
        }

        // ----- Tables -----
        if (!await db.Tables.AnyAsync())
        {
            for (var i = 1; i <= 8; i++)
                db.Tables.Add(new Table { Numero = i, Capacite = i <= 4 ? 2 : 4 });
            db.Tables.Add(new Table { Numero = 9, Capacite = 8 });
            await db.SaveChangesAsync();
        }

        // ----- Menu de démonstration -----
        if (!await db.Categories.AnyAsync())
        {
            var entrees = new Categorie { Libelle = "Entrées" };
            var plats = new Categorie { Libelle = "Plats" };
            var desserts = new Categorie { Libelle = "Desserts" };
            var boissons = new Categorie { Libelle = "Boissons" };
            db.Categories.AddRange(entrees, plats, desserts, boissons);

            var poulet = new Ingredient { Nom = "Poulet", Unite = Unite.Kg, QuantiteEnStock = 10, SeuilAlerte = 2, PrixSupplement = 15, QuantiteSupplement = 0.1m };
            var olives = new Ingredient { Nom = "Olives", Unite = Unite.Kg, QuantiteEnStock = 3, SeuilAlerte = 0.5m, PrixSupplement = 5, QuantiteSupplement = 0.03m };
            var citron = new Ingredient { Nom = "Citron confit", Unite = Unite.Piece, QuantiteEnStock = 40, SeuilAlerte = 10 };
            var tomate = new Ingredient { Nom = "Tomate", Unite = Unite.Kg, QuantiteEnStock = 8, SeuilAlerte = 2 };
            var oignon = new Ingredient { Nom = "Oignon", Unite = Unite.Kg, QuantiteEnStock = 6, SeuilAlerte = 1 };
            var pate = new Ingredient { Nom = "Pâte à pizza", Unite = Unite.Piece, QuantiteEnStock = 30, SeuilAlerte = 5 };
            var mozzarella = new Ingredient { Nom = "Mozzarella", Unite = Unite.Kg, QuantiteEnStock = 4, SeuilAlerte = 1, PrixSupplement = 10, QuantiteSupplement = 0.05m };
            var orange = new Ingredient { Nom = "Orange", Unite = Unite.Kg, QuantiteEnStock = 15, SeuilAlerte = 3 };
            var lait = new Ingredient { Nom = "Lait", Unite = Unite.L, QuantiteEnStock = 10, SeuilAlerte = 2 };
            var sucre = new Ingredient { Nom = "Sucre", Unite = Unite.Kg, QuantiteEnStock = 5, SeuilAlerte = 1 };
            db.Ingredients.AddRange(poulet, olives, citron, tomate, oignon, pate, mozzarella, orange, lait, sucre);

            var tajine = new Plat { Nom = "Tajine poulet citron", Description = "Poulet, olives et citron confit", Prix = 80, Categorie = plats };
            tajine.LignesRecette.Add(new LigneRecette { Ingredient = poulet, QuantiteNecessaire = 0.3m });
            tajine.LignesRecette.Add(new LigneRecette { Ingredient = olives, QuantiteNecessaire = 0.05m });
            tajine.LignesRecette.Add(new LigneRecette { Ingredient = citron, QuantiteNecessaire = 1 });
            tajine.LignesRecette.Add(new LigneRecette { Ingredient = oignon, QuantiteNecessaire = 0.1m });

            var pizza = new Plat { Nom = "Pizza margherita", Description = "Tomate, mozzarella", Prix = 60, Categorie = plats };
            pizza.LignesRecette.Add(new LigneRecette { Ingredient = pate, QuantiteNecessaire = 1 });
            pizza.LignesRecette.Add(new LigneRecette { Ingredient = tomate, QuantiteNecessaire = 0.15m });
            pizza.LignesRecette.Add(new LigneRecette { Ingredient = mozzarella, QuantiteNecessaire = 0.125m });

            var salade = new Plat { Nom = "Salade marocaine", Description = "Tomate, oignon", Prix = 30, Categorie = entrees };
            salade.LignesRecette.Add(new LigneRecette { Ingredient = tomate, QuantiteNecessaire = 0.2m });
            salade.LignesRecette.Add(new LigneRecette { Ingredient = oignon, QuantiteNecessaire = 0.05m });

            var flan = new Plat { Nom = "Flan maison", Prix = 25, Categorie = desserts };
            flan.LignesRecette.Add(new LigneRecette { Ingredient = lait, QuantiteNecessaire = 0.15m });
            flan.LignesRecette.Add(new LigneRecette { Ingredient = sucre, QuantiteNecessaire = 0.03m });

            var jus = new Plat { Nom = "Jus d'orange pressé", Prix = 15, Categorie = boissons };
            jus.LignesRecette.Add(new LigneRecette { Ingredient = orange, QuantiteNecessaire = 0.4m });

            db.Plats.AddRange(tajine, pizza, salade, flan, jus);

            db.Fournisseurs.Add(new Fournisseur { RaisonSociale = "Marché de gros Casablanca", Telephone = "0522000000" });
            await db.SaveChangesAsync();
        }
    }
}
