using System.Security.Claims;
using HotelBooking.Core.Models;
using Microsoft.AspNetCore.Html;

namespace HotelBooking.Web.Helpers;

public static class WebHelpers
{
    /// <summary>Identifiant de l'utilisateur connecté (stocké dans le cookie).</summary>
    public static int UserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    /// <summary>Classe CSS du badge de statut d'une réservation.</summary>
    public static string BadgeClass(this BookingStatus status) => status switch
    {
        BookingStatus.Pending => "badge-pending",
        BookingStatus.Confirmed => "badge-confirmed",
        BookingStatus.Cancelled => "badge-cancelled",
        _ => "badge-done"
    };

    public static string Money(this decimal amount) => amount.ToString("C2");
    public static string MoneyShort(this decimal amount) => amount.ToString("C0");
}

/// <summary>Icônes SVG intégrées (style "trait", 24x24) : évite les emojis et toute dépendance externe.</summary>
public static class Icons
{
    private static readonly Dictionary<string, string> Paths = new()
    {
        ["calendar"] = "<rect x='3' y='4' width='18' height='18' rx='2'/><path d='M16 2v4M8 2v4M3 10h18'/>",
        ["users"] = "<path d='M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2'/><circle cx='9' cy='7' r='4'/><path d='M22 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75'/>",
        ["bed"] = "<path d='M2 4v16M2 8h18a2 2 0 0 1 2 2v10M2 17h20M6 8v9'/>",
        ["check"] = "<path d='M20 6 9 17l-5-5'/>",
        ["arrow-right"] = "<path d='M5 12h14M12 5l7 7-7 7'/>",
        ["menu"] = "<path d='M4 6h16M4 12h16M4 18h16'/>",
        ["x"] = "<path d='M18 6 6 18M6 6l12 12'/>",
        ["user"] = "<path d='M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2'/><circle cx='12' cy='7' r='4'/>",
        ["download"] = "<path d='M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3'/>",
        ["mail"] = "<rect width='20' height='16' x='2' y='4' rx='2'/><path d='m22 7-10 7L2 7'/>",
        ["phone"] = "<path d='M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72c.127.96.361 1.903.7 2.81a2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45c.907.339 1.85.573 2.81.7A2 2 0 0 1 22 16.92z'/>",
        ["map-pin"] = "<path d='M20 10c0 6-8 12-8 12S4 16 4 10a8 8 0 0 1 16 0z'/><circle cx='12' cy='10' r='3'/>",
        ["search"] = "<circle cx='11' cy='11' r='8'/><path d='m21 21-4.3-4.3'/>",
        ["log-out"] = "<path d='M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9'/>",
        ["chevron-down"] = "<path d='m6 9 6 6 6-6'/>",
        ["chevron-left"] = "<path d='m15 18-6-6 6-6'/>",
        ["chevron-right"] = "<path d='m9 18 6-6-6-6'/>",
        ["qr"] = "<rect x='3' y='3' width='7' height='7'/><rect x='14' y='3' width='7' height='7'/><rect x='3' y='14' width='7' height='7'/><path d='M14 14h3v3h-3zM20 14v.01M14 20h3M20 17v4'/>",
        ["shield"] = "<path d='M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z'/><path d='m9 12 2 2 4-4'/>",
        ["sparkles"] = "<path d='m12 3 1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9zM19 3v4M21 5h-4M5 17v4M7 19H3'/>",
        ["sun"] = "<circle cx='12' cy='12' r='4'/><path d='M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41'/>",
        ["alert"] = "<path d='M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0zM12 9v4M12 17h.01'/>",
        ["info"] = "<circle cx='12' cy='12' r='10'/><path d='M12 16v-4M12 8h.01'/>"
    };

    /// <summary>Retourne une icône décorative (aria-hidden) : le texte voisin porte le sens.</summary>
    public static IHtmlContent Svg(string name, string cssClass = "h-5 w-5")
    {
        var inner = Paths.TryGetValue(name, out var p) ? p : "";
        return new HtmlString(
            $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='1.8' " +
            $"stroke-linecap='round' stroke-linejoin='round' class='{cssClass}' aria-hidden='true'>{inner}</svg>");
    }
}
