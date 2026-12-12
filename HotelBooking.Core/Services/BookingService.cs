using System.Data;
using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Services;

public class BookingQuery : ListQuery
{
    public int? ClientId { get; set; }
    public BookingStatus? Status { get; set; }
    /// <summary>Filtre sur la date d'arrivée (bornes incluses).</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    /// <summary>Uniquement les réservations non soldées (hors annulées).</summary>
    public bool UnpaidOnly { get; set; }
}

/// <summary>Données nécessaires pour créer une réservation.</summary>
public record NewBooking(int ClientId, int RoomId, DateOnly CheckIn, DateOnly CheckOut, int Guests,
                         string? Notes = null, BookingStatus Status = BookingStatus.Pending);

/// <summary>Règles métier des réservations, dont la prévention des doubles réservations.</summary>
public class BookingService
{
    private static readonly Random Rng = new();
    private readonly IDbContextFactory<HotelDbContext> _factory;
    private readonly ILogger<BookingService> _log;

    public BookingService(IDbContextFactory<HotelDbContext> factory, ILogger<BookingService> log)
    {
        _factory = factory;
        _log = log;
    }

    // ---------------------------------------------------------------- Lecture

    public async Task<PagedResult<Booking>> SearchAsync(BookingQuery q)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.Bookings.AsNoTracking()
            .Include(b => b.Client).Include(b => b.Room).ThenInclude(r => r!.RoomType).Include(b => b.Payments)
            .AsQueryable();

        if (q.ClientId.HasValue) query = query.Where(b => b.ClientId == q.ClientId.Value);
        if (q.Status.HasValue) query = query.Where(b => b.Status == q.Status.Value);
        if (q.From.HasValue) query = query.Where(b => b.CheckIn >= q.From.Value);
        if (q.To.HasValue) query = query.Where(b => b.CheckIn <= q.To.Value);
        if (q.UnpaidOnly)
            query = query.Where(b => b.Status != BookingStatus.Cancelled && b.TotalPrice > b.Payments.Sum(p => p.Amount));
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(b => b.Reference.Contains(s) || b.Client!.FullName.Contains(s)
                                     || b.Client.Email.Contains(s) || b.Room!.Number.Contains(s));
        }

        query = (q.SortBy, q.Descending) switch
        {
            ("reference", false) => query.OrderBy(b => b.Reference),
            ("reference", true) => query.OrderByDescending(b => b.Reference),
            ("client", false) => query.OrderBy(b => b.Client!.FullName),
            ("client", true) => query.OrderByDescending(b => b.Client!.FullName),
            ("room", false) => query.OrderBy(b => b.Room!.Number),
            ("room", true) => query.OrderByDescending(b => b.Room!.Number),
            ("price", false) => query.OrderBy(b => b.TotalPrice),
            ("price", true) => query.OrderByDescending(b => b.TotalPrice),
            ("status", false) => query.OrderBy(b => b.Status),
            ("status", true) => query.OrderByDescending(b => b.Status),
            ("checkin", false) => query.OrderBy(b => b.CheckIn),
            _ => query.OrderByDescending(b => b.CheckIn) // par défaut : arrivées les plus récentes d'abord
        };
        return await query.ToPagedAsync(q);
    }

    public async Task<Booking?> GetAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Bookings.AsNoTracking()
            .Include(b => b.Client).Include(b => b.Room).ThenInclude(r => r!.RoomType).Include(b => b.Payments)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    // ---------------------------------------------------------------- Création / modification

    public async Task<Booking> CreateAsync(NewBooking n)
    {
        ValidateDates(n.CheckIn, n.CheckOut);
        if (n.CheckIn < DateOnly.FromDateTime(DateTime.Today))
            throw new BusinessException("La date d'arrivée ne peut pas être dans le passé.");

        await using var db = await _factory.CreateDbContextAsync();
        // Transaction "Serializable" : deux réservations simultanées de la même chambre ne peuvent pas passer toutes les deux.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var room = await LoadRoomForBookingAsync(db, n.RoomId, n.Guests);
        if (!await db.Users.AnyAsync(u => u.Id == n.ClientId))
            throw new BusinessException("Client introuvable.");
        await EnsureRoomFreeAsync(db, n.RoomId, n.CheckIn, n.CheckOut, null);

        var booking = new Booking
        {
            Reference = await NewReferenceAsync(db),
            ClientId = n.ClientId,
            RoomId = n.RoomId,
            CheckIn = n.CheckIn,
            CheckOut = n.CheckOut,
            Guests = n.Guests,
            Notes = n.Notes,
            Status = n.Status,
            TotalPrice = Price(room, n.CheckIn, n.CheckOut)
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        _log.LogInformation("Réservation {Reference} créée (chambre {Room}, {In} → {Out})",
            booking.Reference, room.Number, n.CheckIn, n.CheckOut);
        return booking;
    }

    /// <summary>Modifie les dates, la chambre, le nombre de personnes ou les notes d'une réservation active.</summary>
    public async Task<Booking> UpdateAsync(int id, int roomId, DateOnly checkIn, DateOnly checkOut, int guests, string? notes)
    {
        ValidateDates(checkIn, checkOut);
        await using var db = await _factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var booking = await db.Bookings.FindAsync(id) ?? throw new BusinessException("Réservation introuvable.");
        if (booking.Status is BookingStatus.Cancelled or BookingStatus.CheckedOut)
            throw new BusinessException("Une réservation annulée ou terminée ne peut plus être modifiée.");

        var room = await LoadRoomForBookingAsync(db, roomId, guests);
        await EnsureRoomFreeAsync(db, roomId, checkIn, checkOut, id); // on s'ignore soi-même

        booking.RoomId = roomId;
        booking.CheckIn = checkIn;
        booking.CheckOut = checkOut;
        booking.Guests = guests;
        booking.Notes = notes;
        booking.TotalPrice = Price(room, checkIn, checkOut);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        _log.LogInformation("Réservation {Reference} modifiée", booking.Reference);
        return booking;
    }

    // ---------------------------------------------------------------- Statut

    /// <summary>Transitions autorisées : En attente → Confirmée/Annulée, Confirmée → Terminée/Annulée, Annulée → En attente.</summary>
    private static readonly Dictionary<BookingStatus, BookingStatus[]> Transitions = new()
    {
        [BookingStatus.Pending] = new[] { BookingStatus.Confirmed, BookingStatus.Cancelled },
        [BookingStatus.Confirmed] = new[] { BookingStatus.CheckedOut, BookingStatus.Cancelled },
        [BookingStatus.Cancelled] = new[] { BookingStatus.Pending },
        [BookingStatus.CheckedOut] = Array.Empty<BookingStatus>()
    };

    public static IReadOnlyList<BookingStatus> AllowedNextStatuses(BookingStatus current) => Transitions[current];

    public async Task SetStatusAsync(int id, BookingStatus newStatus)
    {
        await using var db = await _factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var booking = await db.Bookings.FindAsync(id) ?? throw new BusinessException("Réservation introuvable.");
        if (booking.Status == newStatus) return;
        if (!Transitions[booking.Status].Contains(newStatus))
            throw new BusinessException($"Impossible de passer de « {booking.Status.ToFrench()} » à « {newStatus.ToFrench()} ».");

        // Rouvrir une réservation annulée : la chambre a pu être reprise entre-temps
        if (booking.Status == BookingStatus.Cancelled)
            await EnsureRoomFreeAsync(db, booking.RoomId, booking.CheckIn, booking.CheckOut, id);

        booking.Status = newStatus;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        _log.LogInformation("Réservation {Reference} → {Status}", booking.Reference, newStatus);
    }

    /// <summary>Annulation par le client lui-même (site web) : uniquement sa propre réservation, avant l'arrivée.</summary>
    public async Task CancelByClientAsync(int bookingId, int clientId)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId && b.ClientId == clientId)
                      ?? throw new BusinessException("Réservation introuvable.");
        if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
            throw new BusinessException("Cette réservation ne peut plus être annulée.");
        if (booking.CheckIn <= DateOnly.FromDateTime(DateTime.Today))
            throw new BusinessException("Une réservation ne peut plus être annulée à partir du jour d'arrivée.");

        booking.Status = BookingStatus.Cancelled;
        await db.SaveChangesAsync();
        _log.LogInformation("Réservation {Reference} annulée par le client", booking.Reference);
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var booking = await db.Bookings.FindAsync(id);
        if (booking == null) return;
        if (booking.Status != BookingStatus.Cancelled)
            throw new BusinessException("Annulez d'abord la réservation avant de la supprimer.");
        db.Bookings.Remove(booking); // ses paiements sont supprimés en cascade
        await db.SaveChangesAsync();
        _log.LogInformation("Réservation {Reference} supprimée", booking.Reference);
    }

    // ---------------------------------------------------------------- Règles internes

    private static void ValidateDates(DateOnly checkIn, DateOnly checkOut)
    {
        if (checkOut <= checkIn)
            throw new BusinessException("La date de départ doit être après la date d'arrivée.");
        if (checkOut.DayNumber - checkIn.DayNumber > 60)
            throw new BusinessException("Une réservation ne peut pas dépasser 60 nuits.");
    }

    private static decimal Price(Room room, DateOnly checkIn, DateOnly checkOut) =>
        room.RoomType!.PricePerNight * (checkOut.DayNumber - checkIn.DayNumber);

    private static async Task<Room> LoadRoomForBookingAsync(HotelDbContext db, int roomId, int guests)
    {
        var room = await db.Rooms.Include(r => r.RoomType).FirstOrDefaultAsync(r => r.Id == roomId)
                   ?? throw new BusinessException("Chambre introuvable.");
        if (!room.IsAvailable) throw new BusinessException($"La chambre {room.Number} est hors service.");
        if (guests < 1) throw new BusinessException("Indiquez au moins 1 personne.");
        if (guests > room.RoomType!.Capacity)
            throw new BusinessException($"La chambre {room.Number} accueille {room.RoomType.Capacity} personne(s) au maximum.");
        return room;
    }

    /// <summary>Cœur de la règle anti double-réservation : aucune réservation active ne doit chevaucher la période.</summary>
    private static async Task EnsureRoomFreeAsync(HotelDbContext db, int roomId, DateOnly checkIn, DateOnly checkOut, int? ignoreBookingId)
    {
        var conflict = await db.Bookings.Blocking(checkIn, checkOut)
            .Where(b => b.RoomId == roomId && b.Id != (ignoreBookingId ?? 0))
            .Select(b => new { b.Reference, b.CheckIn, b.CheckOut }).FirstOrDefaultAsync();
        if (conflict != null)
            throw new BusinessException(
                $"Cette chambre est déjà réservée du {conflict.CheckIn:dd/MM/yyyy} au {conflict.CheckOut:dd/MM/yyyy} ({conflict.Reference}).");
    }

    private static async Task<string> NewReferenceAsync(HotelDbContext db)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // sans 0/O/1/I pour éviter les confusions
        while (true)
        {
            var suffix = new string(Enumerable.Range(0, 4).Select(_ => alphabet[Rng.Next(alphabet.Length)]).ToArray());
            var reference = $"HB-{DateTime.Today:yyyyMMdd}-{suffix}";
            if (!await db.Bookings.AnyAsync(b => b.Reference == reference)) return reference;
        }
    }
}
