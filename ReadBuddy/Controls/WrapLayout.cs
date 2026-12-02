using Microsoft.Maui.Layouts;

namespace ReadBuddy.Controls;

// Lays its children out left to right and starts a new line when the width runs out,
// like text. It measures the height itself on every layout, which FlexLayout did wrongly
// on the first pass (the last lines were clipped until something forced a re-layout).
public class WrapLayout : Layout
{
    protected override ILayoutManager CreateLayoutManager() => new WrapLayoutManager(this);
}

internal class WrapLayoutManager : LayoutManager
{
    // Full name on purpose: "ILayout" alone is ambiguous between Microsoft.Maui and Microsoft.Maui.Controls
    public WrapLayoutManager(Microsoft.Maui.ILayout layout) : base(layout) { }

    public override Size Measure(double widthConstraint, double heightConstraint)
    {
        var rows = BuildRows(widthConstraint);

        var height = rows.Sum(r => r.Height);
        var width = double.IsInfinity(widthConstraint)
            ? (rows.Count == 0 ? 0 : rows.Max(r => r.Width))
            : widthConstraint;

        return new Size(width, height);
    }

    public override Size ArrangeChildren(Rect bounds)
    {
        var y = bounds.Y;

        foreach (var row in BuildRows(bounds.Width))
        {
            var x = bounds.X;

            foreach (var (view, size) in row.Items)
            {
                view.Arrange(new Rect(x, y, size.Width, size.Height));
                x += size.Width;
            }

            y += row.Height;
        }

        return new Size(bounds.Width, y - bounds.Y);
    }

    // Splits the children into lines that fit the available width
    private List<Row> BuildRows(double widthConstraint)
    {
        var rows = new List<Row>();
        var current = new Row();

        foreach (var child in Layout)
        {
            if (child.Visibility == Visibility.Collapsed) continue;

            // Natural size of the child, margins included
            var size = child.Measure(double.PositiveInfinity, double.PositiveInfinity);

            if (current.Items.Count > 0 && current.Width + size.Width > widthConstraint)
            {
                rows.Add(current);
                current = new Row();
            }

            current.Add(child, size);
        }

        if (current.Items.Count > 0)
            rows.Add(current);

        return rows;
    }

    private sealed class Row
    {
        public List<(IView View, Size Size)> Items { get; } = new();
        public double Width { get; private set; }
        public double Height { get; private set; }

        public void Add(IView view, Size size)
        {
            Items.Add((view, size));
            Width += size.Width;
            Height = Math.Max(Height, size.Height);
        }
    }
}