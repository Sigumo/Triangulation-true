using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Triangulation.Desktop.Views;

public partial class MessageDialog : Window
{
    public MessageDialog()
    {
        InitializeComponent();
    }

    public MessageDialog(string title, string message)
        : this()
    {
        Title = title;
        MessageText.Text = message;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
