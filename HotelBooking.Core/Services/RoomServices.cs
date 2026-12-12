using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Services;

/// <summary>CRUD des types de chambre (tarif, capacité, image).</summary>
public class RoomTypeService
{
    private readonly IDbContextFactory<HotelDbContext> _factory;
    private readonly ILogger<RoomTypeService> _log;

    public RoomTypeService(IDbContextFactory<HotelDbContext> factory, ILogger<RoomTypeService> log)
    {
        _factory = factory;
        _log = log;
    }

    public async Task<PagedResult<RoomType>> SearchAsync(ListQuery q)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.RoomTypes.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(t => t.Name.Contains(s) || (t.Description != null && t.Description.Contains(s)));
        }
        query = (q.SortBy, q.Descending) switch
        {
            ("price", false) => query.OrderBy(t => t.PricePerNight),
            ("price", true) => query.OrderByDescending(t => t.PricePerNight),
            ("capacity", false) => query.OrderBy(t => t.Capacity),
            ("capacity", true) => query.OrderByDescending(t => t.Capacity),
            (_, true) => query.OrderByDescending(t => t.Name),
            _ => query.OrderBy(t => t.Name)
        };
        return await query.ToPagedAsync(q);
    }

    /// <summary>Tous les types, sans l'image (rapide) : listes déroulantes et site web.</summary>
    public async Task<List<RoomType>> ListAllAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.RoomTypes.AsNoTracking().OrderBy(t => t.PricePerNight)
            .Select(t => new RoomType
            {
                Id = t.Id, Name = t.Name, Description = t.Description, PricePerNight = t.PricePerNight,
                Capacity = t.Capacity, Amenities = t.Amenities,
                ImageContentType = t.ImageContentType // sert à savoir s'il y a une image sans la charger
            }).ToListAsync();
    }

    public async Task<RoomType?> GetAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.RoomTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
    }

    /// <summary>Retourne uniquement l'image (octets + type MIME) d'un type de chambre.</summary>
    public async Task<(byte[] Data, string ContentType)?> GetImageAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var t = await db.RoomTypes.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.ImageData, x.ImageContentType }).FirstOrDefaultAsync();
        if (t?.ImageData == null || t.ImageData.Length == 0) return null;
        return (t.ImageData, t.ImageContentType ?? "image/jpeg");
    }

    public async Task<RoomType> SaveAsync(RoomType type)
    {
        if (string.IsNullOrWhiteSpace(type.Name)) throw new BusinessException("Le nom est obligatoire.");
        if (type.PricePerNight <= 0) throw new BusinessException("Le tarif par nuit doit être supérieur à 0.");
        if (type.Capacity < 1) throw new BusinessException("La capacité doit être d'au moins 1 personne.");

        await using var db = await _factory.CreateDbContextAsync();
        if (type.Id == 0) db.RoomTypes.Add(type);
        else
        {
            var existing = await db.RoomTypes.FindAsync(type.Id) ?? throw new BusinessException("Type introuvable.");
            existing.Name = type.Name.Trim();
            existing.Description = type.Description;
            existing.PricePerNight = type.PricePerNight;
            existing.Capacity = type.Capacity;
            existing.Amenities = type.Amenities;
            // On ne remplace l'image que si une nouvelle a été choisie
            if (type.ImageData is { Length: > 0 })
            {
                existing.ImageData = type.ImageData;
                existing.ImageContentType = type.ImageContentType;
            }
            type = existing;
        }
        await db.SaveChangesAsync();
        _log.LogInformation("Type de chambre enregistré : {Name}", type.Name);
        return type;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        if (await db.Rooms.AnyAsync(r => r.RoomTypeId == id))
            throw new BusinessException("Des chambres utilisent ce type : supprimez-les ou changez leur type d'abord.");
        var t = await db.RoomTypes.FindAsync(id);
        if (t == null) return;
        db.RoomTypes.Remove(t);
        await db.SaveChangesAsync();
        _log.LogInformation("Type de chambre supprimé : {Name}", t.Name);
    }
}

public class RoomQuery : ListQuery
{
    public int? RoomTypeId { get; set; }
    /// <summary>true = en service, false = hors service, null = toutes.</summary>
    public bool? IsAvailable { get; set; }
    /// <summary>Si les deux dates sont renseignées : uniquement les chambres libres sur cette période.</summary>
    public DateOnly? FreeFrom { get; set; }
    public DateOnly? FreeTo { get; set; }
}

/// <summary>CRUD des chambres et recherche de chambres libres sur une période.</summary>
public class RoomService
{
    private readonly IDbContextFactory<HotelDbContext> _factory;
    private readonly ILogger<RoomService> _log;

    public RoomService(IDbContextFactory<HotelDbContext> factory, ILogger<RoomService> log)
    {
        _factory = factory;
        _log = log;
    }

    public async Task<PagedResult<Room>> SearchAsync(RoomQuery q)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.Rooms.AsNoTracking().Include(r => r.RoomType).AsQueryable();

        if (q.RoomTypeId.HasValue) query = query.Where(r => r.RoomTypeId == q.RoomTypeId.Value);
        if (q.IsAvailable.HasValue) query = query.Where(r => r.IsAvailable == q.IsAvailable.Value);
        if (q.FreeFrom.HasValue && q.FreeTo.HasValue && q.FreeTo > q.FreeFrom)
        {
            // Disponibilité par dates : chambre en service ET sans réservation active qui chevauche la période
            var from = q.FreeFrom.Value;
            var to = q.FreeTo.Value;
            query = query.Where(r => r.IsAvailable && !db.Bookings.Blocking(from, to).Any(b => b.RoomId == r.Id));
        }
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(r => r.Number.Contains(s) || r.RoomType!.Name.Contains(s) || (r.Notes != null && r.Notes.Contains(s)));
        }
        query = (q.SortBy, q.Descending) switch
        {
            ("floor", false) => query.OrderBy(r => r.Floor).ThenBy(r => r.Number),
            ("floor", true) => query.OrderByDescending(r => r.Floor).ThenBy(r => r.Number),
            ("type", false) => query.OrderBy(r => r.RoomType!.Name).ThenBy(r => r.Number),
            ("type", true) => query.OrderByDescending(r => r.RoomType!.Name).ThenBy(r => r.Number),
            ("price", false) => query.OrderBy(r => r.RoomType!.PricePerNight),
            ("price", true) => query.OrderByDescending(r => r.RoomType!.PricePerNight),
            (_, true) => query.OrderByDescending(r => r.Number),
            _ => query.OrderBy(r => r.Number)
        };
        return await query.ToPagedAsync(q);
    }

    public async Task<List<Room>> ListAllAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Rooms.AsNoTracking().Include(r => r.RoomType).OrderBy(r => r.Number).ToListAsync();
    }

    public async Task<Room?> GetAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Rooms.AsNoTracking().Include(r => r.RoomType).FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<Room> SaveAsync(Room room)
    {
        room.Number = room.Number.Trim();
        if (string.IsNullOrWhiteSpace(room.Number)) throw new BusinessException("Le numéro de chambre est obligatoire.");
        if (room.RoomTypeId == 0) throw new BusinessException("Choisissez un type de chambre.");

        await using var db = await _factory.CreateDbContextAsync();
        if (await db.Rooms.AnyAsync(r => r.Number == room.Number && r.Id != room.Id))
            throw new BusinessException($"La chambre {room.Number} existe déjà.");

        if (room.Id == 0) db.Rooms.Add(room);
        else
        {
            var existing = await db.Rooms.FindAsync(room.Id) ?? throw new BusinessException("Chambre introuvable.");
            existing.Number = room.Number;
            existing.Floor = room.Floor;
            existing.RoomTypeId = room.RoomTypeId;
            existing.IsAvailable = room.IsAvailable;
            existing.Notes = room.Notes;
            room = existing;
        }
        await db.SaveChangesAsync();
        _log.LogInformation("Chambre enregistrée : {Number}", room.Number);
        return room;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        if (await db.Bookings.AnyAsync(b => b.RoomId == id))
            throw new BusinessException("Cette chambre a des réservations : mettez-la hors service au lieu de la supprimer.");
        var room = await db.Rooms.FindAsync(id);
        if (room == null) return;
        db.Rooms.Remove(room);
        await db.SaveChangesAsync();
        _log.LogInformation("Chambre supprimée : {Number}", room.Number);
    }

    /// <summary>
    /// Chambres libres (en service ET sans réservation qui chevauche) sur la période,
    /// avec une capacité suffisante. Sert à la recherche du site web et au formulaire de réservation du back-office.
    /// </summary>
    public async Task<List<Room>> FindAvailableAsync(DateOnly checkIn, DateOnly checkOut, int? roomTypeId = null, int guests = 1,
                                                     int? ignoreBookingId = null)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.Rooms.AsNoTracking().Include(r => r.RoomType)
            .Where(r => r.IsAvailable && r.RoomType!.Capacity >= guests)
            .Where(r => !db.Bookings.Blocking(checkIn, checkOut)
                .Any(b => b.RoomId == r.Id && b.Id != (ignoreBookingId ?? 0)));
        if (roomTypeId.HasValue) query = query.Where(r => r.RoomTypeId == roomTypeId.Value);
        return await query.OrderBy(r => r.RoomType!.PricePerNight).ThenBy(r => r.Number).ToListAsync();
    }
}
