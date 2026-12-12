using System.ComponentModel.DataAnnotations;

namespace HotelBooking.Core.Models;

/// <summary>
/// Compte utilisateur. Les administrateurs, employés ET clients sont dans la même table,
/// distingués par <see cref="Role"/> (plus simple qu'une table par type).
/// </summary>
public class User
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(160)]
    public string Email { get; set; } = "";

    /// <summary>Hash BCrypt, jamais le mot de passe en clair.</summary>
    [Required, MaxLength(100)]
    public string PasswordHash { get; set; } = "";

    [MaxLength(30)]
    public string? Phone { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    public UserRole Role { get; set; } = UserRole.Client;

    /// <summary>Un compte désactivé ne peut plus se connecter.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<Booking> Bookings { get; set; } = new();
}

/// <summary>Catégorie de chambre : tarif, capacité, description et photo.</summary>
public class RoomType
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string Name { get; set; } = "";

    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>Tarif par nuit.</summary>
    public decimal PricePerNight { get; set; }

    /// <summary>Nombre maximum de personnes.</summary>
    public int Capacity { get; set; } = 2;

    /// <summary>Équipements séparés par des virgules (ex : "Wi-Fi, Climatisation").</summary>
    [MaxLength(500)]
    public string? Amenities { get; set; }

    /// <summary>Image stockée dans la base pour être partagée entre les deux applications.</summary>
    public byte[]? ImageData { get; set; }

    [MaxLength(60)]
    public string? ImageContentType { get; set; }

    public List<Room> Rooms { get; set; } = new();

    public IEnumerable<string> AmenityList =>
        (Amenities ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>Chambre physique de l'hôtel.</summary>
public class Room
{
    public int Id { get; set; }

    /// <summary>Numéro affiché (ex : "101").</summary>
    [Required, MaxLength(10)]
    public string Number { get; set; } = "";

    public int Floor { get; set; }

    public int RoomTypeId { get; set; }
    public RoomType? RoomType { get; set; }

    /// <summary>
    /// Disponibilité générale : false = chambre hors service (travaux, maintenance).
    /// La disponibilité par dates est calculée à partir des réservations.
    /// </summary>
    public bool IsAvailable { get; set; } = true;

    [MaxLength(250)]
    public string? Notes { get; set; }

    public List<Booking> Bookings { get; set; } = new();
}

/// <summary>Réservation d'une chambre par un client pour une période.</summary>
public class Booking
{
    public int Id { get; set; }

    /// <summary>Référence unique, encodée dans le QR code du bon (ex : HB-20260512-AB12).</summary>
    [Required, MaxLength(30)]
    public string Reference { get; set; } = "";

    public int ClientId { get; set; }
    public User? Client { get; set; }

    public int RoomId { get; set; }
    public Room? Room { get; set; }

    /// <summary>Date d'arrivée.</summary>
    public DateOnly CheckIn { get; set; }

    /// <summary>Date de départ (la nuit du départ n'est pas facturée).</summary>
    public DateOnly CheckOut { get; set; }

    public int Guests { get; set; } = 1;

    public BookingStatus Status { get; set; } = BookingStatus.Pending;

    public decimal TotalPrice { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<Payment> Payments { get; set; } = new();

    public int Nights => Math.Max(0, CheckOut.DayNumber - CheckIn.DayNumber);
    public decimal AmountPaid => Payments.Sum(p => p.Amount);
    public decimal Balance => TotalPrice - AmountPaid;
}

/// <summary>Paiement (acompte ou solde) lié à une réservation.</summary>
public class Payment
{
    public int Id { get; set; }

    public int BookingId { get; set; }
    public Booking? Booking { get; set; }

    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

    public DateTime PaidAt { get; set; } = DateTime.Now;

    [MaxLength(250)]
    public string? Note { get; set; }
}
