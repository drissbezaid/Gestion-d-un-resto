using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Gestion_d_un_resto.Models;

public class Role
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le libellé est obligatoire."), StringLength(50), Display(Name = "Libellé")]
    public string Libelle { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Description { get; set; }

    public ICollection<Employe> Employes { get; set; } = new List<Employe>();

    public bool EstRoleSysteme => Roles.RolesSysteme.Contains(Libelle);
}

public class Employe
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string Nom { get; set; } = string.Empty;

    [Required, StringLength(50), Display(Name = "Prénom")]
    public string Prenom { get; set; } = string.Empty;

    [Required, StringLength(20), Display(Name = "Téléphone")]
    public string Telephone { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Email { get; set; }

    [DataType(DataType.Date), Display(Name = "Date d'embauche")]
    public DateTime DateEmbauche { get; set; } = DateTime.Today;

    public decimal Salaire { get; set; }

    [Required, StringLength(50)]
    public string Login { get; set; } = string.Empty;

    /// <summary>Mot de passe haché (jamais stocké en clair).</summary>
    public string MotDePasseHash { get; set; } = string.Empty;

    [Display(Name = "Rôle")]
    public int RoleId { get; set; }
    public Role? Role { get; set; }

    public ICollection<Commande> Commandes { get; set; } = new List<Commande>();
    public ICollection<Vente> Ventes { get; set; } = new List<Vente>();
    public ICollection<Approvisionnement> Approvisionnements { get; set; } = new List<Approvisionnement>();
    public ICollection<CreneauHoraire> Creneaux { get; set; } = new List<CreneauHoraire>();
    public ICollection<Tache> Taches { get; set; } = new List<Tache>();

    public string NomComplet => $"{Prenom} {Nom}";

    public void DefinirMotDePasse(string motDePasse, IPasswordHasher<Employe> hasher) =>
        MotDePasseHash = hasher.HashPassword(this, motDePasse);

    public bool SAuthentifier(string motDePasse, IPasswordHasher<Employe> hasher) =>
        !string.IsNullOrEmpty(MotDePasseHash)
        && hasher.VerifyHashedPassword(this, MotDePasseHash, motDePasse) != PasswordVerificationResult.Failed;

    /// <summary>Nécessite Creneaux chargé.</summary>
    public List<CreneauHoraire> ConsulterPlanning(DateTime debut, DateTime fin) =>
        Creneaux.Where(c => c.Date.Date >= debut.Date && c.Date.Date <= fin.Date)
                .OrderBy(c => c.Date).ThenBy(c => c.HeureDebut)
                .ToList();
}

public class CreneauHoraire : IValidatableObject
{
    public int Id { get; set; }

    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    [DataType(DataType.Time), Display(Name = "Heure de début")]
    public TimeSpan HeureDebut { get; set; } = new(9, 0, 0);

    [DataType(DataType.Time), Display(Name = "Heure de fin")]
    public TimeSpan HeureFin { get; set; } = new(17, 0, 0);

    [Display(Name = "Employé")]
    public int EmployeId { get; set; }
    public Employe? Employe { get; set; }

    public double DureeEnHeures() => (HeureFin - HeureDebut).TotalHours;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HeureFin <= HeureDebut)
            yield return new ValidationResult("L'heure de fin doit être après l'heure de début.", new[] { nameof(HeureFin) });
    }
}

public class Tache
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le libellé est obligatoire."), StringLength(100), Display(Name = "Libellé")]
    public string Libelle { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Display(Name = "Échéance")]
    public DateTime DateEcheance { get; set; } = DateTime.Today.AddDays(1);

    public StatutTache Statut { get; set; } = StatutTache.AFaire;

    [Display(Name = "Employé")]
    public int EmployeId { get; set; }
    public Employe? Employe { get; set; }

    public void ChangerStatut(StatutTache statut) => Statut = statut;
}
