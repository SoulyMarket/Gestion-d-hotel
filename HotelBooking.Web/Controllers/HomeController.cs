using HotelBooking.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

public class HomeController : Controller
{
    private readonly RoomTypeService _types;

    public HomeController(RoomTypeService types) => _types = types;

    [HttpGet("/")]
    public async Task<IActionResult> Index() => View(await _types.ListAllAsync());

    /// <summary>Page d'erreur conviviale (404, 500...).</summary>
    [HttpGet("/erreur/{code?}")]
    public IActionResult Error(int? code)
    {
        ViewData["Code"] = code ?? 500;
        Response.StatusCode = code ?? 500;
        return View();
    }
}
