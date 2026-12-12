using System.ComponentModel.DataAnnotations;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.ViewModels;

// ------------------------------------------------------------------ Compte

public class LoginVm
{
    [Required(ErrorMessage = "L'adresse e-mail est obligatoire."), EmailAddress(ErrorMessage = "L'adresse e-mail n'est pas valide.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    public string Password { get; set; } = "";
}

public class RegisterVm
{
    [Required(ErrorMessage = "Le nom complet est obligatoire."), StringLength(120)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "L'adresse e-mail est obligatoire."), EmailAddress(ErrorMessage = "L'adresse e-mail n'est pas valide.")]
    public string Email { get; set; } = "";

    [Phone(ErrorMessage = "Le numéro de téléphone n'est pas valide.")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Le mot de passe est obligatoire."), MinLength(8, ErrorMessage = "Le mot de passe doit contenir au moins 8 caractères.")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Veuillez confirmer le mot de passe."), Compare(nameof(Password), ErrorMessage = "Les mots de passe ne correspondent pas.")]
    public string ConfirmPassword { get; set; } = "";
}

// ------------------------------------------------------------------ Chambres

/// <summary>Critères de recherche : les noms d'URL sont en français (?arrivee=...&amp;depart=...).</summary>
public class RoomSearchVm
{
    [FromQuery(Name = "arrivee")] public DateOnly? CheckIn { get; set; }
    [FromQuery(Name = "depart")] public DateOnly? CheckOut { get; set; }
    [FromQuery(Name = "personnes")] public int Guests { get; set; } = 2;
    [FromQuery(Name = "type")] public int? TypeId { get; set; }
    [FromQuery(Name = "tri")] public string? Sort { get; set; }   // "prix" (défaut) ou "prix-desc"
    /// <summary>Case cochée = afficher aussi les types sans chambre libre (par défaut ils sont masqués).</summary>
    [FromQuery(Name = "complets")] public bool ShowSoldOut { get; set; }

    public bool HasDates => CheckIn.HasValue && CheckOut.HasValue;
    public int Nights => HasDates ? Math.Max(0, CheckOut!.Value.DayNumber - CheckIn!.Value.DayNumber) : 0;
}

public class RoomCard
{
    public RoomType Type { get; set; } = null!;
    /// <summary>Nombre de chambres libres (null = pas de dates saisies).</summary>
    public int? Available { get; set; }
    public decimal? Total { get; set; }
}

public class RoomListVm
{
    public RoomSearchVm Search { get; set; } = new();
    public List<RoomCard> Cards { get; set; } = new();
    public List<RoomType> AllTypes { get; set; } = new();
    public string? Error { get; set; }
}

public class RoomDetailsVm
{
    public RoomType Type { get; set; } = null!;
    public RoomSearchVm Search { get; set; } = new();
    public int? Available { get; set; }
    public string? Error { get; set; }
}

// ------------------------------------------------------------------ Réservations

public class BookingFormVm
{
    public int RoomTypeId { get; set; }

    public DateOnly CheckIn { get; set; }
    public DateOnly CheckOut { get; set; }

    [Range(1, 20, ErrorMessage = "Indiquez le nombre de personnes.")]
    public int Guests { get; set; } = 2;

    [StringLength(500, ErrorMessage = "La remarque ne peut pas dépasser 500 caractères.")]
    public string? Notes { get; set; }

    public RoomType? Type { get; set; }
    public int Nights => Math.Max(0, CheckOut.DayNumber - CheckIn.DayNumber);
    public decimal Total => (Type?.PricePerNight ?? 0) * Nights;
}

public class MyBookingsVm
{
    public PagedResult<Booking> Result { get; set; } = null!;
    public string? Search { get; set; }
    public BookingStatus? Status { get; set; }
    public string Period { get; set; } = "";       // "", "avenir", "passees"
    public string Sort { get; set; } = "arrivee-desc";
}
