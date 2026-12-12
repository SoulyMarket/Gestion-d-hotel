using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Dialogs;

/// <summary>Une réservation proposée dans la liste du formulaire de paiement.</summary>
public class BookingChoice
{
    public Booking Booking { get; init; } = null!;
    public string Label => $"{Booking.Reference} · {Booking.Client!.FullName} · reste {Fmt.Money(Booking.Balance)}";
}

/// <summary>Enregistrement d'un paiement. Le montant ne peut pas dépasser le solde restant de la réservation.</summary>
public sealed partial class PaymentDialog : ContentDialog
{
    private readonly Booking? _fixedBooking;

    /// <param name="booking">Réservation imposée (depuis la liste des réservations), ou null pour la choisir.</param>
    public PaymentDialog(Booking? booking)
    {
        InitializeComponent();
        _fixedBooking = booking;

        Loaded += async (_, _) => await InitializeAsync();
        Ui.WireSave(this, ErrorBar, SaveAsync);
    }

    private async Task InitializeAsync()
    {
        List<BookingChoice> choices;
        if (_fixedBooking != null)
        {
            choices = new() { new BookingChoice { Booking = _fixedBooking } };
            BookingBox.IsEnabled = false;
        }
        else
        {
            // Uniquement les réservations avec un solde à payer
            var unpaid = await App.Get<BookingService>().SearchAsync(new BookingQuery { UnpaidOnly = true, PageSize = 200, SortBy = "checkin", Descending = false });
            choices = unpaid.Items.Select(b => new BookingChoice { Booking = b }).ToList();
        }

        BookingBox.ItemsSource = choices;
        BookingBox.SelectedItem = choices.FirstOrDefault();
        if (choices.Count == 0)
        {
            ErrorBar.Severity = InfoBarSeverity.Informational;
            ErrorBar.Message = "Aucune réservation n'a de solde à payer.";
            ErrorBar.IsOpen = true;
        }
    }

    /// <summary>Quand la réservation change : le montant proposé = le solde restant.</summary>
    private void Booking_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (BookingBox.SelectedItem is not BookingChoice choice) return;
        var balance = (double)choice.Booking.Balance;
        AmountBox.Maximum = Math.Max(balance, 0.01);
        AmountBox.Value = balance;
        BalanceText.Text = $"Total {Fmt.Money(choice.Booking.TotalPrice)} · déjà réglé {Fmt.Money(choice.Booking.AmountPaid)} · reste {Fmt.Money(choice.Booking.Balance)}";
    }

    private async Task SaveAsync()
    {
        if (BookingBox.SelectedItem is not BookingChoice choice)
            throw new BusinessException("Choisissez une réservation.");
        if (double.IsNaN(AmountBox.Value))
            throw new BusinessException("Saisissez un montant valide.");

        var method = Enum.Parse<PaymentMethod>((string)((ComboBoxItem)MethodBox.SelectedItem).Tag);
        var note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim();
        await App.Get<PaymentService>().AddAsync(choice.Booking.Id, Math.Round((decimal)AmountBox.Value, 2), method, note);
    }
}
