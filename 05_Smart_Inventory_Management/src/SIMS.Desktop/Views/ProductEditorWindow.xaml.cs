using System.Globalization;
using System.Windows;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;

namespace SIMS.Desktop.Views;

public partial class ProductEditorWindow : Window
{
    public ProductInput? Result { get; private set; }

    private sealed record CategoryOption(
        long Id,
        string Label);

    public ProductEditorWindow()
        : this(Array.Empty<Category>(), null)
    {
    }

    public ProductEditorWindow(
        IReadOnlyList<Category> categories,
        Product? product = null)
    {
        ArgumentNullException.ThrowIfNull(categories);

        InitializeComponent();

        var options = categories
            .Where(category =>
                category.IsActive ||
                (product is { IsActive: false } &&
                 category.Id == product.CategoryId))
            .OrderBy(category => category.Name)
            .Select(category => new CategoryOption(
                category.Id,
                category.IsActive
                    ? category.Name
                    : $"{category.Name} (Inactive)"))
            .ToList();

        CategoryBox.ItemsSource = options;

        UnitBox.Text = "PCS";

        if (product is not null)
        {
            Title = "Edit Product";
            HeadingText.Text = "Edit Product";

            InstructionText.Text =
                "Update product information and inventory settings.";

            SaveButton.Content = "Save Changes";

            SkuBox.Text = product.SKU;
            NameBox.Text = product.Name;
            CategoryBox.SelectedValue = product.CategoryId;
            UnitBox.Text = product.Unit;

            CostPriceBox.Text =
                product.CostPriceMinor.ToString(
                    CultureInfo.InvariantCulture);

            SellingPriceBox.Text =
                product.SellingPriceMinor.ToString(
                    CultureInfo.InvariantCulture);

            ReorderLevelBox.Text =
                product.ReorderLevel.ToString(
                    CultureInfo.InvariantCulture);

            StockBox.Text =
                product.StockUnits.ToString(
                    CultureInfo.InvariantCulture);
        }
        else if (options.Count > 0)
        {
            CategoryBox.SelectedIndex = 0;
        }

        if (options.Count == 0)
        {
            SaveButton.IsEnabled = false;

            ShowError(
                "Create an active category before adding a product.");
        }

        Loaded += (_, _) =>
        {
            SkuBox.Focus();
            SkuBox.SelectAll();
        };
    }

    private static long ParseWholeNumber(
        string text,
        string fieldName)
    {
        if (!long.TryParse(
                text.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var value) ||
            value < 0)
        {
            throw new ArgumentException(
                $"{fieldName} must be a non-negative whole number.");
        }

        return value;
    }

    private void Save_Click(
        object sender,
        RoutedEventArgs e)
    {
        ErrorPanel.Visibility = Visibility.Collapsed;

        try
        {
            if (CategoryBox.SelectedValue is not long categoryId)
            {
                throw new ArgumentException(
                    "Please select a valid category.");
            }

            var input = new ProductInput(
                SkuBox.Text,
                NameBox.Text,
                categoryId,
                UnitBox.Text,
                ParseWholeNumber(
                    CostPriceBox.Text,
                    "Cost price"),
                ParseWholeNumber(
                    SellingPriceBox.Text,
                    "Selling price"),
                ParseWholeNumber(
                    ReorderLevelBox.Text,
                    "Reorder level"));

            Result =
                ProductValidator.NormalizeAndValidate(input);

            DialogResult = true;
        }
        catch (ArgumentException exception)
        {
            Result = null;

            ShowError(exception.Message);
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;

        ErrorPanel.Visibility = Visibility.Visible;
    }
}
