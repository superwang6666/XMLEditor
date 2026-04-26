using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using GameDataEditor.App.ViewModels;

namespace GameDataEditor.App.Views;

public partial class WorkbenchView : UserControl
{
    private MainViewModel? _viewModel;

    public WorkbenchView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => AttachViewModel(DataContext as MainViewModel);
    }

    private void AttachViewModel(MainViewModel? viewModel)
    {
        if (_viewModel is not null)
        {
            _viewModel.Added.TableViews.CollectionChanged -= TableViewsChanged;
            _viewModel.Preview.TableViews.CollectionChanged -= TableViewsChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is null)
            return;

        _viewModel.Added.TableViews.CollectionChanged += TableViewsChanged;
        _viewModel.Preview.TableViews.CollectionChanged += TableViewsChanged;
        RebuildTableTabs(AddedTablesTab, _viewModel.Added.TableViews);
        RebuildTableTabs(PreviewTablesTab, _viewModel.Preview.TableViews);
    }

    private void TableViewsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_viewModel is null)
            return;

        RebuildTableTabs(AddedTablesTab, _viewModel.Added.TableViews);
        RebuildTableTabs(PreviewTablesTab, _viewModel.Preview.TableViews);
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
            tabControl.Items.Add(new TabItem { Header = tableView.Title, Content = grid });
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

    // 固定前缀列（表/节点/来源行）+ 动态 XML 字段列。如需在其他地方复用，请提取为静态工具方法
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

    private void CopyPatch_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(PatchPreviewTextBox.Text ?? string.Empty);
    }

    private void CopyAddedRows_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
            Clipboard.SetText(_viewModel.BuildAddedRowsText());
    }
}
