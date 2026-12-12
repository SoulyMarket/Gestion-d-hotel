using System.Runtime.InteropServices.WindowsRuntime;
using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;

namespace HotelBooking_Admin.Dialogs;

/// <summary>Création / modification d'un type de chambre (nom, tarif, capacité, équipements, photo).</summary>
public sealed partial class RoomTypeDialog : ContentDialog
{
    private const long MaxImageBytes = 4 * 1024 * 1024;

    private readonly RoomType? _existing;
    private byte[]? _newImage;
    private string? _newImageType;

    public RoomTypeDialog(RoomType? existing)
    {
        InitializeComponent();
        _existing = existing;
        Title = existing == null ? "Nouveau type de chambre" : "Modifier le type de chambre";

        if (existing != null)
        {
            NameBox.Text = existing.Name;
            DescriptionBox.Text = existing.Description ?? "";
            PriceBox.Value = (double)existing.PricePerNight;
            CapacityBox.Value = existing.Capacity;
            AmenitiesBox.Text = existing.Amenities ?? "";
            _ = ShowPreviewAsync(existing.ImageData);
        }

        Ui.WireSave(this, ErrorBar, SaveAsync);
    }

    private async Task ShowPreviewAsync(byte[]? data)
    {
        var bitmap = await Ui.ToBitmapAsync(data, 600);
        Preview.Source = bitmap;
        NoImageText.Visibility = bitmap == null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void PickImage_Click(object sender, RoutedEventArgs e)
    {
        ErrorBar.IsOpen = false;
        StorageFile? file = await Ui.PickOpenFileAsync(".jpg", ".jpeg", ".png");
        if (file == null) return;

        var props = await file.GetBasicPropertiesAsync();
        if (props.Size > MaxImageBytes)
        {
            ErrorBar.Message = "L'image est trop lourde (4 Mo maximum).";
            ErrorBar.IsOpen = true;
            return;
        }

        var buffer = await FileIO.ReadBufferAsync(file);
        _newImage = buffer.ToArray();
        _newImageType = file.FileType.Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
        await ShowPreviewAsync(_newImage);
    }

    private async Task SaveAsync()
    {
        // NumberBox renvoie NaN si le champ est vide ou invalide
        if (double.IsNaN(PriceBox.Value)) throw new BusinessException("Saisissez un tarif valide.");
        if (double.IsNaN(CapacityBox.Value)) throw new BusinessException("Saisissez une capacité valide.");

        var type = new RoomType
        {
            Id = _existing?.Id ?? 0,
            Name = NameBox.Text.Trim(),
            Description = string.IsNullOrWhiteSpace(DescriptionBox.Text) ? null : DescriptionBox.Text.Trim(),
            PricePerNight = Math.Round((decimal)PriceBox.Value, 2),
            Capacity = (int)CapacityBox.Value,
            Amenities = string.IsNullOrWhiteSpace(AmenitiesBox.Text) ? null : AmenitiesBox.Text.Trim(),
            ImageData = _newImage,            // null = on conserve la photo actuelle
            ImageContentType = _newImageType
        };
        await App.Get<RoomTypeService>().SaveAsync(type);
    }
}
