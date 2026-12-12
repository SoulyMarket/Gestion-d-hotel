using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Dialogs;

/// <summary>Création / modification d'une chambre.</summary>
public sealed partial class RoomDialog : ContentDialog
{
    private readonly Room? _existing;

    public RoomDialog(Room? existing)
    {
        InitializeComponent();
        _existing = existing;
        Title = existing == null ? "Nouvelle chambre" : $"Modifier la chambre {existing.Number}";

        Loaded += async (_, _) =>
        {
            var types = await App.Get<RoomTypeService>().ListAllAsync();
            TypeBox.ItemsSource = types;
            TypeBox.SelectedItem = types.FirstOrDefault(t => t.Id == existing?.RoomTypeId) ?? types.FirstOrDefault();
        };

        if (existing != null)
        {
            NumberBox.Text = existing.Number;
            FloorBox.Value = existing.Floor;
            ServiceSwitch.IsOn = existing.IsAvailable;
            NotesBox.Text = existing.Notes ?? "";
        }

        Ui.WireSave(this, ErrorBar, SaveAsync);
    }

    private async Task SaveAsync()
    {
        if (TypeBox.SelectedItem is not RoomType type)
            throw new BusinessException("Choisissez un type de chambre.");
        if (double.IsNaN(FloorBox.Value))
            throw new BusinessException("Saisissez un étage valide.");

        var room = new Room
        {
            Id = _existing?.Id ?? 0,
            Number = NumberBox.Text,
            Floor = (int)FloorBox.Value,
            RoomTypeId = type.Id,
            IsAvailable = ServiceSwitch.IsOn,
            Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim()
        };
        await App.Get<RoomService>().SaveAsync(room);
    }
}
