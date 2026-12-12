using HotelBooking_Admin.Dialogs;
using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HotelBooking_Admin.Pages;

/// <summary>
/// Liste des clients OU des employés (même page, même service : seul le rôle affiché change).
/// Recherche, filtres, tri par colonne et pagination.
/// </summary>
public sealed partial class UsersPage : Page
{
    private readonly UserService _users = App.Get<UserService>();
    private readonly Debouncer _debouncer = new();

    private bool _staffMode;
    private string _sortBy = "name";
    private bool _descending;
    private int _page = 1;
    private bool _ready; // évite de recharger pendant l'initialisation des filtres

    public UsersPage()
    {
        InitializeComponent();
        PagerControl.PageChanged += async page => { _page = page; await LoadAsync(); };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _staffMode = (string?)e.Parameter == "staff";

        // Textes et colonnes selon le mode
        EyebrowText.Text = "GESTION";
        TitleText.Text = _staffMode ? "Employés" : "Clients";
        AddText.Text = _staffMode ? "Nouvel employé" : "Nouveau client";
        UsersList.ItemTemplate = (DataTemplate)Resources[_staffMode ? "StaffRow" : "ClientRow"];
        ClientHeader.Visibility = _staffMode ? Visibility.Collapsed : Visibility.Visible;
        StaffHeader.Visibility = _staffMode ? Visibility.Visible : Visibility.Collapsed;
        RoleFilter.Visibility = _staffMode ? Visibility.Visible : Visibility.Collapsed;
        Empty.Message = _staffMode
            ? "Aucun employé ne correspond. Modifiez la recherche ou ajoutez un employé."
            : "Aucun client ne correspond. Modifiez la recherche ou ajoutez un client.";

        _ready = true;
        await LoadAsync();
    }

    private Grid CurrentHeader => _staffMode ? StaffHeader : ClientHeader;

    private async Task LoadAsync()
    {
        if (!_ready) return;
        Busy.IsActive = true;
        try
        {
            var query = new UserQuery
            {
                Search = SearchBox.Text,
                SortBy = _sortBy,
                Descending = _descending,
                Page = _page,
                PageSize = 10,
                Roles = _staffMode
                    ? (TagOf(RoleFilter) is { Length: > 0 } role ? new[] { Enum.Parse<UserRole>(role) } : new[] { UserRole.Admin, UserRole.Employee })
                    : new[] { UserRole.Client },
                IsActive = TagOf(ActiveFilter) switch { "true" => true, "false" => false, _ => null }
            };

            var result = await _users.SearchAsync(query);
            UsersList.ItemsSource = result.Items;
            Empty.Visibility = result.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PagerControl.Update(result, _staffMode ? "employé" : "client");
            TableHelper.UpdateArrows(CurrentHeader, _sortBy, _descending);
        }
        catch (Exception ex)
        {
            Ui.ShowError(MessageBar, ex);
        }
        finally
        {
            Busy.IsActive = false;
        }
    }

    private static string TagOf(ComboBox box) => (box.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

    // ---------------------------------------------------------------- Recherche / filtres / tri

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        _debouncer.Run(async () => { _page = 1; await LoadAsync(); });

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        _page = 1;
        await LoadAsync();
    }

    private async void Sort_Click(object sender, RoutedEventArgs e)
    {
        TableHelper.ApplySort(sender, ref _sortBy, ref _descending);
        _page = 1;
        await LoadAsync();
    }

    // ---------------------------------------------------------------- Actions

    private async void Add_Click(object sender, RoutedEventArgs e) => await OpenDialogAsync(null);

    private async void Edit_Click(object sender, RoutedEventArgs e) =>
        await OpenDialogAsync((User)((Button)sender).Tag);

    private async Task OpenDialogAsync(User? user)
    {
        var dialog = new UserDialog(user, _staffMode) { XamlRoot = XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            Ui.ShowSuccess(MessageBar, user == null ? "Le compte a été créé." : "Les modifications ont été enregistrées.");
            await LoadAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var user = (User)((Button)sender).Tag;
        if (user.Id == App.CurrentUser?.Id)
        {
            Ui.ShowError(MessageBar, new BusinessException("Vous ne pouvez pas supprimer votre propre compte."));
            return;
        }
        if (!await Ui.ConfirmAsync(XamlRoot, "Supprimer ce compte ?",
                $"{user.FullName} ({user.Email}) sera supprimé définitivement."))
            return;

        try
        {
            await _users.DeleteAsync(user.Id);
            Ui.ShowSuccess(MessageBar, "Le compte a été supprimé.");
            await LoadAsync();
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
    }
}
