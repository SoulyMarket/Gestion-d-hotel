using System.Globalization;
using HotelBooking.Core;
using HotelBooking.Core.Data;
using HotelBooking.Core.Logging;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// --- Logs : fichier "logs/web-AAAAMMJJ.log" (Serilog) ---
LoggingSetup.Configure("web", builder.Environment.ContentRootPath);
builder.Host.UseSerilog();

// --- Services : MVC + base de données + services métier partagés avec l'application de bureau ---
builder.Services.AddControllersWithViews();
builder.Services.AddHotelCore(builder.Configuration);

// --- Authentification par cookie (le rôle du client est stocké dans le cookie) ---
builder.Services.AddAuthentication("HotelAuth")
    .AddCookie("HotelAuth", options =>
    {
        options.Cookie.Name = "HotelAzur.Auth";
        options.LoginPath = "/compte/connexion";
        options.AccessDeniedPath = "/compte/connexion";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// --- Tout le site est en français (dates, montants en euros) ---
var french = new CultureInfo("fr-FR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(french),
    SupportedCultures = new List<CultureInfo> { french },
    SupportedUICultures = new List<CultureInfo> { french }
});

// --- Migrations + données de démonstration au démarrage ---
using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<HotelDbContext>>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    await DbInitializer.InitializeAsync(factory, logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/erreur");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/erreur/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers(); // les routes sont déclarées sur les contrôleurs ([Route(...)])

try
{
    Log.Information("Site web démarré");
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}
