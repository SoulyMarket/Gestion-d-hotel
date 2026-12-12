using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using HotelBooking.Web.Helpers;
using HotelBooking.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>Réservation d'une chambre, liste "Mes réservations", bon PDF. Réservé aux clients connectés.</summary>
[Authorize]
public class BookingsController : Controller
{
    private readonly RoomTypeService _types;
    private readonly RoomService _rooms;
    private readonly BookingService _bookings;
    private readonly VoucherService _voucher;
    private readonly BookingNotifier _notifier;

    public BookingsController(RoomTypeService types, RoomService rooms, BookingService bookings,
                              VoucherService voucher, BookingNotifier notifier)
    {
        _types = types;
        _rooms = rooms;
        _bookings = bookings;
        _voucher = voucher;
        _notifier = notifier;
    }

    // ------------------------------------------------------------ Nouvelle réservation

    /// <summary>Récapitulatif avant validation (arrive depuis la fiche d'une chambre).</summary>
    [HttpGet("/reservations/nouvelle")]
    public async Task<IActionResult> New(int type, DateOnly? arrivee, DateOnly? depart, int personnes = 2)
    {
        var roomType = await _types.GetAsync(type);
        if (roomType == null) return NotFound();

        var error = StayValidation.Check(arrivee, depart);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction("Details", "Rooms", new { id = type });
        }

        var vm = new BookingFormVm { RoomTypeId = type, CheckIn = arrivee!.Value, CheckOut = depart!.Value, Guests = personnes, Type = roomType };
        await CheckAvailabilityAsync(vm);
        return View(vm);
    }

    /// <summary>Validation : on cherche une chambre libre du type demandé puis on la réserve.</summary>
    [HttpPost("/reservations/nouvelle"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookingFormVm vm)
    {
        var roomType = await _types.GetAsync(vm.RoomTypeId);
        if (roomType == null) return NotFound();
        vm.Type = roomType;

        var error = StayValidation.Check(vm.CheckIn, vm.CheckOut);
        if (error != null) ModelState.AddModelError("", error);
        if (vm.Guests > roomType.Capacity)
            ModelState.AddModelError(nameof(vm.Guests), $"Ce type de chambre accueille {roomType.Capacity} personne(s) au maximum.");
        if (!ModelState.IsValid) return View("New", vm);

        // Plusieurs chambres du même type peuvent être libres ; si quelqu'un réserve l'une d'elles
        // entre-temps, la règle anti double-réservation du service nous renvoie une erreur et on essaie la suivante.
        var candidates = await _rooms.FindAvailableAsync(vm.CheckIn, vm.CheckOut, vm.RoomTypeId, vm.Guests);
        Booking? created = null;
        foreach (var room in candidates)
        {
            try
            {
                created = await _bookings.CreateAsync(new NewBooking(User.UserId(), room.Id, vm.CheckIn, vm.CheckOut,
                    vm.Guests, vm.Notes, BookingStatus.Confirmed));
                break;
            }
            catch (BusinessException) { /* chambre prise entre-temps : on essaie la suivante */ }
        }

        if (created == null)
        {
            ModelState.AddModelError("", "Désolé, ce type de chambre n'est plus disponible pour ces dates. Essayez d'autres dates ou un autre type.");
            return View("New", vm);
        }

        _notifier.QueueConfirmation(created.Id); // e-mail avec bon PDF, envoyé en arrière-plan
        TempData["Success"] = "Votre réservation est confirmée. Un e-mail avec votre bon PDF vous a été envoyé.";
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    // ------------------------------------------------------------ Mes réservations

    [HttpGet("/mes-reservations")]
    public async Task<IActionResult> Mine(string? q, BookingStatus? statut, string? periode, string? tri, int page = 1)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var query = new BookingQuery
        {
            ClientId = User.UserId(),
            Search = q,
            Status = statut,
            Page = page,
            PageSize = 6,
            From = periode == "avenir" ? today : null,
            To = periode == "passees" ? today.AddDays(-1) : null
        };
        (query.SortBy, query.Descending) = tri switch
        {
            "arrivee-asc" => ("checkin", false),
            "prix-desc" => ("price", true),
            "prix-asc" => ("price", false),
            _ => ("checkin", true)
        };

        var vm = new MyBookingsVm
        {
            Result = await _bookings.SearchAsync(query),
            Search = q, Status = statut, Period = periode ?? "", Sort = tri ?? "arrivee-desc"
        };
        return View(vm);
    }

    [HttpGet("/reservations/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var booking = await GetOwnBookingAsync(id);
        return booking == null ? NotFound() : View(booking);
    }

    // ------------------------------------------------------------ Bon PDF, annulation, renvoi d'e-mail

    /// <summary>Le client peut re-télécharger son bon à tout moment.</summary>
    [HttpGet("/reservations/{id:int}/bon.pdf")]
    public async Task<IActionResult> Voucher(int id)
    {
        var booking = await GetOwnBookingAsync(id);
        if (booking == null) return NotFound();
        return File(_voucher.GeneratePdf(booking), "application/pdf", $"bon-{booking.Reference}.pdf");
    }

    [HttpPost("/reservations/{id:int}/annuler"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        try
        {
            await _bookings.CancelByClientAsync(id, User.UserId());
            TempData["Success"] = "Votre réservation a été annulée.";
        }
        catch (BusinessException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("/reservations/{id:int}/renvoyer-email"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendEmail(int id)
    {
        if (await GetOwnBookingAsync(id) == null) return NotFound();
        _notifier.QueueConfirmation(id);
        TempData["Success"] = "L'e-mail de confirmation vous a été renvoyé.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ------------------------------------------------------------ Aides

    /// <summary>Retourne la réservation seulement si elle appartient au client connecté.</summary>
    private async Task<Booking?> GetOwnBookingAsync(int id)
    {
        var booking = await _bookings.GetAsync(id);
        return booking != null && booking.ClientId == User.UserId() ? booking : null;
    }

    private async Task CheckAvailabilityAsync(BookingFormVm vm)
    {
        var free = await _rooms.FindAvailableAsync(vm.CheckIn, vm.CheckOut, vm.RoomTypeId, vm.Guests);
        if (free.Count == 0)
            ModelState.AddModelError("", "Plus aucune chambre de ce type n'est disponible pour ces dates.");
    }
}
