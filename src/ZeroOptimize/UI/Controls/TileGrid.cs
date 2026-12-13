using System.Windows;
using System.Windows.Controls;

namespace ZeroOptimize.UI.Controls;

/// <summary>
/// Kachel-Raster: verteilt Elemente auf so viele gleich breite Spalten, wie bei
/// <see cref="MinItemWidth"/> hineinpassen, und nutzt die volle Breite (kein leerer Rand rechts).
/// </summary>
public sealed class TileGrid : Panel
{
    public static readonly DependencyProperty MinItemWidthProperty = DependencyProperty.Register(nameof(MinItemWidth), typeof(double), typeof(TileGrid),
        new FrameworkPropertyMetadata(176.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(nameof(Spacing), typeof(double), typeof(TileGrid),
        new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinItemWidth { get => (double)GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }
    public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    private int Columns(double width) => Math.Max(1, (int)((width + Spacing) / (MinItemWidth + Spacing)));

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? (MinItemWidth + Spacing) * 5 - Spacing : available.Width;
        int cols = Columns(w);
        double itemW = Math.Max(0, (w - Spacing * (cols - 1)) / cols);
        double y = 0, rowH = 0;
        int n = InternalChildren.Count;
        for (int i = 0; i < n; i++)
        {
            var child = InternalChildren[i];
            child.Measure(new Size(itemW, double.PositiveInfinity));
            rowH = Math.Max(rowH, child.DesiredSize.Height);
            if ((i + 1) % cols == 0 || i == n - 1)
            {
                y += rowH + (i == n - 1 ? 0 : Spacing);
                rowH = 0;
            }
        }
        return new Size(w, y);
    }

    protected override Size ArrangeOverride(Size final)
    {
        int cols = Columns(final.Width);
        double itemW = Math.Max(0, (final.Width - Spacing * (cols - 1)) / cols);
        var kids = InternalChildren;
        double y = 0;
        for (int start = 0; start < kids.Count; start += cols)
        {
            int end = Math.Min(kids.Count, start + cols);
            double rowH = 0;
            for (int k = start; k < end; k++) rowH = Math.Max(rowH, kids[k].DesiredSize.Height);
            for (int k = start; k < end; k++) kids[k].Arrange(new Rect((k - start) * (itemW + Spacing), y, itemW, rowH));
            y += rowH + Spacing;
        }
        return final;
    }
}
