using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Triangulation.Core;
using Triangulation.Desktop.Services;

namespace Triangulation.Desktop.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    public const int MaxSide = 256;

    private readonly IFileDialogService _fileDialogs;
    private readonly IImageCodec _imageCodec;
    private readonly IUserNotifier _userNotifier;
    private readonly IBitmapFactory _bitmapFactory;
    private readonly TriangulationPipeline _subdivisionPipeline;
    private readonly TriangulationPipeline _legacyPipeline;
    private readonly TriangulationPipeline _delaunayPipeline;

    private PixelImage? _source;
    private PixelImage? _legacyPainted;
    private PixelImage? _delaunayPainted;
    private PixelRect? _selection;
    private SubdivisionSnapshot? _snapshot;
    private TriangulationResult? _legacyResult;
    private TriangulationResult? _delaunayResult;

    public MainViewModel(
        IFileDialogService fileDialogs,
        IImageCodec imageCodec,
        IUserNotifier userNotifier,
        IBitmapFactory bitmapFactory,
        ITriangulator? legacyTriangulator = null,
        ITriangulator? delaunayTriangulator = null)
    {
        _fileDialogs = fileDialogs;
        _imageCodec = imageCodec;
        _userNotifier = userNotifier;
        _bitmapFactory = bitmapFactory;
        _subdivisionPipeline = new TriangulationPipeline();
        _legacyPipeline = new TriangulationPipeline(legacyTriangulator ?? new FarthestPointTriangulator());
        _delaunayPipeline = new TriangulationPipeline(delaunayTriangulator ?? new DelaunayTriangulator());
    }

    [ObservableProperty]
    public partial Bitmap? OriginalImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? FragmentImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? MeshImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? PointsImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? LegacyTriangulatedImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? DelaunayTriangulatedImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? LegacyPaintedImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? DelaunayPaintedImage { get; set; }

    [ObservableProperty]
    public partial int BrightnessThreshold { get; set; } = 100;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = "Откройте изображение, чтобы начать.";

    [ObservableProperty]
    public partial string StatsText { get; set; } = "—";

    [ObservableProperty]
    public partial string SelectionDescription { get; set; } = "Всё изображение";

    [ObservableProperty]
    public partial int ImageWidth { get; set; }

    [ObservableProperty]
    public partial int ImageHeight { get; set; }

    [ObservableProperty]
    public partial string ImageSizeText { get; set; } = "—";

    public bool IsNotBusy => !IsBusy;

    /// <summary>Current fragment selection in source coordinates; <c>null</c> means the whole image.</summary>
    public PixelRect? Selection
    {
        get => _selection;
        set
        {
            if (!SetProperty(ref _selection, value))
            {
                return;
            }

            SelectionDescription = value is { } selection
                ? $"Выделено: {selection.Width} × {selection.Height} px"
                : "Всё изображение";

            if (_snapshot is not null || _legacyResult is not null || _delaunayResult is not null)
            {
                ClearDerived();
                Status = "Выделение изменено. Запустите триангуляцию заново.";
            }
        }
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNotBusy));
        NotifyCommandStates();
    }

    partial void OnBrightnessThresholdChanged(int value)
    {
        if (IsBusy || (_snapshot is null && _legacyResult is null && _delaunayResult is null))
        {
            return;
        }

        ClearDerived();
        Status = $"Порог яркости изменён на {value}. Запустите разбиение заново.";
    }

    /// <summary>Called by the view while a selection is being dragged.</summary>
    public void SetSelection(PixelRect? selection)
    {
        if (_source is null || IsBusy)
        {
            return;
        }

        if (selection is { } value)
        {
            value = value.Clip(_source.Width, _source.Height);
            if (value.Width < 2 || value.Height < 2 || value == PixelRect.Full(_source))
            {
                selection = null;
            }
            else
            {
                selection = value;
            }
        }

        Selection = selection;
    }

    /// <summary>Applies the dragged selection and rebuilds the fragment preview.</summary>
    public void CommitSelection()
    {
        if (_source is null)
        {
            return;
        }

        var selection = Selection ?? PixelRect.Full(_source);
        var workingImage = selection == PixelRect.Full(_source)
            ? _source
            : _source.CropToCanvas(selection, Rgb24.White);

        FragmentImage = _bitmapFactory.Create(workingImage);
        ClearDerived();
        Status = Selection is null
            ? "Выделение сброшено — используется всё изображение."
            : $"Фрагмент {selection.Width} × {selection.Height} px готов.";
    }

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private async Task OpenAsync()
    {
        var path = await _fileDialogs.PickOpenImageAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        IsBusy = true;
        Status = $"Загрузка {Path.GetFileName(path)}…";
        try
        {
            var image = await Task.Run(() => _imageCodec.LoadPreservingAspect(path, MaxSide));

            _source = image;
            _selection = null;
            OnPropertyChanged(nameof(Selection));
            SelectionDescription = "Всё изображение";
            ClearDerived();
            FragmentImage = null;
            OriginalImage = _bitmapFactory.Create(image);
            ImageWidth = image.Width;
            ImageHeight = image.Height;
            ImageSizeText = $"{image.Width} × {image.Height}";
            Status = $"Открыто: {Path.GetFileName(path)} · {image.Width} × {image.Height}";
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("Не удалось открыть изображение", exception);
        }
        finally
        {
            IsBusy = false;
            NotifyCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveDelaunay))]
    private Task SaveDelaunayAsync() => SavePaintedAsync(_delaunayPainted, "Делоне");

    [RelayCommand(CanExecute = nameof(CanSaveLegacy))]
    private Task SaveLegacyAsync() => SavePaintedAsync(_legacyPainted, "легаси");

    [RelayCommand(CanExecute = nameof(CanProcess))]
    private async Task DivideAsync()
    {
        if (_source is null)
        {
            return;
        }

        var options = BuildOptions();
        IsBusy = true;
        Status = "Разбиение изображения…";
        try
        {
            var snapshot = await Task.Run(() => _subdivisionPipeline.Subdivide(_source, options));

            _snapshot = snapshot;
            _legacyResult = null;
            _delaunayResult = null;
            _legacyPainted = null;
            _delaunayPainted = null;
            MeshImage = _bitmapFactory.Create(snapshot.SubdivisionImage);
            PointsImage = _bitmapFactory.Create(snapshot.PointsImage);
            FragmentImage = _bitmapFactory.Create(snapshot.WorkingImage);
            LegacyTriangulatedImage = null;
            DelaunayTriangulatedImage = null;
            LegacyPaintedImage = null;
            DelaunayPaintedImage = null;
            StatsText = $"{snapshot.Vertices.Count} точек";
            Status = $"Разбиение готово: {snapshot.Vertices.Count} точек. Запустите триангуляцию.";
        }
        catch (OperationCanceledException)
        {
            Status = "Разбиение отменено.";
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("Ошибка разбиения изображения", exception);
        }
        finally
        {
            IsBusy = false;
            NotifyCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanProcess))]
    private async Task TriangulateAsync()
    {
        if (_source is null)
        {
            return;
        }

        var options = BuildOptions();
        IsBusy = true;
        Status = "Триангуляция двумя алгоритмами…";
        try
        {
            var result = await Task.Run(() =>
            {
                var snapshot = _subdivisionPipeline.Subdivide(_source, options);
                var legacy = _legacyPipeline.Triangulate(snapshot);
                var delaunay = _delaunayPipeline.Triangulate(snapshot);
                return (Snapshot: snapshot, Legacy: legacy, Delaunay: delaunay);
            });

            _snapshot = result.Snapshot;
            _legacyResult = result.Legacy;
            _delaunayResult = result.Delaunay;
            _legacyPainted = null;
            _delaunayPainted = null;
            MeshImage = _bitmapFactory.Create(result.Snapshot.SubdivisionImage);
            PointsImage = _bitmapFactory.Create(result.Snapshot.PointsImage);
            FragmentImage = _bitmapFactory.Create(result.Snapshot.WorkingImage);
            LegacyTriangulatedImage = _bitmapFactory.Create(result.Legacy.TriangulatedImage);
            DelaunayTriangulatedImage = _bitmapFactory.Create(result.Delaunay.TriangulatedImage);
            LegacyPaintedImage = null;
            DelaunayPaintedImage = null;
            StatsText = BuildStats(result.Snapshot, result.Legacy, result.Delaunay);
            var legacyTriangles = result.Legacy.Mesh.Triangles.Count;
            var delaunayTriangles = result.Delaunay.Mesh.Triangles.Count;
            Status = result.Snapshot.Vertices.Count < 3 || (legacyTriangles == 0 && delaunayTriangles == 0)
                ? "Недостаточно точек для триангуляции. Попробуйте другой порог яркости."
                : result.Legacy.Mesh.Truncated || result.Delaunay.Mesh.Truncated
                    ? "Триангуляция остановлена предохранителем. Попробуйте увеличить порог яркости."
                    : $"Триангуляция готова: легаси {legacyTriangles}, Делоне {delaunayTriangles} треугольников.";
        }
        catch (OperationCanceledException)
        {
            Status = "Триангуляция отменена.";
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("Ошибка триангуляции", exception);
        }
        finally
        {
            IsBusy = false;
            NotifyCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanPaint))]
    private async Task PaintAsync()
    {
        var legacy = _legacyResult;
        var delaunay = _delaunayResult;
        if (!HasTriangles(legacy) && !HasTriangles(delaunay))
        {
            return;
        }

        IsBusy = true;
        Status = "Обратная покраска обоих результатов…";
        try
        {
            var painted = await Task.Run(() => (
                Legacy: PaintIfPossible(legacy),
                Delaunay: PaintIfPossible(delaunay)));

            if (!ReferenceEquals(_legacyResult, legacy) || !ReferenceEquals(_delaunayResult, delaunay))
            {
                return;
            }

            _legacyPainted = painted.Legacy;
            _delaunayPainted = painted.Delaunay;
            LegacyPaintedImage = _bitmapFactory.CreateIfNotNull(painted.Legacy);
            DelaunayPaintedImage = _bitmapFactory.CreateIfNotNull(painted.Delaunay);
            Status = painted.Legacy is not null && painted.Delaunay is not null
                ? "Готово. Оба результата раскрашены — сохраните нужный."
                : painted.Legacy is not null
                    ? "Готово: раскрашен только легаси-результат."
                    : "Готово: раскрашен только результат Делоне.";
        }
        catch (OperationCanceledException)
        {
            Status = "Покраска отменена.";
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("Ошибка покраски", exception);
        }
        finally
        {
            IsBusy = false;
            NotifyCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanProcess))]
    private void ClearSelection()
    {
        SetSelection(null);
        CommitSelection();
    }

    [RelayCommand(CanExecute = nameof(CanClean))]
    private void Clean()
    {
        _selection = null;
        OnPropertyChanged(nameof(Selection));
        SelectionDescription = "Всё изображение";
        FragmentImage = null;
        ClearDerived();
        Status = _source is null
            ? "Откройте изображение, чтобы начать."
            : "Состояние сброшено. Можно выбрать фрагмент и запустить разбиение.";
    }

    private bool CanOpen() => !IsBusy;

    private bool CanSaveDelaunay() => _delaunayPainted is not null && !IsBusy;

    private bool CanSaveLegacy() => _legacyPainted is not null && !IsBusy;

    private bool CanProcess() => _source is not null && !IsBusy;

    private bool CanPaint() => !IsBusy && (HasTriangles(_legacyResult) || HasTriangles(_delaunayResult));

    private bool CanClean() => !IsBusy;

    private TriangulationOptions BuildOptions() => new()
    {
        BrightnessThreshold = BrightnessThreshold,
        Selection = Selection,
    };

    private async Task SavePaintedAsync(PixelImage? image, string label)
    {
        if (image is null)
        {
            return;
        }

        var path = await _fileDialogs.PickSaveImageAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        IsBusy = true;
        Status = $"Сохранение результата {label}…";
        try
        {
            await Task.Run(() => _imageCodec.Save(image, path));
            Status = $"Сохранено ({label}): {Path.GetFileName(path)}";
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("Не удалось сохранить изображение", exception);
        }
        finally
        {
            IsBusy = false;
            NotifyCommandStates();
        }
    }

    private void ClearDerived()
    {
        _snapshot = null;
        _legacyResult = null;
        _delaunayResult = null;
        _legacyPainted = null;
        _delaunayPainted = null;
        MeshImage = null;
        PointsImage = null;
        LegacyTriangulatedImage = null;
        DelaunayTriangulatedImage = null;
        LegacyPaintedImage = null;
        DelaunayPaintedImage = null;
        StatsText = "—";
        NotifyCommandStates();
    }

    private static bool HasTriangles(TriangulationResult? result)
        => result is not null && result.Mesh.Triangles.Count > 0;

    private static PixelImage? PaintIfPossible(TriangulationResult? result)
        => result is not null && result.Mesh.Triangles.Count > 0
            ? TriangulationRenderer.Paint(result.TriangulatedImage, result.Mesh.Vertices, result.Mesh.Triangles)
            : null;

    private static string BuildStats(
        SubdivisionSnapshot snapshot,
        TriangulationResult legacy,
        TriangulationResult delaunay)
        => string.Join(
            Environment.NewLine,
            $"Точек: {snapshot.Vertices.Count}",
            $"Легаси: {legacy.Mesh.Edges.Count} рёбер · {legacy.Mesh.Triangles.Count} треугольников",
            $"Делоне: {delaunay.Mesh.Edges.Count} рёбер · {delaunay.Mesh.Triangles.Count} треугольников");

    private async Task ShowErrorAsync(string title, Exception exception)
    {
        Status = $"{title}: {exception.Message}";
        await _userNotifier.ShowErrorAsync(title, exception.Message);
    }

    private void NotifyCommandStates()
    {
        OpenCommand.NotifyCanExecuteChanged();
        SaveDelaunayCommand.NotifyCanExecuteChanged();
        SaveLegacyCommand.NotifyCanExecuteChanged();
        DivideCommand.NotifyCanExecuteChanged();
        TriangulateCommand.NotifyCanExecuteChanged();
        PaintCommand.NotifyCanExecuteChanged();
        ClearSelectionCommand.NotifyCanExecuteChanged();
        CleanCommand.NotifyCanExecuteChanged();
    }
}
