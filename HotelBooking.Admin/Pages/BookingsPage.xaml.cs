using HotelBooking_Admin.Dialogs;
using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage;

namespace HotelBooking_Admin.Pages;

/// <summary>
/// Réservations : liste filtrable / triable / paginée, création, modification, changement de statut,
/// paiements, bon PDF et e-mail de confirmation.
/// </summary>
public sealed partial class BookingsPage : Page
{
    private readonly BookingService _bookings = App.Get<BookingService>();
    private readonly Debouncer _debouncer = new();

    private string _sortBy = "checkin";
    private bool _descending = true;
    private int _page = 1;
    private bool _ready;

    public BookingsPage()
    {
        InitializeComponent();
        PagerControl.PageChanged += async page => { _page = page; await LoadAsync(); };
    }

    /// <summary>Le tableau de bord peut ouvrir cette page avec un filtre : "unpaid" ou "arrivals".</summary>
    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        switch (e.Parameter as string)
        {
            case "unpaid": UnpaidSwitch.IsOn = true; break;
            case "arrivals":
                var today = DateTimeOffset.Now.Date;
                FromDate.Date = today;
                ToDate.Date = today;
                break;
        }
        _ready = true;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (!_ready) return;
        Busy.IsActive = true;
        try
        {
            var query = new BookingQuery
            {
                Search = SearchBox.Text,
                SortBy = _sortBy,
                Descending = _descending,
                Page = _page,
                PageSize = 10,
                Status = ((StatusFilter.SelectedItem as ComboBoxItem)?.Tag as string) is { Length: > 0 } s ? Enum.Parse<BookingStatus>(s) : null,
                UnpaidOnly = UnpaidSwitch.IsOn,
                From = FromDate.Date.HasValue ? DateOnly.FromDateTime(FromDate.Date.Value.Date) : null,
                To = ToDate.Date.HasValue ? DateOnly.FromDateTime(ToDate.Date.Value.Date) : null
            };
            var result = await _bookings.SearchAsync(query);
            BookingsList.ItemsSource = result.Items;
            Empty.Visibility = result.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PagerControl.Update(result, "réservation");
            TableHelper.UpdateArrows(HeaderRow, _sortBy, _descending);
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
        finally { Busy.IsActive = false; }
    }

    // ---------------------------------------------------------------- Recherche / filtres / tri

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        _debouncer.Run(async () => { _page = 1; await LoadAsync(); });

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e) { _page = 1; await LoadAsync(); }
    private async void Unpaid_Toggled(object sender, RoutedEventArgs e) { _page = 1; await LoadAsync(); }
    private async void Dates_Changed(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args) { _page = 1; await LoadAsync(); }

    private void ClearDates_Click(object sender, RoutedEventArgs e)
    {
        FromDate.Date = null;
        ToDate.Date = null;
    }

    private async void Sort_Click(object sender, RoutedEventArgs e)
    {
        TableHelper.ApplySort(sender, ref _sortBy, ref _descending);
        _page = 1;
        await LoadAsync();
    }

    // ---------------------------------------------------------------- Création / modification

    private async void Add_Click(object sender, RoutedEventArgs e) => await OpenDialogAsync(null);
    private async void Edit_Click(object sender, RoutedEventArgs e) => await EditAsync((Booking)((Button)sender).Tag);

    private async Task EditAsync(Booking booking)
    {
        if (booking.Status is BookingStatus.Cancelled or BookingStatus.CheckedOut)
        {
            Ui.ShowError(MessageBar, new BusinessException("Une réservation annulée ou terminée ne peut plus être modifiée."));
            return;
        }
        await OpenDialogAsync(booking);
    }

    private async Task OpenDialogAsync(Booking? booking)
    {
        var dialog = new BookingDialog(booking) { XamlRoot = XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            Ui.ShowSuccess(MessageBar, booking == null
                ? $"Réservation {dialog.Result!.Reference} créée." + (dialog.EmailQueued ? " L'e-mail de confirmation est en cours d'envoi." : "")
                : "Les modifications ont été enregistrées.");
            await LoadAsync();
        }
    }

    // ---------------------------------------------------------------- Menu "Plus d'actions"

    /// <summary>Le menu est reconstruit à chaque ouverture : les actions proposées dépendent du statut.</summary>
    private void RowMenu_Opening(object? sender, object e)
    {
        var flyout = (MenuFlyout)sender!;
        var booking = (Booking)((FrameworkElement)flyout.Target).Tag;
        flyout.Items.Clear();

        var active = booking.Status is BookingStatus.Pending or BookingStatus.Confirmed;
        flyout.Items.Add(MenuItem("Modifier la réservation", "", active, () => EditAsync(booking)));

        var nextStatuses = BookingService.AllowedNextStatuses(booking.Status);
        if (nextStatuses.Count > 0)
        {
            var sub = new MenuFlyoutSubItem { Text = "Changer le statut", Icon = new FontIcon { Glyph = "" } };
            foreach (var status in nextStatuses)
                sub.Items.Add(MenuItem(status.ToFrench(), null, true, () => ChangeStatusAsync(booking, status)));
            flyout.Items.Add(sub);
        }

        flyout.Items.Add(MenuItem("Ajouter un paiement", "",
            booking.Status != BookingStatus.Cancelled && booking.Balance > 0, () => AddPaymentAsync(booking)));
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(MenuItem("Générer le bon PDF…", "", booking.Status != BookingStatus.Cancelled, () => SaveVoucherAsync(booking)));
        flyout.Items.Add(MenuItem("Envoyer la confirmation par e-mail", "", booking.Status != BookingStatus.Cancelled, () => SendEmailAsync(booking)));

        if (booking.Status == BookingStatus.Cancelled)
        {
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(MenuItem("Supprimer", "", true, () => DeleteAsync(booking)));
        }
    }

    private MenuFlyoutItem MenuItem(string text, string? glyph, bool enabled, Func<Task> action)
    {
        var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
        if (glyph != null) item.Icon = new FontIcon { Glyph = glyph };
        item.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
        };
        return item;
    }

    private async Task ChangeStatusAsync(Booking booking, BookingStatus status)
    {
        if (status == BookingStatus.Cancelled &&
            !await Ui.ConfirmAsync(XamlRoot, "Annuler cette réservation ?",
                $"La réservation {booking.Reference} de {booking.Client!.FullName} sera annulée et la chambre libérée.", "Annuler la réservation"))
            return;

        await _bookings.SetStatusAsync(booking.Id, status);
        Ui.ShowSuccess(MessageBar, $"Statut mis à jour : {status.ToFrench()}.");
        await LoadAsync();
    }

    private async Task AddPaymentAsync(Booking booking)
    {
        var dialog = new PaymentDialog(booking) { XamlRoot = XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            Ui.ShowSuccess(MessageBar, "Paiement enregistré.");
            await LoadAsync();
        }
    }

    /// <summary>Génère le bon (PDF + QR code) et propose de l'enregistrer, puis l'ouvre.</summary>
    private async Task SaveVoucherAsync(Booking booking)
    {
        var full = await _bookings.GetAsync(booking.Id) ?? throw new BusinessException("Réservation introuvable.");
        var pdf = await Task.Run(() => App.Get<VoucherService>().GeneratePdf(full));

        StorageFile? file = await Ui.PickSaveFileAsync($"bon-{booking.Reference}", "Document PDF", ".pdf");
        if (file == null) return;
        await FileIO.WriteBytesAsync(file, pdf);
        Ui.ShowSuccess(MessageBar, $"Bon enregistré : {file.Name}");
        await Ui.LaunchFileAsync(file);
    }

    private async Task SendEmailAsync(Booking booking)
    {
        await App.Get<BookingNotifier>().SendConfirmationAsync(booking.Id);
        if (App.Get<IEmailSender>() is LoggingEmailSender)
            Ui.ShowSuccess(MessageBar, "Envoi simulé : le serveur SMTP n'est pas configuré. Le message figure dans le fichier de logs.");
        else
            Ui.ShowSuccess(MessageBar, $"Confirmation envoyée à {booking.Client!.Email}.");
    }

    private async Task DeleteAsync(Booking booking)
    {
        if (!await Ui.ConfirmAsync(XamlRoot, "Supprimer cette réservation ?",
                $"La réservation annulée {booking.Reference} et ses paiements seront supprimés définitivement."))
            return;
        await _bookings.DeleteAsync(booking.Id);
        Ui.ShowSuccess(MessageBar, "La réservation a été supprimée.");
        await LoadAsync();
    }
}
