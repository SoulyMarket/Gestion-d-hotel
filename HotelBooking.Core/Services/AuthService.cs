using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Services;

/// <summary>Connexion, inscription et mots de passe (hashés avec BCrypt).</summary>
public class AuthService
{
    private readonly IDbContextFactory<HotelDbContext> _factory;
    private readonly ILogger<AuthService> _log;

    public AuthService(IDbContextFactory<HotelDbContext> factory, ILogger<AuthService> log)
    {
        _factory = factory;
        _log = log;
    }

    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);

    /// <summary>
    /// Vérifie e-mail + mot de passe. Retourne l'utilisateur, ou null si les identifiants sont faux
    /// ou si le compte est désactivé. <paramref name="allowedRoles"/> limite l'accès (ex : back-office = Admin/Employee).
    /// </summary>
    public async Task<User?> LoginAsync(string email, string password, params UserRole[] allowedRoles)
    {
        email = email.Trim();
        await using var db = await _factory.CreateDbContextAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user == null || !user.IsActive || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
        {
            _log.LogWarning("Échec de connexion pour {Email}", email);
            return null;
        }
        if (allowedRoles.Length > 0 && !allowedRoles.Contains(user.Role))
        {
            _log.LogWarning("Connexion refusée pour {Email} : rôle {Role} non autorisé ici", email, user.Role);
            return null;
        }

        _log.LogInformation("Connexion réussie : {Email} ({Role})", email, user.Role);
        return user;
    }

    /// <summary>Inscription d'un client depuis le site web.</summary>
    public async Task<User> RegisterClientAsync(string fullName, string email, string password, string? phone)
    {
        email = email.Trim();
        await using var db = await _factory.CreateDbContextAsync();

        if (await db.Users.AnyAsync(u => u.Email == email))
            throw new BusinessException("Un compte existe déjà avec cet e-mail.");

        var user = new User
        {
            FullName = fullName.Trim(),
            Email = email,
            Phone = phone?.Trim(),
            PasswordHash = Hash(password),
            Role = UserRole.Client
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        _log.LogInformation("Nouveau client inscrit : {Email}", email);
        return user;
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
    }
}
