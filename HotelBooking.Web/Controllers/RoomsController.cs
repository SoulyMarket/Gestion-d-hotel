using HotelBooking.Core.Services;
using HotelBooking.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>Catalogue des chambres : recherche par dates / type / personnes, fiche détaillée, photos.</summary>
[Route("chambres")]
public class RoomsController : Controller
{
    private readonly RoomTypeService _types;
    private readonly RoomService _rooms;

    public RoomsController(RoomTypeService types, RoomService rooms)
    {
        _types = types;
        _rooms = rooms;
    }

    /// <summary>
    /// Liste des types de chambre. Avec des dates valides, chaque carte indique le nombre de chambres libres
    /// et le prix total du séjour. Avec ?partial=true on ne renvoie que les cartes (appel fetch d'Alpine.js).
    /// </summary>
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] RoomSearchVm search, [FromQuery] bool partial = false)
    {
        var vm = new RoomListVm { Search = search, AllTypes = await _types.ListAllAsync() };

        var types = vm.AllTypes.Where(t => t.Capacity >= search.Guests);
        if (search.TypeId.HasValue) types = types.Where(t => t.Id == search.TypeId.Value);

        // Disponibilités : seulement si les dates sont valides
        Dictionary<int, int>? free = null;
        if (search.CheckIn.HasValue || search.CheckOut.HasValue)
        {
            vm.Error = StayValidation.Check(search.CheckIn, search.CheckOut);
            if (vm.Error == null)
            {
                var available = await _rooms.FindAvailableAsync(search.CheckIn!.Value, search.CheckOut!.Value, null, search.Guests);
                free = available.GroupBy(r => r.RoomTypeId).ToDictionary(g => g.Key, g => g.Count());
            }
        }

        vm.Cards = types.Select(t => new RoomCard
        {
            Type = t,
            Available = free == null ? null : free.GetValueOrDefault(t.Id),
            Total = free == null ? null : t.PricePerNight * search.Nights
        }).ToList();

        if (free != null && !search.ShowSoldOut)
            vm.Cards = vm.Cards.Where(c => c.Available > 0).ToList();

        vm.Cards = search.Sort == "prix-desc"
            ? vm.Cards.OrderByDescending(c => c.Type.PricePerNight).ToList()
            : vm.Cards.OrderBy(c => c.Type.PricePerNight).ToList();

        return partial ? PartialView("_RoomCards", vm) : View(vm);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, [FromQuery] RoomSearchVm search)
    {
        var type = await _types.GetAsync(id);
        if (type == null) return NotFound();

        var vm = new RoomDetailsVm { Type = type, Search = search };
        if (search.CheckIn.HasValue || search.CheckOut.HasValue)
        {
            vm.Error = StayValidation.Check(search.CheckIn, search.CheckOut);
            if (vm.Error == null)
            {
                var available = await _rooms.FindAvailableAsync(search.CheckIn!.Value, search.CheckOut!.Value, id, search.Guests);
                vm.Available = available.Count;
            }
        }
        return View(vm);
    }

    /// <summary>Photo du type de chambre (lue dans la base) ou un visuel de remplacement.</summary>
    [HttpGet("{id:int}/photo")]
    [ResponseCache(Duration = 3600)]
    public async Task<IActionResult> Photo(int id)
    {
        var image = await _types.GetImageAsync(id);
        if (image == null) return Content(PlaceholderSvg, "image/svg+xml");
        return File(image.Value.Data, image.Value.ContentType);
    }

    private const string PlaceholderSvg =
        "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 800 500'>" +
        "<defs><linearGradient id='g' x1='0' y1='0' x2='1' y2='1'><stop offset='0' stop-color='#0E3B4A'/><stop offset='1' stop-color='#1F6F78'/></linearGradient></defs>" +
        "<rect width='800' height='500' fill='url(#g)'/>" +
        "<g fill='none' stroke='#B8893B' stroke-width='6' stroke-linecap='round' transform='translate(300 160) scale(8)'>" +
        "<path d='M2 4v16M2 8h18a2 2 0 0 1 2 2v10M2 17h20M6 8v9'/></g></svg>";
}

/// <summary>Règles de validation des dates de séjour, partagées par les contrôleurs.</summary>
public static class StayValidation
{
    /// <summary>Retourne un message d'erreur en français, ou null si les dates sont valides.</summary>
    public static string? Check(DateOnly? checkIn, DateOnly? checkOut)
    {
        if (checkIn == null || checkOut == null) return "Indiquez la date d'arrivée et la date de départ.";
        if (checkIn.Value < DateOnly.FromDateTime(DateTime.Today)) return "La date d'arrivée ne peut pas être dans le passé.";
        if (checkOut.Value <= checkIn.Value) return "La date de départ doit être après la date d'arrivée.";
        if (checkOut.Value.DayNumber - checkIn.Value.DayNumber > 60) return "Un séjour ne peut pas dépasser 60 nuits.";
        return null;
    }
}
