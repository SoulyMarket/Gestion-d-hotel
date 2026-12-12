using System.Runtime.InteropServices;
using HotelBooking_Admin.Pages;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;

namespace HotelBooking_Admin;

public sealed partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon("Assets/AppIcon.ico");

        // Taille de départ : application multi-volets (menu + contenu), ~1280 x 800 pixels indépendants de l'écran.
        // AppWindow.Resize attend des pixels physiques : on multiplie par l'échelle DPI de l'écran.
        var hwnd = Win32Interop.GetWindowFromWindowId(AppWindow.Id);
        var scale = GetDpiForWindow(hwnd) / 96.0;
        AppWindow.Resize(new SizeInt32((int)(1280 * scale), (int)(800 * scale)));

        ShowLogin();
    }

    /// <summary>Affiche la page de connexion (au démarrage et après une déconnexion).</summary>
    public void ShowLogin()
    {
        App.CurrentUser = null;
        RootFrame.BackStack.Clear();
        RootFrame.Navigate(typeof(LoginPage), null, new EntranceNavigationTransitionInfo());
    }

    /// <summary>Affiche l'application principale (menu latéral) une fois connecté.</summary>
    public void ShowShell()
    {
        RootFrame.Navigate(typeof(ShellPage), null, new DrillInNavigationTransitionInfo());
        RootFrame.BackStack.Clear(); // pas de retour vers l'écran de connexion
    }
}
