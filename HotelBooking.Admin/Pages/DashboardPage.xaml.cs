using System.Globalization;
using System.Numerics;
using HotelBooking_Admin.Controls;
using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;

namespace HotelBooking_Admin.Pages;

/// <summary>Tableau de bord : occupation, chiffre d'affaires, réservations par mois et alertes du jour.</summary>
public sealed partial class DashboardPage : Page
{
    public DashboardPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var fr = new CultureInfo("fr-FR");
            var first = (App.CurrentUser?.FullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            GreetingText.Text = $"Bonjour {first}";
            var date = DateTime.Today.ToString("dddd d MMMM yyyy", fr);
            DateText.Text = char.ToUpper(date[0], fr) + date[1..];

            var data = await App.Get<DashboardService>().GetAsync();

            OccupancyText.Text = $"{data.OccupancyPercent:0} %";
            OccupancyBar.Value = data.OccupancyPercent;
            OccupancyDetail.Text = $"{data.OccupiedTonight} chambre(s) occupée(s) sur {data.RoomsInService} en service";
            MonthRevenueText.Text = Fmt.Money(data.RevenueThisMonth);
            TotalRevenueText.Text = Fmt.Money(data.RevenueTotal);
            PendingText.Text = data.PendingBookings.ToString();

            BookingsChart.SetData(data.Months.Select(m => new BarItem(m.Label, m.Bookings, m.Bookings.ToString())).ToList());
            RevenueChart.SetData(data.Months.Select(m => new BarItem(m.Label, (double)m.Revenue, m.Revenue.ToString("N0", fr))).ToList());

            ArrivalsList.ItemsSource = data.ArrivalsToday;
            ArrivalsEmpty.Visibility = data.ArrivalsToday.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            DeparturesList.ItemsSource = data.DeparturesToday;
            DeparturesEmpty.Visibility = data.DeparturesToday.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UnpaidList.ItemsSource = data.UnpaidBookings;
            UnpaidEmpty.Visibility = data.UnpaidBookings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UnpaidSummary.Text = data.UnpaidBookings.Count == 0 ? "" : $"{Fmt.Money(data.UnpaidAmount)} restant à encaisser";

            RevealCards();
        }
        catch (Exception ex)
        {
            Ui.ShowError(MessageBar, ex);
        }
    }

    /// <summary>
    /// Animation d'apparition subtile : chaque bloc se fond et glisse de 12 px vers le haut, avec un léger décalage.
    /// Utilise les animations implicites natives (OpacityTransition / TranslationTransition).
    /// </summary>
    private void RevealCards()
    {
        if (!new UISettings().AnimationsEnabled) return;

        UIElement[] blocks = { HeaderBlock, StatsRow, ChartsRow, AlertsRow };
        foreach (var block in blocks)
        {
            block.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(350) };
            block.TranslationTransition = new Vector3Transition { Duration = TimeSpan.FromMilliseconds(350) };
            block.Opacity = 0;
            block.Translation = new Vector3(0, 12, 0);
        }

        var delay = 0;
        foreach (var block in blocks)
        {
            var b = block;
            var d = delay;
            _ = Task.Run(async () =>
            {
                await Task.Delay(d);
                DispatcherQueue.TryEnqueue(() => { b.Opacity = 1; b.Translation = Vector3.Zero; });
            });
            delay += 70;
        }
    }

    private void GoBookings_Click(object sender, RoutedEventArgs e) => ShellPage.Current?.NavigateTo("bookings");
    private void GoArrivals_Click(object sender, RoutedEventArgs e) => ShellPage.Current?.NavigateTo("bookings", "arrivals");
    private void GoUnpaid_Click(object sender, RoutedEventArgs e) => ShellPage.Current?.NavigateTo("bookings", "unpaid");
}
