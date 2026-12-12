using HotelBooking.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace HotelBooking_Admin.Pages;

/// <summary>Coque de l'application : menu latéral + zone de contenu. Gère aussi les rôles et le thème.</summary>
public sealed partial class ShellPage : Page
{
    public ShellPage()
    {
        InitializeComponent();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        // Seul l'administrateur gère les comptes du personnel
        StaffItem.Visibility = App.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

        var user = App.CurrentUser!;
        ToolTipService.SetToolTip(LogoutItem, $"{user.FullName} · {user.Role.ToFrench()}");

        // Page d'accueil
        NavView.SelectedItem = NavView.MenuItems.OfType<NavigationViewItem>().First();
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;

        // Chaque entrée du menu = un type de page (+ un paramètre pour réutiliser la même page)
        (Type Page, object? Parameter)? target = (item.Tag as string) switch
        {
            "bookings" => (typeof(BookingsPage), null),
            "payments" => (typeof(PaymentsPage), null),
            "rooms" => (typeof(RoomsPage), null),
            "roomtypes" => (typeof(RoomTypesPage), null),
            "clients" => (typeof(UsersPage), "clients"),
            "staff" => (typeof(UsersPage), "staff"),
            _ => null
        };
        if (target == null) return;

        // Pas de ré-navigation si on clique sur la page déjà affichée
        if (ContentFrame.CurrentSourcePageType == target.Value.Page && Equals(ContentFrame.Tag, item.Tag)) return;
        ContentFrame.Tag = item.Tag;
        ContentFrame.Navigate(target.Value.Page, target.Value.Parameter, new EntranceNavigationTransitionInfo());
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
