using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Core.Services;

/// <summary>
/// Erreur "métier" (règle non respectée : chambre déjà réservée, e-mail déjà utilisé...).
/// Son message est en français et peut être affiché tel quel à l'utilisateur.
/// </summary>
public class BusinessException : Exception
{
    public BusinessException(string message) : base(message) { }
}

/// <summary>Paramètres communs à toutes les listes : recherche, tri, pagination.</summary>
public class ListQuery
{
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public bool Descending { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

/// <summary>Une page de résultats + le total, pour afficher la pagination.</summary>
public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}

public static class QueryableExtensions
{
    /// <summary>Applique la pagination (Skip/Take) et compte le total en une seule méthode.</summary>
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, ListQuery q)
    {
        var pageSize = Math.Clamp(q.PageSize, 1, 200);
        var total = await query.CountAsync();
        var page = Math.Clamp(q.Page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<T> { Items = items, Total = total, Page = page, PageSize = pageSize };
    }

    /// <summary>
    /// Réservations qui "bloquent" la chambre sur la période [checkIn, checkOut[ :
    /// seules les réservations En attente / Confirmées comptent, et deux périodes se chevauchent
    /// si chacune commence avant la fin de l'autre. Le jour de départ reste donc libre pour un nouvel arrivant.
    /// </summary>
    public static IQueryable<Booking> Blocking(this IQueryable<Booking> bookings, DateOnly checkIn, DateOnly checkOut) =>
        bookings.Where(b => (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed)
                            && b.CheckIn < checkOut && b.CheckOut > checkIn);
}
