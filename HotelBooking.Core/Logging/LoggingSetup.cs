using Serilog;
using Serilog.Events;

namespace HotelBooking.Core.Logging;

/// <summary>Configuration Serilog commune : un fichier de log par jour dans le dossier "logs" de l'application.</summary>
public static class LoggingSetup
{
    /// <param name="appName">Nom du fichier : "web" → logs/web-20260512.log, "admin" → logs/admin-....log</param>
    /// <param name="baseDirectory">Dossier où créer "logs" (par défaut : dossier de l'application).</param>
    public static ILogger Configure(string appName, string? baseDirectory = null)
    {
        var path = Path.Combine(baseDirectory ?? AppContext.BaseDirectory, "logs", $"{appName}-.log");

        var logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)           // moins de bruit du framework
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
            .Enrich.WithProperty("App", appName)
            .WriteTo.File(path,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                encoding: new System.Text.UTF8Encoding(true), // avec BOM : les accents s'affichent bien dans tous les éditeurs Windows
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        Log.Logger = logger; // logger global (Log.Information(...))
        return logger;
    }
}
