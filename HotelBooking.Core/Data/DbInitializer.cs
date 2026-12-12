using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Data;

/// <summary>Au dÃ©marrage de chaque application : applique les migrations puis insÃ¨re les donnÃ©es de dÃ©monstration.</summary>
public static class DbInitializer
{
    public const string AdminEmail = "admin@hotel.com";
    public const string AdminPassword = "Admin@123";
    public const string EmployeePassword = "Employee@123";
    public const string ClientPassword = "Client@123";

    public static async Task InitializeAsync(IDbContextFactory<HotelDbContext> factory, ILogger logger)
    {
        await using var db = await factory.CreateDbContextAsync();
        try
        {
            await db.Database.MigrateAsync(); // crÃ©e la base/les tables si besoin (la base elle-mÃªme doit exister)
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Connexion Ã  la base MySQL impossible");
            throw new InvalidOperationException(
                "Impossible de se connecter Ã  la base MySQL Â« hotel_booking Â». VÃ©rifiez que MySQL est dÃ©marrÃ©, " +
                "que la base existe et que la chaÃ®ne de connexion (user-secrets) est correcte. DÃ©tail : " + ex.Message, ex);
        }

        if (!await db.Users.AnyAsync())
        {
            await SeedAsync(db);
            logger.LogInformation("DonnÃ©es de dÃ©monstration insÃ©rÃ©es");
        }
    }

    /// <summary>Lit une photo intégrée à la DLL (dossier SeedImages) pour les données de démonstration.</summary>
    private static byte[]? Image(string name)
    {
        var asm = typeof(DbInitializer).Assembly;
        using var stream = asm.GetManifestResourceStream($"HotelBooking.Core.SeedImages.{name}.jpg");
        if (stream == null) return null;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static async Task SeedAsync(HotelDbContext db)
    {
        // ---------- Utilisateurs ----------
        var admin = new User { FullName = "Administrateur", Email = AdminEmail, Role = UserRole.Admin, PasswordHash = AuthService.Hash(AdminPassword), Phone = "+33 4 93 00 00 01" };
        var employee = new User { FullName = "Camille Dubois", Email = "reception@hotel.com", Role = UserRole.Employee, PasswordHash = AuthService.Hash(EmployeePassword), Phone = "+33 4 93 00 00 02" };
        var clientHash = AuthService.Hash(ClientPassword); // mÃªme mot de passe pour les clients de dÃ©mo
        var clients = new[]
        {
            new User { FullName = "Sophie Martin", Email = "sophie.martin@example.com", Role = UserRole.Client, PasswordHash = clientHash, Phone = "06 12 34 56 78", Address = "14 rue des Lilas, Lyon" },
            new User { FullName = "Karim Benali", Email = "karim.benali@example.com", Role = UserRole.Client, PasswordHash = clientHash, Phone = "06 98 76 54 32", Address = "5 avenue Foch, Paris" },
            new User { FullName = "Emma Laurent", Email = "emma.laurent@example.com", Role = UserRole.Client, PasswordHash = clientHash, Phone = "07 11 22 33 44", Address = "20 quai Saint-Pierre, Marseille" },
            new User { FullName = "Lucas Moreau", Email = "lucas.moreau@example.com", Role = UserRole.Client, PasswordHash = clientHash, Phone = "06 55 44 33 22", Address = "8 place Bellecour, Lyon" }
        };
        db.Users.AddRange(admin, employee);
        db.Users.AddRange(clients);

        // ---------- Types de chambre ----------
        var standard = new RoomType { ImageData = Image("standard"), ImageContentType = "image/jpeg", Name = "Chambre Standard", PricePerNight = 89, Capacity = 2, Amenities = "Wi-Fi, Climatisation, TÃ©lÃ©vision, Salle de bain privative", Description = "Une chambre calme et lumineuse, idÃ©ale pour un sÃ©jour en couple ou en voyage d'affaires." };
        var deluxe = new RoomType { ImageData = Image("deluxe"), ImageContentType = "image/jpeg", Name = "Chambre Deluxe Vue Mer", PricePerNight = 139, Capacity = 2, Amenities = "Wi-Fi, Climatisation, Balcon, Vue sur la mer, Minibar", Description = "RÃ©veillez-vous face Ã  la MÃ©diterranÃ©e depuis votre balcon privÃ©." };
        var junior = new RoomType { ImageData = Image("junior"), ImageContentType = "image/jpeg", Name = "Suite Junior", PricePerNight = 189, Capacity = 3, Amenities = "Wi-Fi, Climatisation, Salon sÃ©parÃ©, Baignoire, Machine Ã  cafÃ©", Description = "Un espace salon sÃ©parÃ© et une salle de bain avec baignoire pour plus de confort." };
        var family = new RoomType { ImageData = Image("family"), ImageContentType = "image/jpeg", Name = "Suite Familiale", PricePerNight = 239, Capacity = 5, Amenities = "Wi-Fi, Climatisation, Deux chambres, Cuisine Ã©quipÃ©e, Balcon", Description = "Deux chambres communicantes et un coin cuisine : parfait pour les familles." };
        db.RoomTypes.AddRange(standard, deluxe, junior, family);

        // ---------- Chambres ----------
        var rooms = new List<Room>();
        void Add(string number, int floor, RoomType type, bool inService = true, string? note = null) =>
            rooms.Add(new Room { Number = number, Floor = floor, RoomType = type, IsAvailable = inService, Notes = note });
        Add("101", 1, standard); Add("102", 1, standard); Add("103", 1, standard); Add("104", 1, standard, false, "Peinture en cours");
        Add("201", 2, deluxe); Add("202", 2, deluxe); Add("203", 2, deluxe);
        Add("301", 3, junior); Add("302", 3, junior); Add("303", 3, junior);
        Add("401", 4, family); Add("402", 4, family);
        db.Rooms.AddRange(rooms);
        await db.SaveChangesAsync();

        // ---------- RÃ©servations d'exemple (relatives Ã  aujourd'hui, pour alimenter le tableau de bord) ----------
        var today = DateOnly.FromDateTime(DateTime.Today);
        Room R(string n) => rooms.First(r => r.Number == n);

        Booking Book(User client, string room, int inDays, int nights, BookingStatus status, int guests, decimal paidFraction, int n)
        {
            var r = R(room);
            var ci = today.AddDays(inDays);
            var co = ci.AddDays(nights);
            var b = new Booking
            {
                Reference = $"HB-{ci:yyyyMMdd}-{"DEMO"}{n}",
                Client = client, Room = r, CheckIn = ci, CheckOut = co, Guests = guests, Status = status,
                TotalPrice = r.RoomType!.PricePerNight * nights,
                CreatedAt = ci.ToDateTime(TimeOnly.MinValue).AddDays(-7)
            };
            if (paidFraction > 0)
                b.Payments.Add(new Payment
                {
                    Amount = Math.Round(b.TotalPrice * paidFraction, 2),
                    Method = n % 2 == 0 ? PaymentMethod.Card : PaymentMethod.Cash,
                    PaidAt = ci.ToDateTime(TimeOnly.MinValue).AddDays(-3),
                    Note = paidFraction < 1 ? "Acompte" : "Paiement intÃ©gral"
                });
            return b;
        }

        db.Bookings.AddRange(
            Book(clients[0], "101", -100, 3, BookingStatus.CheckedOut, 2, 1m, 1),
            Book(clients[1], "202", -70, 4, BookingStatus.CheckedOut, 2, 1m, 2),
            Book(clients[2], "301", -40, 2, BookingStatus.CheckedOut, 3, 1m, 3),
            Book(clients[3], "401", -35, 5, BookingStatus.CheckedOut, 4, 1m, 4),
            Book(clients[0], "102", -12, 3, BookingStatus.CheckedOut, 2, 1m, 5),
            Book(clients[1], "302", -2, 3, BookingStatus.Confirmed, 2, 1m, 6),      // occupÃ©e cette nuit
            Book(clients[2], "201", 0, 3, BookingStatus.Confirmed, 2, 0.5m, 7),     // arrivÃ©e aujourd'hui, acompte versÃ©
            Book(clients[3], "103", 0, 2, BookingStatus.Pending, 1, 0m, 8),         // arrivÃ©e aujourd'hui, impayÃ©e
            Book(clients[0], "203", 5, 3, BookingStatus.Confirmed, 2, 0.3m, 9),
            Book(clients[1], "303", 10, 2, BookingStatus.Pending, 3, 0m, 10),
            Book(clients[2], "402", 14, 4, BookingStatus.Confirmed, 5, 0.5m, 11),
            Book(clients[3], "101", 3, 2, BookingStatus.Cancelled, 2, 0m, 12));
        await db.SaveChangesAsync();
    }
}

