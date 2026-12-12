using System.Globalization;
using System.Text;
using ClosedXML.Attributes;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using CsvHelper.Configuration.Attributes;
using HotelBooking.Core.Data;
using HotelBooking.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Core.Services;

public enum ExportKind { Clients, Rooms, Bookings, Payments }
public enum ImportKind { Clients, Rooms }
public enum FileFormat { Excel, Csv }

/// <summary>Bilan d'un import : combien de lignes créées / ignorées, et pourquoi.</summary>
public class ImportResult
{
    public int Imported { get; set; }
    public int Skipped { get; set; }
    public List<string> Messages { get; } = new();
}

// ----- Lignes exportées : les mêmes en-têtes (français) servent à l'export Excel, à l'export CSV et à l'import -----

public class ClientRow
{
    [Name("Nom complet"), XLColumnAttribute(Header = "Nom complet")] public string FullName { get; set; } = "";
    [Name("E-mail"), XLColumnAttribute(Header = "E-mail")] public string Email { get; set; } = "";
    [Name("Téléphone"), XLColumnAttribute(Header = "Téléphone")] public string Phone { get; set; } = "";
    [Name("Adresse"), XLColumnAttribute(Header = "Adresse")] public string Address { get; set; } = "";
    [Name("Actif"), XLColumnAttribute(Header = "Actif")] public string Active { get; set; } = "Oui";
}

public class RoomRow
{
    [Name("Numéro"), XLColumnAttribute(Header = "Numéro")] public string Number { get; set; } = "";
    [Name("Étage"), XLColumnAttribute(Header = "Étage")] public int Floor { get; set; }
    [Name("Type"), XLColumnAttribute(Header = "Type")] public string Type { get; set; } = "";
    [Name("Tarif par nuit"), XLColumnAttribute(Header = "Tarif par nuit")] public decimal Price { get; set; }
    [Name("En service"), XLColumnAttribute(Header = "En service")] public string InService { get; set; } = "Oui";
    [Name("Remarques"), XLColumnAttribute(Header = "Remarques")] public string Notes { get; set; } = "";
}

public class BookingRow
{
    [Name("Référence"), XLColumnAttribute(Header = "Référence")] public string Reference { get; set; } = "";
    [Name("Client"), XLColumnAttribute(Header = "Client")] public string Client { get; set; } = "";
    [Name("E-mail"), XLColumnAttribute(Header = "E-mail")] public string Email { get; set; } = "";
    [Name("Chambre"), XLColumnAttribute(Header = "Chambre")] public string Room { get; set; } = "";
    [Name("Arrivée"), XLColumnAttribute(Header = "Arrivée")] public string CheckIn { get; set; } = "";
    [Name("Départ"), XLColumnAttribute(Header = "Départ")] public string CheckOut { get; set; } = "";
    [Name("Nuits"), XLColumnAttribute(Header = "Nuits")] public int Nights { get; set; }
    [Name("Personnes"), XLColumnAttribute(Header = "Personnes")] public int Guests { get; set; }
    [Name("Statut"), XLColumnAttribute(Header = "Statut")] public string Status { get; set; } = "";
    [Name("Total"), XLColumnAttribute(Header = "Total")] public decimal Total { get; set; }
    [Name("Payé"), XLColumnAttribute(Header = "Payé")] public decimal Paid { get; set; }
    [Name("Reste dû"), XLColumnAttribute(Header = "Reste dû")] public decimal Balance { get; set; }
}

public class PaymentRow
{
    [Name("Date"), XLColumnAttribute(Header = "Date")] public string Date { get; set; } = "";
    [Name("Réservation"), XLColumnAttribute(Header = "Réservation")] public string Reference { get; set; } = "";
    [Name("Client"), XLColumnAttribute(Header = "Client")] public string Client { get; set; } = "";
    [Name("Montant"), XLColumnAttribute(Header = "Montant")] public decimal Amount { get; set; }
    [Name("Mode"), XLColumnAttribute(Header = "Mode")] public string Method { get; set; } = "";
    [Name("Note"), XLColumnAttribute(Header = "Note")] public string Note { get; set; } = "";
}

/// <summary>Import / export Excel (ClosedXML) et CSV (CsvHelper).</summary>
public class ImportExportService
{
    private static readonly CultureInfo Fr = new("fr-FR");
    private readonly IDbContextFactory<HotelDbContext> _factory;
    private readonly ILogger<ImportExportService> _log;

    public ImportExportService(IDbContextFactory<HotelDbContext> factory, ILogger<ImportExportService> log)
    {
        _factory = factory;
        _log = log;
    }

    public static string FileExtension(FileFormat format) => format == FileFormat.Excel ? ".xlsx" : ".csv";

    // ================================================================ EXPORT

    public async Task<byte[]> ExportAsync(ExportKind kind, FileFormat format)
    {
        await using var db = await _factory.CreateDbContextAsync();
        byte[] bytes;
        switch (kind)
        {
            case ExportKind.Clients:
                var clients = await db.Users.AsNoTracking().Where(u => u.Role == UserRole.Client).OrderBy(u => u.FullName).ToListAsync();
                bytes = Write(clients.Select(u => new ClientRow
                {
                    FullName = u.FullName, Email = u.Email, Phone = u.Phone ?? "", Address = u.Address ?? "", Active = u.IsActive ? "Oui" : "Non"
                }), "Clients", format);
                break;

            case ExportKind.Rooms:
                var roomList = await db.Rooms.AsNoTracking().Include(r => r.RoomType).OrderBy(r => r.Number).ToListAsync();
                bytes = Write(roomList.Select(r => new RoomRow
                {
                    Number = r.Number, Floor = r.Floor, Type = r.RoomType!.Name, Price = r.RoomType.PricePerNight,
                    InService = r.IsAvailable ? "Oui" : "Non", Notes = r.Notes ?? ""
                }), "Chambres", format);
                break;

            case ExportKind.Bookings:
                var bookingList = await db.Bookings.AsNoTracking().Include(b => b.Client).Include(b => b.Room).Include(b => b.Payments)
                    .OrderByDescending(b => b.CheckIn).ToListAsync();
                bytes = Write(bookingList.Select(b => new BookingRow
                {
                    Reference = b.Reference, Client = b.Client!.FullName, Email = b.Client.Email, Room = b.Room!.Number,
                    CheckIn = b.CheckIn.ToString("dd/MM/yyyy"), CheckOut = b.CheckOut.ToString("dd/MM/yyyy"), Nights = b.Nights,
                    Guests = b.Guests, Status = b.Status.ToFrench(), Total = b.TotalPrice, Paid = b.AmountPaid, Balance = b.Balance
                }), "Réservations", format);
                break;

            default:
                var paymentList = await db.Payments.AsNoTracking().Include(p => p.Booking).ThenInclude(b => b!.Client)
                    .OrderByDescending(p => p.PaidAt).ToListAsync();
                bytes = Write(paymentList.Select(p => new PaymentRow
                {
                    Date = p.PaidAt.ToString("dd/MM/yyyy HH:mm"), Reference = p.Booking!.Reference, Client = p.Booking.Client!.FullName,
                    Amount = p.Amount, Method = p.Method.ToFrench(), Note = p.Note ?? ""
                }), "Paiements", format);
                break;
        }
        _log.LogInformation("Export {Kind} ({Format}) : {Size} octets", kind, format, bytes.Length);
        return bytes;
    }

    private static byte[] Write<T>(IEnumerable<T> rows, string sheetName, FileFormat format)
    {
        var list = rows.ToList();
        using var stream = new MemoryStream();

        if (format == FileFormat.Excel)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.AddWorksheet(sheetName);
            if (list.Count > 0) sheet.Cell(1, 1).InsertTable(list, sheetName, true);
            else sheet.Cell(1, 1).Value = "Aucune donnée";
            sheet.Columns().AdjustToContents();
            workbook.SaveAs(stream);
        }
        else
        {
            // CSV avec point-virgule et BOM UTF-8 : s'ouvre correctement (accents) dans Excel en français
            using var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true);
            using var csv = new CsvWriter(writer, new CsvConfiguration(Fr) { Delimiter = ";" });
            csv.WriteRecords(list);
        }
        return stream.ToArray();
    }

    // ================================================================ IMPORT

    public async Task<ImportResult> ImportAsync(ImportKind kind, Stream file, string fileName)
    {
        var rows = ReadRows(file, fileName);
        var result = new ImportResult();
        if (rows.Count == 0)
        {
            result.Messages.Add("Le fichier ne contient aucune ligne de données.");
            return result;
        }

        if (kind == ImportKind.Clients) await ImportClientsAsync(rows, result);
        else await ImportRoomsAsync(rows, result);

        _log.LogInformation("Import {Kind} : {Imported} créés, {Skipped} ignorés", kind, result.Imported, result.Skipped);
        return result;
    }

    private async Task ImportClientsAsync(List<Dictionary<string, string>> rows, ImportResult result)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var existing = (await db.Users.Select(u => u.Email).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var passwordHash = AuthService.Hash(DbInitializer.ClientPassword); // mot de passe initial commun, à changer par le client

        var line = 1;
        foreach (var row in rows)
        {
            line++;
            var name = Get(row, "Nom complet", "Nom", "FullName");
            var email = Get(row, "E-mail", "Email", "Mail");
            if (name == "" || !email.Contains('@'))
            {
                result.Skipped++;
                result.Messages.Add($"Ligne {line} ignorée : nom ou e-mail manquant/invalide.");
                continue;
            }
            if (!existing.Add(email))
            {
                result.Skipped++;
                result.Messages.Add($"Ligne {line} ignorée : l'e-mail {email} existe déjà.");
                continue;
            }
            db.Users.Add(new User
            {
                FullName = name, Email = email, Role = UserRole.Client, PasswordHash = passwordHash,
                Phone = NullIfEmpty(Get(row, "Téléphone", "Telephone", "Phone")),
                Address = NullIfEmpty(Get(row, "Adresse", "Address")),
                IsActive = !Get(row, "Actif").Equals("Non", StringComparison.OrdinalIgnoreCase)
            });
            result.Imported++;
        }
        await db.SaveChangesAsync();
    }

    private async Task ImportRoomsAsync(List<Dictionary<string, string>> rows, ImportResult result)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var existing = (await db.Rooms.Select(r => r.Number).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var types = await db.RoomTypes.ToDictionaryAsync(t => t.Name, t => t.Id, StringComparer.OrdinalIgnoreCase);

        var line = 1;
        foreach (var row in rows)
        {
            line++;
            var number = Get(row, "Numéro", "Numero", "N°", "Number");
            var typeName = Get(row, "Type", "Type de chambre");
            if (number == "")
            {
                result.Skipped++;
                result.Messages.Add($"Ligne {line} ignorée : numéro de chambre manquant.");
                continue;
            }
            if (!types.TryGetValue(typeName, out var typeId))
            {
                result.Skipped++;
                result.Messages.Add($"Ligne {line} ignorée : le type « {typeName} » n'existe pas (créez-le d'abord).");
                continue;
            }
            if (!existing.Add(number))
            {
                result.Skipped++;
                result.Messages.Add($"Ligne {line} ignorée : la chambre {number} existe déjà.");
                continue;
            }
            int.TryParse(Get(row, "Étage", "Etage", "Floor"), out var floor);
            db.Rooms.Add(new Room
            {
                Number = number, Floor = floor, RoomTypeId = typeId,
                IsAvailable = !Get(row, "En service").Equals("Non", StringComparison.OrdinalIgnoreCase),
                Notes = NullIfEmpty(Get(row, "Remarques", "Notes"))
            });
            result.Imported++;
        }
        await db.SaveChangesAsync();
    }

    // ---------------------------------------------------------------- Lecture générique Excel / CSV

    /// <summary>Lit un fichier .xlsx ou .csv et retourne une liste de lignes (nom de colonne → valeur texte).</summary>
    private static List<Dictionary<string, string>> ReadRows(Stream file, string fileName)
    {
        var rows = new List<Dictionary<string, string>>();

        if (fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            using var workbook = new XLWorkbook(file);
            var sheet = workbook.Worksheet(1);
            var used = sheet.RangeUsed();
            if (used == null) return rows;

            var headers = used.FirstRow().Cells().Select(c => c.GetString().Trim()).ToList();
            foreach (var xlRow in used.RowsUsed().Skip(1))
            {
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < headers.Count; i++)
                    dict[headers[i]] = xlRow.Cell(i + 1).GetString().Trim();
                rows.Add(dict);
            }
        }
        else
        {
            using var reader = new StreamReader(file, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            using var csv = new CsvReader(reader, new CsvConfiguration(Fr) { DetectDelimiter = true, MissingFieldFound = null, BadDataFound = null });
            csv.Read();
            csv.ReadHeader();
            var headers = csv.HeaderRecord ?? Array.Empty<string>();
            while (csv.Read())
            {
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in headers) dict[h.Trim()] = (csv.GetField(h) ?? "").Trim();
                rows.Add(dict);
            }
        }
        return rows;
    }

    /// <summary>Valeur de la première colonne trouvée parmi plusieurs noms possibles ("" si absente).</summary>
    private static string Get(Dictionary<string, string> row, params string[] names)
    {
        foreach (var n in names)
            if (row.TryGetValue(n, out var v) && !string.IsNullOrWhiteSpace(v)) return v.Trim();
        return "";
    }

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
