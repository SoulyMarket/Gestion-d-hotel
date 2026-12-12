using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace HotelBooking_Admin.Pages;

/// <summary>Écran de connexion du back-office (administrateurs et employés uniquement).</summary>
public sealed partial class LoginPage : Page
{
    // La base n'est initialisée (migrations + données de démo) qu'une seule fois par exécution
    private static bool _databaseReady;

    public LoginPage()
    {
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await EnsureDatabaseAsync();
        if (_databaseReady) EmailBox.Focus(FocusState.Programmatic);
    }

    /// <summary>Applique les migrations et insère les données de démonstration au premier lancement.</summary>
    private async Task EnsureDatabaseAsync()
    {
        if (_databaseReady) return;

        ErrorBar.IsOpen = false;
        Form.Visibility = Visibility.Collapsed;
        DbStatus.Visibility = Visibility.Visible;
        try
        {
            var factory = App.Get<IDbContextFactory<HotelDbContext>>();
            var logger = App.Get<ILoggerFactory>().CreateLogger("Startup");
            await DbInitializer.InitializeAsync(factory, logger);
            _databaseReady = true;
            Form.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            // MySQL arrêté, base inexistante, mauvais mot de passe... : on explique et on propose de réessayer
            ErrorBar.Title = "Base de données inaccessible";
            ErrorBar.Message = ex.Message;
            ErrorBar.ActionButton = RetryButton();
            ErrorBar.IsOpen = true;
        }
        finally
        {
            DbStatus.Visibility = Visibility.Collapsed;
        }
    }

    private Button RetryButton()
    {
        var button = new Button { Content = "Réessayer" };
        button.Click += async (_, _) => await EnsureDatabaseAsync();
        return button;
    }

    private void Field_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) Login_Click(sender, e);
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        ErrorBar.IsOpen = false;
        if (string.IsNullOrWhiteSpace(EmailBox.Text) || string.IsNullOrEmpty(PasswordBox.Password))
        {
            ErrorBar.Title = "Connexion impossible";
            ErrorBar.ActionButton = null;
            ErrorBar.Message = "Saisissez votre adresse e-mail et votre mot de passe.";
            ErrorBar.IsOpen = true;
            return;
        }

        LoginButton.IsEnabled = false;
        try
        {
            // Seuls Admin et Employé peuvent entrer dans le back-office (les clients utilisent le site web)
            var user = await App.Get<AuthService>().LoginAsync(EmailBox.Text, PasswordBox.Password, UserRole.Admin, UserRole.Employee);
            if (user == null)
            {
                ErrorBar.Title = "Connexion impossible";
                ErrorBar.ActionButton = null;
                ErrorBar.Message = "Adresse e-mail ou mot de passe incorrect, ou compte non autorisé.";
                ErrorBar.IsOpen = true;
                PasswordBox.Password = "";
                return;
            }

            App.CurrentUser = user;
            App.MainWindow.ShowShell();
        }
        catch (Exception ex)
        {
            ErrorBar.Title = "Erreur";
            ErrorBar.ActionButton = null;
            ErrorBar.Message = ex.Message;
            ErrorBar.IsOpen = true;
        }
        finally
        {
            LoginButton.IsEnabled = true;
        }
    }
}
