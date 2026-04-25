using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using GameDataEditor.App.Views;
using GameDataEditor.App.ViewModels;

namespace GameDataEditor.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;

        _viewModel.AddedTableViews.CollectionChanged += (_, _) => RebuildTableTabs(AddedTablesTab, _viewModel.AddedTableViews);
        _viewModel.PreviewTableViews.CollectionChanged += (_, _) => RebuildTableTabs(PreviewTablesTab, _viewModel.PreviewTableViews);
        RebuildTableTabs(AddedTablesTab, _viewModel.AddedTableViews);
        RebuildTableTabs(PreviewTablesTab, _viewModel.PreviewTableViews);
    }

    private static void RebuildTableTabs(TabControl tabControl, IEnumerable<TableRowsDisplay> tableViews)
    {
        tabControl.Items.Clear();

        foreach (var tableView in tableViews)
        {
            var grid = new DataGrid
            {
                ItemsSource = tableView.Rows,
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                EnableRowVirtualization = true,
                EnableColumnVirtualization = true
            };

            RebuildXmlGridColumns(grid, tableView.Columns);
            tabControl.Items.Add(new TabItem
            {
                Header = tableView.Title,
                Content = grid
            });
        }

        if (tabControl.Items.Count == 0)
        {
            tabControl.Items.Add(new TabItem
            {
                Header = "暂无数据",
                Content = new TextBlock
                {
                    Text = "导入 XML 或预览任务后，这里会按表显示数据。",
                    Margin = new Thickness(16),
                    Foreground = System.Windows.Media.Brushes.Gray
                }
            });
        }
    }

    private static void RebuildXmlGridColumns(DataGrid grid, IEnumerable<string> dynamicColumns)
    {
        grid.Columns.Clear();
        grid.Columns.Add(new DataGridTextColumn { Header = "表", Binding = new Binding("SourceTableKey"), Width = 90 });
        grid.Columns.Add(new DataGridTextColumn { Header = "节点", Binding = new Binding("NodeName"), Width = 110 });
        grid.Columns.Add(new DataGridTextColumn { Header = "来源行", Binding = new Binding("SourceLineNumber"), Width = 70 });

        foreach (var column in dynamicColumns.Where(c => !string.IsNullOrWhiteSpace(c)))
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = column,
                Binding = new Binding($"Fields[{column}]"),
                Width = new DataGridLength(120)
            });
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            _viewModel.LoadXmlFiles(files.Where(f =>
                string.Equals(System.IO.Path.GetExtension(f), ".xml", StringComparison.OrdinalIgnoreCase)));
        }
    }

    private void PickDefaultFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(_viewModel) { Owner = this };
        if (dialog.ShowDialog() == true)
            _viewModel.AddDefaultValueFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickLockedFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(_viewModel) { Owner = this };
        if (dialog.ShowDialog() == true)
            _viewModel.AddLockedFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickExcelMappingFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(_viewModel) { Owner = this };
        if (dialog.ShowDialog() == true)
            _viewModel.AddExcelMappingFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickIdRuleFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(_viewModel) { Owner = this };
        if (dialog.ShowDialog() == true)
            _viewModel.AddIdRuleFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickRelation_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new RelationPickerWindow(_viewModel) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.AddRelations(
                dialog.SourceTable,
                dialog.SourceField,
                dialog.TargetTable,
                dialog.TargetFields,
                dialog.RuleType,
                dialog.Multiplier);
        }
    }

    private void PickOperation_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OperationPickerWindow(_viewModel, _viewModel.CurrentMode) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.AddOperationFromFields(
                dialog.TableKey,
                dialog.IdFields,
                dialog.LoopFields,
                dialog.OperationType,
                dialog.PatchNameInputKey);
        }
    }
}
