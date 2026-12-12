using System.Runtime.InteropServices.WindowsRuntime;
using HotelBooking.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace HotelBooking_Admin.Helpers;

/// <summary>Petites aides pour les boîtes de dialogue, les sélecteurs de fichiers et les images.</summary>
public static class Ui
{
    /// <summary>Demande une confirmation (suppression...). Le bouton principal porte le verbe de l'action.</summary>
    public static async Task<bool> ConfirmAsync(XamlRoot root, string title, string message, string verb = "Supprimer")
    {
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = verb,
            CloseButtonText = "Annuler",
            DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public static async Task MessageAsync(XamlRoot root, string title, string message)
    {
        await new ContentDialog
        {
            XamlRoot = root,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "OK"
        }.ShowAsync();
    }

    /// <summary>
    /// Branche l'enregistrement d'un formulaire sur le bouton principal d'un ContentDialog :
    /// en cas d'erreur métier (BusinessException), la boîte reste ouverte et l'erreur s'affiche dans la barre d'info.
    /// </summary>
    public static void WireSave(ContentDialog dialog, InfoBar errorBar, Func<Task> save)
    {
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                errorBar.IsOpen = false;
                await save();
            }
            catch (BusinessException ex)
            {
                args.Cancel = true;
                errorBar.Message = ex.Message;
                errorBar.IsOpen = true;
            }
            catch (Exception ex)
            {
                args.Cancel = true;
                errorBar.Message = "Une erreur inattendue est survenue : " + ex.Message;
                errorBar.IsOpen = true;
                App.Get<Microsoft.Extensions.Logging.ILogger<App>>().LogError(ex, "Erreur dans un formulaire");
            }
            finally
            {
                deferral.Complete();
            }
        };
    }

    /// <summary>Message d'erreur affiché dans une InfoBar de page.</summary>
    public static void ShowError(InfoBar bar, Exception ex)
    {
        bar.Severity = InfoBarSeverity.Error;
        bar.Title = "Erreur";
        bar.Message = ex is BusinessException ? ex.Message : "Une erreur est survenue : " + ex.Message;
        bar.IsOpen = true;
    }

    public static void ShowSuccess(InfoBar bar, string message)
    {
        bar.Severity = InfoBarSeverity.Success;
        bar.Title = "";
        bar.Message = message;
        bar.IsOpen = true;
    }

    // ---------------------------------------------------------------- Fichiers

    private static nint WindowHandle => WindowNative.GetWindowHandle(App.MainWindow);

    public static async Task<StorageFile?> PickSaveFileAsync(string suggestedName, string typeLabel, string extension)
    {
        var picker = new FileSavePicker { SuggestedFileName = suggestedName };
        picker.FileTypeChoices.Add(typeLabel, new List<string> { extension });
        InitializeWithWindow.Initialize(picker, WindowHandle);
        return await picker.PickSaveFileAsync();
    }

    public static async Task<StorageFile?> PickOpenFileAsync(params string[] extensions)
    {
        var picker = new FileOpenPicker();
        foreach (var e in extensions) picker.FileTypeFilter.Add(e);
        InitializeWithWindow.Initialize(picker, WindowHandle);
        return await picker.PickSingleFileAsync();
    }

    /// <summary>Convertit les octets d'une image (stockée en base) en image affichable.</summary>
    public static async Task<BitmapImage?> ToBitmapAsync(byte[]? data, int decodeWidth = 0)
    {
        if (data == null || data.Length == 0) return null;
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(data.AsBuffer());
        stream.Seek(0);
        var bitmap = new BitmapImage();
        if (decodeWidth > 0) bitmap.DecodePixelWidth = decodeWidth; // économise la mémoire pour les miniatures
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    /// <summary>Ouvre un fichier avec l'application par défaut de Windows (ex : PDF).</summary>
    public static async Task LaunchFileAsync(StorageFile file) => await Windows.System.Launcher.LaunchFileAsync(file);
}
