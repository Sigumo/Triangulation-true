using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Triangulation.Core;
using Triangulation.Desktop.Services;

namespace Triangulation.Desktop.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    public const int WorkSize = 256;

    private readonly IFileDialogService _fileDialogs;
    private readonly IImageCodec _imageCodec;
    private readonly IUserNotifier _userNotifier;
    private readonly IBitmapFactory _bitmapFactory;
    private readonly TriangulationPipeline _pipeline;

    private PixelImage? _source;
    private PixelImage? _painted;
    private PixelRect? _selection;
    private SubdivisionSnapshot? _snapshot;
    private TriangulationResult? _result;

    public MainViewModel(
        IFileDialogService fileDialogs,
        IImageCodec imageCodec,
        IUserNotifier userNotifier,
        IBitmapFactory bitmapFactory,
        TriangulationPipeline? pipeline = null)
    {
        _fileDialogs = fileDialogs;
        _imageCodec = imageCodec;
        _userNotifier = userNotifier;
        _bitmapFactory = bitmapFactory;
        _pipeline = pipeline ?? new TriangulationPipeline();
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
    public partial Bitmap? TriangulatedImage { get; set; }

    [ObservableProperty]
    public partial Bitmap? PaintedImage { get; set; }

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

            if (_snapshot is not null || _result is not null)
            {
                ClearDerived();
                Status = "Выделение изменено. Запустите разбиение или триангуляцию заново.";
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
        if (IsBusy || (_snapshot is null && _result is null))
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
            var image = await Task.Run(() => _imageCodec.LoadNormalized(path, WorkSize, WorkSize));

            _source = image;
            _selection = null;
            OnPropertyChanged(nameof(Selection));
            SelectionDescription = "Всё изображение";
            ClearDerived();
            FragmentImage = null;
            OriginalImage = _bitmapFactory.Create(image);
            Status = $"Открыто: {Path.GetFileName(path)} · {WorkSize} × {WorkSize}";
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

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (_painted is null)
        {
            return;
        }

        var path = await _fileDialogs.PickSaveImageAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        IsBusy = true;
        Status = "Сохранение результата…";
        try
        {
            await Task.Run(() => _imageCodec.Save(_painted, path));
            Status = $"Сохранено: {Path.GetFileName(path)}";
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
            var snapshot = await Task.Run(() => _pipeline.Subdivide(_source, options));

            _snapshot = snapshot;
            _result = null;
            _painted = null;
            MeshImage = _bitmapFactory.Create(snapshot.SubdivisionImage);
            PointsImage = _bitmapFactory.Create(snapshot.PointsImage);
            FragmentImage = _bitmapFactory.Create(snapshot.WorkingImage);
            TriangulatedImage = null;
            PaintedImage = null;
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
        Status = "Построение триангуляции…";
        try
        {
            var result = await Task.Run(() => _pipeline.Triangulate(_source, options));

            _snapshot = result.Subdivision;
            _result = result;
            _painted = null;
            MeshImage = _bitmapFactory.Create(result.Subdivision.SubdivisionImage);
            PointsImage = _bitmapFactory.Create(result.Subdivision.PointsImage);
            FragmentImage = _bitmapFactory.Create(result.Subdivision.WorkingImage);
            TriangulatedImage = _bitmapFactory.Create(result.TriangulatedImage);
            PaintedImage = null;
            StatsText = $"{result.Mesh.Vertices.Count} точек · {result.Mesh.Edges.Count} рёбер · {result.Mesh.Triangles.Count} треугольников";

            Status = result.Mesh.Vertices.Count < 3
                ? "Недостаточно точек для триангуляции. Попробуйте другой порог яркости."
                : result.Mesh.Truncated
                    ? "Триангуляция остановлена предохранителем. Попробуйте увеличить порог яркости."
                    : "Триангуляция готова. Теперь раскрасьте изображение.";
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
        if (_result is null || _result.Mesh.Triangles.Count == 0)
        {
            return;
        }

        var result = _result;
        IsBusy = true;
        Status = "Обратная покраска треугольников…";
        try
        {
            var painted = await Task.Run(() => TriangulationRenderer.Paint(
                result.TriangulatedImage,
                result.Mesh.Vertices,
                result.Mesh.Triangles));

            if (!ReferenceEquals(_result, result))
            {
                return;
            }

            _painted = painted;
            PaintedImage = _bitmapFactory.Create(painted);
            Status = "Готово. Результат можно сохранить.";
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

    private bool CanSave() => _painted is not null && !IsBusy;

    private bool CanProcess() => _source is not null && !IsBusy;

    private bool CanPaint() => !IsBusy && _result is not null && _result.Mesh.Triangles.Count > 0;

    private bool CanClean() => !IsBusy;

    private TriangulationOptions BuildOptions() => new()
    {
        BrightnessThreshold = BrightnessThreshold,
        Selection = Selection,
    };

    private void ClearDerived()
    {
        _snapshot = null;
        _result = null;
        _painted = null;
        MeshImage = null;
        PointsImage = null;
        TriangulatedImage = null;
        PaintedImage = null;
        StatsText = "—";
        NotifyCommandStates();
    }

    private async Task ShowErrorAsync(string title, Exception exception)
    {
        Status = $"{title}: {exception.Message}";
        await _userNotifier.ShowErrorAsync(title, exception.Message);
    }

    private void NotifyCommandStates()
    {
        OpenCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        DivideCommand.NotifyCanExecuteChanged();
        TriangulateCommand.NotifyCanExecuteChanged();
        PaintCommand.NotifyCanExecuteChanged();
        ClearSelectionCommand.NotifyCanExecuteChanged();
        CleanCommand.NotifyCanExecuteChanged();
    }
}
