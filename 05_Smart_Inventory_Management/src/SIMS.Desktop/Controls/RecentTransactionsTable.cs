using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SIMS.Application.Dashboard;

namespace SIMS.Desktop.Controls;

public sealed class RecentTransactionsTable : StackPanel
{
    private readonly StackPanel _rows;
    private readonly TextBlock _message;

    private static readonly Brush DarkBrush =
        CreateBrush("#0F172A");

    private static readonly Brush MutedBrush =
        CreateBrush("#64748B");

    private static readonly Brush HeaderBrush =
        CreateBrush("#F1F5F9");

    private static readonly Brush AlternateBrush =
        CreateBrush("#F8FAFC");

    private static readonly Brush LineBrush =
        CreateBrush("#E2E8F0");

    private static readonly Brush PurchaseBrush =
        CreateBrush("#15803D");

    private static readonly Brush SaleBrush =
        CreateBrush("#B45309");

    public RecentTransactionsTable()
    {
        Orientation = Orientation.Vertical;

        HorizontalAlignment =
            HorizontalAlignment.Stretch;

        var header = new Border
        {
            Background = HeaderBrush,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 8, 0, 0)
        };

        var headerGrid = CreateColumns();

        AddCell(
            headerGrid, 0, "Reference",
            DarkBrush, true);

        AddCell(
            headerGrid, 1, "Type",
            DarkBrush, true);

        AddCell(
            headerGrid, 2, "Date",
            DarkBrush, true);

        AddCell(
            headerGrid, 3, "Quantity",
            DarkBrush, true, true);

        header.Child = headerGrid;

        Children.Add(header);

        _rows = new StackPanel();

        Children.Add(_rows);

        _message = new TextBlock
        {
            FontSize = 12,
            Foreground = MutedBrush,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment =
                HorizontalAlignment.Stretch,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 24, 8, 16)
        };

        Children.Add(_message);

        SetData(Array.Empty<RecentTransaction>());
    }

    public void SetData(
        IReadOnlyList<RecentTransaction> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        _rows.Children.Clear();

        if (items.Count == 0)
        {
            ShowMessage(
                "No transactions recorded",
                MutedBrush);

            return;
        }

        _message.Visibility = Visibility.Collapsed;

        for (var i = 0; i < items.Count; i++)
        {
            AddTransactionRow(items[i], i);
        }
    }

    public void SetError(string message)
    {
        _rows.Children.Clear();

        ShowMessage(
            string.IsNullOrWhiteSpace(message)
                ? "Transaction data unavailable"
                : message,
            SaleBrush);
    }

    private void ShowMessage(
        string message,
        Brush foreground)
    {
        _message.Text = message;
        _message.Foreground = foreground;
        _message.Visibility = Visibility.Visible;
    }

    private static Brush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush(
            (Color)ColorConverter.ConvertFromString(hex));

        brush.Freeze();

        return brush;
    }

    private static Grid CreateColumns()
    {
        var grid = new Grid();

        foreach (var width in new[] { 1.3, 1.0, 1.2, 1.0 })
        {
            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = new GridLength(
                        width, GridUnitType.Star)
                });
        }

        return grid;
    }

    private static void AddCell(
        Grid grid,
        int column,
        string value,
        Brush foreground,
        bool emphasized = false,
        bool alignRight = false)
    {
        var text = new TextBlock
        {
            Text = value,
            Foreground = foreground,
            FontSize = 12,
            FontWeight = emphasized
                ? FontWeights.SemiBold
                : FontWeights.Normal,
            TextTrimming =
                TextTrimming.CharacterEllipsis,
            VerticalAlignment =
                VerticalAlignment.Center,
            TextAlignment = alignRight
                ? TextAlignment.Right
                : TextAlignment.Left,
            Margin = new Thickness(
                0, 0, alignRight ? 0 : 8, 0),
            ToolTip = value
        };

        Grid.SetColumn(text, column);

        grid.Children.Add(text);
    }

    private void AddTransactionRow(
        RecentTransaction item,
        int index)
    {
        var isPurchase = string.Equals(
            item.TransactionType,
            "Purchase",
            StringComparison.OrdinalIgnoreCase);

        var isSale = string.Equals(
            item.TransactionType,
            "Sale",
            StringComparison.OrdinalIgnoreCase);

        var transactionBrush = isPurchase
            ? PurchaseBrush
            : isSale
                ? SaleBrush
                : MutedBrush;

        var quantity = item.Quantity.ToString(
            "N0",
            CultureInfo.CurrentCulture);

        if (isPurchase)
        {
            quantity = "+" + quantity;
        }
        else if (isSale)
        {
            quantity = "\u2212" + quantity;
        }

        var row = new Border
        {
            Background = index % 2 == 0
                ? Brushes.White
                : AlternateBrush,
            BorderBrush = LineBrush,
            BorderThickness =
                new Thickness(0, 0, 0, 1),
            Padding =
                new Thickness(12, 11, 12, 11)
        };

        var grid = CreateColumns();

        AddCell(
            grid, 0,
            item.ReferenceNo,
            DarkBrush, true);

        AddCell(
            grid, 1,
            item.TransactionType,
            transactionBrush, true);

        AddCell(
            grid, 2,
            item.TransactionDate.ToString(
                "dd MMM yyyy",
                CultureInfo.CurrentCulture),
            MutedBrush);

        AddCell(
            grid, 3,
            quantity,
            transactionBrush,
            true, true);

        row.Child = grid;

        _rows.Children.Add(row);
    }
}
