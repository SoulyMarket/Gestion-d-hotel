using Microsoft.UI.Xaml.Controls;

namespace HotelBooking_Admin.Controls;

public sealed partial class EmptyState : UserControl
{
    public EmptyState()
    {
        InitializeComponent();
        Title = "Aucun résultat";
    }

    public string Title { get => TitleText.Text; set => TitleText.Text = value; }
    public string Message { get => MessageText.Text; set => MessageText.Text = value; }
}
