using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using GameDataEditor.App.ViewModels;

namespace GameDataEditor.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        _viewModel.PreviewColumns.CollectionChanged += (_, _) => RebuildXmlGridColumns(PreviewGrid, _viewModel.PreviewColumns);
        _viewModel.AddedColumns.CollectionChanged += (_, _) => RebuildXmlGridColumns(AddedGrid, _viewModel.AddedColumns);
        _viewModel.PropertyChanged += ViewModelOnPropertyChanged;
        RebuildXmlGridColumns(PreviewGrid, _viewModel.PreviewColumns);
        RebuildXmlGridColumns(AddedGrid, _viewModel.AddedColumns);
    }

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.PreviewColumns))
            RebuildXmlGridColumns(PreviewGrid, _viewModel.PreviewColumns);
        if (e.PropertyName == nameof(MainViewModel.AddedColumns))
            RebuildXmlGridColumns(AddedGrid, _viewModel.AddedColumns);
    }

    private static void RebuildXmlGridColumns(DataGrid grid, IEnumerable<string> dynamicColumns)
    {
        grid.Columns.Clear();
        grid.Columns.Add(new DataGridTextColumn { Header = "表", Binding = new Binding("SourceTableKey"), Width = 90 });
        grid.Columns.Add(new DataGridTextColumn { Header = "节点", Binding = new Binding("NodeName"), Width = 110 });
        grid.Columns.Add(new DataGridTextColumn { Header = "行号", Binding = new Binding("SourceLineNumber"), Width = 70 });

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
}
