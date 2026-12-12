using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Data;

/// <summary>
/// Au démarrage de chaque application : applique les migrations puis, sur une base vide,
/// crée uniquement le compte administrateur (sans lui, personne ne pourrait se connecter au back-office).
/// Aucune donnée de démonstration : types de chambre, chambres, clients... se saisissent dans le back-office.
/// </summary>
public static class DbInitializer
{
    public const string AdminEmail = "admin@hotel.com";
    public const string AdminPassword = "Admin@123";

    /// <summary>Mot de passe initial donné aux clients créés par l'import Excel/CSV.</summary>
    public const string ClientPassword = "Client@123";

    public static async Task InitializeAsync(IDbContextFactory<HotelDbContext> factory, ILogger logger)
    {
        await using var db = await factory.CreateDbContextAsync();
        try
        {
            await db.Database.MigrateAsync(); // crée la base/les tables si besoin (la base elle-même doit exister)
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Connexion à la base MySQL impossible");
            throw new InvalidOperationException(
                "Impossible de se connecter à la base MySQL « hotel_booking ». Vérifiez que MySQL est démarré, " +
                "que la base existe et que la chaîne de connexion (user-secrets) est correcte. Détail : " + ex.GetBaseException().Message, ex);
        }

        if (!await db.Users.AnyAsync())
        {
            await SeedAdminAsync(db);
            logger.LogInformation("Compte administrateur par défaut créé ({Email})", AdminEmail);
        }
    }

    private static async Task SeedAdminAsync(HotelDbContext db)
    {
        db.Users.Add(new User
        {
            FullName = "Administrateur",
            Email = AdminEmail,
            Role = UserRole.Admin,
            PasswordHash = AuthService.Hash(AdminPassword)
        });
        await db.SaveChangesAsync();
    }
}
