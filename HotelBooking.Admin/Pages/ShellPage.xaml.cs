using HotelBooking.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace HotelBooking_Admin.Pages;

/// <summary>Coque de l'application : menu latéral + zone de contenu. Gère aussi les rôles et le thème.</summary>
public sealed partial class ShellPage : Page
{
    /// <summary>Permet aux pages (ex : tableau de bord) de naviguer vers une autre section du menu.</summary>
    public static ShellPage? Current { get; private set; }

    private bool _selectionChangeIsProgrammatic;

    public ShellPage()
    {
        InitializeComponent();
        Current = this;
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        // Seul l'administrateur gère les comptes du personnel
        StaffItem.Visibility = App.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

        var user = App.CurrentUser!;
        ToolTipService.SetToolTip(LogoutItem, $"{user.FullName} · {user.Role.ToFrench()}");

        // Page d'accueil : le tableau de bord
        NavView.SelectedItem = NavView.MenuItems.OfType<NavigationViewItem>().First();
    }

    /// <summary>Chaque entrée du menu = un type de page (+ un paramètre pour réutiliser la même page).</summary>
    private static (Type Page, object? Parameter)? TargetFor(string? tag) => tag switch
    {
        "dashboard" => (typeof(DashboardPage), null),
        "bookings" => (typeof(BookingsPage), null),
        "payments" => (typeof(PaymentsPage), null),
        "clients" => (typeof(UsersPage), "clients"),
        "rooms" => (typeof(RoomsPage), null),
        "roomtypes" => (typeof(RoomTypesPage), null),
        "staff" => (typeof(UsersPage), "staff"),
        "importexport" => (typeof(ImportExportPage), null),
        _ => null
    };

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_selectionChangeIsProgrammatic || args.SelectedItem is not NavigationViewItem item) return;
        Navigate(item.Tag as string, null);
    }

    /// <summary>Navigation depuis une page (ex : "voir les impayés") : sélectionne l'entrée du menu puis ouvre la page.</summary>
    public void NavigateTo(string tag, object? parameter = null)
    {
        var item = NavView.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => i.Tag as string == tag);
        if (item == null) return;

        _selectionChangeIsProgrammatic = true;
        NavView.SelectedItem = item;
        _selectionChangeIsProgrammatic = false;
        Navigate(tag, parameter);
    }

    private void Navigate(string? tag, object? parameterOverride)
    {
        var target = TargetFor(tag);
        if (target == null) return;

        var parameter = parameterOverride ?? target.Value.Parameter;
        // Même page déjà affichée avec les mêmes réglages : rien à faire
        if (parameterOverride == null && ContentFrame.CurrentSourcePageType == target.Value.Page && Equals(ContentFrame.Tag, tag)) return;

        ContentFrame.Tag = tag;
        ContentFrame.Navigate(target.Value.Page, parameter, new EntranceNavigationTransitionInfo());
    }

    private async void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        switch (args.InvokedItemContainer?.Tag as string)
        {
            case "logout":
                if (await Helpers.Ui.ConfirmAsync(XamlRoot, "Se déconnecter ?", "Vous allez revenir à l'écran de connexion.", "Se déconnecter"))
                    App.MainWindow.ShowLogin();
                break;

            case "theme":
                // Bascule clair/sombre pour toute l'application
                ElementTheme next = ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
                if (App.MainWindow.Content is FrameworkElement root) root.RequestedTheme = next;
                break;
        }
    }
}
