using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Data;

/// <summary>Remplit la base avec des données de départ si elle est vide.</summary>
public static class DbSeeder
{
    /// <param name="emailComptesDemo">
    /// Adresse réelle à donner aux comptes de démonstration (secrets utilisateur, clé « ComptesDemo:Email »),
    /// pour recevoir les codes de connexion. Null = rien à changer.
    /// </param>
    public static async Task SeedAsync(RestaurantContext db, IPasswordHasher<Employe> hasher, string? emailComptesDemo = null)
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
                Email = $"{c.Login}@fourchette.ma",
                DateEmbauche = DateTime.Today,
                Salaire = c.Salaire,
                Login = c.Login,
                RoleId = role.Id
            };
            employe.DefinirMotDePasse(c.MotDePasse, hasher);
            db.Employes.Add(employe);
        }
        await db.SaveChangesAsync();

        // ----- Ancien nom du restaurant : adresses email passées en @fourchette.ma -----
        var anciensDomaines = new[] { "@lesdeuxb.ma", "@fourchettebistro.ma" };
        var aRenommer = await db.Employes
            .Where(e => e.Email != null && (e.Email.EndsWith("@lesdeuxb.ma") || e.Email.EndsWith("@fourchettebistro.ma")))
            .ToListAsync();
        foreach (var e in aRenommer)
        {
            var domaine = anciensDomaines.First(d => e.Email!.EndsWith(d));
            e.Email = e.Email![..^domaine.Length] + "@fourchette.ma";
        }
        if (aRenommer.Count > 0) await db.SaveChangesAsync();

        // ----- Adresse réelle pour les comptes de démonstration (reçoit les codes de connexion) -----
        // Seuls les comptes qui ont encore leur adresse de démo (@fourchette.ma) sont modifiés :
        // une adresse changée à la main dans « Employés » n'est jamais écrasée.
        if (!string.IsNullOrWhiteSpace(emailComptesDemo))
        {
            var logins = comptes.Select(c => c.Login).ToList();
            var demos = await db.Employes
                .Where(e => logins.Contains(e.Login) && (e.Email == null || e.Email.EndsWith("@fourchette.ma")))
                .ToListAsync();
            foreach (var e in demos) e.Email = emailComptesDemo.Trim();
            if (demos.Count > 0) await db.SaveChangesAsync();
        }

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

        await SeedMenuAsync(db);

        if (!await db.Fournisseurs.AnyAsync())
        {
            db.Fournisseurs.Add(new Fournisseur { RaisonSociale = "Marché de gros Casablanca", Telephone = "0522000000" });
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Carte du restaurant : ajoute les catégories, ingrédients et plats qui manquent (par leur nom)
    /// et la photo des plats qui n'en ont pas. Ne supprime ni ne modifie rien d'autre.
    /// Photos : Wikimedia Commons (licences libres, voir README).
    /// </summary>
    private static async Task SeedMenuAsync(RestaurantContext db)
    {
        var categories = await db.Categories.ToDictionaryAsync(c => c.Libelle);
        var ingredients = await db.Ingredients.ToDictionaryAsync(i => i.Nom);
        var plats = await db.Plats.ToDictionaryAsync(p => p.Nom);

        Categorie Cat(string libelle)
        {
            if (!categories.TryGetValue(libelle, out var c))
            {
                c = new Categorie { Libelle = libelle };
                db.Categories.Add(c);
                categories[libelle] = c;
            }
            return c;
        }

        Ingredient Ing(string nom, Unite unite, decimal stock, decimal seuil, decimal? prixSupplement = null, decimal? quantiteSupplement = null)
        {
            if (!ingredients.TryGetValue(nom, out var i))
            {
                i = new Ingredient
                {
                    Nom = nom, Unite = unite, QuantiteEnStock = stock, SeuilAlerte = seuil,
                    PrixSupplement = prixSupplement, QuantiteSupplement = quantiteSupplement
                };
                db.Ingredients.Add(i);
                ingredients[nom] = i;
            }
            return i;
        }

        void AjouterPlat(string categorie, string nom, string description, decimal prix, string photo, params (Ingredient Ingredient, decimal Quantite)[] recette)
        {
            if (plats.TryGetValue(nom, out var existant))
            {
                if (string.IsNullOrWhiteSpace(existant.ImageUrl)) existant.ImageUrl = Plat.PhotoCommons(photo);
                if (string.IsNullOrWhiteSpace(existant.Description)) existant.Description = description;
                return;
            }
            var plat = new Plat
            {
                Nom = nom, Description = description, Prix = prix, Actif = true,
                Categorie = Cat(categorie), ImageUrl = Plat.PhotoCommons(photo)
            };
            foreach (var (ingredient, quantite) in recette)
                plat.LignesRecette.Add(new LigneRecette { Ingredient = ingredient, QuantiteNecessaire = quantite });
            db.Plats.Add(plat);
            plats[nom] = plat;
        }

        // ---------- Ingrédients ----------
        var poulet = Ing("Poulet", Unite.Kg, 12, 2, 15, 0.1m);
        var agneau = Ing("Agneau", Unite.Kg, 8, 2);
        var viandeHachee = Ing("Viande hachée", Unite.Kg, 8, 2);
        var poisson = Ing("Poisson frais", Unite.Kg, 6, 1.5m);
        var oeufs = Ing("Œufs", Unite.Piece, 120, 24, 4, 1);
        var olives = Ing("Olives", Unite.Kg, 3, 0.5m, 5, 0.03m);
        var citron = Ing("Citron confit", Unite.Piece, 40, 10);
        var tomate = Ing("Tomate", Unite.Kg, 10, 2);
        var oignon = Ing("Oignon", Unite.Kg, 8, 1.5m);
        var concombre = Ing("Concombre", Unite.Kg, 5, 1);
        var aubergine = Ing("Aubergine", Unite.Kg, 5, 1);
        var legumes = Ing("Légumes de saison", Unite.Kg, 12, 3);
        var pommesDeTerre = Ing("Pommes de terre", Unite.Kg, 15, 3);
        var lentilles = Ing("Lentilles", Unite.Kg, 5, 1);
        var poisChiches = Ing("Pois chiches", Unite.Kg, 5, 1);
        var semoule = Ing("Semoule", Unite.Kg, 10, 2);
        var farine = Ing("Farine", Unite.Kg, 10, 2);
        var brick = Ing("Feuilles de brick", Unite.Piece, 200, 40);
        var fromageFrais = Ing("Fromage frais", Unite.Kg, 3, 0.5m);
        var amandes = Ing("Amandes", Unite.Kg, 4, 1);
        var pate = Ing("Pâte à pizza", Unite.Piece, 30, 5);
        var mozzarella = Ing("Mozzarella", Unite.Kg, 4, 1, 10, 0.05m);
        var painBurger = Ing("Pain burger", Unite.Piece, 40, 10);
        var cheddar = Ing("Cheddar", Unite.Kg, 2, 0.5m, 8, 0.03m);
        var mascarpone = Ing("Mascarpone", Unite.Kg, 3, 0.5m);
        var biscuits = Ing("Biscuits à la cuillère", Unite.Piece, 120, 24);
        var cafe = Ing("Café", Unite.Kg, 2, 0.5m);
        var lait = Ing("Lait", Unite.L, 12, 2);
        var sucre = Ing("Sucre", Unite.Kg, 8, 1);
        var the = Ing("Thé vert", Unite.Kg, 2, 0.3m);
        var menthe = Ing("Menthe fraîche", Unite.Piece, 60, 10);
        var orange = Ing("Orange", Unite.Kg, 20, 4);

        // ---------- Carte ----------
        AjouterPlat("Entrées", "Salade marocaine", "Tomates, concombre et oignon, huile d'olive et coriandre", 30,
            "Tomato cucumber salad.jpg", (tomate, 0.2m), (concombre, 0.1m), (oignon, 0.05m));
        AjouterPlat("Entrées", "Harira", "La soupe traditionnelle : tomates, lentilles, pois chiches et herbes", 25,
            "Harira..JPG", (tomate, 0.15m), (lentilles, 0.05m), (poisChiches, 0.05m), (agneau, 0.05m));
        AjouterPlat("Entrées", "Briouates", "Feuilletés croustillants au fromage frais et aux herbes", 35,
            "Briouat (cropped).jpg", (brick, 4), (fromageFrais, 0.08m));
        AjouterPlat("Entrées", "Zaalouk", "Caviar d'aubergines à la tomate, ail et cumin", 28,
            "Zaalouk-01.JPG", (aubergine, 0.25m), (tomate, 0.1m));

        AjouterPlat("Plats", "Tajine poulet citron", "Poulet fermier, citron confit et olives violettes", 80,
            "Moroccan food-Chicken tagine with preserved lemons and olives-01.jpg", (poulet, 0.3m), (olives, 0.05m), (citron, 1), (oignon, 0.1m));
        AjouterPlat("Plats", "Couscous royal", "Semoule fine, agneau, poulet et sept légumes", 95,
            "Couscous Royal Marocain.JPG", (semoule, 0.2m), (agneau, 0.15m), (poulet, 0.15m), (legumes, 0.3m), (poisChiches, 0.03m));
        AjouterPlat("Plats", "Pastilla au poulet", "Feuilleté sucré-salé au poulet, amandes et cannelle", 90,
            "Pastilla au poulet et sucre glace.jpg", (brick, 6), (poulet, 0.25m), (amandes, 0.05m), (oeufs, 2), (sucre, 0.02m));
        AjouterPlat("Plats", "Tajine kefta aux œufs", "Boulettes de viande épicées, sauce tomate et œufs", 75,
            "Tajine kefta (8348397161).jpg", (viandeHachee, 0.2m), (tomate, 0.2m), (oeufs, 2), (oignon, 0.05m));
        AjouterPlat("Plats", "Brochettes mixtes", "Agneau et poulet grillés au charbon, frites maison", 85,
            "Moroccan kebab.jpg", (agneau, 0.15m), (poulet, 0.15m), (pommesDeTerre, 0.25m));
        AjouterPlat("Plats", "Poisson grillé", "Poisson du jour grillé, légumes de saison", 110,
            "Plated grilled fish.jpg", (poisson, 0.35m), (legumes, 0.2m));
        AjouterPlat("Plats", "Pizza margherita", "Sauce tomate, mozzarella et basilic", 60,
            "Pizza Margherita (14703152728).jpg", (pate, 1), (tomate, 0.15m), (mozzarella, 0.125m));
        AjouterPlat("Plats", "Cheeseburger maison", "Bœuf haché, cheddar fondu, salade, tomate, frites", 70,
            "Cheeseburger (17237580619).jpg", (painBurger, 1), (viandeHachee, 0.18m), (cheddar, 0.03m), (tomate, 0.05m), (pommesDeTerre, 0.25m));

        AjouterPlat("Desserts", "Cornes de gazelle", "Pâte d'amande parfumée à la fleur d'oranger", 30,
            "Cornes de gazelles.jpg", (amandes, 0.06m), (farine, 0.03m), (sucre, 0.03m));
        AjouterPlat("Desserts", "Flan maison", "Crème vanillée et caramel", 25,
            "Creme Caramel.jpg", (lait, 0.15m), (oeufs, 1), (sucre, 0.03m));
        AjouterPlat("Desserts", "Tiramisu", "Mascarpone, café et cacao", 40,
            "Tiramisu - Raffaele Diomede.jpg", (mascarpone, 0.08m), (biscuits, 4), (cafe, 0.01m), (oeufs, 1));

        AjouterPlat("Boissons", "Thé à la menthe", "Thé vert, menthe fraîche, servi à la marocaine", 15,
            "Moroccan mint tea.jpg", (the, 0.005m), (menthe, 1), (sucre, 0.02m));
        AjouterPlat("Boissons", "Jus d'orange pressé", "Oranges fraîchement pressées", 15,
            "Orange Juice (13638538444).jpg", (orange, 0.4m));

        await db.SaveChangesAsync();
    }
}
