using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Data;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;

namespace HotelBooking_Admin.Pages;

/// <summary>Export et import Excel / CSV (clients, chambres, réservations, paiements).</summary>
public sealed partial class ImportExportPage : Page
{
    private readonly ImportExportService _service = App.Get<ImportExportService>();

    public ImportExportPage()
    {
        InitializeComponent();
        ImportKind_Changed(this, null!);
    }

    private ExportKind SelectedExportKind => Enum.Parse<ExportKind>((string)((ComboBoxItem)ExportKindBox.SelectedItem).Tag);
    private FileFormat SelectedFormat => Enum.Parse<FileFormat>((string)((RadioButton)ExportFormatBox.SelectedItem).Tag);
    private ImportKind SelectedImportKind => Enum.Parse<ImportKind>((string)((ComboBoxItem)ImportKindBox.SelectedItem).Tag);

    private void ImportKind_Changed(object sender, SelectionChangedEventArgs? e)
    {
        if (ColumnsHint == null || ImportKindBox.SelectedItem == null) return;
        ColumnsHint.Text = SelectedImportKind == ImportKind.Clients
            ? $"Colonnes : Nom complet, E-mail (obligatoires), Téléphone, Adresse, Actif. Les clients importés reçoivent le mot de passe initial « {DbInitializer.ClientPassword} »."
            : "Colonnes : Numéro, Type (doit déjà exister), Étage, En service (Oui/Non), Remarques.";
    }

    // ---------------------------------------------------------------- Export

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        ExportButton.IsEnabled = false;
        try
        {
            var kind = SelectedExportKind;
            var format = SelectedFormat;
            var extension = ImportExportService.FileExtension(format);
            var names = new Dictionary<ExportKind, string>
            {
                [ExportKind.Clients] = "clients", [ExportKind.Rooms] = "chambres",
                [ExportKind.Bookings] = "reservations", [ExportKind.Payments] = "paiements"
            };

            StorageFile? file = await Ui.PickSaveFileAsync($"{names[kind]}-{DateTime.Today:yyyyMMdd}",
                format == FileFormat.Excel ? "Classeur Excel" : "Fichier CSV", extension);
            if (file == null) return;

            var bytes = await _service.ExportAsync(kind, format);
            await FileIO.WriteBytesAsync(file, bytes);
            Ui.ShowSuccess(MessageBar, $"Export terminé : {file.Name}");
            await Ui.LaunchFileAsync(file);
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
        finally { ExportButton.IsEnabled = true; }
    }

    // ---------------------------------------------------------------- Import

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        ImportButton.IsEnabled = false;
        try
        {
            StorageFile? file = await Ui.PickOpenFileAsync(".xlsx", ".csv");
            if (file == null) return;

            using var stream = (await file.OpenReadAsync()).AsStreamForRead();
            var result = await _service.ImportAsync(SelectedImportKind, stream, file.Name);

            ResultTitle.Text = $"Résultat de l'import : {result.Imported} créé(s), {result.Skipped} ignoré(s)";
            ResultMessages.ItemsSource = result.Messages;
            ResultCard.Visibility = Visibility.Visible;

            if (result.Imported > 0) Ui.ShowSuccess(MessageBar, $"{result.Imported} élément(s) importé(s) depuis {file.Name}.");
            else
            {
                MessageBar.Severity = InfoBarSeverity.Warning;
                MessageBar.Title = "";
                MessageBar.Message = "Aucun élément n'a été importé. Consultez le détail ci-dessous.";
                MessageBar.IsOpen = true;
            }
        }
        catch (Exception ex) { Ui.ShowError(MessageBar, ex); }
        finally { ImportButton.IsEnabled = true; }
    }
}
