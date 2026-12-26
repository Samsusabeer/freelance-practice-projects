using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;

namespace SIMS.Desktop.Views;

public partial class ProductManagementView : UserControl
{
    private readonly IProductService? _productService;
    private readonly ICategoryService? _categoryService;

    private bool _refreshing;
    private bool _databaseAvailable;

    private sealed record CategoryOption(
        long? Id,
        string Label);

    private static readonly Brush NormalBrush =
        new SolidColorBrush(Color.FromRgb(100, 116, 139));

    private static readonly Brush SuccessBrush =
        new SolidColorBrush(Color.FromRgb(21, 128, 61));

    private static readonly Brush ErrorBrush =
        new SolidColorBrush(Color.FromRgb(185, 28, 28));

    public ProductManagementView()
    {
        InitializeComponent();

        SearchBox.TextChanged += (_, _) => ApplyFilters();

        CategoryFilter.SelectionChanged +=
            (_, _) => ApplyFilters();

        StatusFilter.SelectionChanged +=
            (_, _) => ApplyFilters();

        LowStockFilter.Checked +=
            (_, _) => ApplyFilters();

        LowStockFilter.Unchecked +=
            (_, _) => ApplyFilters();

        ProductsGrid.SelectionChanged +=
            (_, _) => UpdateButtons();

        AddProductButton.Click += AddProduct_Click;
        EditProductButton.Click += EditProduct_Click;
        ChangeStatusButton.Click += ChangeStatus_Click;

        RefreshProductsButton.Click +=
            (_, _) => RefreshData();
    }

    public ProductManagementView(
        IProductService productService,
        ICategoryService categoryService)
        : this()
    {
        _productService = productService ??
            throw new ArgumentNullException(
                nameof(productService));

        _categoryService = categoryService ??
            throw new ArgumentNullException(
                nameof(categoryService));

        RefreshProductsButton.IsEnabled = true;

        RefreshData();
    }

    public void RefreshData()
    {
        RefreshDataCore(null);
    }

    private void RefreshDataCore(long? selectedId)
    {
        if (_productService is null ||
            _categoryService is null ||
            _refreshing)
        {
            return;
        }

        selectedId ??=
            (ProductsGrid.SelectedItem as Product)?.Id;

        var previousCategory =
            (CategoryFilter.SelectedItem as CategoryOption)?.Id;

        _refreshing = true;

        try
        {
            var products =
                _productService.GetProducts(
                    includeInactive: true);

            var categories =
                _categoryService.GetCategories(
                    includeInactive: true);

            TotalProductsText.Text =
                products.Count.ToString("N0");

            ActiveProductsText.Text =
                products.Count(p => p.IsActive)
                    .ToString("N0");

            InactiveProductsText.Text =
                products.Count(p => !p.IsActive)
                    .ToString("N0");

            LowStockProductsText.Text =
                products.Count(p => p.IsLowStock)
                    .ToString("N0");

            var options = new List<CategoryOption>
            {
                new(null, "All Categories")
            };

            options.AddRange(
                categories.Select(category =>
                    new CategoryOption(
                        category.Id,
                        category.IsActive
                            ? category.Name
                            : $"{category.Name} (Inactive)")));

            CategoryFilter.ItemsSource = null;
            CategoryFilter.Items.Clear();

            CategoryFilter.DisplayMemberPath = "Label";

            CategoryFilter.ItemsSource = options;

            CategoryFilter.SelectedItem =
                options.FirstOrDefault(option =>
                    option.Id == previousCategory)
                ?? options[0];

            _databaseAvailable = true;

            SearchBox.IsEnabled = true;
            CategoryFilter.IsEnabled = true;
            StatusFilter.IsEnabled = true;
            LowStockFilter.IsEnabled = true;

            LoadFilteredProducts(selectedId);

            SetStatus(
                "Database connected | Product management",
                NormalBrush);
        }
        catch (Exception exception)
        {
            ShowDatabaseUnavailable(exception);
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
            _productService is null)
        {
            return;
        }

        _refreshing = true;

        try
        {
            var selectedId =
                (ProductsGrid.SelectedItem as Product)?.Id;

            LoadFilteredProducts(selectedId);
        }
        catch (Exception exception)
        {
            ShowDatabaseUnavailable(exception);
        }
        finally
        {
            _refreshing = false;

            UpdateButtons();
        }
    }

    private void LoadFilteredProducts(long? selectedId)
    {
        if (_productService is null)
        {
            return;
        }

        var categoryId =
            (CategoryFilter.SelectedItem as CategoryOption)?.Id;

        var statusIndex = StatusFilter.SelectedIndex;

        var lowStockOnly =
            LowStockFilter.IsChecked == true;

        var products =
            _productService.GetProducts(
                includeInactive: statusIndex != 1,
                search: SearchBox.Text,
                categoryId: categoryId,
                lowStockOnly: lowStockOnly);

        IEnumerable<Product> filtered = products;

        if (statusIndex == 1)
        {
            filtered = filtered.Where(p => p.IsActive);
        }
        else if (statusIndex == 2)
        {
            filtered = filtered.Where(p => !p.IsActive);
        }

        var rows = filtered.ToList();

        ProductsGrid.ItemsSource = rows;

        RecordCountText.Text =
            $"Records: {rows.Count:N0}";

        EmptyStatePanel.Visibility =
            rows.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;

        EmptyStateText.Text =
            "No products found";

        if (selectedId.HasValue)
        {
            ProductsGrid.SelectedItem =
                rows.FirstOrDefault(
                    p => p.Id == selectedId.Value);
        }
        else
        {
            ProductsGrid.SelectedItem = null;
        }
    }

    private void UpdateButtons()
    {
        var selected =
            ProductsGrid.SelectedItem as Product;

        AddProductButton.IsEnabled =
            _databaseAvailable &&
            !_refreshing;

        EditProductButton.IsEnabled =
            _databaseAvailable &&
            !_refreshing &&
            selected is not null;

        ChangeStatusButton.IsEnabled =
            _databaseAvailable &&
            !_refreshing &&
            selected is not null;

        ChangeStatusButton.Content =
            selected is { IsActive: false }
                ? "Activate"
                : "Deactivate";

        RefreshProductsButton.IsEnabled =
            _productService is not null &&
            !_refreshing;
    }

    private void AddProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!_databaseAvailable ||
            _productService is null ||
            _categoryService is null)
        {
            return;
        }

        try
        {
            var categories =
                _categoryService.GetCategories(
                    includeInactive: false);

            if (categories.Count == 0)
            {
                MessageBox.Show(
                    "Create an active category before adding a product.",
                    "Category required",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            var editor =
                new ProductEditorWindow(categories);

            var owner = Window.GetWindow(this);

            if (owner is not null)
            {
                editor.Owner = owner;
            }

            if (editor.ShowDialog() != true ||
                editor.Result is null)
            {
                return;
            }

            var productId =
                _productService.Create(editor.Result);

            RefreshDataCore(productId);

            if (_databaseAvailable)
            {
                SetStatus(
                    "Product created successfully.",
                    SuccessBrush);
            }
        }
        catch (Exception exception)
        {
            ShowOperationError(exception);
        }
    }

    private void EditProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!_databaseAvailable ||
            _productService is null ||
            _categoryService is null ||
            ProductsGrid.SelectedItem is not Product selected)
        {
            return;
        }

        try
        {
            var current =
                _productService.GetById(selected.Id)
                ?? throw new KeyNotFoundException(
                    "Product no longer exists.");

            var categories =
                _categoryService.GetCategories(
                    includeInactive: true);

            var editor =
                new ProductEditorWindow(
                    categories,
                    current);

            var owner = Window.GetWindow(this);

            if (owner is not null)
            {
                editor.Owner = owner;
            }

            if (editor.ShowDialog() != true ||
                editor.Result is null)
            {
                return;
            }

            _productService.Update(
                current.Id,
                editor.Result);

            RefreshDataCore(current.Id);

            if (_databaseAvailable)
            {
                SetStatus(
                    "Product updated successfully.",
                    SuccessBrush);
            }
        }
        catch (Exception exception)
        {
            ShowOperationError(exception);
        }
    }

    private void ChangeStatus_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!_databaseAvailable ||
            _productService is null ||
            ProductsGrid.SelectedItem is not Product selected)
        {
            return;
        }

        try
        {
            var current =
                _productService.GetById(selected.Id)
                ?? throw new KeyNotFoundException(
                    "Product no longer exists.");

            var activate = !current.IsActive;

            var action =
                activate ? "Activate" : "Deactivate";

            var answer = MessageBox.Show(
                $"{action} product '{current.Name}'?\n\n" +
                "Existing transaction history will be preserved.",
                "Confirm product status",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                return;
            }

            _productService.SetActive(
                current.Id,
                activate);

            RefreshDataCore(current.Id);

            if (_databaseAvailable)
            {
                SetStatus(
                    activate
                        ? "Product activated successfully."
                        : "Product deactivated successfully.",
                    SuccessBrush);
            }
        }
        catch (Exception exception)
        {
            ShowOperationError(exception);
        }
    }

    private void ShowDatabaseUnavailable(
        Exception exception)
    {
        Trace.TraceError(exception.ToString());

        _databaseAvailable = false;

        TotalProductsText.Text = "--";
        ActiveProductsText.Text = "--";
        InactiveProductsText.Text = "--";
        LowStockProductsText.Text = "--";

        ProductsGrid.ItemsSource = null;

        RecordCountText.Text = "Records: --";

        EmptyStateText.Text =
            "Product database unavailable";

        EmptyStatePanel.Visibility =
            Visibility.Visible;

        SearchBox.IsEnabled = false;
        CategoryFilter.IsEnabled = false;
        StatusFilter.IsEnabled = false;
        LowStockFilter.IsEnabled = false;

        SetStatus(
            "Database unavailable | Click Refresh to retry",
            ErrorBrush);

        UpdateButtons();
    }

    private void ShowOperationError(
        Exception exception)
    {
        Trace.TraceError(exception.ToString());

        var message =
            exception is ArgumentException
                or InvalidOperationException
                or KeyNotFoundException
                ? exception.Message
                : "Unable to complete the product operation.";

        RefreshData();

        if (_databaseAvailable)
        {
            SetStatus(message, ErrorBrush);
        }

        MessageBox.Show(
            message,
            "Product management",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void SetStatus(
        string message,
        Brush foreground)
    {
        ProductStatusText.Text = message;

        ProductStatusText.Foreground = foreground;
    }
}
