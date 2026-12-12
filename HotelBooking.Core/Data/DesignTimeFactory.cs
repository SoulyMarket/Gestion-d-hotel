using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HotelBooking.Core.Data;

/// <summary>
/// Utilisée uniquement par les outils "dotnet ef migrations ..." (aucune connexion n'est ouverte
/// pour créer une migration, la chaîne ci-dessous n'est donc qu'un exemple).
/// </summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<HotelDbContext>
{
    public HotelDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<HotelDbContext>()
            .UseMySql("Server=localhost;Database=hotel_booking;User=root;Password=x",
                      new MySqlServerVersion(new Version(8, 0, 36)))
            .Options;
        return new HotelDbContext(options);
    }
}
