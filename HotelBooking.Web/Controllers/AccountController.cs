using System.Security.Claims;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using HotelBooking.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>Inscription, connexion et déconnexion des clients.</summary>
[Route("compte")]
public class AccountController : Controller
{
    private readonly AuthService _auth;

    public AccountController(AuthService auth) => _auth = auth;

    [HttpGet("connexion")]
    public IActionResult Login(string? returnUrl) => View(new LoginVm { });

    [HttpPost("connexion"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm vm, string? returnUrl)
    {
        if (!ModelState.IsValid) return View(vm);

        // Le site est réservé aux clients : les comptes du personnel passent par l'application de bureau.
        var user = await _auth.LoginAsync(vm.Email, vm.Password, UserRole.Client);
        if (user == null)
        {
            ModelState.AddModelError("", "Adresse e-mail ou mot de passe incorrect.");
            vm.Password = "";
            return View(vm);
        }

        await SignInAsync(user);
        return LocalRedirectOrHome(returnUrl);
    }

    [HttpGet("inscription")]
    public IActionResult Register() => View(new RegisterVm());

    [HttpPost("inscription"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        try
        {
            var user = await _auth.RegisterClientAsync(vm.FullName, vm.Email, vm.Password, vm.Phone);
            await SignInAsync(user);
            TempData["Success"] = "Bienvenue ! Votre compte a été créé.";
            return RedirectToAction("Index", "Home");
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError(nameof(vm.Email), ex.Message);
            vm.Password = vm.ConfirmPassword = ""; // on ne renvoie jamais les mots de passe dans la page
            return View(vm);
        }
    }

    [HttpPost("deconnexion"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("HotelAuth");
        return RedirectToAction("Index", "Home");
    }

    private async Task SignInAsync(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "HotelAuth"));
        await HttpContext.SignInAsync("HotelAuth", principal, new AuthenticationProperties { IsPersistent = true });
    }

    private IActionResult LocalRedirectOrHome(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
}
