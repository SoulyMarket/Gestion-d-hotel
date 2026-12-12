using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Core.Data;

/// <summary>Contexte EF Core : correspond à la base MySQL "hotel_booking" (partagée par les 2 applications).</summary>
public class HotelDbContext : DbContext
{
    public HotelDbContext(DbContextOptions<HotelDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // --- Utilisateurs : e-mail unique, rôle enregistré en texte lisible ---
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        });

        // --- Types de chambre : tarif en décimal, image en gros BLOB ---
        b.Entity<RoomType>(e =>
        {
            e.Property(t => t.PricePerNight).HasPrecision(10, 2);
            e.Property(t => t.ImageData).HasColumnType("longblob");
        });

        // --- Chambres : numéro unique ---
        b.Entity<Room>(e =>
        {
            e.HasIndex(r => r.Number).IsUnique();
            e.HasOne(r => r.RoomType).WithMany(t => t.Rooms).HasForeignKey(r => r.RoomTypeId)
                .OnDelete(DeleteBehavior.Restrict); // on ne supprime pas un type encore utilisé
        });

        // --- Réservations ---
        b.Entity<Booking>(e =>
        {
            e.HasIndex(x => x.Reference).IsUnique();
            e.HasIndex(x => new { x.RoomId, x.CheckIn, x.CheckOut }); // accélère le test de chevauchement
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.TotalPrice).HasPrecision(10, 2);
            e.Ignore(x => x.Nights);
            e.Ignore(x => x.AmountPaid);
            e.Ignore(x => x.Balance);
            e.HasOne(x => x.Client).WithMany(u => u.Bookings).HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Room).WithMany(r => r.Bookings).HasForeignKey(x => x.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // --- Paiements : supprimés avec leur réservation ---
        b.Entity<Payment>(e =>
        {
            e.Property(p => p.Amount).HasPrecision(10, 2);
            e.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
            e.HasOne(p => p.Booking).WithMany(x => x.Payments).HasForeignKey(p => p.BookingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RoomType>().Ignore(t => t.AmenityList);
    }
}
