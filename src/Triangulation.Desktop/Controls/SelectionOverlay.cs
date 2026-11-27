using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PixelRect = Triangulation.Core.PixelRect;

namespace Triangulation.Desktop.Controls;

/// <summary>Draws the current fragment selection over the letterboxed original image.</summary>
public sealed class SelectionOverlay : Control
{
    public static readonly StyledProperty<PixelRect?> SelectionProperty =
        AvaloniaProperty.Register<SelectionOverlay, PixelRect?>(nameof(Selection));

    public static readonly StyledProperty<int> SourceWidthProperty =
        AvaloniaProperty.Register<SelectionOverlay, int>(nameof(SourceWidth));

    public static readonly StyledProperty<int> SourceHeightProperty =
        AvaloniaProperty.Register<SelectionOverlay, int>(nameof(SourceHeight));

    private static readonly IBrush Fill = new SolidColorBrush(Color.FromArgb(38, 255, 209, 102));
    private static readonly IPen BorderPen = new Pen(new SolidColorBrush(Color.Parse("#FFD166")), 2);

    static SelectionOverlay()
    {
        AffectsRender<SelectionOverlay>(SelectionProperty, SourceWidthProperty, SourceHeightProperty);
    }

    public PixelRect? Selection
    {
        get => GetValue(SelectionProperty);
        set => SetValue(SelectionProperty, value);
    }

    public int SourceWidth
    {
        get => GetValue(SourceWidthProperty);
        set => SetValue(SourceWidthProperty, value);
    }

    public int SourceHeight
    {
        get => GetValue(SourceHeightProperty);
        set => SetValue(SourceHeightProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Selection is not { } selection
            || selection.IsEmpty
            || SourceWidth <= 0
            || SourceHeight <= 0
            || Bounds.Width <= 0
            || Bounds.Height <= 0)
        {
            return;
        }

        var displayed = ImageGeometry.GetDisplayedRect(Bounds.Size, SourceWidth, SourceHeight);
        var scale = displayed.Width / SourceWidth;
        var rectangle = new Rect(
            displayed.X + (selection.X * scale),
            displayed.Y + (selection.Y * scale),
            selection.Width * scale,
            selection.Height * scale);

        context.FillRectangle(Fill, rectangle);
        context.DrawRectangle(null, BorderPen, rectangle);
    }
}
