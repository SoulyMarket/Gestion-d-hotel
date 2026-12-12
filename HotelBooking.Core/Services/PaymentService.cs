using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Services;

public class PaymentQuery : ListQuery
{
    public int? BookingId { get; set; }
    public PaymentMethod? Method { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

/// <summary>Paiements (acomptes, soldes) liés aux réservations.</summary>
public class PaymentService
{
    private readonly IDbContextFactory<HotelDbContext> _factory;
    private readonly ILogger<PaymentService> _log;

    public PaymentService(IDbContextFactory<HotelDbContext> factory, ILogger<PaymentService> log)
    {
        _factory = factory;
        _log = log;
    }

    public async Task<PagedResult<Payment>> SearchAsync(PaymentQuery q)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.Payments.AsNoTracking()
            .Include(p => p.Booking).ThenInclude(b => b!.Client)
            .AsQueryable();

        if (q.BookingId.HasValue) query = query.Where(p => p.BookingId == q.BookingId.Value);
        if (q.Method.HasValue) query = query.Where(p => p.Method == q.Method.Value);
        if (q.From.HasValue) { var f = q.From.Value.ToDateTime(TimeOnly.MinValue); query = query.Where(p => p.PaidAt >= f); }
        if (q.To.HasValue) { var t = q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue); query = query.Where(p => p.PaidAt < t); }
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(p => p.Booking!.Reference.Contains(s) || p.Booking.Client!.FullName.Contains(s)
                                     || (p.Note != null && p.Note.Contains(s)));
        }

        query = (q.SortBy, q.Descending) switch
        {
            ("amount", false) => query.OrderBy(p => p.Amount),
            ("amount", true) => query.OrderByDescending(p => p.Amount),
            ("reference", false) => query.OrderBy(p => p.Booking!.Reference),
            ("reference", true) => query.OrderByDescending(p => p.Booking!.Reference),
            ("method", false) => query.OrderBy(p => p.Method),
            ("method", true) => query.OrderByDescending(p => p.Method),
            ("date", false) => query.OrderBy(p => p.PaidAt),
            _ => query.OrderByDescending(p => p.PaidAt)
        };
        return await query.ToPagedAsync(q);
    }

    /// <summary>Enregistre un paiement. Le montant ne peut pas dépasser le solde restant de la réservation.</summary>
    public async Task<Payment> AddAsync(int bookingId, decimal amount, PaymentMethod method, string? note)
    {
        if (amount <= 0) throw new BusinessException("Le montant doit être supérieur à 0.");

        await using var db = await _factory.CreateDbContextAsync();
        var booking = await db.Bookings.Include(b => b.Payments).FirstOrDefaultAsync(b => b.Id == bookingId)
                      ?? throw new BusinessException("Réservation introuvable.");
        if (booking.Status == BookingStatus.Cancelled)
            throw new BusinessException("Impossible d'enregistrer un paiement sur une réservation annulée.");
        if (amount > booking.Balance)
            throw new BusinessException($"Le montant dépasse le solde restant ({booking.Balance:N2} €).");

        var payment = new Payment { BookingId = bookingId, Amount = amount, Method = method, Note = note, PaidAt = DateTime.Now };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        _log.LogInformation("Paiement de {Amount} € ({Method}) sur {Reference}", amount, method, booking.Reference);
        return payment;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var payment = await db.Payments.FindAsync(id);
        if (payment == null) return;
        db.Payments.Remove(payment);
        await db.SaveChangesAsync();
        _log.LogInformation("Paiement {Id} supprimé", id);
    }
}
