using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SIMS.Application.Inventory;
using SIMS.Domain.Inventory;

namespace SIMS.Desktop.Views;

public partial class CategoryManagementView : UserControl
{
    private ICategoryService? _service;

    private bool _refreshing;
    private bool _databaseAvailable;

    private static readonly Brush SuccessBrush =
        Brushes.SeaGreen;

    private static readonly Brush ErrorBrush =
        Brushes.Firebrick;

    private static readonly Brush NormalBrush =
        Brushes.SlateGray;

    public CategoryManagementView()
    {
        InitializeComponent();

        SearchBox.TextChanged += (_, _) =>
            ApplyFilters();

        StatusFilter.SelectionChanged += (_, _) =>
            ApplyFilters();

        CategoriesGrid.SelectionChanged += (_, _) =>
            UpdateActionButtons();

        AddCategoryButton.Click += (_, _) =>
            AddCategory();

        EditCategoryButton.Click += (_, _) =>
            EditCategory();

        ChangeStatusButton.Click += (_, _) =>
            ChangeCategoryStatus();

        RefreshCategoriesButton.Click += (_, _) =>
            RefreshData();

        UpdateActionButtons();
    }

    public CategoryManagementView(
        ICategoryService service)
        : this()
    {
        ArgumentNullException.ThrowIfNull(service);

        _service = service;

        RefreshCategoriesButton.IsEnabled = true;

        RefreshData();
    }

    private Category? SelectedCategory =>
        CategoriesGrid.SelectedItem as Category;

    public void RefreshData()
    {
        if (_service is null || _refreshing)
        {
            return;
        }

        _refreshing = true;

        try
        {
            var selectedId = SelectedCategory?.Id;

            var allCategories =
                _service.GetCategories(
                    includeInactive: true);

            TotalCategoriesText.Text =
                allCategories.Count.ToString("N0");

            ActiveCategoriesText.Text =
                allCategories.Count(
                    c => c.IsActive).ToString("N0");

            InactiveCategoriesText.Text =
                allCategories.Count(
                    c => !c.IsActive).ToString("N0");

            LoadFilteredCategories(selectedId);

            _databaseAvailable = true;

            SearchBox.IsEnabled = true;
            StatusFilter.IsEnabled = true;

            SetStatus(
                "Database connected | Category management",
                SuccessBrush);
        }
        catch (Exception ex)
        {
            ShowDatabaseUnavailable(ex);
        }
        finally
        {
            _refreshing = false;

            UpdateActionButtons();
        }
    }

    private void ApplyFilters()
    {
        if (_service is null ||
            !_databaseAvailable ||
            _refreshing)
        {
            return;
        }

        _refreshing = true;

        try
        {
            LoadFilteredCategories(
                SelectedCategory?.Id);
        }
        catch (Exception ex)
        {
            ShowDatabaseUnavailable(ex);
        }
        finally
        {
            _refreshing = false;

            UpdateActionButtons();
        }
    }

    private void LoadFilteredCategories(
        long? selectedId)
    {
        if (_service is null)
        {
            return;
        }

        IEnumerable<Category> categories =
            _service.GetCategories(
                includeInactive: true,
                search: SearchBox.Text);

        categories = StatusFilter.SelectedIndex switch
        {
            1 => categories.Where(c => c.IsActive),
            2 => categories.Where(c => !c.IsActive),
            _ => categories
        };

        var visible = categories.ToList();

        CategoriesGrid.ItemsSource = visible;

        CategoriesGrid.SelectedItem =
            selectedId.HasValue
                ? visible.FirstOrDefault(
                    c => c.Id == selectedId.Value)
                : null;

        RecordCountText.Text =
            $"Records: {visible.Count:N0}";

        EmptyStateText.Text =
            "No categories match the current filters.";

        EmptyStateText.Visibility =
            visible.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
    }

    private void AddCategory()
    {
        if (_service is null || !_databaseAvailable)
        {
            return;
        }

        var editor = new CategoryEditorWindow();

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

        try
        {
            var id = _service.Create(editor.Result);

            RefreshData();

            if (_databaseAvailable)
            {
                SelectCategory(id);

                SetStatus(
                    "Category created successfully.",
                    SuccessBrush);
            }
        }
        catch (Exception ex)
        {
            ShowOperationError(
                "Unable to create category", ex);
        }
    }

    private void EditCategory()
    {
        if (_service is null ||
            !_databaseAvailable ||
            SelectedCategory is not Category selected)
        {
            return;
        }

        var editor =
            new CategoryEditorWindow(selected);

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

        try
        {
            _service.Update(
                selected.Id, editor.Result);

            RefreshData();

            if (_databaseAvailable)
            {
                SelectCategory(selected.Id);

                SetStatus(
                    "Category updated successfully.",
                    SuccessBrush);
            }
        }
        catch (Exception ex)
        {
            ShowOperationError(
                "Unable to update category", ex);
        }
    }

    private void ChangeCategoryStatus()
    {
        if (_service is null ||
            !_databaseAvailable ||
            SelectedCategory is not Category selected)
        {
            return;
        }

        var newStatus = !selected.IsActive;

        var action = newStatus
            ? "activate"
            : "deactivate";

        var message =
            $"Do you want to {action} " +
            $"'{selected.Name}'?\n\n" +
            "Existing records will not be deleted.";

        var owner = Window.GetWindow(this);

        var answer = owner is null
            ? MessageBox.Show(
                message,
                "Confirm category status",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No)
            : MessageBox.Show(
                owner,
                message,
                "Confirm category status",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _service.SetActive(
                selected.Id, newStatus);

            RefreshData();

            if (_databaseAvailable)
            {
                SelectCategory(selected.Id);

                SetStatus(
                    newStatus
                        ? "Category activated successfully."
                        : "Category deactivated successfully.",
                    SuccessBrush);
            }
        }
        catch (Exception ex)
        {
            ShowOperationError(
                "Unable to change category status",
                ex);
        }
    }

    private void SelectCategory(long categoryId)
    {
        var selected = CategoriesGrid.Items
            .OfType<Category>()
            .FirstOrDefault(
                c => c.Id == categoryId);

        CategoriesGrid.SelectedItem = selected;

        if (selected is not null)
        {
            CategoriesGrid.ScrollIntoView(selected);
        }

        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        var ready =
            _service is not null &&
            _databaseAvailable &&
            !_refreshing;

        var selected = SelectedCategory;

        AddCategoryButton.IsEnabled = ready;

        EditCategoryButton.IsEnabled =
            ready && selected is not null;

        ChangeStatusButton.IsEnabled =
            ready && selected is not null;

        ChangeStatusButton.Content =
            selected is null
                ? "Change Status"
                : selected.IsActive
                    ? "Deactivate"
                    : "Activate";

        RefreshCategoriesButton.IsEnabled =
            _service is not null && !_refreshing;
    }

    private void ShowDatabaseUnavailable(
        Exception exception)
    {
        Trace.TraceError(exception.ToString());

        _databaseAvailable = false;

        CategoriesGrid.ItemsSource = null;

        TotalCategoriesText.Text = "--";
        ActiveCategoriesText.Text = "--";
        InactiveCategoriesText.Text = "--";

        RecordCountText.Text = "Records: --";

        EmptyStateText.Text =
            "Category data unavailable. Click Refresh to retry.";

        EmptyStateText.Visibility =
            Visibility.Visible;

        SearchBox.IsEnabled = false;
        StatusFilter.IsEnabled = false;

        SetStatus(
            "Database unavailable | Refresh to retry",
            ErrorBrush);
    }

    private void ShowOperationError(
        string title,
        Exception exception)
    {
        Trace.TraceError(exception.ToString());

        var message = exception switch
        {
            ArgumentException =>
                exception.Message,

            InvalidOperationException =>
                exception.Message,

            KeyNotFoundException =>
                exception.Message,

            _ =>
                "The database operation could not be completed. " +
                "Please refresh and try again."
        };

        RefreshData();

        if (_databaseAvailable)
        {
            SetStatus(message, ErrorBrush);
        }

        var owner = Window.GetWindow(this);

        if (owner is not null)
        {
            MessageBox.Show(
                owner,
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        else
        {
            MessageBox.Show(
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void SetStatus(
        string message,
        Brush foreground)
    {
        CategoryStatusText.Text = message;

        CategoryStatusText.Foreground =
            foreground ?? NormalBrush;
    }
}
