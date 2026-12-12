using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Dialogs;

/// <summary>Une chambre libre proposée dans la liste déroulante.</summary>
public class RoomChoice
{
    public Room Room { get; init; } = null!;
    public string Label => $"{Room.Number} · {Room.RoomType!.Name} · {Fmt.Money(Room.RoomType.PricePerNight)} / nuit · {Room.RoomType.Capacity} pers. max";
}

/// <summary>
/// Création / modification d'une réservation. La liste des chambres est recalculée à chaque
/// changement de dates, de nombre de personnes ou de type : seules les chambres libres sont proposées.
/// </summary>
public sealed partial class BookingDialog : ContentDialog
{
    private readonly Booking? _existing;
    private readonly BookingService _bookings = App.Get<BookingService>();
    private readonly RoomService _rooms = App.Get<RoomService>();
    private bool _initializing = true;
    private int _refreshVersion; // ignore les réponses obsolètes si l'utilisateur change vite les dates

    public Booking? Result { get; private set; }
    public bool EmailQueued { get; private set; }

    public BookingDialog(Booking? existing)
    {
        InitializeComponent();
        _existing = existing;
        Title = existing == null ? "Nouvelle réservation" : $"Modifier la réservation {existing.Reference}";

        if (existing == null)
        {
            // On ne peut pas réserver dans le passé
            CheckInPicker.MinDate = DateTimeOffset.Now.Date;
            CheckOutPicker.MinDate = DateTimeOffset.Now.Date.AddDays(1);
        }
        else
        {
            // En modification : le client et le statut ne changent pas ici (le statut a son propre menu)
            ClientBox.IsEnabled = false;
            StatusBox.Visibility = Visibility.Collapsed;
            EmailCheck.Visibility = Visibility.Collapsed;
        }

        Loaded += async (_, _) => await InitializeAsync();
        Ui.WireSave(this, ErrorBar, SaveAsync);
    }

    private async Task InitializeAsync()
    {
        // Listes déroulantes
        var clients = await App.Get<UserService>().ListClientsAsync();
        ClientBox.ItemsSource = clients;

        var types = new List<RoomType> { new() { Id = 0, Name = "Tous les types" } };
        types.AddRange(await App.Get<RoomTypeService>().ListAllAsync());
        TypeBox.ItemsSource = types;
        TypeBox.SelectedIndex = 0;

        if (_existing != null)
        {
            // Le client d'une ancienne réservation peut avoir été désactivé : on l'ajoute pour l'afficher
            var current = clients.FirstOrDefault(c => c.Id == _existing.ClientId) ?? _existing.Client;
            if (current != null && clients.All(c => c.Id != current.Id)) clients.Insert(0, current);
            ClientBox.SelectedItem = clients.FirstOrDefault(c => c.Id == _existing.ClientId);

            CheckInPicker.Date = _existing.CheckIn.ToDateTime(TimeOnly.MinValue);
            CheckOutPicker.Date = _existing.CheckOut.ToDateTime(TimeOnly.MinValue);
            GuestsBox.Value = _existing.Guests;
            NotesBox.Text = _existing.Notes ?? "";
        }
        else
        {
            CheckInPicker.Date = DateTimeOffset.Now.Date;
            CheckOutPicker.Date = DateTimeOffset.Now.Date.AddDays(1);
        }

        _initializing = false;
        await RefreshRoomsAsync();
    }

    // ---------------------------------------------------------------- Événements

    private async void CheckIn_Changed(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (_initializing || !CheckInPicker.Date.HasValue) return;
        var checkIn = CheckInPicker.Date.Value.Date;
        // Le départ doit toujours rester après l'arrivée
        CheckOutPicker.MinDate = checkIn.AddDays(1);
        if (!CheckOutPicker.Date.HasValue || CheckOutPicker.Date.Value.Date <= checkIn)
            CheckOutPicker.Date = checkIn.AddDays(1); // déclenche CheckOut_Changed
        else
            await RefreshRoomsAsync();
    }

    private async void CheckOut_Changed(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (!_initializing) await RefreshRoomsAsync();
    }

    private async void Guests_Changed(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_initializing) await RefreshRoomsAsync();
    }

    private async void Type_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_initializing) await RefreshRoomsAsync();
    }

    private void Room_Changed(object sender, SelectionChangedEventArgs e) => UpdateSummary();

    // ---------------------------------------------------------------- Chambres libres

    private bool TryGetDates(out DateOnly checkIn, out DateOnly checkOut)
    {
        checkIn = checkOut = default;
        if (!CheckInPicker.Date.HasValue || !CheckOutPicker.Date.HasValue) return false;
        checkIn = DateOnly.FromDateTime(CheckInPicker.Date.Value.Date);
        checkOut = DateOnly.FromDateTime(CheckOutPicker.Date.Value.Date);
        return checkOut > checkIn;
    }

    private async Task RefreshRoomsAsync()
    {
        var version = ++_refreshVersion;
        var previousRoomId = (RoomBox.SelectedItem as RoomChoice)?.Room.Id ?? _existing?.RoomId;

        if (!TryGetDates(out var checkIn, out var checkOut) || double.IsNaN(GuestsBox.Value))
        {
            RoomBox.ItemsSource = null;
            RoomHint.Text = "Choisissez une date d'arrivée et une date de départ valides.";
            UpdateSummary();
            return;
        }

        try
        {
            var typeId = TypeBox.SelectedItem is RoomType { Id: > 0 } t ? t.Id : (int?)null;
            var free = await _rooms.FindAvailableAsync(checkIn, checkOut, typeId, (int)GuestsBox.Value, _existing?.Id);
            if (version != _refreshVersion) return; // une recherche plus récente est en cours

            var choices = free.Select(r => new RoomChoice { Room = r }).ToList();
            RoomBox.ItemsSource = choices;
            RoomBox.SelectedItem = choices.FirstOrDefault(c => c.Room.Id == previousRoomId) ?? choices.FirstOrDefault();
            RoomHint.Text = choices.Count == 0
                ? "Aucune chambre libre pour ces dates (ou capacité insuffisante). Essayez d'autres dates."
                : $"{choices.Count} chambre{(choices.Count > 1 ? "s" : "")} libre{(choices.Count > 1 ? "s" : "")} sur cette période.";
        }
        catch (Exception ex)
        {
            RoomHint.Text = "Impossible de charger les chambres : " + ex.Message;
        }
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        if (RoomBox.SelectedItem is RoomChoice choice && TryGetDates(out var checkIn, out var checkOut))
        {
            var nights = checkOut.DayNumber - checkIn.DayNumber;
            var price = choice.Room.RoomType!.PricePerNight;
            SummaryText.Text = $"{nights} nuit{(nights > 1 ? "s" : "")} × {Fmt.Money(price)}";
            TotalText.Text = Fmt.Money(price * nights);
        }
        else
        {
            SummaryText.Text = "Choisissez des dates et une chambre.";
            TotalText.Text = "";
        }
    }

    // ---------------------------------------------------------------- Enregistrement

    private async Task SaveAsync()
    {
        if (!TryGetDates(out var checkIn, out var checkOut))
            throw new BusinessException("La date de départ doit être après la date d'arrivée.");
        if (RoomBox.SelectedItem is not RoomChoice room)
            throw new BusinessException("Aucune chambre sélectionnée : choisissez une chambre libre.");
        if (double.IsNaN(GuestsBox.Value))
            throw new BusinessException("Indiquez le nombre de personnes.");

        var guests = (int)GuestsBox.Value;
        var notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();

        if (_existing == null)
        {
            if (ClientBox.SelectedItem is not User client)
                throw new BusinessException("Choisissez un client.");
            var status = ((StatusBox.SelectedItem as ComboBoxItem)?.Tag as string) == "Confirmed"
                ? BookingStatus.Confirmed : BookingStatus.Pending;

            // Le service refait la vérification de chevauchement dans une transaction (sécurité en cas de réservation simultanée)
            Result = await _bookings.CreateAsync(new NewBooking(client.Id, room.Room.Id, checkIn, checkOut, guests, notes, status));
            if (EmailCheck.IsChecked == true)
            {
                App.Get<BookingNotifier>().QueueConfirmation(Result.Id); // envoi en arrière-plan
                EmailQueued = true;
            }
        }
        else
        {
            Result = await _bookings.UpdateAsync(_existing.Id, room.Room.Id, checkIn, checkOut, guests, notes);
        }
    }
}
