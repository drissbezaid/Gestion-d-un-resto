# Gestion d'un restaurant – ASP.NET Core MVC (.NET 10)

Application web de gestion d'un restaurant : commandes (sur place, à emporter, personnalisées), réservations, stocks, ventes et factures, personnel.
Elle est développée en ASP.NET Core MVC avec Entity Framework Core et SQL Server, à partir du diagramme de cas d'utilisation et du diagramme de classes du projet.

## Lancer le projet

1. Ouvrir `Gestion d'un resto.slnx` dans Visual Studio 2026.
2. Les paquets NuGet `Microsoft.EntityFrameworkCore.SqlServer` et `Microsoft.EntityFrameworkCore.Tools` sont déjà déclarés dans le `.csproj`. Visual Studio les restaure automatiquement.
3. Lancer avec le profil **https** (F5). La base SQL Server LocalDB est **créée automatiquement** au premier lancement : aucune commande n'est nécessaire.

### Migrations (facultatif)

Pour utiliser des migrations, supprimez d'abord la base créée automatiquement : *Affichage → Explorateur d'objets SQL Server*, puis `(localdb)\MSSQLLocalDB` → base `GestionDunResto` → Supprimer.
Le nom du dossier du projet contient une apostrophe, ce qui peut gêner la Console du Gestionnaire de package. Utilisez plutôt un terminal (*Affichage → Terminal*) :

```
dotnet tool install --global dotnet-ef
cd "Gestion d'un resto"
dotnet ef migrations add Initial
dotnet ef database update
```

Une fois des migrations présentes, l'application les applique d'elle-même au démarrage.

Au premier lancement, des données de démonstration sont créées : 4 rôles, 9 tables, 5 plats avec leur recette, 10 ingrédients et 1 fournisseur.

**Compte gérant :** login `admin`, mot de passe `Admin123!`.
Les serveurs, cuisiniers et caissiers se créent ensuite dans *Personnel → Employés*.

La chaîne de connexion se trouve dans `appsettings.json` (base `GestionDunResto` sur `(localdb)\mssqllocaldb`).

## Organisation du code

| Dossier | Contenu |
|---|---|
| `Models/` | Classes du diagramme de classes et énumérations |
| `Data/RestaurantContext.cs` | DbContext : associations, multiplicités, compositions (cascade), héritage TPH des commandes |
| `Data/DbSeeder.cs` | Données de départ |
| `Services/StockService.cs` | Calcul et décrément du stock d'une commande |
| `ViewModels/` | Modèles des formulaires |
| `Controllers/` | Un contrôleur par groupe de cas d'utilisation |
| `Views/` | Vues Razor (Bootstrap 5) |

### Correspondance avec le diagramme de classes

| Classes | Fichier |
|---|---|
| Client, Table, Reservation | `Models/ClientReservation.cs` |
| Commande (abstraite), CommandeSurPlace, CommandeAEmporter, LigneCommande, Personnalisation | `Models/Commandes.cs` |
| Categorie, Plat, LigneRecette (classe-association), Ingredient, Fournisseur, Approvisionnement | `Models/MenuStock.cs` |
| Promotion, Vente, Facture | `Models/Ventes.cs` |
| Employe, Role, CreneauHoraire, Tache | `Models/Personnel.cs` |

Les montants et les quantités sont de type `decimal`, le type adapté en C# pour l'argent.

### Correspondance avec les cas d'utilisation

| Cas d'utilisation | Contrôleur / action |
|---|---|
| Consulter le menu | `MenuController.Index` |
| Réserver une table / Annuler sa réservation | `ReservationsController.Create` / `Annuler` |
| Gérer les réservations | `ReservationsController.Index`, `Confirmer`, `Honorer` |
| Prendre une commande sur place / Commander à emporter | `CommandesController.CreerSurPlace` / `Emporter` |
| Personnaliser la commande (extend) | Cases « Sans … » du formulaire + `CommandesController.Personnaliser` |
| Modifier / annuler une commande | `CommandesController.AjouterLigne`, `SupprimerLigne`, `ChangerStatut` |
| Consulter les commandes à préparer / Mettre à jour l'état | `CuisineController.Index` + `CommandesController.ChangerStatut` |
| Gérer les plats (include Définir la composition) | `PlatsController` (`Details` = recette) |
| Gérer les ingrédients / Niveaux de stock / Alertes | `IngredientsController` |
| Enregistrer un approvisionnement | `ApprovisionnementsController.Create` |
| Encaisser (include Générer la facture, extend Remise) | `VentesController.Encaisser` → `Facture` |
| Gérer les promotions | `PromotionsController` |
| Consulter l'historique des ventes | `VentesController.Index` |
| Gérer les employés / Attribuer les rôles | `EmployesController`, `RolesController` |
| Planifier les horaires / Affecter les tâches | `PlanningController`, `TachesController` |
| S'authentifier / Consulter son planning | `AccountController.Login`, `MonEspaceController` |

## Règles de gestion

- **Cycle d'une commande :** *En attente → En préparation → Prête → Servie* (sur place) ou *Retirée* (à emporter). Une commande ne peut être modifiée ou annulée que tant qu'elle est *En attente*.
- **Stock :** le passage en préparation décrémente le stock selon la recette de chaque plat. Un ingrédient retiré par le client n'est pas consommé, un ingrédient ajouté est consommé en plus. Si un ingrédient manque, le passage est refusé.
- **Disponibilité :** un plat n'est proposé que s'il est actif, qu'il a une recette et que tous ses ingrédients sont en stock.
- **Promotions :** la meilleure promotion valide est appliquée automatiquement, et le prix est figé dans la ligne de commande.
- **Encaissement :** une commande sur place s'encaisse une fois servie, et le paiement libère la table.
- **Facture :** TTC = montant payé, HT = TTC / (1 + TVA). La TVA est de 10 % par défaut et se modifie à l'encaissement.
- **Sécurité :** mots de passe hachés (`PasswordHasher`), accès contrôlés par rôle (Gérant, Serveur, Cuisinier, Caissier).
