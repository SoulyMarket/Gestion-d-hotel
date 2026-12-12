using HotelBooking.Core.Data;
using HotelBooking.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HotelBooking.Core;

/// <summary>Réglages du serveur d'e-mails (section "Smtp" de appsettings.json / user-secrets).</summary>
public class SmtpSettings
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = false;      // false = STARTTLS (port 587), true = SSL direct (port 465)
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromName { get; set; } = "Hôtel Azur";
    public string FromAddress { get; set; } = "";
}

/// <summary>Informations de l'hôtel affichées sur le bon de réservation et dans les e-mails.</summary>
public class HotelSettings
{
    public string Name { get; set; } = "Hôtel Azur";
    public string Address { get; set; } = "12 avenue de la Corniche, 06000 Nice";
    public string Phone { get; set; } = "+33 4 93 00 00 00";
    public string Email { get; set; } = "contact@hotel-azur.example";
}

public static class HotelCoreExtensions
{
    /// <summary>
    /// Construit la configuration commune : appsettings.json, puis user-secrets (mots de passe réels),
    /// puis variables d'environnement. Utilisé par l'application WinUI (le site web a déjà son propre builder).
    /// </summary>
    public static IConfiguration BuildConfiguration(string basePath)
    {
        return new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false)
            // Même identifiant de secrets dans les 3 projets (voir HotelBooking.Core.csproj)
            .AddUserSecrets("eccef122-856e-4b9a-9dfc-27be46741595", reloadOnChange: false)
            .AddEnvironmentVariables()
            .Build();
    }

    /// <summary>Enregistre la base de données et tous les services métier. Appelé par les 2 applications.</summary>
    public static IServiceCollection AddHotelCore(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("HotelBooking")
            ?? throw new InvalidOperationException("Chaîne de connexion 'HotelBooking' introuvable.");

        // Version du serveur indiquée dans la config : évite de se connecter au démarrage pour la détecter.
        // Exemples : "8.0.36-mysql" ou "10.11.0-mariadb" (XAMPP).
        var serverVersion = ServerVersion.Parse(config["Database:ServerVersion"] ?? "8.0.36-mysql");

        // Une "factory" crée un DbContext par opération : adapté au site web ET à l'application de bureau.
        services.AddDbContextFactory<HotelDbContext>(o => o.UseMySql(connectionString, serverVersion));

        services.AddLogging(); // ILogger<T> pour les services (Serilog s'y branche dans chaque application)
        services.Configure<SmtpSettings>(config.GetSection("Smtp"));
        services.Configure<HotelSettings>(config.GetSection("Hotel"));

        services.AddSingleton<AuthService>();
        services.AddSingleton<UserService>();
        services.AddSingleton<RoomTypeService>();
        services.AddSingleton<RoomService>();
        services.AddSingleton<BookingService>();
        services.AddSingleton<PaymentService>();
        services.AddSingleton<DashboardService>();
        services.AddSingleton<VoucherService>();
        services.AddSingleton<BookingNotifier>();
        services.AddSingleton<ImportExportService>();

        // E-mail : vrai envoi SMTP si un hôte est configuré, sinon un faux expéditeur qui écrit dans les logs.
        var smtpHost = config["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(smtpHost))
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
        else
            services.AddSingleton<IEmailSender, MailKitEmailSender>();

        return services;
    }
}
