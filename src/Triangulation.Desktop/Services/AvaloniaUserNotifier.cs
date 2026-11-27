using Avalonia.Controls;
using Triangulation.Desktop.Views;

namespace Triangulation.Desktop.Services;

public sealed class AvaloniaUserNotifier(Window owner) : IUserNotifier
{
    public async Task ShowErrorAsync(string title, string message)
    {
        var dialog = new MessageDialog(title, message);
        await dialog.ShowDialog(owner);
    }
}
