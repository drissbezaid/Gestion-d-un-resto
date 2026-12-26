# Gestion d'un restaurant – ASP.NET Core MVC (.NET 10)

Application web de gestion d'un restaurant : commandes (sur place, à emporter, personnalisées), réservations, stocks, ventes et factures, personnel.
Elle est développée en ASP.NET Core MVC avec Entity Framework Core et SQL Server, à partir du diagramme de cas d'utilisation et du diagramme de classes du projet.

## Lancer le projet

1. Ouvrir `Gestion d'un resto.slnx` dans Visual Studio 2026.
2. Les paquets NuGet `Microsoft.EntityFrameworkCore.SqlServer` et `Microsoft.EntityFrameworkCore.Tools` sont déjà déclarés dans le `.csproj`. Visual Studio les restaure automatiquement.
3. Lancer avec le profil **https** (F5). La base SQL Server LocalDB est **créée automatiquement** au premier lancement : aucune commande n'est nécessaire.

### Base de données dans SSMS

Le script `Database/GestionDunResto.sql` crée la base complète (tables, clés, relations, données de démonstration).
Dans SSMS : se connecter à `(localdb)\MSSQLLocalDB`, ouvrir le script, F5.
Les noms sont ceux d'Entity Framework : l'application utilise directement cette base.

> Après une mise à jour qui modifie les modèles, supprimez l'ancienne base (bloc `DROP DATABASE` en tête du script) puis relancez le script ou l'application.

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

**Comptes créés automatiquement (un par rôle) :**

| Rôle | Login | Mot de passe | Page d'arrivée |
|---|---|---|---|
| Gérant | `admin` | `Admin123!` | Tableau de bord |
| Serveur | `serveur` | `Serveur123!` | Commandes |
| Cuisinier | `cuisinier` | `Cuisinier123!` | Écran cuisine |
| Caissier | `caissier` | `Caissier123!` | Caisse |

D'autres employés se créent dans *Personnel → Employés*.

La chaîne de connexion se trouve dans `appsettings.json` (base `GestionDunResto` sur `(localdb)\mssqllocaldb`).

## Connexion en deux étapes (code par email)

À chaque connexion d'un employé :
1. il saisit son login et son mot de passe ;
2. un **code à 6 chiffres** lui est envoyé par email (Gmail SMTP) ;
3. il saisit le code pour accéder à son espace.

Le code est valable **10 minutes**, avec **5 essais** maximum. Il peut être renvoyé après 60 secondes. Il n'est jamais stocké en clair (empreinte SHA-256, comparaison à temps constant).
Code : `Controllers/AccountController.cs`, `Services/CodeVerificationService.cs`, `Services/EmailService.cs`.

### Configurer Gmail

1. Sur le compte Google qui enverra les emails, activer la **validation en deux étapes**, puis créer un **mot de passe d'application** (Compte Google → Sécurité → Mots de passe des applications). Google fournit un code de 16 caractères.
2. Dans Visual Studio : clic droit sur le projet → **Gérer les secrets utilisateur**, puis coller :
   ```json
   {
     "Smtp": {
       "Utilisateur": "votre.adresse@gmail.com",
       "MotDePasse": "xxxx xxxx xxxx xxxx"
     }
   }
   ```
   Ne mettez jamais ce mot de passe dans `appsettings.json` : ce fichier est publié sur GitHub.
3. Donner une **adresse email réelle** aux employés : dans *Équipe → Employés*, ou, pour les 4 comptes de démonstration, en ajoutant dans les secrets utilisateur :
   ```json
   "ComptesDemo": { "Email": "votre.adresse@gmail.com" }
   ```
   Au démarrage, les comptes qui ont encore une adresse `@fourchette.ma` reçoivent cette adresse. Une adresse modifiée à la main n'est jamais écrasée.

**Première connexion :** tant que Gmail n'est pas configuré, ou si l'adresse de l'employé ne reçoit pas d'email, l'application écrit le code dans la fenêtre *Sortie* de Visual Studio. Cela ne se produit qu'en mode développement. On peut ainsi se connecter avec `admin`, puis renseigner les vraies adresses.
Pour désactiver la vérification : `"DoubleAuthentification": { "Active": false }` dans `appsettings.json`.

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
| Personnaliser la commande (extend) | Cases « Sans … » / « Avec … (supplément) » du formulaire + `CommandesController.Personnaliser` |
| Modifier / annuler une commande | `CommandesController.AjouterLigne`, `SupprimerLigne`, `ChangerStatut` |
| Consulter les commandes à préparer / Mettre à jour l'état | `CuisineController.Index` + `CommandesController.ChangerStatut` |
| Gérer les plats (include Définir la composition) | `PlatsController` (`Details` = recette) |
| Gérer les ingrédients / Niveaux de stock / Alertes | `IngredientsController` |
| Enregistrer un approvisionnement | `ApprovisionnementsController.Create` |
| Encaisser (include Générer la facture, extend Remise) | `VentesController.Caisse` → `Encaisser` → `Facture` |
| Gestion des clients | `ClientsController` (liste, recherche, fiche avec historique) |
| Gérer les promotions | `PromotionsController` |
| Consulter l'historique des ventes | `VentesController.Index` |
| Gérer les employés / Attribuer les rôles | `EmployesController`, `RolesController` |
| Planifier les horaires / Affecter les tâches | `PlanningController`, `TachesController` |
| S'authentifier / Consulter son planning | `AccountController.Login`, `MonEspaceController` |

## Rôles et accès

| Rôle | Accès |
|---|---|
| Client (visiteur) | Menu, réserver / annuler une réservation, commander à emporter avec suppléments |
| Serveur | Commandes sur place et à emporter, modification / annulation (tant qu'en attente), passage à *Servie* / *Retirée*, réservations, tables, clients |
| Cuisinier | Écran cuisine : *En préparation* puis *Prête* ; niveaux de stock et alertes |
| Caissier | Caisse : encaissement, remise, facture ; passage à *Retirée* |
| Gérant | Tout, plus menu, stocks, promotions, historique des ventes et personnel |

Les droits sur les statuts de commande sont centralisés dans `Helpers/DroitsCommande.cs`.

## Interface

- **Visiteurs :** site vitrine avec en-tête, page d'accueil en grande photo, carte avec photos, filtres par catégorie et recherche, commande à emporter avec panier en direct, réservation et carte de fidélité.
- **Employés :** barre latérale à 7 rubriques (Accueil, Service, Salle, Carte, Stock, Équipe, Ventes). Les pages d'une rubrique s'affichent en onglets, et chaque rôle ne voit que les siennes (`Helpers/Navigation.cs`).
- **Thème « Bistro élégant » :** crème, noir et doré, titres en Cormorant Garamond, texte en Manrope, icônes Lucide (`wwwroot/css/site.css`).

## Photos

Chaque plat a une photo. Le gérant peut en envoyer une depuis son ordinateur (enregistrée dans `wwwroot/uploads/plats`) ou coller l'adresse d'une image dans *Carte → Plats → Modifier*.
Les photos de la carte de départ viennent de [Wikimedia Commons](https://commons.wikimedia.org) sous licences libres (Creative Commons ou domaine public). La page *Crédits photos* (lien en bas du site) renvoie vers la page de chaque photo, avec son auteur et sa licence.

## Règles de gestion

- **Cycle d'une commande :** *En attente → En préparation → Prête → Servie* (sur place) ou *Retirée* (à emporter). Une commande ne peut être modifiée ou annulée que tant qu'elle est *En attente*.
- **Stock :** le passage en préparation décrémente le stock selon la recette de chaque plat. Un ingrédient retiré par le client n'est pas consommé, un ingrédient ajouté est consommé en plus. Si un ingrédient manque, le passage est refusé.
- **Disponibilité :** un plat n'est proposé que s'il est actif, qu'il a une recette et que tous ses ingrédients sont en stock.
- **Suppléments :** un ingrédient avec un *prix de supplément* et une *quantité par supplément* est proposé au client (« Avec : … »). Le supplément est facturé et consommé dans le stock.
- **Coupons :** le gérant crée des codes promo (pourcentage ou montant fixe, date d'expiration, réservés ou non à un client). Un coupon se saisit à la caisse et ne sert qu'une fois. Le code `BIENVENUE` (-10 %) est créé au premier lancement.
- **Carte de fidélité :** chaque commande payée par un client identifié compte comme un repas. Au 5e repas, un coupon de 50 DH valable 60 jours lui est offert automatiquement pour le suivant (réglable dans `appsettings.json`, section `Fidelite`). Le client consulte sa carte sur la page publique *Ma carte de fidélité* avec son téléphone. Le caissier peut rattacher un client à une commande anonyme au moment du paiement.
- **Promotions :** la meilleure promotion valide est appliquée automatiquement, et le prix est figé dans la ligne de commande.
- **Encaissement :** la page *Caisse* liste les commandes à encaisser. Une commande sur place s'encaisse une fois servie et le paiement libère la table ; une commande à emporter s'encaisse dès qu'elle est passée et passe à *Retirée* si elle était prête.
- **Facture :** TTC = montant payé, HT = TTC / (1 + TVA). La TVA est de 10 % par défaut et se modifie à l'encaissement.
- **Sécurité :** mots de passe hachés (`PasswordHasher`), accès contrôlés par rôle (Gérant, Serveur, Cuisinier, Caissier).
