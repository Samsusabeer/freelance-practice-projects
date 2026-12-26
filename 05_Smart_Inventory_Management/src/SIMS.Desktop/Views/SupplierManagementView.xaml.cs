using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;

namespace SIMS.Desktop.Views;

public partial class SupplierManagementView : UserControl
{
    private readonly ISupplierService? _service;

    private bool _refreshing;
    private bool _databaseAvailable;

    private static readonly Brush NormalBrush =
        new SolidColorBrush(Color.FromRgb(100, 116, 139));

    private static readonly Brush SuccessBrush =
        new SolidColorBrush(Color.FromRgb(22, 163, 74));

    private static readonly Brush ErrorBrush =
        new SolidColorBrush(Color.FromRgb(185, 28, 28));

    public SupplierManagementView()
    {
        InitializeComponent();

        SearchBox.TextChanged += (_, _) => ApplyFilters();

        StatusFilter.SelectionChanged +=
            (_, _) => ApplyFilters();

        SuppliersGrid.SelectionChanged +=
            (_, _) => UpdateButtons();

        AddSupplierButton.Click += AddSupplier_Click;
        EditSupplierButton.Click += EditSupplier_Click;
        ChangeStatusButton.Click += ChangeStatus_Click;

        RefreshSuppliersButton.Click +=
            (_, _) => RefreshData();
    }

    public SupplierManagementView(
        ISupplierService service) : this()
    {
        _service = service ??
            throw new ArgumentNullException(nameof(service));

        RefreshSuppliersButton.IsEnabled = true;

        RefreshData();
    }

    public void RefreshData()
    {
        RefreshDataCore(
            (SuppliersGrid.SelectedItem as Supplier)?.Id);
    }

    private void RefreshDataCore(long? selectedId)
    {
        if (_service is null || _refreshing)
            return;

        _refreshing = true;

        try
        {
            var all = _service.GetSuppliers(
                includeInactive: true);

            TotalSuppliersText.Text =
                all.Count.ToString("N0");

            ActiveSuppliersText.Text =
                all.Count(x => x.IsActive).ToString("N0");

            InactiveSuppliersText.Text =
                all.Count(x => !x.IsActive).ToString("N0");

            LoadFilteredSuppliers(selectedId);

            _databaseAvailable = true;

            SearchBox.IsEnabled = true;
            StatusFilter.IsEnabled = true;

            SetStatus("Database connected", SuccessBrush);
        }
        catch (Exception ex)
        {
            ShowUnavailable(ex);
        }
        finally
        {
            _refreshing = false;
            UpdateButtons();
        }
    }

    private void ApplyFilters()
    {
        if (_refreshing ||
            !_databaseAvailable ||
            _service is null)
            return;

        try
        {
            LoadFilteredSuppliers(
                (SuppliersGrid.SelectedItem as Supplier)?.Id);
        }
        catch (Exception ex)
        {
            ShowUnavailable(ex);
        }

        UpdateButtons();
    }

    private void LoadFilteredSuppliers(long? selectedId)
    {
        if (_service is null)
            return;

        var status = StatusFilter.SelectedIndex;

        var suppliers = _service.GetSuppliers(
            includeInactive: status != 1,
            search: SearchBox.Text);

        var filtered = suppliers
            .Where(x => status != 2 || !x.IsActive)
            .ToList();

        SuppliersGrid.ItemsSource = filtered;

        SuppliersGrid.SelectedItem = filtered
            .FirstOrDefault(x => x.Id == selectedId);

        RecordCountText.Text =
            $"{filtered.Count:N0} records";

        EmptyStateText.Text = "No suppliers found";

        EmptyStatePanel.Visibility = filtered.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void UpdateButtons()
    {
        var selected =
            SuppliersGrid.SelectedItem as Supplier;

        AddSupplierButton.IsEnabled =
            _databaseAvailable && !_refreshing;

        EditSupplierButton.IsEnabled =
            _databaseAvailable &&
            !_refreshing &&
            selected is not null;

        ChangeStatusButton.IsEnabled =
            EditSupplierButton.IsEnabled;

        ChangeStatusButton.Content =
            selected is null
                ? "Change Status"
                : selected.IsActive
                    ? "Deactivate"
                    : "Activate";

        RefreshSuppliersButton.IsEnabled =
            _service is not null && !_refreshing;
    }

    private void AddSupplier_Click(
        object sender, RoutedEventArgs e)
    {
        if (_service is null || !_databaseAvailable)
            return;

        try
        {
            var editor = new SupplierEditorWindow();

            SetOwner(editor);

            if (editor.ShowDialog() != true ||
                editor.Result is null)
                return;

            var id = _service.Create(editor.Result);

            RefreshDataCore(id);

            if (_databaseAvailable)
                SetStatus(
                    "Supplier created successfully.",
                    SuccessBrush);
        }
        catch (Exception ex)
        {
            ShowOperationError(ex);
        }
    }

    private void EditSupplier_Click(
        object sender, RoutedEventArgs e)
    {
        if (_service is null ||
            !_databaseAvailable ||
            SuppliersGrid.SelectedItem is not Supplier selected)
            return;

        try
        {
            var current = _service.GetById(selected.Id)
                ?? throw new KeyNotFoundException(
                    "Supplier not found.");

            var editor =
                new SupplierEditorWindow(current);

            SetOwner(editor);

            if (editor.ShowDialog() != true ||
                editor.Result is null)
                return;

            _service.Update(current.Id, editor.Result);

            RefreshDataCore(current.Id);

            if (_databaseAvailable)
                SetStatus(
                    "Supplier updated successfully.",
                    SuccessBrush);
        }
        catch (Exception ex)
        {
            ShowOperationError(ex);
        }
    }

    private void ChangeStatus_Click(
        object sender, RoutedEventArgs e)
    {
        if (_service is null ||
            !_databaseAvailable ||
            SuppliersGrid.SelectedItem is not Supplier selected)
            return;

        try
        {
            var current = _service.GetById(selected.Id)
                ?? throw new KeyNotFoundException(
                    "Supplier not found.");

            var action = current.IsActive
                ? "deactivate"
                : "activate";

            var confirmation = MessageBox.Show(
                $"Do you want to {action} '{current.Name}'?\n\n" +
                "Existing purchase history will be preserved.",
                "Confirm Supplier Status",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            if (confirmation != MessageBoxResult.Yes)
                return;

            _service.SetActive(
                current.Id, !current.IsActive);

            RefreshDataCore(current.Id);

            if (_databaseAvailable)
                SetStatus(
                    $"Supplier status updated successfully.",
                    SuccessBrush);
        }
        catch (Exception ex)
        {
            ShowOperationError(ex);
        }
    }

    private void SetOwner(Window editor)
    {
        var owner = Window.GetWindow(this);

        if (owner is not null)
            editor.Owner = owner;
    }

    private void SetStatus(string message, Brush brush)
    {
        SupplierStatusText.Text = message;
        SupplierStatusText.Foreground = brush;
    }

    private void ShowUnavailable(Exception ex)
    {
        Trace.TraceError(ex.ToString());

        _databaseAvailable = false;

        TotalSuppliersText.Text = "--";
        ActiveSuppliersText.Text = "--";
        InactiveSuppliersText.Text = "--";

        SuppliersGrid.ItemsSource = null;

        SearchBox.IsEnabled = false;
        StatusFilter.IsEnabled = false;

        RecordCountText.Text = "0 records";

        EmptyStateText.Text = "Database unavailable";
        EmptyStatePanel.Visibility = Visibility.Visible;

        SetStatus(
            "Unable to load suppliers. Click Refresh to retry.",
            ErrorBrush);

        UpdateButtons();
    }

    private void ShowOperationError(Exception ex)
    {
        Trace.TraceError(ex.ToString());

        var message =
            ex is ArgumentException ||
            ex is InvalidOperationException ||
            ex is KeyNotFoundException
                ? ex.Message
                : "Unable to complete the supplier operation.";

        RefreshData();

        SetStatus(message, ErrorBrush);

        MessageBox.Show(
            message,
            "Supplier Management",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }
}
