using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using SIMS.Application.Inventory;

namespace SIMS.Desktop.Views;

public sealed class InventoryOperationsView : UserControl
{
    private readonly IInventoryOperations _service;
    private readonly string _page;
    private readonly DataGrid _grid = new() { IsReadOnly=true, AutoGenerateColumns=true, CanUserAddRows=false,
        CanUserDeleteRows=false, AlternatingRowBackground=new SolidColorBrush(Color.FromRgb(248,250,252)),
        RowHeight=36, HeadersVisibility=DataGridHeadersVisibility.Column, HorizontalGridLinesBrush=Brushes.Gainsboro,
        GridLinesVisibility=DataGridGridLinesVisibility.Horizontal, Background=Brushes.White, BorderThickness=new Thickness(0) };
    private readonly ComboBox _product=new() { Width=280, DisplayMemberPath="Label" };
    private readonly ComboBox _supplier=new() { Width=200, DisplayMemberPath="Label" };
    private readonly TextBox _customer=new() { Width=180 };
    private readonly TextBox _quantity=new() { Width=95, Text="1" };
    private readonly TextBox _price=new() { Width=120 };
    private readonly DatePicker _date=new() { Width=135, SelectedDate=DateTime.Today };
    private readonly TextBlock _status=new() { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,10,0,10) };
    private readonly TextBlock _summary=new() { FontSize=15, Margin=new Thickness(0,8,0,12), TextWrapping=TextWrapping.Wrap };
    private readonly Button _save=Action("Post transaction");
    private bool _purchase => _page=="Purchases";
    private bool _entry => _purchase || _page=="Sales";
    public InventoryOperationsView(IInventoryOperations service,string page)
    {
        _service=service; _page=page;
        var root=new DockPanel { Margin=new Thickness(24), LastChildFill=true };
        var top=new StackPanel();
        DockPanel.SetDock(top,Dock.Top); root.Children.Add(top);
        top.Children.Add(new TextBlock { Text=page, FontSize=26, FontWeight=FontWeights.SemiBold,
            Foreground=new SolidColorBrush(Color.FromRgb(15,23,42)) });
        top.Children.Add(new TextBlock { Text=page switch {
            "Purchases"=>"Receive inventory from an active supplier.",
            "Sales"=>"Record a sale and automatically deduct available stock.",
            "Stock Movements"=>"Trace every stock-in and stock-out transaction.",
            "Low-Stock Alerts"=>"Active products at or below their reorder level.",
            "Reports"=>"Current inventory value and historical purchase and sales totals.",
            _=>"Create a verified backup of the database."
        }, Foreground=Brushes.SlateGray, Margin=new Thickness(0,5,0,10), TextWrapping=TextWrapping.Wrap });
        var toolbar=new WrapPanel(); top.Children.Add(toolbar);
        var refresh=Action("Refresh"); refresh.Click+=(_,_)=>RefreshData(); toolbar.Children.Add(refresh);
        if(page=="Settings")
        {
            var backup=Action("Backup database"); backup.Click+=(_,_)=>Backup(); toolbar.Children.Add(backup);
        }
        else
        {
            var export=Action("Export CSV"); export.Click+=(_,_)=>Export(); toolbar.Children.Add(export);
        }
        if(_entry)
        {
            var form=new WrapPanel { Margin=new Thickness(0,10,0,6) }; top.Children.Add(form);
            Field(form,"Product",_product); Field(form,_purchase?"Supplier":"Customer (optional)",_purchase?(Control)_supplier:_customer);
            Field(form,"Quantity",_quantity); Field(form,"Unit price",_price); Field(form,"Business date",_date);
            _save.Margin=new Thickness(0,21,8,8); form.Children.Add(_save); _save.Click+=(_,_)=>Post();
            _product.SelectionChanged+=(_,_)=> { if(_product.SelectedItem is InventoryProduct p)
                _price.Text=((_purchase?p.CostMinor:p.PriceMinor)/100m).ToString("0.00",CultureInfo.CurrentCulture); };
        }
        top.Children.Add(_summary); top.Children.Add(_status);
        if(page!="Settings") root.Children.Add(_grid);
        Content=root;
        RefreshData();
    }
    private static Button Action(string text)=>new() { Content=text, Padding=new Thickness(14,8,14,8),
        Margin=new Thickness(0,0,8,8), Background=new SolidColorBrush(Color.FromRgb(37,99,235)),
        Foreground=Brushes.White, BorderThickness=new Thickness(0), MinHeight=34 };
    private static void Field(Panel parent,string name,Control control)
    {
        var panel=new StackPanel { Margin=new Thickness(0,0,12,8) };
        panel.Children.Add(new TextBlock { Text=name, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,5) });
        control.Height=35; panel.Children.Add(control); parent.Children.Add(panel);
    }
    private void Status(string message,bool error=false)
    { _status.Text=message; _status.Foreground=error?Brushes.Firebrick:Brushes.SeaGreen; }
    public void RefreshData()
    {
        try
        {
            if(_entry)
            {
                var productId=(_product.SelectedItem as InventoryProduct)?.Id;
                var supplierId=(_supplier.SelectedItem as InventorySupplier)?.Id;
                var products=_service.Products(); _product.ItemsSource=products;
                _product.SelectedItem=products.FirstOrDefault(p=>p.Id==productId);
                if(_purchase) { var suppliers=_service.Suppliers(); _supplier.ItemsSource=suppliers;
                    _supplier.SelectedItem=suppliers.FirstOrDefault(s=>s.Id==supplierId); }
                var rows=_service.Entries(_purchase); _grid.ItemsSource=rows;
                _summary.Text=$"{rows.Count:N0} item records   |   Total: {rows.Sum(r=>r.Total):N2}";
                _save.IsEnabled=products.Count>0 && (!_purchase || _supplier.Items.Count>0);
            }
            else if(_page=="Stock Movements")
            {
                var rows=_service.Movements(); _grid.ItemsSource=rows;
                _summary.Text=$"{rows.Count:N0} movements   |   In: {rows.Where(r=>r.Direction=="IN").Sum(r=>r.Quantity):N0}   |   Out: {rows.Where(r=>r.Direction=="OUT").Sum(r=>r.Quantity):N0}";
            }
            else if(_page=="Settings")
            {
                _= _service.Report(false); _summary.Text="Database connection available. Choose a new backup file.";
            }
            else
            {
                var rows=_service.Report(_page=="Low-Stock Alerts"); _grid.ItemsSource=rows;
                _summary.Text=$"{rows.Count:N0} products   |   Stock: {rows.Sum(r=>r.Stock):N0}   |   Estimated stock value: {rows.Sum(r=>r.StockValue):N2}";
            }
            Status("Updated "+DateTime.Now.ToString("HH:mm:ss"));
        }
        catch(Exception ex)
        { _grid.ItemsSource=null; _save.IsEnabled=false; _summary.Text="Data unavailable"; Status(ex.Message,true); }
    }
    private void Post()
    {
        try
        {
            if(_product.SelectedItem is not InventoryProduct p) throw new ArgumentException("Select a product.");
            if(!long.TryParse(_quantity.Text,out long quantity)) throw new ArgumentException("Enter a whole-number quantity.");
            if(!decimal.TryParse(_price.Text,NumberStyles.Number,CultureInfo.CurrentCulture,out decimal price) ||
                price<0 || price*100m!=decimal.Truncate(price*100m))
                throw new ArgumentException("Enter a non-negative price with at most two decimal places.");
            long minor=checked((long)(price*100m));
            if(_date.SelectedDate is not DateTime date) throw new ArgumentException("Select a date.");
            if(_purchase && _supplier.SelectedItem is not InventorySupplier) throw new ArgumentException("Select a supplier.");
            if(MessageBox.Show($"Post {quantity:N0} x {p.Name} at {price:N2}? This creates a permanent transaction.",
                "Confirm transaction",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes) return;
            string reference=_purchase
                ?_service.PostPurchase(((InventorySupplier)_supplier.SelectedItem).Id,p.Id,quantity,minor,DateOnly.FromDateTime(date))
                :_service.PostSale(_customer.Text,p.Id,quantity,minor,DateOnly.FromDateTime(date));
            RefreshData(); Status("Saved: "+reference+" (refresh Dashboard to view totals).");
        }
        catch(Exception ex) { Status(ex.Message,true); }
    }
    private static string Csv(object? value)
    {
        string text=Convert.ToString(value,CultureInfo.InvariantCulture)??"";
        if(value is string && text.Length>0 && "=+-@\t\r\n".Contains(text[0])) text="'"+text;
        return "\""+text.Replace("\"","\"\"")+"\"";
    }
    private void Export()
    {
        try
        {
            IEnumerable? items=_grid.ItemsSource; var rows=items?.Cast<object>().ToList();
            if(rows is null || rows.Count==0) { Status("No records to export.",true); return; }
            var dialog=new SaveFileDialog { FileName=_page.Replace(" ","-")+".csv", Filter="CSV file|*.csv", AddExtension=true, OverwritePrompt=true };
            if(dialog.ShowDialog()!=true) return;
            if(!dialog.FileName.EndsWith(".csv",StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose a CSV file.");
            var props=rows[0].GetType().GetProperties();
            var lines=new List<string> { string.Join(",",props.Select(p=>Csv(p.Name))) };
            lines.AddRange(rows.Select(row=>string.Join(",",props.Select(p=>Csv(p.GetValue(row))))));
            File.WriteAllLines(dialog.FileName,lines,new UTF8Encoding(true));
            Status("CSV exported: "+dialog.FileName);
        }
        catch(Exception ex) { Status(ex.Message,true); }
    }
    private void Backup()
    {
        try
        {
            var dialog=new SaveFileDialog { FileName="SIMS_Backup_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".db",
                Filter="SQLite database|*.db", AddExtension=true, OverwritePrompt=true };
            if(dialog.ShowDialog()!=true) return;
            _service.Backup(dialog.FileName); Status("Verified database backup created.");
        }
        catch(Exception ex) { Status(ex.Message,true); }
    }
}
