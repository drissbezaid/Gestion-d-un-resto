using System.ComponentModel.DataAnnotations;

namespace Gestion_d_un_resto.Models;

public class Client
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire."), StringLength(50)]
    public string Nom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le prénom est obligatoire."), StringLength(50), Display(Name = "Prénom")]
    public string Prenom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Le téléphone est obligatoire."), Phone, StringLength(20), Display(Name = "Téléphone")]
    public string Telephone { get; set; } = string.Empty;

    [EmailAddress, StringLength(100)]
    public string? Email { get; set; }

    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<Commande> Commandes { get; set; } = new List<Commande>();
    public ICollection<Coupon> Coupons { get; set; } = new List<Coupon>();

    public string NomComplet => $"{Prenom} {Nom}";

    public Reservation Reserver(DateTime dateHeure, int nbPersonnes)
    {
        if (dateHeure <= DateTime.Now)
            throw new InvalidOperationException("La date de réservation doit être dans le futur.");
        var reservation = new Reservation
        {
            DateHeure = dateHeure,
            NbPersonnes = nbPersonnes,
            Statut = StatutReservation.EnAttente,
            Client = this
        };
        Reservations.Add(reservation);
        return reservation;
    }

    public void AnnulerReservation(Reservation reservation)
    {
        if (reservation.ClientId != Id)
            throw new InvalidOperationException("Cette réservation n'appartient pas à ce client.");
        reservation.Annuler();
    }
}

public class Table
{
    public int Id { get; set; }

    [Range(1, 999), Display(Name = "Numéro")]
    public int Numero { get; set; }

    [Range(1, 50), Display(Name = "Capacité")]
    public int Capacite { get; set; }

    public StatutTable Statut { get; set; } = StatutTable.Libre;

    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<CommandeSurPlace> Commandes { get; set; } = new List<CommandeSurPlace>();

    /// <summary>Nécessite que Reservations soit chargé (Include).</summary>
    public bool EstDisponible(DateTime dateHeure, int? reservationIgnoreeId = null) =>
        !Reservations.Any(r => r.Id != reservationIgnoreeId
                               && r.Statut == StatutReservation.Confirmee
                               && Math.Abs((r.DateHeure - dateHeure).TotalHours) < Reservation.DureeHeures);

    public void ChangerStatut(StatutTable statut) => Statut = statut;
}

public class Reservation
{
    /// <summary>Durée pendant laquelle une table réservée est bloquée.</summary>
    public const double DureeHeures = 2;

    public int Id { get; set; }

    [Display(Name = "Date et heure")]
    public DateTime DateHeure { get; set; }

    [Range(1, 50), Display(Name = "Nombre de personnes")]
    public int NbPersonnes { get; set; }

    public StatutReservation Statut { get; set; } = StatutReservation.EnAttente;

    public int ClientId { get; set; }
    public Client? Client { get; set; }

    public ICollection<Table> Tables { get; set; } = new List<Table>();

    public void Confirmer(IReadOnlyCollection<Table> tables)
    {
        if (Statut != StatutReservation.EnAttente)
            throw new InvalidOperationException("Seule une réservation en attente peut être confirmée.");
        if (tables.Count == 0)
            throw new InvalidOperationException("Choisissez au moins une table.");
        if (tables.Sum(t => t.Capacite) < NbPersonnes)
            throw new InvalidOperationException("La capacité des tables choisies est insuffisante.");

        Tables.Clear();
        foreach (var t in tables)
        {
            Tables.Add(t);
            if (DateHeure.Date == DateTime.Today && t.Statut == StatutTable.Libre)
                t.ChangerStatut(StatutTable.Reservee);
        }
        Statut = StatutReservation.Confirmee;
    }

    public void Annuler()
    {
        if (Statut is StatutReservation.Annulee or StatutReservation.Honoree)
            throw new InvalidOperationException("Cette réservation ne peut plus être annulée.");
        foreach (var t in Tables.Where(t => t.Statut == StatutTable.Reservee))
            t.ChangerStatut(StatutTable.Libre);
        Statut = StatutReservation.Annulee;
    }

    public void Honorer()
    {
        if (Statut != StatutReservation.Confirmee)
            throw new InvalidOperationException("Seule une réservation confirmée peut être honorée.");
        foreach (var t in Tables)
            t.ChangerStatut(StatutTable.Occupee);
        Statut = StatutReservation.Honoree;
    }
}
