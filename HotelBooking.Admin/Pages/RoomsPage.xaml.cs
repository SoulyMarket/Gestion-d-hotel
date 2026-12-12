using HotelBooking_Admin.Dialogs;
using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Pages;

/// <summary>Chambres : CRUD, filtres (type, état) et recherche des chambres libres sur une période.</summary>
public sealed partial class RoomsPage : Page
{
    private readonly RoomService _rooms = App.Get<RoomService>();
    private readonly Debouncer _debouncer = new();

    private string _sortBy = "number";
    private bool _descending;
    private int _page = 1;
    private bool _ready;

    public RoomsPage()
    {
        InitializeComponent();
        PagerControl.PageChanged += async page => { _page = page; await LoadAsync(); };
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        // Liste des types pour le filtre (première entrée = "tous")
        var types = new List<RoomType> { new() { Id = 0, Name = "Tous les types" } };
        types.AddRange(await App.Get<RoomTypeService>().ListAllAsync());
        TypeFilter.ItemsSource = types;
        TypeFilter.SelectedIndex = 0;

        _ready = true;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (!_ready) return;
        Busy.IsActive = true;
        try
        {
            var query = new RoomQuery
            {
                Search = SearchBox.Text,
                SortBy = _sortBy,
                Descending = _descending,
                Page = _page,
                PageSize = 10,
                RoomTypeId = TypeFilter.SelectedItem is RoomType { Id: > 0 } t ? t.Id : null,
                IsAvailable = ((ServiceFilter.SelectedItem as ComboBoxItem)?.Tag as string) switch { "true" => true, "false" => false, _ => null },
                FreeFrom = ToDateOnly(FreeFrom.Date),
                FreeTo = ToDateOnly(FreeTo.Date)
            };

            // Aide : la période n'est prise en compte que si les deux dates sont cohérentes
            DatesHint.Text = query.FreeFrom.HasValue && query.FreeTo.HasValue
                ? (query.FreeTo > query.FreeFrom ? "Chambres libres sur cette période uniquement." : "La date de fin doit être après la date de début.")
                : "";

            var result = await _rooms.SearchAsync(query);
            RoomsList.ItemsSource = result.Items;
            Empty.Visibility = result.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PagerControl.Update(result, "chambre");
            TableHelper.UpdateArrows(HeaderRow, _sortBy, _descending);
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
        finally { Busy.IsActive = false; }
    }

    private static DateOnly? ToDateOnly(DateTimeOffset? d) => d.HasValue ? DateOnly.FromDateTime(d.Value.Date) : null;

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        _debouncer.Run(async () => { _page = 1; await LoadAsync(); });

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        _page = 1;
        await LoadAsync();
    }

    private async void Dates_Changed(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        _page = 1;
        await LoadAsync();
    }

    private void ClearDates_Click(object sender, RoutedEventArgs e)
    {
        FreeFrom.Date = null;
        FreeTo.Date = null; // chaque changement relance le chargement
    }

    private async void Sort_Click(object sender, RoutedEventArgs e)
    {
        TableHelper.ApplySort(sender, ref _sortBy, ref _descending);
        _page = 1;
        await LoadAsync();
    }

    private async void Add_Click(object sender, RoutedEventArgs e) => await OpenDialogAsync(null);

    private async void Edit_Click(object sender, RoutedEventArgs e) =>
        await OpenDialogAsync((Room)((Button)sender).Tag);

    private async Task OpenDialogAsync(Room? room)
    {
        var dialog = new RoomDialog(room) { XamlRoot = XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            Ui.ShowSuccess(MessageBar, room == null ? "La chambre a été créée." : "Les modifications ont été enregistrées.");
            await LoadAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var room = (Room)((Button)sender).Tag;
        if (!await Ui.ConfirmAsync(XamlRoot, "Supprimer cette chambre ?", $"La chambre {room.Number} sera supprimée définitivement."))
            return;
        try
        {
            await _rooms.DeleteAsync(room.Id);
            Ui.ShowSuccess(MessageBar, "La chambre a été supprimée.");
            await LoadAsync();
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
    }
}
