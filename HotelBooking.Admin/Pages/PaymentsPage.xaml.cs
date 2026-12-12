using HotelBooking_Admin.Dialogs;
using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Pages;

/// <summary>Historique des paiements (liés aux réservations) avec recherche, filtres, tri et pagination.</summary>
public sealed partial class PaymentsPage : Page
{
    private readonly PaymentService _payments = App.Get<PaymentService>();
    private readonly Debouncer _debouncer = new();

    private string _sortBy = "date";
    private bool _descending = true;
    private int _page = 1;

    public PaymentsPage()
    {
        InitializeComponent();
        PagerControl.PageChanged += async page => { _page = page; await LoadAsync(); };
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy.IsActive = true;
        try
        {
            var query = new PaymentQuery
            {
                Search = SearchBox.Text,
                SortBy = _sortBy,
                Descending = _descending,
                Page = _page,
                PageSize = 10,
                Method = ((MethodFilter.SelectedItem as ComboBoxItem)?.Tag as string) is { Length: > 0 } m ? Enum.Parse<PaymentMethod>(m) : null,
                From = FromDate.Date.HasValue ? DateOnly.FromDateTime(FromDate.Date.Value.Date) : null,
                To = ToDate.Date.HasValue ? DateOnly.FromDateTime(ToDate.Date.Value.Date) : null
            };
            var result = await _payments.SearchAsync(query);
            PaymentsList.ItemsSource = result.Items;
            Empty.Visibility = result.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PagerControl.Update(result, "paiement");
            TableHelper.UpdateArrows(HeaderRow, _sortBy, _descending);
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
        finally { Busy.IsActive = false; }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        _debouncer.Run(async () => { _page = 1; await LoadAsync(); });

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        _page = 1;
        await LoadAsync();
    }

    private async void Dates_Changed(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (!IsLoaded) return;
        _page = 1;
        await LoadAsync();
    }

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

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PaymentDialog(null) { XamlRoot = XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            Ui.ShowSuccess(MessageBar, "Paiement enregistré.");
            await LoadAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var payment = (Payment)((Button)sender).Tag;
        if (!await Ui.ConfirmAsync(XamlRoot, "Supprimer ce paiement ?",
                $"Le paiement de {Fmt.Money(payment.Amount)} sur la réservation {payment.Booking!.Reference} sera supprimé."))
            return;
        try
        {
            await _payments.DeleteAsync(payment.Id);
            Ui.ShowSuccess(MessageBar, "Le paiement a été supprimé.");
            await LoadAsync();
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
    }
}
