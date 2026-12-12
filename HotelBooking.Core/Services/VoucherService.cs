using System.Globalization;
using HotelBooking.Core.Models;
using Microsoft.Extensions.Options;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HotelBooking.Core.Services;

/// <summary>Génère le bon de réservation en PDF (QuestPDF) avec un QR code (QRCoder) contenant la référence.</summary>
public class VoucherService
{
    private static readonly CultureInfo Fr = new("fr-FR");
    private readonly HotelSettings _hotel;

    static VoucherService()
    {
        QuestPDF.Settings.License = LicenseType.Community; // licence gratuite pour les projets scolaires
    }

    public VoucherService(IOptions<HotelSettings> hotel) => _hotel = hotel.Value;

    /// <summary>QR code en PNG qui encode simplement la référence de la réservation.</summary>
    public static byte[] GenerateQrPng(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(12);
    }

    /// <summary>Le booking doit être chargé avec Client, Room.RoomType et Payments.</summary>
    public byte[] GeneratePdf(Booking b)
    {
        var qr = GenerateQrPng(b.Reference);
        var room = b.Room!;
        var type = room.RoomType!;

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(0);
            page.DefaultTextStyle(t => t.FontSize(10.5f).FontColor(Brand.Ink));

            // ---- Bandeau d'en-tête ----
            page.Header().Background(Brand.Primary).Padding(28).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text(_hotel.Name).FontSize(26).SemiBold().FontColor("#FFFFFF");
                    c.Item().PaddingTop(2).Text("BON DE RÉSERVATION").FontSize(10).LetterSpacing(0.2f).FontColor(Brand.Accent);
                });
                row.ConstantItem(90).Background("#FFFFFF").Padding(5).Image(qr);
            });

            page.Content().Padding(28).Column(col =>
            {
                col.Spacing(16);

                // ---- Référence + statut ----
                col.Item().Row(r =>
                {
                    r.RelativeItem().Column(c =>
                    {
                        c.Item().Text("Référence").FontSize(9).FontColor(Brand.Muted);
                        c.Item().Text(b.Reference).FontSize(20).Bold().FontColor(Brand.PrimaryLight);
                    });
                    r.ConstantItem(140).AlignRight().Column(c =>
                    {
                        c.Item().AlignRight().Text("Statut").FontSize(9).FontColor(Brand.Muted);
                        c.Item().AlignRight().Text(b.Status.ToFrench()).FontSize(14).SemiBold();
                    });
                });

                // ---- Séjour ----
                col.Item().Element(c => Section(c, "Votre séjour", s =>
                {
                    Line(s, "Arrivée", $"{Capitalize(b.CheckIn.ToString("dddd d MMMM yyyy", Fr))} (à partir de 15h00)");
                    Line(s, "Départ", $"{Capitalize(b.CheckOut.ToString("dddd d MMMM yyyy", Fr))} (avant 11h00)");
                    Line(s, "Durée", $"{b.Nights} nuit{(b.Nights > 1 ? "s" : "")}");
                    Line(s, "Chambre", $"{room.Number} - {type.Name} (étage {room.Floor})");
                    Line(s, "Personnes", b.Guests.ToString());
                }));

                // ---- Client ----
                col.Item().Element(c => Section(c, "Client", s =>
                {
                    Line(s, "Nom", b.Client!.FullName);
                    Line(s, "E-mail", b.Client.Email);
                    if (!string.IsNullOrWhiteSpace(b.Client.Phone)) Line(s, "Téléphone", b.Client.Phone!);
                }));

                // ---- Montants ----
                col.Item().Element(c => Section(c, "Montants", s =>
                {
                    Line(s, "Tarif par nuit", Money(type.PricePerNight));
                    Line(s, "Total du séjour", Money(b.TotalPrice), bold: true);
                    Line(s, "Déjà réglé", Money(b.AmountPaid));
                    Line(s, "Reste à payer", Money(b.Balance), bold: true);
                }));

                if (!string.IsNullOrWhiteSpace(b.Notes))
                    col.Item().Element(c => Section(c, "Remarques", s => s.Item().Text(b.Notes)));

                col.Item().Text("Présentez ce bon (ou le QR code) à la réception lors de votre arrivée.")
                    .Italic().FontColor(Brand.Muted);
            });

            // ---- Pied de page ----
            page.Footer().Background(Brand.Sand).Padding(14).AlignCenter()
                .Text($"{_hotel.Name}  ·  {_hotel.Address}  ·  {_hotel.Phone}  ·  {_hotel.Email}")
                .FontSize(8.5f).FontColor(Brand.Muted);
        })).GeneratePdf();
    }

    // ---- Petits helpers de mise en page ----

    private static void Section(IContainer container, string title, Action<ColumnDescriptor> content)
    {
        container.Border(1).BorderColor("#E3DACA").Column(c =>
        {
            c.Item().Background(Brand.Sand).PaddingVertical(6).PaddingHorizontal(12)
                .Text(title).SemiBold().FontColor(Brand.Primary);
            c.Item().Padding(12).Column(inner => { inner.Spacing(5); content(inner); });
        });
    }

    private static void Line(ColumnDescriptor col, string label, string value, bool bold = false)
    {
        col.Item().Row(r =>
        {
            r.ConstantItem(110).Text(label).FontColor(Brand.Muted);
            var t = r.RelativeItem().Text(value);
            if (bold) t.SemiBold();
        });
    }

    private static string Money(decimal amount) => amount.ToString("C2", Fr);

    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Fr) + s[1..];
}
