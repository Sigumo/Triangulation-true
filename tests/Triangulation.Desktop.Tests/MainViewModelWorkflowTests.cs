using Avalonia.Media.Imaging;
using Triangulation.Core;
using Triangulation.Desktop.Services;
using Triangulation.Desktop.ViewModels;

namespace Triangulation.Desktop.Tests;

public sealed class MainViewModelWorkflowTests : IDisposable
{
    private readonly string _tempDirectory = Path.Combine(
        Path.GetTempPath(),
        $"triangulation-tests-{Guid.NewGuid():N}");

    private readonly SkiaImageCodec _codec = new();

    public MainViewModelWorkflowTests()
    {
        Directory.CreateDirectory(_tempDirectory);
    }

    [Fact]
    public async Task FullWorkflow_OpenDivideTriangulatePaintSave()
    {
        var sourcePath = Path.Combine(_tempDirectory, "source.png");
        var resultPath = Path.Combine(_tempDirectory, "result.png");
        _codec.Save(CreatePattern(128), sourcePath);

        var notifier = new RecordingNotifier();
        var viewModel = CreateViewModel(sourcePath, resultPath, notifier);

        await viewModel.OpenCommand.ExecuteAsync(null);
        Assert.Contains("Открыто", viewModel.Status);
        Assert.True(viewModel.DivideCommand.CanExecute(null));

        await viewModel.DivideCommand.ExecuteAsync(null);
        Assert.Contains("Разбиение готово", viewModel.Status);
        Assert.True(viewModel.TriangulateCommand.CanExecute(null));

        await viewModel.TriangulateCommand.ExecuteAsync(null);
        Assert.Contains("Легаси:", viewModel.StatsText);
        Assert.Contains("Делоне:", viewModel.StatsText);
        Assert.True(viewModel.PaintCommand.CanExecute(null));

        await viewModel.PaintCommand.ExecuteAsync(null);
        Assert.Contains("Готово", viewModel.Status);
        Assert.True(viewModel.SaveDelaunayCommand.CanExecute(null));

        await viewModel.SaveDelaunayCommand.ExecuteAsync(null);
        Assert.True(File.Exists(resultPath));
        Assert.Equal([137, 80, 78, 71, 13, 10, 26, 10], File.ReadAllBytes(resultPath)[..8]);
        Assert.Empty(notifier.Errors);
    }

    [Fact]
    public async Task Open_PreservesAspectRatioOfWideImage()
    {
        var sourcePath = Path.Combine(_tempDirectory, "wide.png");
        _codec.Save(CreatePattern(160, 90), sourcePath);
        var viewModel = CreateViewModel(sourcePath, Path.Combine(_tempDirectory, "result.png"), new RecordingNotifier());

        await viewModel.OpenCommand.ExecuteAsync(null);

        Assert.Equal(256, viewModel.ImageWidth);
        Assert.Equal(144, viewModel.ImageHeight);
        Assert.Equal("256 × 144", viewModel.ImageSizeText);
        Assert.Contains("256 × 144", viewModel.Status);
    }

    [Fact]
    public async Task PartialSelection_IsAppliedAndCleared()
    {
        var sourcePath = Path.Combine(_tempDirectory, "source.png");
        _codec.Save(CreatePattern(128), sourcePath);
        var viewModel = CreateViewModel(sourcePath, Path.Combine(_tempDirectory, "result.png"), new RecordingNotifier());

        await viewModel.OpenCommand.ExecuteAsync(null);

        viewModel.SetSelection(new PixelRect(32, 32, 48, 48));
        viewModel.CommitSelection();

        Assert.NotNull(viewModel.Selection);
        Assert.Contains("48 × 48", viewModel.SelectionDescription);
        Assert.Contains("Фрагмент", viewModel.Status);

        await viewModel.TriangulateCommand.ExecuteAsync(null);
        Assert.Contains("Легаси:", viewModel.StatsText);
        Assert.Contains("Делоне:", viewModel.StatsText);

        viewModel.ClearSelectionCommand.Execute(null);
        Assert.Null(viewModel.Selection);
        Assert.Equal("—", viewModel.StatsText);
    }

    [Fact]
    public async Task Clean_ResetsDerivedState()
    {
        var sourcePath = Path.Combine(_tempDirectory, "source.png");
        _codec.Save(CreatePattern(128), sourcePath);
        var viewModel = CreateViewModel(sourcePath, Path.Combine(_tempDirectory, "result.png"), new RecordingNotifier());

        await viewModel.OpenCommand.ExecuteAsync(null);
        await viewModel.DivideCommand.ExecuteAsync(null);
        Assert.NotEqual("—", viewModel.StatsText);

        viewModel.CleanCommand.Execute(null);

        Assert.Null(viewModel.Selection);
        Assert.Null(viewModel.MeshImage);
        Assert.Null(viewModel.PointsImage);
        Assert.Equal("—", viewModel.StatsText);
    }

    [Fact]
    public async Task BrokenImage_ShowsErrorAndKeepsStateConsistent()
    {
        var sourcePath = Path.Combine(_tempDirectory, "broken.png");
        await File.WriteAllTextAsync(sourcePath, "this is not an image");

        var notifier = new RecordingNotifier();
        var viewModel = CreateViewModel(sourcePath, Path.Combine(_tempDirectory, "result.png"), notifier);

        await viewModel.OpenCommand.ExecuteAsync(null);

        Assert.Single(notifier.Errors);
        Assert.Contains("Не удалось открыть изображение", viewModel.Status);
        Assert.False(viewModel.DivideCommand.CanExecute(null));
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task BothAlgorithms_CanBePaintedAndSavedSeparately()
    {
        var sourcePath = Path.Combine(_tempDirectory, "source.png");
        var delaunayPath = Path.Combine(_tempDirectory, "delaunay.png");
        var legacyPath = Path.Combine(_tempDirectory, "legacy.png");
        _codec.Save(CreatePattern(128), sourcePath);

        var notifier = new RecordingNotifier();
        var viewModel = new MainViewModel(
            new StubFileDialogService(sourcePath, delaunayPath, legacyPath),
            new SkiaImageCodec(),
            notifier,
            new NullBitmapFactory());

        await viewModel.OpenCommand.ExecuteAsync(null);
        await viewModel.TriangulateCommand.ExecuteAsync(null);

        Assert.Contains("Легаси:", viewModel.StatsText);
        Assert.Contains("Делоне:", viewModel.StatsText);
        Assert.True(viewModel.PaintCommand.CanExecute(null));

        await viewModel.PaintCommand.ExecuteAsync(null);

        Assert.True(viewModel.SaveDelaunayCommand.CanExecute(null));
        Assert.True(viewModel.SaveLegacyCommand.CanExecute(null));

        await viewModel.SaveDelaunayCommand.ExecuteAsync(null);
        await viewModel.SaveLegacyCommand.ExecuteAsync(null);

        Assert.True(File.Exists(delaunayPath));
        Assert.True(File.Exists(legacyPath));
        Assert.Equal([137, 80, 78, 71, 13, 10, 26, 10], File.ReadAllBytes(delaunayPath)[..8]);
        Assert.Equal([137, 80, 78, 71, 13, 10, 26, 10], File.ReadAllBytes(legacyPath)[..8]);
        Assert.Empty(notifier.Errors);
    }

    [Fact]
    public void Commands_AreDisabledWithoutAnImage()
    {
        var viewModel = CreateViewModel(null, null, new RecordingNotifier());

        Assert.False(viewModel.SaveDelaunayCommand.CanExecute(null));
        Assert.False(viewModel.SaveLegacyCommand.CanExecute(null));
        Assert.False(viewModel.DivideCommand.CanExecute(null));
        Assert.False(viewModel.TriangulateCommand.CanExecute(null));
        Assert.False(viewModel.PaintCommand.CanExecute(null));
        Assert.True(viewModel.OpenCommand.CanExecute(null));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private static MainViewModel CreateViewModel(
        string? sourcePath,
        string? resultPath,
        RecordingNotifier notifier)
        => new(
            new StubFileDialogService(sourcePath, resultPath),
            new SkiaImageCodec(),
            notifier,
            new NullBitmapFactory());

    private static PixelImage CreatePattern(int size) => CreatePattern(size, size);

    private static PixelImage CreatePattern(int width, int height)
    {
        var image = new PixelImage(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                image[x, y] = new Rgb24(
                    (byte)(x * 255 / Math.Max(1, width - 1)),
                    (byte)(y * 255 / Math.Max(1, height - 1)),
                    (byte)(((x * 3) + (y * 5)) % 256));
            }
        }

        return image;
    }

    private sealed class StubFileDialogService : IFileDialogService
    {
        private readonly string? _openPath;
        private readonly Queue<string?> _savePaths;

        public StubFileDialogService(string? openPath, params string?[] savePaths)
        {
            _openPath = openPath;
            _savePaths = new Queue<string?>(savePaths);
        }

        public Task<string?> PickOpenImageAsync() => Task.FromResult(_openPath);

        public Task<string?> PickSaveImageAsync()
            => Task.FromResult(_savePaths.Count > 0 ? _savePaths.Dequeue() : null);
    }

    private sealed class NullBitmapFactory : IBitmapFactory
    {
        public Bitmap? Create(PixelImage image) => null;
    }

    private sealed class RecordingNotifier : IUserNotifier
    {
        public List<(string Title, string Message)> Errors { get; } = [];

        public Task ShowErrorAsync(string title, string message)
        {
            Errors.Add((title, message));
            return Task.CompletedTask;
        }
    }
}
