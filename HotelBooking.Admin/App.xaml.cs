using HotelBooking.Core;
using HotelBooking.Core.Logging;
using HotelBooking.Core.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Serilog;

namespace HotelBooking_Admin;

/// <summary>
/// Point d'entrée de l'application de bureau (back-office) : configure les logs, la base de données
/// et les services partagés avec le site web (HotelBooking.Core).
/// </summary>
public partial class App : Application
{
    /// <summary>Conteneur de services (base de données, services métier, e-mail...).</summary>
    public static IServiceProvider Services { get; private set; } = null!;

    /// <summary>Utilisateur connecté (Admin ou Employé), null avant la connexion.</summary>
    public static User? CurrentUser { get; set; }

    public static MainWindow MainWindow { get; private set; } = null!;

    public static T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    public static bool IsAdmin => CurrentUser?.Role == UserRole.Admin;

    private static ILogger<App>? _log;

    public App()
    {
        InitializeComponent();

        // Logs dans le dossier "logs" à côté de l'exécutable
        LoggingSetup.Configure("admin");

        // Les services sont créés une seule fois, avec la configuration (appsettings.json + user-secrets)
        var config = HotelCoreExtensions.BuildConfiguration(AppContext.BaseDirectory);
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddSerilog(dispose: true));
        services.AddHotelCore(config);
        Services = services.BuildServiceProvider();
        _log = Services.GetRequiredService<ILogger<App>>();

        // Une erreur inattendue est écrite dans les logs au lieu de fermer brutalement l'application
        UnhandledException += (_, e) =>
        {
            _log?.LogError(e.Exception, "Erreur non gérée dans l'interface");
            e.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _log?.LogInformation("Back-office démarré");
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
