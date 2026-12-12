using System.Globalization;
using HotelBooking.Core.Models;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace HotelBooking_Admin.Helpers;

/// <summary>
/// Fonctions de mise en forme utilisées directement dans le XAML ({x:Bind helpers:Fmt.Money(Total)}).
/// Tout est en français (dates JJ/MM/AAAA, montants en euros).
/// </summary>
public static class Fmt
{
    private static readonly CultureInfo Fr = new("fr-FR");

    public static string Money(decimal amount) => amount.ToString("C2", Fr);
    public static string Date(DateOnly d) => d.ToString("dd/MM/yyyy", Fr);
    public static string DateTimeText(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", Fr);
    public static string DateShort(DateTime d) => d.ToString("dd/MM/yyyy", Fr);
    public static string DateRange(DateOnly checkIn, DateOnly checkOut) => $"{checkIn:dd/MM/yyyy} → {checkOut:dd/MM/yyyy}";
    public static string NightsText(DateOnly checkIn, DateOnly checkOut)
    {
        var nights = checkOut.DayNumber - checkIn.DayNumber;
        return $"{nights} nuit{(nights > 1 ? "s" : "")}";
    }
    public static string BalanceText(decimal balance) => balance > 0 ? Money(balance) : "Soldé";

    public static string Status(BookingStatus s) => s.ToFrench();
    public static string Role(UserRole r) => r.ToFrench();
    public static string Method(PaymentMethod m) => m.ToFrench();
    public static string ActiveText(bool active) => active ? "Actif" : "Désactivé";
    public static string InServiceText(bool inService) => inService ? "En service" : "Hors service";

    public static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility Hide(bool value) => value ? Visibility.Collapsed : Visibility.Visible;
    public static Visibility ShowIfText(string? s) => string.IsNullOrWhiteSpace(s) ? Visibility.Collapsed : Visibility.Visible;
    public static bool Not(bool value) => !value;

    // ---- Pastilles de statut : teinte semi-transparente (lisible en thème clair ET sombre, le texte garde sa couleur normale) ----
    private static SolidColorBrush Tint(byte r, byte g, byte b, byte alpha) =>
        new(Color.FromArgb(alpha, r, g, b));

    private static readonly SolidColorBrush Amber = Tint(0xF2, 0xA9, 0x00, 0x55);
    private static readonly SolidColorBrush Green = Tint(0x1E, 0x9E, 0x5A, 0x50);
    private static readonly SolidColorBrush Red = Tint(0xD1, 0x34, 0x38, 0x48);
    private static readonly SolidColorBrush Gray = Tint(0x80, 0x80, 0x80, 0x48);

    public static Brush StatusTint(BookingStatus s) => s switch
    {
        BookingStatus.Pending => Amber,
        BookingStatus.Confirmed => Green,
        BookingStatus.Cancelled => Red,
        _ => Gray
    };

    public static Brush ActiveTint(bool active) => active ? Green : Red;
    public static Brush BalanceTint(decimal balance) => balance > 0 ? Amber : Green;
}
