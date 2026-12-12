using HotelBooking_Admin.Helpers;
using HotelBooking.Core.Models;
using HotelBooking.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Dialogs;

/// <summary>Création / modification d'un compte (client, employé ou administrateur).</summary>
public sealed partial class UserDialog : ContentDialog
{
    private readonly User? _existing;
    private readonly bool _staffMode;

    public UserDialog(User? existing, bool staffMode)
    {
        InitializeComponent();
        _existing = existing;
        _staffMode = staffMode;

        Title = (existing == null ? "Nouveau " : "Modifier ") + (staffMode ? "compte du personnel" : "client");

        // Le choix du rôle n'a de sens que pour le personnel (les clients sont toujours "Client")
        RoleBox.Visibility = staffMode ? Visibility.Visible : Visibility.Collapsed;
        RoleBox.SelectedIndex = 0;

        if (existing != null)
        {
            NameBox.Text = existing.FullName;
            EmailBox.Text = existing.Email;
            PhoneBox.Text = existing.Phone ?? "";
            AddressBox.Text = existing.Address ?? "";
            ActiveSwitch.IsOn = existing.IsActive;
            RoleBox.SelectedIndex = existing.Role == UserRole.Admin ? 1 : 0;
            PasswordHint.Text = "Laissez vide pour conserver le mot de passe actuel.";
        }
        else
        {
            PasswordHint.Text = "Au moins 8 caractères. Communiquez-le à l'intéressé.";
        }

        Ui.WireSave(this, ErrorBar, SaveAsync);
    }

    private async Task SaveAsync()
    {
        var role = _staffMode
            ? (((ComboBoxItem)RoleBox.SelectedItem).Tag as string == "Admin" ? UserRole.Admin : UserRole.Employee)
            : UserRole.Client;

        // Un mot de passe saisi doit être suffisamment long (obligatoire à la création)
        var password = PasswordBox.Password;
        if ((_existing == null || password.Length > 0) && password.Length < 8)
            throw new BusinessException("Le mot de passe doit contenir au moins 8 caractères.");

        var user = new User
        {
            Id = _existing?.Id ?? 0,
            FullName = NameBox.Text,
            Email = EmailBox.Text,
            Phone = string.IsNullOrWhiteSpace(PhoneBox.Text) ? null : PhoneBox.Text.Trim(),
            Address = string.IsNullOrWhiteSpace(AddressBox.Text) ? null : AddressBox.Text.Trim(),
            Role = role,
            IsActive = ActiveSwitch.IsOn
        };

        // On ne peut pas se retirer ses propres droits d'administrateur ni désactiver son compte
        if (_existing != null && _existing.Id == App.CurrentUser?.Id && (role != UserRole.Admin || !user.IsActive))
            throw new BusinessException("Vous ne pouvez pas retirer vos droits d'administrateur ni désactiver votre propre compte.");

        await App.Get<UserService>().SaveAsync(user, password);
    }
}
