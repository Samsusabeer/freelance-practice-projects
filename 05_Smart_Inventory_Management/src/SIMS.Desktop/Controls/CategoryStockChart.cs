using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SIMS.Application.Dashboard;

namespace SIMS.Desktop.Controls;

public sealed class CategoryStockChart : Grid
{
    private readonly Canvas _chartCanvas;
    private readonly StackPanel _legend;
    private readonly TextBlock _message;

    private IReadOnlyList<CategoryStock> _items =
        Array.Empty<CategoryStock>();

    private string? _error;

    private static readonly Brush[] Palette =
    {
        CreateBrush("#2563EB"),
        CreateBrush("#0D9488"),
        CreateBrush("#F59E0B"),
        CreateBrush("#8B5CF6"),
        CreateBrush("#EC4899"),
        CreateBrush("#64748B")
    };

    private static readonly Brush EmptyBrush =
        CreateBrush("#E2E8F0");

    private static readonly Brush TextBrush =
        CreateBrush("#64748B");

    private static readonly Brush DarkBrush =
        CreateBrush("#0F172A");

    private static readonly Brush WarningBrush =
        CreateBrush("#B45309");

    public CategoryStockChart()
    {
        ClipToBounds = true;

        RowDefinitions.Add(
            new RowDefinition
            {
                Height = new GridLength(1, GridUnitType.Star)
            });

        RowDefinitions.Add(
            new RowDefinition
            {
                Height = GridLength.Auto
            });

        RowDefinitions.Add(
            new RowDefinition
            {
                Height = GridLength.Auto
            });

        _chartCanvas = new Canvas
        {
            MinHeight = 110,
            ClipToBounds = true
        };

        _legend = new StackPanel
        {
            Margin = new Thickness(2, 6, 2, 0)
        };

        _message = new TextBlock
        {
            FontSize = 11,
            Foreground = TextBrush,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(2, 4, 2, 0),
            Visibility = Visibility.Collapsed
        };

        SetRow(_chartCanvas, 0);
        SetRow(_legend, 1);
        SetRow(_message, 2);

        Children.Add(_chartCanvas);
        Children.Add(_legend);
        Children.Add(_message);

        _chartCanvas.SizeChanged +=
            (_, _) => DrawRing();
    }

    public void SetData(
        IReadOnlyList<CategoryStock> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        _items = items.ToArray();
        _error = null;

        RefreshVisuals();
    }

    public void SetError(string message)
    {
        _items = Array.Empty<CategoryStock>();
        _error = message;

        RefreshVisuals();
    }

    private static Brush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush(
            (Color)ColorConverter.ConvertFromString(hex));

        brush.Freeze();

        return brush;
    }

    private sealed record Slice(
        string Name,
        decimal Units,
        Brush Color);

    private IReadOnlyList<Slice> GetSlices()
    {
        var positive = _items
            .Where(x => x.StockUnits > 0)
            .OrderByDescending(x => x.StockUnits)
            .ThenBy(x => x.CategoryName,
                StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.CategoryId)
            .ToArray();

        var slices = new List<Slice>();

        var visibleCount =
            positive.Length > 6 ? 5 : positive.Length;

        for (var i = 0; i < visibleCount; i++)
        {
            slices.Add(
                new Slice(
                    positive[i].CategoryName,
                    positive[i].StockUnits,
                    Palette[i]));
        }

        if (positive.Length > visibleCount)
        {
            var remaining = positive
                .Skip(visibleCount)
                .Sum(x => (decimal)x.StockUnits);

            slices.Add(
                new Slice(
                    "Other categories",
                    remaining,
                    Palette[5]));
        }

        return slices;
    }

    private void RefreshVisuals()
    {
        _legend.Children.Clear();

        _message.Visibility = Visibility.Collapsed;

        if (_error is not null)
        {
            ShowMessage(_error, WarningBrush);
            DrawRing();
            return;
        }

        if (_items.Any(x => x.StockUnits < 0))
        {
            ShowMessage(
                "Negative category balance detected. Review inventory.",
                WarningBrush);

            DrawRing();
            return;
        }

        var slices = GetSlices();
        var total = slices.Sum(x => x.Units);

        if (total > 0)
        {
            foreach (var slice in slices)
            {
                AddLegendRow(slice, total);
            }
        }

        DrawRing();
    }

    private void ShowMessage(
        string message,
        Brush brush)
    {
        _message.Text = message;
        _message.Foreground = brush;
        _message.Visibility = Visibility.Visible;
    }

    private void DrawRing()
    {
        _chartCanvas.Children.Clear();

        var width = _chartCanvas.ActualWidth;
        var height = _chartCanvas.ActualHeight;

        if (width < 70 || height < 70)
            return;

        var diameter = Math.Min(
            180, Math.Min(width - 12, height - 12));

        var center = new Point(
            width / 2, height / 2);

        var thickness = diameter * 0.17;

        var radius =
            (diameter - thickness) / 2;

        AddFullRing(
            center,
            radius,
            thickness,
            EmptyBrush,
            null);

        if (_error is not null)
        {
            AddCenterText(
                "Unavailable",
                null,
                center);

            return;
        }

        if (_items.Any(x => x.StockUnits < 0))
        {
            AddCenterText(
                "Review",
                "Stock balance",
                center);

            return;
        }

        var slices = GetSlices();
        var total = slices.Sum(x => x.Units);

        if (total <= 0)
        {
            AddCenterText(
                "0",
                "Stock units",
                center);

            return;
        }

        var startAngle = -90.0;

        foreach (var slice in slices)
        {
            var ratio = (double)(slice.Units / total);

            var sweep = ratio * 360.0;

            var tooltip =
                $"{slice.Name}: {slice.Units:N0} units " +
                $"({ratio:P1})";

            if (sweep >= 359.999999)
            {
                AddFullRing(
                    center,
                    radius,
                    thickness,
                    slice.Color,
                    tooltip);
            }
            else if (sweep > 0)
            {
                AddArc(
                    center,
                    radius,
                    thickness,
                    startAngle,
                    sweep,
                    slice.Color,
                    tooltip);
            }

            startAngle += sweep;
        }

        AddCenterText(
            total.ToString(
                "N0", CultureInfo.CurrentCulture),
            "Stock units",
            center);
    }

    private void AddFullRing(
        Point center,
        double radius,
        double thickness,
        Brush brush,
        string? tooltip)
    {
        var diameter = radius * 2 + thickness;

        var ring = new Ellipse
        {
            Width = diameter,
            Height = diameter,
            Stroke = brush,
            StrokeThickness = thickness,
            ToolTip = tooltip
        };

        Canvas.SetLeft(
            ring, center.X - diameter / 2);

        Canvas.SetTop(
            ring, center.Y - diameter / 2);

        _chartCanvas.Children.Add(ring);
    }

    private static Point PointOnCircle(
        Point center,
        double radius,
        double degrees)
    {
        var radians = degrees * Math.PI / 180.0;

        return new Point(
            center.X + radius * Math.Cos(radians),
            center.Y + radius * Math.Sin(radians));
    }

    private void AddArc(
        Point center,
        double radius,
        double thickness,
        double start,
        double sweep,
        Brush brush,
        string tooltip)
    {
        var figure = new PathFigure
        {
            StartPoint = PointOnCircle(
                center, radius, start),
            IsClosed = false,
            IsFilled = false
        };

        figure.Segments.Add(
            new ArcSegment
            {
                Point = PointOnCircle(
                    center, radius, start + sweep),
                Size = new Size(radius, radius),
                IsLargeArc = sweep > 180,
                SweepDirection = SweepDirection.Clockwise,
                IsStroked = true
            });

        var geometry = new PathGeometry();

        geometry.Figures.Add(figure);

        var path = new Path
        {
            Data = geometry,
            Stroke = brush,
            StrokeThickness = thickness,
            ToolTip = tooltip
        };

        _chartCanvas.Children.Add(path);
    }

    private void AddCenterText(
        string value,
        string? subtitle,
        Point center)
    {
        var panel = new StackPanel
        {
            IsHitTestVisible = false
        };

        panel.Children.Add(
            new TextBlock
            {
                Text = value,
                FontSize = value.Length > 10 ? 11 : 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = DarkBrush,
                TextAlignment = TextAlignment.Center
            });

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            panel.Children.Add(
                new TextBlock
                {
                    Text = subtitle,
                    FontSize = 10,
                    Foreground = TextBrush,
                    TextAlignment = TextAlignment.Center
                });
        }

        panel.Measure(
            new Size(
                double.PositiveInfinity,
                double.PositiveInfinity));

        Canvas.SetLeft(
            panel,
            center.X - panel.DesiredSize.Width / 2);

        Canvas.SetTop(
            panel,
            center.Y - panel.DesiredSize.Height / 2);

        _chartCanvas.Children.Add(panel);
    }

    private void AddLegendRow(
        Slice slice,
        decimal total)
    {
        var ratio = slice.Units / total;

        var row = new Grid
        {
            Margin = new Thickness(0, 2, 0, 2),
            ToolTip =
                $"{slice.Name}: {slice.Units:N0} units " +
                $"({ratio:P1})"
        };

        row.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = new GridLength(14)
            });

        row.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = new GridLength(
                    1, GridUnitType.Star)
            });

        row.ColumnDefinitions.Add(
            new ColumnDefinition
            {
                Width = GridLength.Auto
            });

        var marker = new Rectangle
        {
            Width = 8,
            Height = 8,
            RadiusX = 2,
            RadiusY = 2,
            Fill = slice.Color,
            HorizontalAlignment =
                HorizontalAlignment.Left,
            VerticalAlignment =
                VerticalAlignment.Center
        };

        var name = new TextBlock
        {
            Text = slice.Name,
            FontSize = 10,
            Foreground = DarkBrush,
            TextTrimming =
                TextTrimming.CharacterEllipsis
        };

        var percentage = new TextBlock
        {
            Text = ratio.ToString("P1"),
            FontSize = 10,
            Foreground = TextBrush,
            Margin = new Thickness(4, 0, 0, 0)
        };

        SetColumn(marker, 0);
        SetColumn(name, 1);
        SetColumn(percentage, 2);

        row.Children.Add(marker);
        row.Children.Add(name);
        row.Children.Add(percentage);

        _legend.Children.Add(row);
    }
}
