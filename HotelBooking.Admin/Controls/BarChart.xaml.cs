using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;

namespace HotelBooking_Admin.Controls;

public record BarItem(string Label, double Value, string ValueText);

/// <summary>
/// Petit histogramme dessiné avec des éléments XAML (pas de bibliothèque de graphiques).
/// Les barres "poussent" depuis le bas grâce à une animation implicite (ScaleTransition) native de WinUI.
/// </summary>
public sealed partial class BarChart : UserControl
{
    private const double ChartHeight = 140;

    public BarChart()
    {
        InitializeComponent();
    }

    public void SetData(IReadOnlyList<BarItem> items)
    {
        Root.Children.Clear();
        Root.ColumnDefinitions.Clear();

        var max = items.Count == 0 ? 1 : Math.Max(items.Max(i => i.Value), 1);
        var animate = new UISettings().AnimationsEnabled; // respecte le réglage "Afficher les animations" de Windows

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            Root.ColumnDefinitions.Add(new ColumnDefinition());

            var bar = new Border
            {
                Style = (Style)Resources["BarStyle"],
                Height = item.Value <= 0 ? 3 : Math.Max(6, item.Value / max * ChartHeight),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            if (animate)
            {
                // Animation d'entrée : la barre part aplatie et se déploie (durée courte, décalée de 50 ms par colonne)
                bar.ScaleTransition = new Vector3Transition { Duration = TimeSpan.FromMilliseconds(420) };
                bar.Scale = new Vector3(1, 0, 1);
                var delay = i * 50;
                bar.Loaded += async (_, _) =>
                {
                    bar.CenterPoint = new Vector3(0, (float)bar.ActualHeight, 0); // l'échelle se fait depuis le bas
                    await Task.Delay(delay);
                    bar.Scale = Vector3.One;
                };
            }

            var column = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = item.ValueText, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                    bar,
                    new TextBlock { Text = item.Label, Style = (Style)Resources["LabelStyle"] }
                }
            };
            Grid.SetColumn(column, i);
            Root.Children.Add(column);
        }
    }
}
