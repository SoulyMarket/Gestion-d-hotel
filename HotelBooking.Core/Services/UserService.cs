using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Services;

public class UserQuery : ListQuery
{
    /// <summary>Limite aux rôles donnés (ex : Admin + Employee pour l'écran "Employés").</summary>
    public UserRole[]? Roles { get; set; }
    public bool? IsActive { get; set; }
}

/// <summary>CRUD des utilisateurs : employés, administrateurs et clients (même table, rôles différents).</summary>
public class UserService
{
    private readonly IDbContextFactory<HotelDbContext> _factory;
    private readonly ILogger<UserService> _log;

    public UserService(IDbContextFactory<HotelDbContext> factory, ILogger<UserService> log)
    {
        _factory = factory;
        _log = log;
    }

    public async Task<PagedResult<User>> SearchAsync(UserQuery q)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var query = db.Users.AsNoTracking().AsQueryable();

        if (q.Roles is { Length: > 0 }) query = query.Where(u => q.Roles.Contains(u.Role));
        if (q.IsActive.HasValue) query = query.Where(u => u.IsActive == q.IsActive.Value);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(u => u.FullName.Contains(s) || u.Email.Contains(s) || (u.Phone != null && u.Phone.Contains(s)));
        }

        query = (q.SortBy, q.Descending) switch
        {
            ("email", false) => query.OrderBy(u => u.Email),
            ("email", true) => query.OrderByDescending(u => u.Email),
            ("role", false) => query.OrderBy(u => u.Role).ThenBy(u => u.FullName),
            ("role", true) => query.OrderByDescending(u => u.Role).ThenBy(u => u.FullName),
            ("created", false) => query.OrderBy(u => u.CreatedAt),
            ("created", true) => query.OrderByDescending(u => u.CreatedAt),
            (_, true) => query.OrderByDescending(u => u.FullName),
            _ => query.OrderBy(u => u.FullName)
        };
        return await query.ToPagedAsync(q);
    }

    /// <summary>Liste complète des clients (pour les listes déroulantes).</summary>
    public async Task<List<User>> ListClientsAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().Where(u => u.Role == UserRole.Client && u.IsActive)
            .OrderBy(u => u.FullName).ToListAsync();
    }

    public async Task<User?> GetAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
    }

    /// <summary>
    /// Crée ou modifie un utilisateur. <paramref name="newPassword"/> est obligatoire à la création ;
    /// à la modification, vide = on garde l'ancien mot de passe.
    /// </summary>
    public async Task<User> SaveAsync(User user, string? newPassword)
    {
        user.Email = user.Email.Trim();
        user.FullName = user.FullName.Trim();
        if (string.IsNullOrWhiteSpace(user.FullName)) throw new BusinessException("Le nom est obligatoire.");
        if (string.IsNullOrWhiteSpace(user.Email) || !user.Email.Contains('@'))
            throw new BusinessException("L'adresse e-mail n'est pas valide.");

        await using var db = await _factory.CreateDbContextAsync();
        if (await db.Users.AnyAsync(u => u.Email == user.Email && u.Id != user.Id))
            throw new BusinessException("Cet e-mail est déjà utilisé par un autre compte.");

        if (user.Id == 0)
        {
            if (string.IsNullOrWhiteSpace(newPassword)) throw new BusinessException("Le mot de passe est obligatoire.");
            user.PasswordHash = AuthService.Hash(newPassword);
            user.CreatedAt = DateTime.Now;
            db.Users.Add(user);
        }
        else
        {
            var existing = await db.Users.FindAsync(user.Id) ?? throw new BusinessException("Utilisateur introuvable.");
            existing.FullName = user.FullName;
            existing.Email = user.Email;
            existing.Phone = user.Phone;
            existing.Address = user.Address;
            existing.Role = user.Role;
            existing.IsActive = user.IsActive;
            if (!string.IsNullOrWhiteSpace(newPassword)) existing.PasswordHash = AuthService.Hash(newPassword);
            user = existing;
        }
        await db.SaveChangesAsync();
        _log.LogInformation("Utilisateur enregistré : {Email} ({Role})", user.Email, user.Role);
        return user;
    }

    public async Task DeleteAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        if (await db.Bookings.AnyAsync(b => b.ClientId == id))
            throw new BusinessException("Cet utilisateur a des réservations : désactivez son compte au lieu de le supprimer.");
        var user = await db.Users.FindAsync(id);
        if (user == null) return;
        db.Users.Remove(user);
        await db.SaveChangesAsync();
        _log.LogInformation("Utilisateur supprimé : {Email}", user.Email);
    }
}
