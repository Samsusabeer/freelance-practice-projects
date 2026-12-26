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

public sealed class MonthlyStockChart : Canvas
{
    private IReadOnlyList<MonthlyStockMovement> _items =
        Array.Empty<MonthlyStockMovement>();

    private string? _error;

    private static readonly Brush InBrush =
        new SolidColorBrush(Color.FromRgb(37, 99, 235));

    private static readonly Brush OutBrush =
        new SolidColorBrush(Color.FromRgb(245, 158, 11));

    private static readonly Brush TextBrush =
        new SolidColorBrush(Color.FromRgb(100, 116, 139));

    private static readonly Brush GridBrush =
        new SolidColorBrush(Color.FromRgb(226, 232, 240));

    public MonthlyStockChart()
    {
        ClipToBounds = true;

        SizeChanged += (_, _) => DrawChart();
    }

    public void SetData(
        IReadOnlyList<MonthlyStockMovement> items)
    {
        _items = items;
        _error = null;

        DrawChart();
    }

    public void SetError(string message)
    {
        _items = Array.Empty<MonthlyStockMovement>();
        _error = message;

        DrawChart();
    }

    private void DrawChart()
    {
        Children.Clear();

        var width = ActualWidth;
        var height = ActualHeight;

        if (width < 160 || height < 100)
            return;

        if (_error is not null)
        {
            AddLabel(_error, width / 2,
                height / 2, 12, TextBrush, true);

            return;
        }

        if (_items.Count == 0)
        {
            AddLabel("No data loaded", width / 2,
                height / 2, 12, TextBrush, true);

            return;
        }

        const double left = 48;
        const double right = 10;
        const double top = 28;
        const double bottom = 28;

        var plotWidth = width - left - right;
        var plotHeight = height - top - bottom;
        var baseline = top + plotHeight;

        if (plotWidth <= 0 || plotHeight <= 0)
            return;

        var maximum = _items.Max(
            x => Math.Max(x.StockIn, x.StockOut));

        var axisMax = Math.Max(
            4.0, Math.Ceiling(maximum / 4.0) * 4.0);

        AddLegend(left, 4, InBrush, "Stock In");

        AddLegend(left + 85, 4, OutBrush, "Stock Out");

        for (var i = 0; i <= 4; i++)
        {
            var y = baseline - plotHeight * i / 4.0;

            var line = new Line
            {
                X1 = left,
                X2 = width - right,
                Y1 = y,
                Y2 = y,
                Stroke = GridBrush,
                StrokeThickness = 1
            };

            Children.Add(line);

            var label = (axisMax * i / 4.0)
                .ToString("0", CultureInfo.InvariantCulture);

            AddLabel(label, 0, y - 7,
                10, TextBrush, false);
        }

        var groupWidth = plotWidth / _items.Count;

        var barWidth = Math.Min(
            24, groupWidth * 0.30);

        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];

            var center = left +
                groupWidth * (i + 0.5);

            AddBar(
                center - barWidth - 2,
                baseline,
                barWidth,
                plotHeight * item.StockIn / axisMax,
                InBrush,
                $"{item.Month:MMM yyyy}: Stock In {item.StockIn:N0}");

            AddBar(
                center + 2,
                baseline,
                barWidth,
                plotHeight * item.StockOut / axisMax,
                OutBrush,
                $"{item.Month:MMM yyyy}: Stock Out {item.StockOut:N0}");

            AddLabel(
                item.Month.ToString(
                    "MMM", CultureInfo.InvariantCulture),
                center,
                baseline + 7,
                10,
                TextBrush,
                true);
        }

        if (maximum == 0)
        {
            AddLabel(
                "No stock movements recorded",
                left + plotWidth / 2,
                top + plotHeight / 2,
                12,
                TextBrush,
                true);
        }
    }

    private void AddBar(
        double x,
        double baseline,
        double width,
        double height,
        Brush brush,
        string tooltip)
    {
        if (height <= 0)
            return;

        var rectangle = new Rectangle
        {
            Width = width,
            Height = height,
            Fill = brush,
            RadiusX = 2,
            RadiusY = 2,
            ToolTip = tooltip
        };

        SetLeft(rectangle, x);
        SetTop(rectangle, baseline - height);

        Children.Add(rectangle);
    }

    private void AddLegend(
        double x,
        double y,
        Brush brush,
        string label)
    {
        var marker = new Rectangle
        {
            Width = 9,
            Height = 9,
            Fill = brush,
            RadiusX = 2,
            RadiusY = 2
        };

        SetLeft(marker, x);
        SetTop(marker, y + 3);

        Children.Add(marker);

        AddLabel(
            label, x + 14, y,
            10, TextBrush, false);
    }

    private void AddLabel(
        string value,
        double x,
        double y,
        double fontSize,
        Brush brush,
        bool centered)
    {
        var text = new TextBlock
        {
            Text = value,
            FontSize = fontSize,
            Foreground = brush,
            FontFamily = new FontFamily("Segoe UI")
        };

        text.Measure(
            new Size(
                double.PositiveInfinity,
                double.PositiveInfinity));

        SetLeft(
            text,
            centered
                ? x - text.DesiredSize.Width / 2
                : x);

        SetTop(text, y);

        Children.Add(text);
    }
}
