using System.Globalization;
using HotelBooking.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HotelBooking.Core.Services;

/// <summary>Envoie l'e-mail de confirmation avec le bon PDF en pièce jointe.</summary>
public class BookingNotifier
{
    private static readonly CultureInfo Fr = new("fr-FR");
    private readonly BookingService _bookings;
    private readonly VoucherService _voucher;
    private readonly IEmailSender _sender;
    private readonly HotelSettings _hotel;
    private readonly ILogger<BookingNotifier> _log;

    public BookingNotifier(BookingService bookings, VoucherService voucher, IEmailSender sender,
                           IOptions<HotelSettings> hotel, ILogger<BookingNotifier> log)
    {
        _bookings = bookings;
        _voucher = voucher;
        _sender = sender;
        _hotel = hotel.Value;
        _log = log;
    }

    /// <summary>
    /// Envoi NON bloquant : la page ou l'écran n'attend pas le serveur SMTP.
    /// Si l'envoi échoue, l'erreur est écrite dans les logs et l'utilisateur n'est pas bloqué.
    /// </summary>
    public void QueueConfirmation(int bookingId)
    {
        _ = Task.Run(async () =>
        {
            try { await SendConfirmationAsync(bookingId); }
            catch (Exception ex) { _log.LogError(ex, "Confirmation non envoyée pour la réservation {Id}", bookingId); }
        });
    }

    /// <summary>Envoi attendu (utilisé par le bouton "Renvoyer l'e-mail" du back-office pour afficher le résultat).</summary>
    public async Task SendConfirmationAsync(int bookingId)
    {
        var b = await _bookings.GetAsync(bookingId) ?? throw new BusinessException("Réservation introuvable.");
        var pdf = _voucher.GeneratePdf(b);

        var message = new EmailMessage(
            b.Client!.Email,
            $"Confirmation de votre réservation {b.Reference} - {_hotel.Name}",
            BuildHtml(b),
            new[] { new EmailAttachment($"bon-{b.Reference}.pdf", pdf, "application/pdf") });

        await _sender.SendAsync(message);
    }

    private string BuildHtml(Booking b)
    {
        string D(DateOnly d) => d.ToString("dddd d MMMM yyyy", Fr);
        return $"""
        <div style="font-family:Arial,Helvetica,sans-serif;max-width:560px;margin:auto;color:{Brand.Ink}">
          <div style="background:{Brand.Primary};padding:24px;border-radius:8px 8px 0 0">
            <h1 style="margin:0;color:#fff;font-size:22px">{_hotel.Name}</h1>
            <p style="margin:4px 0 0;color:{Brand.Accent};letter-spacing:2px;font-size:12px">CONFIRMATION DE RÉSERVATION</p>
          </div>
          <div style="border:1px solid #e3dac9;border-top:0;padding:24px;border-radius:0 0 8px 8px">
            <p>Bonjour {System.Net.WebUtility.HtmlEncode(b.Client!.FullName)},</p>
            <p>Merci pour votre réservation. Votre bon est joint à cet e-mail au format PDF.</p>
            <table style="width:100%;border-collapse:collapse;font-size:14px">
              <tr><td style="padding:6px 0;color:{Brand.Muted}">Référence</td><td><b>{b.Reference}</b></td></tr>
              <tr><td style="padding:6px 0;color:{Brand.Muted}">Chambre</td><td>{b.Room!.RoomType!.Name} (n° {b.Room.Number})</td></tr>
              <tr><td style="padding:6px 0;color:{Brand.Muted}">Arrivée</td><td>{D(b.CheckIn)}</td></tr>
              <tr><td style="padding:6px 0;color:{Brand.Muted}">Départ</td><td>{D(b.CheckOut)}</td></tr>
              <tr><td style="padding:6px 0;color:{Brand.Muted}">Total</td><td><b>{b.TotalPrice.ToString("C2", Fr)}</b></td></tr>
            </table>
            <p style="color:{Brand.Muted};font-size:13px">Présentez le bon PDF ou son QR code à la réception.<br>
            {_hotel.Name} · {_hotel.Address} · {_hotel.Phone}</p>
          </div>
        </div>
        """;
    }
}
