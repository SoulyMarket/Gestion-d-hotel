using System.Globalization;
using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Core.Services;

public record MonthStat(string Label, int Bookings, decimal Revenue);

/// <summary>Chiffres affichés sur le tableau de bord du back-office.</summary>
public class DashboardData
{
    public int RoomsInService { get; set; }
    public int OccupiedTonight { get; set; }
    public double OccupancyPercent => RoomsInService == 0 ? 0 : Math.Round(100.0 * OccupiedTonight / RoomsInService, 0);
    public decimal RevenueThisMonth { get; set; }
    public decimal RevenueTotal { get; set; }
    public int PendingBookings { get; set; }
    public List<MonthStat> Months { get; set; } = new();
    public List<Booking> ArrivalsToday { get; set; } = new();
    public List<Booking> DeparturesToday { get; set; } = new();
    public List<Booking> UnpaidBookings { get; set; } = new();
    public decimal UnpaidAmount { get; set; }
}

public class DashboardService
{
    private readonly IDbContextFactory<HotelDbContext> _factory;

    public DashboardService(IDbContextFactory<HotelDbContext> factory) => _factory = factory;

    public async Task<DashboardData> GetAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var data = new DashboardData();

        // Taux d'occupation : chambres occupées cette nuit / chambres en service
        data.RoomsInService = await db.Rooms.CountAsync(r => r.IsAvailable);
        data.OccupiedTonight = await db.Bookings.Blocking(today, today.AddDays(1))
            .Select(b => b.RoomId).Distinct().CountAsync();

        // Chiffre d'affaires = somme des paiements encaissés
        data.RevenueThisMonth = await db.Payments.Where(p => p.PaidAt >= monthStart).SumAsync(p => (decimal?)p.Amount) ?? 0;
        data.RevenueTotal = await db.Payments.SumAsync(p => (decimal?)p.Amount) ?? 0;
        data.PendingBookings = await db.Bookings.CountAsync(b => b.Status == BookingStatus.Pending);

        // Réservations et encaissements par mois sur les 6 derniers mois
        var fr = new CultureInfo("fr-FR");
        var firstMonth = monthStart.AddMonths(-5);
        var firstMonthDate = DateOnly.FromDateTime(firstMonth);
        var checkIns = await db.Bookings.Where(b => b.Status != BookingStatus.Cancelled && b.CheckIn >= firstMonthDate)
            .Select(b => b.CheckIn).ToListAsync();
        var payments = await db.Payments.Where(p => p.PaidAt >= firstMonth).Select(p => new { p.PaidAt, p.Amount }).ToListAsync();
        for (var i = 0; i < 6; i++)
        {
            var m = firstMonth.AddMonths(i);
            data.Months.Add(new MonthStat(
                m.ToString("MMM yy", fr),
                checkIns.Count(d => d.Year == m.Year && d.Month == m.Month),
                payments.Where(p => p.PaidAt.Year == m.Year && p.PaidAt.Month == m.Month).Sum(p => p.Amount)));
        }

        // Alertes : arrivées / départs du jour et réservations impayées
        data.ArrivalsToday = await db.Bookings.AsNoTracking().Include(b => b.Client).Include(b => b.Room)
            .Where(b => b.CheckIn == today && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed))
            .OrderBy(b => b.Room!.Number).ToListAsync();
        data.DeparturesToday = await db.Bookings.AsNoTracking().Include(b => b.Client).Include(b => b.Room)
            .Where(b => b.CheckOut == today && b.Status == BookingStatus.Confirmed)
            .OrderBy(b => b.Room!.Number).ToListAsync();

        var unpaid = await db.Bookings.AsNoTracking().Include(b => b.Client).Include(b => b.Room).Include(b => b.Payments)
            .Where(b => b.Status != BookingStatus.Cancelled && b.TotalPrice > b.Payments.Sum(p => p.Amount))
            .OrderBy(b => b.CheckIn).ToListAsync();
        data.UnpaidAmount = unpaid.Sum(b => b.Balance);
        data.UnpaidBookings = unpaid.Take(10).ToList();
        return data;
    }
}
