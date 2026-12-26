using System.Windows;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;

namespace SIMS.Desktop.Views;

public partial class SupplierEditorWindow : Window
{
    public SupplierInput? Result { get; private set; }

    public SupplierEditorWindow() : this(null)
    {
    }

    public SupplierEditorWindow(Supplier? supplier)
    {
        InitializeComponent();

        MaxHeight = SystemParameters.WorkArea.Height;

        if (supplier is not null)
        {
            Title = "Edit Supplier";
            HeadingText.Text = "Edit Supplier";
            SaveButton.Content = "Save Changes";

            NameBox.Text = supplier.Name;
            PhoneBox.Text = supplier.Phone ?? "";
            EmailBox.Text = supplier.Email ?? "";
            AddressBox.Text = supplier.Address ?? "";
        }

        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void Save_Click(
        object sender, RoutedEventArgs e)
    {
        ErrorPanel.Visibility = Visibility.Collapsed;

        try
        {
            Result = SupplierValidator.NormalizeAndValidate(
                new SupplierInput(
                    NameBox.Text,
                    PhoneBox.Text,
                    EmailBox.Text,
                    AddressBox.Text));

            DialogResult = true;
        }
        catch (ArgumentException ex)
        {
            Result = null;
            ErrorText.Text = ex.Message;
            ErrorPanel.Visibility = Visibility.Visible;
        }
    }
}
