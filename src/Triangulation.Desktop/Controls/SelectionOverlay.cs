using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PixelRect = Triangulation.Core.PixelRect;

namespace Triangulation.Desktop.Controls;

/// <summary>Draws the current fragment selection over the original image preview.</summary>
public sealed class SelectionOverlay : Control
{
    public static readonly StyledProperty<PixelRect?> SelectionProperty =
        AvaloniaProperty.Register<SelectionOverlay, PixelRect?>(nameof(Selection));

    public static readonly StyledProperty<int> SourceSizeProperty =
        AvaloniaProperty.Register<SelectionOverlay, int>(nameof(SourceSize), defaultValue: 256);

    private static readonly IBrush Fill = new SolidColorBrush(Color.FromArgb(38, 255, 209, 102));
    private static readonly IPen BorderPen = new Pen(new SolidColorBrush(Color.Parse("#FFD166")), 2);

    static SelectionOverlay()
    {
        AffectsRender<SelectionOverlay>(SelectionProperty, SourceSizeProperty);
    }

    public PixelRect? Selection
    {
        get => GetValue(SelectionProperty);
        set => SetValue(SelectionProperty, value);
    }

    public int SourceSize
    {
        get => GetValue(SourceSizeProperty);
        set => SetValue(SourceSizeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Selection is not { } selection || selection.IsEmpty || SourceSize <= 0
            || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var scaleX = Bounds.Width / SourceSize;
        var scaleY = Bounds.Height / SourceSize;
        var rectangle = new Rect(
            selection.X * scaleX,
            selection.Y * scaleY,
            selection.Width * scaleX,
            selection.Height * scaleY);

        context.FillRectangle(Fill, rectangle);
        context.DrawRectangle(null, BorderPen, rectangle);
    }
}
