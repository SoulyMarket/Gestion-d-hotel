using HotelBooking.Core.Services;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Controls;

/// <summary>Contrôle de pagination réutilisé par toutes les listes.</summary>
public sealed partial class Pager : UserControl
{
    private int _page = 1;
    private int _totalPages = 1;

    /// <summary>Déclenché avec le numéro de page demandé.</summary>
    public event Action<int>? PageChanged;

    public Pager()
    {
        InitializeComponent();
    }

    /// <summary>Met à jour l'affichage à partir d'un résultat paginé du service.</summary>
    public void Update<T>(PagedResult<T> result, string itemName = "résultat")
    {
        _page = result.Page;
        _totalPages = result.TotalPages;
        TotalText.Text = $"{result.Total} {itemName}{(result.Total > 1 ? "s" : "")}";
        PageText.Text = $"Page {_page} sur {_totalPages}";
        PreviousButton.IsEnabled = result.HasPrevious;
        NextButton.IsEnabled = result.HasNext;
    }

    private void Previous_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => PageChanged?.Invoke(_page - 1);
    private void Next_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => PageChanged?.Invoke(_page + 1);
}
