using HotelBooking_Admin.Dialogs;
using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace HotelBooking_Admin.Pages;

/// <summary>Un type de chambre + son image déjà décodée pour l'affichage.</summary>
public class RoomTypeCard
{
    public RoomType Type { get; init; } = null!;
    public BitmapImage? Image { get; init; }
    public string CapacityText => $"Jusqu'à {Type.Capacity} pers.";
}

/// <summary>Types de chambre : tarifs, capacité, photo. Recherche, tri et pagination (8 cartes par page).</summary>
public sealed partial class RoomTypesPage : Page
{
    private readonly RoomTypeService _types = App.Get<RoomTypeService>();
    private readonly Debouncer _debouncer = new();
    private int _page = 1;

    public RoomTypesPage()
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
            var query = new ListQuery
            {
                Search = SearchBox.Text,
                SortBy = (SortBox.SelectedItem as ComboBoxItem)?.Tag as string,
                Descending = (DirectionBox.SelectedItem as ComboBoxItem)?.Tag as string == "desc",
                Page = _page,
                PageSize = 8
            };
            var result = await _types.SearchAsync(query);

            var cards = new List<RoomTypeCard>();
            foreach (var t in result.Items)
                cards.Add(new RoomTypeCard { Type = t, Image = await Ui.ToBitmapAsync(t.ImageData, 600) });

            TypesGrid.ItemsSource = cards;
            Empty.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PagerControl.Update(result, "type");
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
        finally { Busy.IsActive = false; }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        _debouncer.Run(async () => { _page = 1; await LoadAsync(); });

    private async void Sort_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return; // la sélection par défaut se fait pendant le chargement de la page
        _page = 1;
        await LoadAsync();
    }

    private async void Add_Click(object sender, RoutedEventArgs e) => await OpenDialogAsync(null);

    private async void Edit_Click(object sender, RoutedEventArgs e) =>
        await OpenDialogAsync((RoomType)((Button)sender).Tag);

    private async Task OpenDialogAsync(RoomType? type)
    {
        var dialog = new RoomTypeDialog(type) { XamlRoot = XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            Ui.ShowSuccess(MessageBar, type == null ? "Le type de chambre a été créé." : "Les modifications ont été enregistrées.");
            await LoadAsync();
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var type = (RoomType)((Button)sender).Tag;
        if (!await Ui.ConfirmAsync(XamlRoot, "Supprimer ce type de chambre ?", $"« {type.Name} » sera supprimé définitivement."))
            return;
        try
        {
            await _types.DeleteAsync(type.Id);
            Ui.ShowSuccess(MessageBar, "Le type de chambre a été supprimé.");
            await LoadAsync();
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
    }
}
