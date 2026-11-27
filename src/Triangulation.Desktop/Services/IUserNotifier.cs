namespace Triangulation.Desktop.Services;

public interface IUserNotifier
{
    Task ShowErrorAsync(string title, string message);
}
