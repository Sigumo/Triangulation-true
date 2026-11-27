using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Triangulation.Desktop.Services;

public interface IFileDialogService
{
    Task<string?> PickOpenImageAsync();

    Task<string?> PickSaveImageAsync();
}

public sealed class StorageFileDialogService(Window owner) : IFileDialogService
{
    private static readonly FilePickerFileType ImageFiles = new("Изображения")
    {
        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.webp"],
        MimeTypes = ["image/*"],
        AppleUniformTypeIdentifiers = ["public.image"],
    };

    private static readonly FilePickerFileType Png = new("PNG")
    {
        Patterns = ["*.png"],
        MimeTypes = ["image/png"],
        AppleUniformTypeIdentifiers = ["public.png"],
    };

    private static readonly FilePickerFileType Jpeg = new("JPEG")
    {
        Patterns = ["*.jpg", "*.jpeg"],
        MimeTypes = ["image/jpeg"],
        AppleUniformTypeIdentifiers = ["public.jpeg"],
    };

    private static readonly FilePickerFileType Bmp = new("BMP")
    {
        Patterns = ["*.bmp"],
        MimeTypes = ["image/bmp"],
        AppleUniformTypeIdentifiers = ["com.microsoft.bmp"],
    };

    public async Task<string?> PickOpenImageAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Открыть изображение",
            AllowMultiple = false,
            FileTypeFilter = [ImageFiles],
        });

        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> PickSaveImageAsync()
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Сохранить результат",
            SuggestedFileName = "triangulation.png",
            DefaultExtension = "png",
            ShowOverwritePrompt = true,
            FileTypeChoices = [Png, Jpeg, Bmp],
        });

        return file?.TryGetLocalPath();
    }
}
