using System;
using System.Windows;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;

namespace SIMS.Desktop.Views;

public partial class CategoryEditorWindow : Window
{
    public CategoryInput? Result { get; private set; }

    public CategoryEditorWindow()
        : this(null)
    {
    }

    public CategoryEditorWindow(Category? category)
    {
        InitializeComponent();

        if (category is not null)
        {
            Title = "Edit Category - SIMS";

            HeadingText.Text = "Edit Category";

            InstructionText.Text =
                "Update the selected category details.";

            NameBox.Text = category.Name;

            DescriptionBox.Text =
                category.Description ?? string.Empty;

            SaveButton.Content = "Save Changes";
        }

        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };

        NameBox.TextChanged += (_, _) =>
            ClearError();

        DescriptionBox.TextChanged += (_, _) =>
            ClearError();
    }

    private void Save_Click(
        object sender,
        RoutedEventArgs e)
    {
        ClearError();

        try
        {
            var input = new CategoryInput(
                NameBox.Text,
                DescriptionBox.Text);

            Result =
                CategoryValidator.NormalizeAndValidate(
                    input);

            DialogResult = true;
        }
        catch (ArgumentException ex)
        {
            Result = null;

            ErrorText.Text = ex.Message;

            ErrorPanel.Visibility =
                Visibility.Visible;
        }
    }

    private void ClearError()
    {
        ErrorText.Text = string.Empty;

        ErrorPanel.Visibility =
            Visibility.Collapsed;
    }
}
