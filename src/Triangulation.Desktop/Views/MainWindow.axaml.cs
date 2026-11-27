using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Triangulation.Desktop.Services;
using Triangulation.Desktop.ViewModels;
using PixelRect = Triangulation.Core.PixelRect;

namespace Triangulation.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    private bool _dragging;
    private bool _hasDragSelection;
    private int _selectionStartX;
    private int _selectionStartY;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel(
            new StorageFileDialogService(this),
            new SkiaImageCodec(),
            new AvaloniaUserNotifier(this),
            new AvaloniaBitmapFactory());

        DataContext = _viewModel;

        OriginalSurface.PointerPressed += OnPointerPressed;
        OriginalSurface.PointerMoved += OnPointerMoved;
        OriginalSurface.PointerReleased += OnPointerReleased;
        OriginalSurface.PointerCaptureLost += OnPointerCaptureLost;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_viewModel.IsBusy || _viewModel.OriginalImage is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(OriginalSurface).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (!TryMapToSource(e.GetPosition(OriginalSurface), out var x, out var y))
        {
            return;
        }

        _dragging = true;
        _hasDragSelection = false;
        _selectionStartX = x;
        _selectionStartY = y;
        e.Pointer.Capture(OriginalSurface);
        e.Handled = true;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_dragging || _viewModel.IsBusy)
        {
            return;
        }

        if (!TryMapToSource(e.GetPosition(OriginalSurface), out var x, out var y))
        {
            return;
        }

        var left = Math.Min(_selectionStartX, x);
        var top = Math.Min(_selectionStartY, y);
        var right = Math.Max(_selectionStartX, x);
        var bottom = Math.Max(_selectionStartY, y);
        if (right - left < 1 || bottom - top < 1)
        {
            return;
        }

        _viewModel.SetSelection(PixelRect.FromInclusive(left, top, right, bottom));
        _hasDragSelection = true;
        e.Handled = true;
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        e.Pointer.Capture(null);
        if (_hasDragSelection)
        {
            _viewModel.CommitSelection();
        }

        _hasDragSelection = false;
        e.Handled = true;
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        if (_hasDragSelection)
        {
            _viewModel.CommitSelection();
        }

        _hasDragSelection = false;
    }

    private bool TryMapToSource(Point point, out int x, out int y)
    {
        var bounds = OriginalSurface.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            x = 0;
            y = 0;
            return false;
        }

        var scaleX = MainViewModel.WorkSize / bounds.Width;
        var scaleY = MainViewModel.WorkSize / bounds.Height;
        x = Math.Clamp((int)(point.X * scaleX), 0, MainViewModel.WorkSize - 1);
        y = Math.Clamp((int)(point.Y * scaleY), 0, MainViewModel.WorkSize - 1);
        return true;
    }
}
