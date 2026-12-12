using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Helpers;

/// <summary>
/// Tri par clic sur les en-têtes de colonnes. Chaque en-tête est un Button dont
/// Tag = clé de tri envoyée au service ("name", "price"...) et Content = libellé.
/// </summary>
public static class TableHelper
{
    /// <summary>Applique le clic : même colonne → on inverse le sens, nouvelle colonne → tri croissant.</summary>
    public static void ApplySort(object sender, ref string sortBy, ref bool descending)
    {
        var key = (string)((Button)sender).Tag;
        if (key == sortBy) descending = !descending;
        else { sortBy = key; descending = false; }
    }

    /// <summary>Affiche une flèche ▲/▼ sur la colonne triée.</summary>
    public static void UpdateArrows(Grid headerRow, string sortBy, bool descending)
    {
        foreach (var button in headerRow.Children.OfType<Button>())
        {
            // Le libellé d'origine est mémorisé dans AutomationProperties.Name (lu aussi par les lecteurs d'écran)
            var label = AutomationProperties.GetName(button);
            if (string.IsNullOrEmpty(label))
            {
                label = button.Content?.ToString() ?? "";
                AutomationProperties.SetName(button, label);
            }
            var active = (string)button.Tag == sortBy;
            button.Content = active ? $"{label}  {(descending ? "▼" : "▲")}" : label;
        }
    }
}
