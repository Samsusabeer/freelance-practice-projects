using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using SIMS.Application.Dashboard;

namespace SIMS.Desktop.ViewModels;

public sealed class DashboardViewModel : INotifyPropertyChanged
{
    private readonly IDashboardService _service;

    public event PropertyChangedEventHandler? PropertyChanged;

    private string _products = "--";
    private string _stock = "--";
    private string _lowStock = "--";
    private string _suppliers = "--";
    private string _status = "Database not loaded";
    private string _lastUpdated = "Not updated";

    public string Products
    {
        get => _products;
        private set => Set(ref _products, value);
    }

    public string Stock
    {
        get => _stock;
        private set => Set(ref _stock, value);
    }

    public string LowStock
    {
        get => _lowStock;
        private set => Set(ref _lowStock, value);
    }

    public string Suppliers
    {
        get => _suppliers;
        private set => Set(ref _suppliers, value);
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public string LastUpdated
    {
        get => _lastUpdated;
        private set => Set(ref _lastUpdated, value);
    }

    public DashboardViewModel(IDashboardService service)
    {
        _service = service;
    }

    public void Refresh()
    {
        try
        {
            var summary = _service.GetSummary();

            Products = summary.TotalProducts.ToString("N0");
            Stock = summary.StockUnits.ToString("N0");
            LowStock = summary.LowStockProducts.ToString("N0");
            Suppliers = summary.TotalSuppliers.ToString("N0");

            Status = "Database connected | Read-only dashboard";

            LastUpdated = "Updated: " +
                DateTime.Now.ToString("dd MMM yyyy, HH:mm:ss");
        }
        catch (Exception ex)
        {
            Products = "--";
            Stock = "--";
            LowStock = "--";
            Suppliers = "--";

            Status = "Database unavailable | Please retry";
            LastUpdated = "Refresh failed";

            System.Diagnostics.Trace.TraceError(
                ex.ToString());
        }
    }

    private void Set(
        ref string field,
        string value,
        [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
            return;

        field = value;

        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(propertyName));
    }
}
