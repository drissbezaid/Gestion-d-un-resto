/* =====================================================================
   Base de données : GestionDunResto
   Projet : Gestion d'un restaurant (ASP.NET Core MVC + EF Core)

   Exécution dans SSMS :
     1. Se connecter au serveur  (localdb)\MSSQLLocalDB  (authentification Windows)
     2. Ouvrir ce fichier (Fichier > Ouvrir > Fichier) puis F5 (Exécuter)

   Les noms de tables et de colonnes sont ceux qu'utilise Entity Framework :
   l'application fonctionne directement sur cette base. Au premier
   lancement, elle ajoute le compte gérant  admin / Admin123!
   (mot de passe haché par l'application).

   Si la base existe déjà (créée par l'application avec F5), les CREATE TABLE
   échoueront : supprimez-la d'abord en exécutant seul ce bloc :
       USE master;
       ALTER DATABASE GestionDunResto SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
       DROP DATABASE GestionDunResto;
   ===================================================================== */

IF DB_ID(N'GestionDunResto') IS NULL
    CREATE DATABASE GestionDunResto;
GO
USE GestionDunResto;
GO

/* ---------------------------------------------------------------------
   Énumérations (stockées en entier)
     StatutTable        : 0 Libre, 1 Réservée, 2 Occupée
     StatutReservation  : 0 En attente, 1 Confirmée, 2 Annulée, 3 Honorée
     StatutCommande     : 0 En attente, 1 En préparation, 2 Prête, 3 Servie, 4 Retirée, 5 Annulée
     TypePersonnalisation : 0 Ajout, 1 Retrait
     Unite              : 0 kg, 1 g, 2 L, 3 mL, 4 pièce
     TypePromotion      : 0 Pourcentage, 1 Montant fixe
     ModePaiement       : 0 Espèces, 1 Carte bancaire, 2 Paiement mobile
     StatutTache        : 0 À faire, 1 En cours, 2 Terminée
   --------------------------------------------------------------------- */

/* =========================== PERSONNEL =========================== */

CREATE TABLE Roles (
    Id           int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    Libelle      nvarchar(50)  NOT NULL,
    Description  nvarchar(200) NULL
);
CREATE UNIQUE INDEX IX_Roles_Libelle ON Roles (Libelle);

CREATE TABLE Employes (
    Id              int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Employes PRIMARY KEY,
    Nom             nvarchar(50)  NOT NULL,
    Prenom          nvarchar(50)  NOT NULL,
    Telephone       nvarchar(20)  NOT NULL,
    Email           nvarchar(100) NULL,
    DateEmbauche    datetime2     NOT NULL,
    Salaire         decimal(10,2) NOT NULL,
    Login           nvarchar(50)  NOT NULL,
    MotDePasseHash  nvarchar(max) NOT NULL,
    RoleId          int           NOT NULL,
    CONSTRAINT FK_Employes_Roles_RoleId FOREIGN KEY (RoleId) REFERENCES Roles (Id)
);
CREATE UNIQUE INDEX IX_Employes_Login ON Employes (Login);
CREATE INDEX IX_Employes_RoleId ON Employes (RoleId);

CREATE TABLE CreneauxHoraires (
    Id          int IDENTITY(1,1) NOT NULL CONSTRAINT PK_CreneauxHoraires PRIMARY KEY,
    Date        datetime2 NOT NULL,
    HeureDebut  time      NOT NULL,
    HeureFin    time      NOT NULL,
    EmployeId   int       NOT NULL,
    CONSTRAINT FK_CreneauxHoraires_Employes_EmployeId FOREIGN KEY (EmployeId) REFERENCES Employes (Id) ON DELETE CASCADE
);
CREATE INDEX IX_CreneauxHoraires_EmployeId ON CreneauxHoraires (EmployeId);

CREATE TABLE Taches (
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Taches PRIMARY KEY,
    Libelle       nvarchar(100) NOT NULL,
    Description   nvarchar(500) NULL,
    DateEcheance  datetime2     NOT NULL,
    Statut        int           NOT NULL,
    EmployeId     int           NOT NULL,
    CONSTRAINT FK_Taches_Employes_EmployeId FOREIGN KEY (EmployeId) REFERENCES Employes (Id) ON DELETE CASCADE
);
CREATE INDEX IX_Taches_EmployeId ON Taches (EmployeId);

/* ====================== CLIENTS / RÉSERVATIONS ====================== */

CREATE TABLE Clients (
    Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Clients PRIMARY KEY,
    Nom        nvarchar(50)  NOT NULL,
    Prenom     nvarchar(50)  NOT NULL,
    Telephone  nvarchar(20)  NOT NULL,
    Email      nvarchar(100) NULL
);
CREATE UNIQUE INDEX IX_Clients_Telephone ON Clients (Telephone);

CREATE TABLE Tables (
    Id        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tables PRIMARY KEY,
    Numero    int NOT NULL,
    Capacite  int NOT NULL,
    Statut    int NOT NULL
);
CREATE UNIQUE INDEX IX_Tables_Numero ON Tables (Numero);

CREATE TABLE Reservations (
    Id           int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Reservations PRIMARY KEY,
    DateHeure    datetime2 NOT NULL,
    NbPersonnes  int       NOT NULL,
    Statut       int       NOT NULL,
    ClientId     int       NOT NULL,
    CONSTRAINT FK_Reservations_Clients_ClientId FOREIGN KEY (ClientId) REFERENCES Clients (Id)
);
CREATE INDEX IX_Reservations_ClientId ON Reservations (ClientId);

-- Association plusieurs-à-plusieurs Reservation <-> Table
CREATE TABLE ReservationTables (
    ReservationsId  int NOT NULL,
    TablesId        int NOT NULL,
    CONSTRAINT PK_ReservationTables PRIMARY KEY (ReservationsId, TablesId),
    CONSTRAINT FK_ReservationTables_Reservations_ReservationsId FOREIGN KEY (ReservationsId) REFERENCES Reservations (Id) ON DELETE CASCADE,
    CONSTRAINT FK_ReservationTables_Tables_TablesId FOREIGN KEY (TablesId) REFERENCES Tables (Id) ON DELETE CASCADE
);
CREATE INDEX IX_ReservationTables_TablesId ON ReservationTables (TablesId);

/* =========================== MENU / STOCKS =========================== */

CREATE TABLE Categories (
    Id       int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    Libelle  nvarchar(50) NOT NULL
);
CREATE UNIQUE INDEX IX_Categories_Libelle ON Categories (Libelle);

CREATE TABLE Plats (
    Id           int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Plats PRIMARY KEY,
    Nom          nvarchar(100) NOT NULL,
    Description  nvarchar(500) NULL,
    Prix         decimal(10,2) NOT NULL,
    Actif        bit           NOT NULL,
    ImageUrl     nvarchar(500) NULL,          -- photo du plat (adresse web ou /uploads/plats/...)
    CategorieId  int           NOT NULL,
    CONSTRAINT FK_Plats_Categories_CategorieId FOREIGN KEY (CategorieId) REFERENCES Categories (Id)
);
CREATE INDEX IX_Plats_CategorieId ON Plats (CategorieId);

CREATE TABLE Ingredients (
    Id               int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Ingredients PRIMARY KEY,
    Nom              nvarchar(100) NOT NULL,
    Unite            int           NOT NULL,
    QuantiteEnStock  decimal(12,3) NOT NULL,
    SeuilAlerte         decimal(12,3) NOT NULL,
    PrixSupplement      decimal(10,2) NULL,     -- vide = pas proposé en supplément
    QuantiteSupplement  decimal(12,3) NULL
);

-- Classe-association Plat <-> Ingredient (recette)
CREATE TABLE LignesRecette (
    PlatId              int           NOT NULL,
    IngredientId        int           NOT NULL,
    QuantiteNecessaire  decimal(12,3) NOT NULL,
    CONSTRAINT PK_LignesRecette PRIMARY KEY (PlatId, IngredientId),
    CONSTRAINT FK_LignesRecette_Plats_PlatId FOREIGN KEY (PlatId) REFERENCES Plats (Id) ON DELETE CASCADE,
    CONSTRAINT FK_LignesRecette_Ingredients_IngredientId FOREIGN KEY (IngredientId) REFERENCES Ingredients (Id)
);
CREATE INDEX IX_LignesRecette_IngredientId ON LignesRecette (IngredientId);

CREATE TABLE Fournisseurs (
    Id             int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Fournisseurs PRIMARY KEY,
    RaisonSociale  nvarchar(100) NOT NULL,
    Telephone      nvarchar(20)  NOT NULL,
    Email          nvarchar(100) NULL
);

CREATE TABLE Approvisionnements (
    Id                 int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Approvisionnements PRIMARY KEY,
    Date               datetime2     NOT NULL,
    Quantite           decimal(12,3) NOT NULL,
    PrixAchatUnitaire  decimal(10,2) NOT NULL,
    IngredientId       int           NOT NULL,
    FournisseurId      int           NOT NULL,
    EmployeId          int           NOT NULL,
    CONSTRAINT FK_Approvisionnements_Ingredients_IngredientId FOREIGN KEY (IngredientId) REFERENCES Ingredients (Id),
    CONSTRAINT FK_Approvisionnements_Fournisseurs_FournisseurId FOREIGN KEY (FournisseurId) REFERENCES Fournisseurs (Id),
    CONSTRAINT FK_Approvisionnements_Employes_EmployeId FOREIGN KEY (EmployeId) REFERENCES Employes (Id)
);
CREATE INDEX IX_Approvisionnements_IngredientId ON Approvisionnements (IngredientId);
CREATE INDEX IX_Approvisionnements_FournisseurId ON Approvisionnements (FournisseurId);
CREATE INDEX IX_Approvisionnements_EmployeId ON Approvisionnements (EmployeId);

/* =========================== PROMOTIONS =========================== */

CREATE TABLE Promotions (
    Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Promotions PRIMARY KEY,
    Libelle    nvarchar(100) NOT NULL,
    Type       int           NOT NULL,
    Valeur     decimal(10,2) NOT NULL,
    DateDebut  datetime2     NOT NULL,
    DateFin    datetime2     NOT NULL
);

-- Association plusieurs-à-plusieurs Promotion <-> Plat
CREATE TABLE PromotionPlats (
    PlatsId       int NOT NULL,
    PromotionsId  int NOT NULL,
    CONSTRAINT PK_PromotionPlats PRIMARY KEY (PlatsId, PromotionsId),
    CONSTRAINT FK_PromotionPlats_Plats_PlatsId FOREIGN KEY (PlatsId) REFERENCES Plats (Id) ON DELETE CASCADE,
    CONSTRAINT FK_PromotionPlats_Promotions_PromotionsId FOREIGN KEY (PromotionsId) REFERENCES Promotions (Id) ON DELETE CASCADE
);
CREATE INDEX IX_PromotionPlats_PromotionsId ON PromotionPlats (PromotionsId);

/* =========================== COMMANDES =========================== */

-- Héritage TPH : Commande (abstraite), CommandeSurPlace et CommandeAEmporter
-- dans une seule table ; la colonne TypeCommande indique le type.
CREATE TABLE Commandes (
    Id                  int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Commandes PRIMARY KEY,
    DateHeure           datetime2    NOT NULL,
    Statut              int          NOT NULL,
    ClientId            int          NULL,
    EmployeId           int          NULL,
    TypeCommande        nvarchar(16) NOT NULL,   -- 'SurPlace' ou 'AEmporter'
    HeureRetraitPrevue  datetime2    NULL,       -- CommandeAEmporter
    NbCouverts          int          NULL,       -- CommandeSurPlace
    TableId             int          NULL,       -- CommandeSurPlace
    CONSTRAINT FK_Commandes_Clients_ClientId FOREIGN KEY (ClientId) REFERENCES Clients (Id),
    CONSTRAINT FK_Commandes_Employes_EmployeId FOREIGN KEY (EmployeId) REFERENCES Employes (Id),
    CONSTRAINT FK_Commandes_Tables_TableId FOREIGN KEY (TableId) REFERENCES Tables (Id)
);
CREATE INDEX IX_Commandes_ClientId ON Commandes (ClientId);
CREATE INDEX IX_Commandes_EmployeId ON Commandes (EmployeId);
CREATE INDEX IX_Commandes_TableId ON Commandes (TableId);

-- Composition : Commande -> LigneCommande
CREATE TABLE LignesCommande (
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_LignesCommande PRIMARY KEY,
    CommandeId    int           NOT NULL,
    PlatId        int           NOT NULL,
    Quantite      int           NOT NULL,
    PrixUnitaire  decimal(10,2) NOT NULL,
    Commentaire   nvarchar(200) NULL,
    PromotionId   int           NULL,
    CONSTRAINT FK_LignesCommande_Commandes_CommandeId FOREIGN KEY (CommandeId) REFERENCES Commandes (Id) ON DELETE CASCADE,
    CONSTRAINT FK_LignesCommande_Plats_PlatId FOREIGN KEY (PlatId) REFERENCES Plats (Id),
    CONSTRAINT FK_LignesCommande_Promotions_PromotionId FOREIGN KEY (PromotionId) REFERENCES Promotions (Id)
);
CREATE INDEX IX_LignesCommande_CommandeId ON LignesCommande (CommandeId);
CREATE INDEX IX_LignesCommande_PlatId ON LignesCommande (PlatId);
CREATE INDEX IX_LignesCommande_PromotionId ON LignesCommande (PromotionId);

-- Composition : LigneCommande -> Personnalisation
CREATE TABLE Personnalisations (
    Id               int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Personnalisations PRIMARY KEY,
    Type             int           NOT NULL,
    Quantite         decimal(12,3) NOT NULL,
    SupplementPrix   decimal(10,2) NOT NULL,
    LigneCommandeId  int           NOT NULL,
    IngredientId     int           NOT NULL,
    CONSTRAINT FK_Personnalisations_LignesCommande_LigneCommandeId FOREIGN KEY (LigneCommandeId) REFERENCES LignesCommande (Id) ON DELETE CASCADE,
    CONSTRAINT FK_Personnalisations_Ingredients_IngredientId FOREIGN KEY (IngredientId) REFERENCES Ingredients (Id)
);
CREATE INDEX IX_Personnalisations_LigneCommandeId ON Personnalisations (LigneCommandeId);
CREATE INDEX IX_Personnalisations_IngredientId ON Personnalisations (IngredientId);

/* ============================= VENTES ============================= */

-- Coupons : code promo (gérant) ou récompense de la carte de fidélité ; utilisé au plus une fois
CREATE TABLE Coupons (
    Id              int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Coupons PRIMARY KEY,
    Code            nvarchar(20)  NOT NULL,
    Type            int           NOT NULL,   -- 0 pourcentage, 1 montant fixe
    Valeur          decimal(10,2) NOT NULL,
    DateCreation    datetime2     NOT NULL,
    DateExpiration  datetime2     NOT NULL,
    Origine         int           NOT NULL,   -- 0 créé par le gérant, 1 carte de fidélité
    ClientId        int           NULL,       -- NULL = utilisable par tout le monde
    CONSTRAINT FK_Coupons_Clients_ClientId FOREIGN KEY (ClientId) REFERENCES Clients (Id)
);
CREATE UNIQUE INDEX IX_Coupons_Code ON Coupons (Code);
CREATE INDEX IX_Coupons_ClientId ON Coupons (ClientId);

CREATE TABLE Ventes (
    Id                    int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Ventes PRIMARY KEY,
    DateHeure             datetime2     NOT NULL,
    MontantBrut           decimal(12,2) NOT NULL,
    RemiseExceptionnelle  decimal(12,2) NOT NULL,
    RemiseCoupon          decimal(12,2) NOT NULL,
    CouponId              int           NULL,
    MontantNet            decimal(12,2) NOT NULL,
    ModePaiement          int           NOT NULL,
    CommandeId            int           NOT NULL,
    EmployeId             int           NOT NULL,
    CONSTRAINT FK_Ventes_Commandes_CommandeId FOREIGN KEY (CommandeId) REFERENCES Commandes (Id),
    CONSTRAINT FK_Ventes_Employes_EmployeId FOREIGN KEY (EmployeId) REFERENCES Employes (Id),
    CONSTRAINT FK_Ventes_Coupons_CouponId FOREIGN KEY (CouponId) REFERENCES Coupons (Id)
);
CREATE UNIQUE INDEX IX_Ventes_CouponId ON Ventes (CouponId) WHERE CouponId IS NOT NULL;   -- un coupon ne sert qu'une fois
CREATE UNIQUE INDEX IX_Ventes_CommandeId ON Ventes (CommandeId);   -- une commande = au plus une vente
CREATE INDEX IX_Ventes_EmployeId ON Ventes (EmployeId);

-- Composition : Vente -> Facture (1-1)
CREATE TABLE Factures (
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Factures PRIMARY KEY,
    Numero        nvarchar(30)  NOT NULL,
    DateEmission  datetime2     NOT NULL,
    MontantHT     decimal(12,2) NOT NULL,
    TauxTVA       decimal(5,2)  NOT NULL,
    MontantTTC    decimal(12,2) NOT NULL,
    VenteId       int           NOT NULL,
    CONSTRAINT FK_Factures_Ventes_VenteId FOREIGN KEY (VenteId) REFERENCES Ventes (Id) ON DELETE CASCADE
);
CREATE UNIQUE INDEX IX_Factures_Numero ON Factures (Numero);
CREATE UNIQUE INDEX IX_Factures_VenteId ON Factures (VenteId);
GO

/* ======================= DONNÉES DE DÉPART ======================= */

INSERT INTO Roles (Libelle, Description) VALUES
 (N'Gerant',    N'Gère le menu, les stocks, les ventes et le personnel'),
 (N'Serveur',   N'Prend les commandes et gère les réservations'),
 (N'Cuisinier', N'Prépare les commandes'),
 (N'Caissier',  N'Encaisse les commandes');

INSERT INTO Tables (Numero, Capacite, Statut) VALUES
 (1,2,0),(2,2,0),(3,2,0),(4,2,0),(5,4,0),(6,4,0),(7,4,0),(8,4,0),(9,8,0);

SET IDENTITY_INSERT Categories ON;
INSERT INTO Categories (Id, Libelle) VALUES
 (1, N'Entrées'), (2, N'Plats'), (3, N'Desserts'), (4, N'Boissons');
SET IDENTITY_INSERT Categories OFF;

SET IDENTITY_INSERT Ingredients ON;
INSERT INTO Ingredients (Id, Nom, Unite, QuantiteEnStock, SeuilAlerte, PrixSupplement, QuantiteSupplement) VALUES
 (1,  N'Poulet',        0, 10,  2,   15,   0.1),
 (2,  N'Olives',        0, 3,   0.5, 5,    0.03),
 (3,  N'Citron confit', 4, 40,  10, NULL, NULL),
 (4,  N'Tomate',        0, 8,   2, NULL, NULL),
 (5,  N'Oignon',        0, 6,   1, NULL, NULL),
 (6,  N'Pâte à pizza',  4, 30,  5, NULL, NULL),
 (7,  N'Mozzarella',    0, 4,   1,   10,   0.05),
 (8,  N'Orange',        0, 15,  3, NULL, NULL),
 (9,  N'Lait',          2, 10,  2, NULL, NULL),
 (10, N'Sucre',         0, 5,   1, NULL, NULL);
SET IDENTITY_INSERT Ingredients OFF;

SET IDENTITY_INSERT Plats ON;
INSERT INTO Plats (Id, Nom, Description, Prix, Actif, CategorieId) VALUES
 (1, N'Tajine poulet citron', N'Poulet, olives et citron confit', 80, 1, 2),
 (2, N'Pizza margherita',     N'Tomate, mozzarella',              60, 1, 2),
 (3, N'Salade marocaine',     N'Tomate, oignon',                  30, 1, 1),
 (4, N'Flan maison',          NULL,                               25, 1, 3),
 (5, N'Jus d''orange pressé', NULL,                               15, 1, 4);
SET IDENTITY_INSERT Plats OFF;

INSERT INTO LignesRecette (PlatId, IngredientId, QuantiteNecessaire) VALUES
 (1, 1, 0.3), (1, 2, 0.05), (1, 3, 1), (1, 5, 0.1),     -- Tajine
 (2, 6, 1),   (2, 4, 0.15), (2, 7, 0.125),              -- Pizza
 (3, 4, 0.2), (3, 5, 0.05),                             -- Salade
 (4, 9, 0.15),(4, 10, 0.03),                            -- Flan
 (5, 8, 0.4);                                           -- Jus

INSERT INTO Coupons (Code, Type, Valeur, DateCreation, DateExpiration, Origine, ClientId) VALUES
 (N'BIENVENUE', 0, 10, SYSDATETIME(), DATEADD(year, 1, CAST(SYSDATETIME() AS date)), 0, NULL);

-- Le reste de la carte (17 plats avec photo et recette) est ajouté automatiquement
-- par l'application à son premier lancement (Data/DbSeeder.cs).

INSERT INTO Fournisseurs (RaisonSociale, Telephone, Email) VALUES
 (N'Marché de gros Casablanca', N'0522000000', NULL);
GO

/* ===================== REQUÊTES UTILES (exemples) =====================

-- Menu avec catégorie
SELECT c.Libelle AS Categorie, p.Nom, p.Prix FROM Plats p JOIN Categories c ON c.Id = p.CategorieId ORDER BY c.Libelle, p.Nom;

-- Recette d'un plat
SELECT p.Nom AS Plat, i.Nom AS Ingredient, lr.QuantiteNecessaire FROM LignesRecette lr
JOIN Plats p ON p.Id = lr.PlatId JOIN Ingredients i ON i.Id = lr.IngredientId ORDER BY p.Nom;

-- Ingrédients sous le seuil d'alerte
SELECT Nom, QuantiteEnStock, SeuilAlerte FROM Ingredients WHERE QuantiteEnStock <= SeuilAlerte;

-- Coupons encore utilisables
SELECT c.Code, c.Valeur, c.DateExpiration, cl.Prenom + ' ' + cl.Nom AS Client FROM Coupons c
LEFT JOIN Clients cl ON cl.Id = c.ClientId
WHERE NOT EXISTS (SELECT 1 FROM Ventes v WHERE v.CouponId = c.Id) AND c.DateExpiration >= CAST(SYSDATETIME() AS date);

-- Carte de fidélité : nombre de repas payés par client
SELECT cl.Prenom + ' ' + cl.Nom AS Client, COUNT(v.Id) AS RepasPayes FROM Clients cl
JOIN Commandes co ON co.ClientId = cl.Id JOIN Ventes v ON v.CommandeId = co.Id
GROUP BY cl.Prenom, cl.Nom ORDER BY RepasPayes DESC;

-- Chiffre d'affaires par jour
SELECT CAST(DateHeure AS date) AS Jour, COUNT(*) AS NbVentes, SUM(MontantNet) AS CA FROM Ventes GROUP BY CAST(DateHeure AS date) ORDER BY Jour DESC;

====================================================================== */
