using Microsoft.EntityFrameworkCore;
using Gestion_d_un_resto.Models;

namespace Gestion_d_un_resto.Data;

public class RestaurantContext : DbContext
{
    public RestaurantContext(DbContextOptions<RestaurantContext> options) : base(options) { }

    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Table> Tables => Set<Table>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Commande> Commandes => Set<Commande>();
    public DbSet<CommandeSurPlace> CommandesSurPlace => Set<CommandeSurPlace>();
    public DbSet<CommandeAEmporter> CommandesAEmporter => Set<CommandeAEmporter>();
    public DbSet<LigneCommande> LignesCommande => Set<LigneCommande>();
    public DbSet<Personnalisation> Personnalisations => Set<Personnalisation>();
    public DbSet<Categorie> Categories => Set<Categorie>();
    public DbSet<Plat> Plats => Set<Plat>();
    public DbSet<LigneRecette> LignesRecette => Set<LigneRecette>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Fournisseur> Fournisseurs => Set<Fournisseur>();
    public DbSet<Approvisionnement> Approvisionnements => Set<Approvisionnement>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<Vente> Ventes => Set<Vente>();
    public DbSet<Facture> Factures => Set<Facture>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<Employe> Employes => Set<Employe>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<CreneauHoraire> CreneauxHoraires => Set<CreneauHoraire>();
    public DbSet<Tache> Taches => Set<Tache>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---------- Index uniques ----------
        modelBuilder.Entity<Client>().HasIndex(c => c.Telephone).IsUnique();
        modelBuilder.Entity<Table>().HasIndex(t => t.Numero).IsUnique();
        modelBuilder.Entity<Role>().HasIndex(r => r.Libelle).IsUnique();
        modelBuilder.Entity<Employe>().HasIndex(e => e.Login).IsUnique();
        modelBuilder.Entity<Facture>().HasIndex(f => f.Numero).IsUnique();
        modelBuilder.Entity<Categorie>().HasIndex(c => c.Libelle).IsUnique();
        modelBuilder.Entity<Coupon>().HasIndex(c => c.Code).IsUnique();

        // ---------- Montants (DH) : 2 décimales ----------
        modelBuilder.Entity<Plat>().Property(p => p.Prix).HasPrecision(10, 2);
        modelBuilder.Entity<LigneCommande>().Property(l => l.PrixUnitaire).HasPrecision(10, 2);
        modelBuilder.Entity<Personnalisation>().Property(p => p.SupplementPrix).HasPrecision(10, 2);
        modelBuilder.Entity<Approvisionnement>().Property(a => a.PrixAchatUnitaire).HasPrecision(10, 2);
        modelBuilder.Entity<Promotion>().Property(p => p.Valeur).HasPrecision(10, 2);
        modelBuilder.Entity<Vente>().Property(v => v.MontantBrut).HasPrecision(12, 2);
        modelBuilder.Entity<Vente>().Property(v => v.RemiseExceptionnelle).HasPrecision(12, 2);
        modelBuilder.Entity<Vente>().Property(v => v.MontantNet).HasPrecision(12, 2);
        modelBuilder.Entity<Vente>().Property(v => v.RemiseCoupon).HasPrecision(12, 2);
        modelBuilder.Entity<Coupon>().Property(c => c.Valeur).HasPrecision(10, 2);
        modelBuilder.Entity<Facture>().Property(f => f.MontantHT).HasPrecision(12, 2);
        modelBuilder.Entity<Facture>().Property(f => f.MontantTTC).HasPrecision(12, 2);
        modelBuilder.Entity<Facture>().Property(f => f.TauxTVA).HasPrecision(5, 2);
        modelBuilder.Entity<Employe>().Property(e => e.Salaire).HasPrecision(10, 2);

        // ---------- Quantités : 3 décimales (0,250 kg) ----------
        modelBuilder.Entity<Ingredient>().Property(i => i.QuantiteEnStock).HasPrecision(12, 3);
        modelBuilder.Entity<Ingredient>().Property(i => i.SeuilAlerte).HasPrecision(12, 3);
        modelBuilder.Entity<Ingredient>().Property(i => i.QuantiteSupplement).HasPrecision(12, 3);
        modelBuilder.Entity<Ingredient>().Property(i => i.PrixSupplement).HasPrecision(10, 2);
        modelBuilder.Entity<LigneRecette>().Property(l => l.QuantiteNecessaire).HasPrecision(12, 3);
        modelBuilder.Entity<Personnalisation>().Property(p => p.Quantite).HasPrecision(12, 3);
        modelBuilder.Entity<Approvisionnement>().Property(a => a.Quantite).HasPrecision(12, 3);

        // ---------- Clients / Réservations / Tables ----------
        modelBuilder.Entity<Reservation>()
            .HasOne(r => r.Client).WithMany(c => c.Reservations)
            .HasForeignKey(r => r.ClientId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Reservation>()
            .HasMany(r => r.Tables).WithMany(t => t.Reservations)
            .UsingEntity(j => j.ToTable("ReservationTables"));

        // ---------- Commandes : héritage TPH (une seule table + discriminant) ----------
        modelBuilder.Entity<Commande>().ToTable("Commandes")
            .HasDiscriminator<string>("TypeCommande")
            .HasValue<CommandeSurPlace>("SurPlace")
            .HasValue<CommandeAEmporter>("AEmporter");

        modelBuilder.Entity<Commande>()
            .HasOne(c => c.Client).WithMany(c => c.Commandes)
            .HasForeignKey(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Commande>()
            .HasOne(c => c.Employe).WithMany(e => e.Commandes)
            .HasForeignKey(c => c.EmployeId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CommandeSurPlace>()
            .HasOne(c => c.Table).WithMany(t => t.Commandes)
            .HasForeignKey(c => c.TableId).OnDelete(DeleteBehavior.Restrict);

        // Composition : Commande ◆— LigneCommande ◆— Personnalisation
        modelBuilder.Entity<LigneCommande>()
            .HasOne(l => l.Commande).WithMany(c => c.Lignes)
            .HasForeignKey(l => l.CommandeId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<LigneCommande>()
            .HasOne(l => l.Plat).WithMany(p => p.LignesCommande)
            .HasForeignKey(l => l.PlatId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<LigneCommande>()
            .HasOne(l => l.Promotion).WithMany(p => p.LignesCommande)
            .HasForeignKey(l => l.PromotionId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Personnalisation>()
            .HasOne(p => p.LigneCommande).WithMany(l => l.Personnalisations)
            .HasForeignKey(p => p.LigneCommandeId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Personnalisation>()
            .HasOne(p => p.Ingredient).WithMany(i => i.Personnalisations)
            .HasForeignKey(p => p.IngredientId).OnDelete(DeleteBehavior.Restrict);

        // ---------- Menu / Stocks ----------
        modelBuilder.Entity<Plat>()
            .HasOne(p => p.Categorie).WithMany(c => c.Plats)
            .HasForeignKey(p => p.CategorieId).OnDelete(DeleteBehavior.Restrict);

        // Classe-association LigneRecette (clé composée PlatId + IngredientId)
        modelBuilder.Entity<LigneRecette>().HasKey(lr => new { lr.PlatId, lr.IngredientId });

        modelBuilder.Entity<LigneRecette>()
            .HasOne(lr => lr.Plat).WithMany(p => p.LignesRecette)
            .HasForeignKey(lr => lr.PlatId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<LigneRecette>()
            .HasOne(lr => lr.Ingredient).WithMany(i => i.LignesRecette)
            .HasForeignKey(lr => lr.IngredientId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Approvisionnement>()
            .HasOne(a => a.Ingredient).WithMany(i => i.Approvisionnements)
            .HasForeignKey(a => a.IngredientId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Approvisionnement>()
            .HasOne(a => a.Fournisseur).WithMany(f => f.Approvisionnements)
            .HasForeignKey(a => a.FournisseurId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Approvisionnement>()
            .HasOne(a => a.Employe).WithMany(e => e.Approvisionnements)
            .HasForeignKey(a => a.EmployeId).OnDelete(DeleteBehavior.Restrict);

        // ---------- Ventes ----------
        modelBuilder.Entity<Promotion>()
            .HasMany(p => p.Plats).WithMany(p => p.Promotions)
            .UsingEntity(j => j.ToTable("PromotionPlats"));

        modelBuilder.Entity<Vente>()
            .HasOne(v => v.Commande).WithOne(c => c.Vente)
            .HasForeignKey<Vente>(v => v.CommandeId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Vente>()
            .HasOne(v => v.Employe).WithMany(e => e.Ventes)
            .HasForeignKey(v => v.EmployeId).OnDelete(DeleteBehavior.Restrict);

        // Coupons : réservé à un client (facultatif), utilisé au plus une fois par une vente
        modelBuilder.Entity<Coupon>()
            .HasOne(c => c.Client).WithMany(c => c.Coupons)
            .HasForeignKey(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Vente>()
            .HasOne(v => v.Coupon).WithOne(c => c.Vente)
            .HasForeignKey<Vente>(v => v.CouponId).OnDelete(DeleteBehavior.Restrict);

        // Composition : Vente ◆— Facture
        modelBuilder.Entity<Facture>()
            .HasOne(f => f.Vente).WithOne(v => v.Facture)
            .HasForeignKey<Facture>(f => f.VenteId).OnDelete(DeleteBehavior.Cascade);

        // ---------- Personnel ----------
        modelBuilder.Entity<Employe>()
            .HasOne(e => e.Role).WithMany(r => r.Employes)
            .HasForeignKey(e => e.RoleId).OnDelete(DeleteBehavior.Restrict);

        // Composition : Employe ◆— CreneauHoraire
        modelBuilder.Entity<CreneauHoraire>()
            .HasOne(c => c.Employe).WithMany(e => e.Creneaux)
            .HasForeignKey(c => c.EmployeId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Tache>()
            .HasOne(t => t.Employe).WithMany(e => e.Taches)
            .HasForeignKey(t => t.EmployeId).OnDelete(DeleteBehavior.Cascade);
    }
}
