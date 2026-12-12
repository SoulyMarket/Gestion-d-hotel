namespace HotelBooking.Core.Models;

/// <summary>Rôle d'un utilisateur (stocké en texte dans la base).</summary>
public enum UserRole
{
    Admin,
    Employee,
    Client
}

/// <summary>Statut d'une réservation.</summary>
public enum BookingStatus
{
    Pending,    // En attente
    Confirmed,  // Confirmée
    Cancelled,  // Annulée
    CheckedOut  // Terminée (départ effectué)
}

/// <summary>Mode de paiement.</summary>
public enum PaymentMethod
{
    Cash,
    Card,
    Transfer
}

/// <summary>Libellés français affichés dans les deux applications.</summary>
public static class EnumLabels
{
    public static string ToFrench(this UserRole role) => role switch
    {
        UserRole.Admin => "Administrateur",
        UserRole.Employee => "Employé",
        _ => "Client"
    };

    public static string ToFrench(this BookingStatus status) => status switch
    {
        BookingStatus.Pending => "En attente",
        BookingStatus.Confirmed => "Confirmée",
        BookingStatus.Cancelled => "Annulée",
        BookingStatus.CheckedOut => "Terminée",
        _ => status.ToString()
    };

    public static string ToFrench(this PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Espèces",
        PaymentMethod.Card => "Carte bancaire",
        PaymentMethod.Transfer => "Virement",
        _ => method.ToString()
    };
}
