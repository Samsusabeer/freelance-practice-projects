using System;
using System.IO;
using System.Windows;
using SIMS.Application.Dashboard;
using SIMS.Desktop.Controls;
using SIMS.Desktop.ViewModels;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Dashboard;
using SIMS.Application.Inventory;
using SIMS.Infrastructure.Inventory;
using SIMS.Desktop.Views;
using System.Windows.Controls;
using System.Windows.Media;

namespace SIMS.Desktop;

public partial class MainWindow : Window
{
    private readonly DashboardViewModel _viewModel;
    private readonly IInventoryOperations _inventoryOperations;

    private readonly ICategoryService _categoryManagementService;

    private CategoryManagementView? _categoryManagementView;

    private readonly IProductService _productManagementService;

    private ProductManagementView? _productManagementView;

    private readonly ISupplierService _supplierManagementService;

    private SupplierManagementView? _supplierManagementView;

    private readonly IMonthlyStockService _monthlyService;
    private readonly MonthlyStockChart _monthlyChart;

    private readonly ICategoryStockService _categoryService;
    private readonly CategoryStockChart _categoryChart;

    private readonly IRecentTransactionService
        _recentTransactionService;

    private readonly RecentTransactionsTable
        _transactionsTable;

    public MainWindow()
    {
        InitializeComponent();

        _monthlyChart =
            FindName("MonthlyChart") as MonthlyStockChart
            ?? throw new InvalidOperationException(
                "Monthly chart control not found.");

        _categoryChart =
            FindName("CategoryChart") as CategoryStockChart
            ?? throw new InvalidOperationException(
                "Category chart control not found.");

        _transactionsTable =
            FindName("TransactionsTable")
                as RecentTransactionsTable
            ?? throw new InvalidOperationException(
                "Transactions table control not found.");

        DateText.Text = DateTime.Now.ToString(
            "dddd, dd MMM yyyy");

        var databasePath = Path.GetFullPath(
            Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..",
                "data", "sims.db"));

        var factory = new SqliteConnectionFactory(databasePath);
        _inventoryOperations = new SqliteInventoryOperations(factory);

        _categoryManagementService =
            new SqliteCategoryService(factory);

        _productManagementService =
            new SqliteProductService(factory);

        _supplierManagementService =
            new SqliteSupplierService(factory);

        var service = new SqliteDashboardService(
            factory);

        _monthlyService =
            new SqliteMonthlyStockService(factory);

        _categoryService =
            new SqliteCategoryStockService(factory);

        _recentTransactionService =
            new SqliteRecentTransactionService(factory);

        _viewModel = new DashboardViewModel(service);

        DataContext = _viewModel;

        Loaded += (_, _) => RefreshDashboard();
    }

    private void RefreshDashboard()
    {
        _viewModel.Refresh();

        RefreshMonthlyChart();
        RefreshCategoryChart();
        RefreshRecentTransactions();
    }

    private void RefreshMonthlyChart()
    {
        try
        {
            var movements =
                _monthlyService.GetMonthlyMovements(
                    DateOnly.FromDateTime(DateTime.Now));

            _monthlyChart.SetData(movements);
        }
        catch (Exception ex)
        {
            _monthlyChart.SetError(
                "Stock movement data unavailable");

            System.Diagnostics.Trace.TraceError(
                ex.ToString());
        }
    }

    private void RefreshCategoryChart()
    {
        try
        {
            var categories =
                _categoryService.GetCategoryStock();

            _categoryChart.SetData(categories);
        }
        catch (Exception ex)
        {
            _categoryChart.SetError(
                "Category stock data unavailable");

            System.Diagnostics.Trace.TraceError(
                ex.ToString());
        }
    }

    private void RefreshRecentTransactions()
    {
        try
        {
            var transactions =
                _recentTransactionService
                    .GetRecentTransactions(5);

            _transactionsTable.SetData(transactions);
        }
        catch (Exception ex)
        {
            _transactionsTable.SetError(
                "Transaction data unavailable");

            System.Diagnostics.Trace.TraceError(
                ex.ToString());
        }
    }

    private enum WorkspacePage
    {
        Dashboard,
        Categories,
        Products,
        Suppliers,
        Purchases,
        Sales,
        Movements,
        Alerts,
        Reports,
        Settings
    }

    private void ShowDashboard_Click(
        object sender,
        RoutedEventArgs e)
    {
        SelectWorkspace(WorkspacePage.Dashboard);

        RefreshDashboard();
    }

    private void ShowCategories_Click(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            if (_categoryManagementView is null)
            {
                _categoryManagementView =
                    new CategoryManagementView(
                        _categoryManagementService);

                CategoryWorkspace.Content =
                    _categoryManagementView;
            }
            else
            {
                _categoryManagementView.RefreshData();
            }

            SelectWorkspace(WorkspacePage.Categories);
        }
        catch (Exception ex)
        {
            HandleNavigationError(
                ex,
                "Category management could not be opened.");
        }
    }

    private void ShowProducts_Click(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            if (_productManagementView is null)
            {
                _productManagementView =
                    new ProductManagementView(
                        _productManagementService,
                        _categoryManagementService);

                ProductWorkspace.Content =
                    _productManagementView;
            }
            else
            {
                _productManagementView.RefreshData();
            }

            SelectWorkspace(WorkspacePage.Products);
        }
        catch (Exception ex)
        {
            HandleNavigationError(
                ex,
                "Product management could not be opened.");
        }
    }

    private void ShowSuppliers_Click(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            if (_supplierManagementView is null)
            {
                _supplierManagementView =
                    new SupplierManagementView(
                        _supplierManagementService);

                SupplierWorkspace.Content =
                    _supplierManagementView;
            }
            else
            {
                _supplierManagementView.RefreshData();
            }

            SelectWorkspace(WorkspacePage.Suppliers);
        }
        catch (Exception ex)
        {
            HandleNavigationError(
                ex,
                "Supplier management could not be opened.");
        }
    }

    private void SelectWorkspace(WorkspacePage page)
    {
        OperationsWorkspace.Visibility = page is WorkspacePage.Purchases or WorkspacePage.Sales
            or WorkspacePage.Movements or WorkspacePage.Alerts or WorkspacePage.Reports or WorkspacePage.Settings
            ? Visibility.Visible : Visibility.Collapsed;
        DashboardWorkspace.Visibility =
            page == WorkspacePage.Dashboard
                ? Visibility.Visible
                : Visibility.Collapsed;

        CategoryWorkspace.Visibility =
            page == WorkspacePage.Categories
                ? Visibility.Visible
                : Visibility.Collapsed;

        ProductWorkspace.Visibility =
            page == WorkspacePage.Products
                ? Visibility.Visible
                : Visibility.Collapsed;

        SupplierWorkspace.Visibility =
            page == WorkspacePage.Suppliers
                ? Visibility.Visible
                : Visibility.Collapsed;

        UpdateNavigationButton(
            DashboardNavButton,
            page == WorkspacePage.Dashboard);

        UpdateNavigationButton(
            CategoriesNavButton,
            page == WorkspacePage.Categories);

        UpdateNavigationButton(
            ProductsNavButton,
            page == WorkspacePage.Products);

        UpdateNavigationButton(
            SuppliersNavButton,
            page == WorkspacePage.Suppliers);
        UpdateNavigationButton(PurchasesNavButton, page == WorkspacePage.Purchases);
        UpdateNavigationButton(SalesNavButton, page == WorkspacePage.Sales);
        UpdateNavigationButton(MovementsNavButton, page == WorkspacePage.Movements);
        UpdateNavigationButton(AlertsNavButton, page == WorkspacePage.Alerts);
        UpdateNavigationButton(ReportsNavButton, page == WorkspacePage.Reports);
        UpdateNavigationButton(SettingsNavButton, page == WorkspacePage.Settings);
    }

    private void ShowPurchases_Click(object sender, RoutedEventArgs e) => OpenOperations(WorkspacePage.Purchases, "Purchases");
    private void ShowSales_Click(object sender, RoutedEventArgs e) => OpenOperations(WorkspacePage.Sales, "Sales");
    private void ShowMovements_Click(object sender, RoutedEventArgs e) => OpenOperations(WorkspacePage.Movements, "Stock Movements");
    private void ShowAlerts_Click(object sender, RoutedEventArgs e) => OpenOperations(WorkspacePage.Alerts, "Low-Stock Alerts");
    private void ShowReports_Click(object sender, RoutedEventArgs e) => OpenOperations(WorkspacePage.Reports, "Reports");
    private void ShowSettings_Click(object sender, RoutedEventArgs e) => OpenOperations(WorkspacePage.Settings, "Settings");

    private void OpenOperations(WorkspacePage page, string title)
    {
        try
        {
            OperationsWorkspace.Content = new InventoryOperationsView(_inventoryOperations, title);
            SelectWorkspace(page);
        }
        catch (Exception ex)
        {
            HandleNavigationError(ex, title + " could not be opened.");
        }
    }

    private static void UpdateNavigationButton(
        Button button,
        bool selected)
    {
        button.Background =
            selected
                ? new SolidColorBrush(
                    Color.FromRgb(37, 99, 235))
                : Brushes.Transparent;

        button.Foreground =
            selected
                ? Brushes.White
                : new SolidColorBrush(
                    Color.FromRgb(203, 213, 225));
    }

    private void HandleNavigationError(
        Exception exception,
        string message)
    {
        System.Diagnostics.Trace.TraceError(
            exception.ToString());

        SelectWorkspace(WorkspacePage.Dashboard);

        RefreshDashboard();

        MessageBox.Show(
            this,
            message,
            "SIMS",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void Refresh_Click(
        object sender,
        RoutedEventArgs e)
    {
        RefreshDashboard();
    }
}
