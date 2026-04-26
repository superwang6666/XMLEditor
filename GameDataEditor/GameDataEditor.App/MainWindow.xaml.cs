using System.Windows;
using System.Windows.Input;
using GameDataEditor.App.ViewModels;
using Wpf.Ui.Controls;

namespace GameDataEditor.App;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel = new();
    private bool _sidebarExpanded = false;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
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

    private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
    {
        _sidebarExpanded = !_sidebarExpanded;
        SidebarColumn.Width = new System.Windows.GridLength(_sidebarExpanded ? 164 : 60);

        var vis = _sidebarExpanded ? Visibility.Visible : Visibility.Collapsed;
        var alignment = _sidebarExpanded ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        var contentAlignment = _sidebarExpanded ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        var padding = _sidebarExpanded ? new Thickness(10, 0, 0, 0) : new Thickness(0);

        foreach (var (btn, lbl) in new[]
        {
            (BtnImportTemplates, LblImportTemplates),
            (BtnImportExcel,     LblImportExcel),
            (BtnPreview,         LblPreview),
            (BtnExecute,         LblExecute),
            (BtnExport,          LblExport),
        })
        {
            lbl.Visibility = vis;
            btn.HorizontalAlignment = alignment;
            btn.HorizontalContentAlignment = contentAlignment;
            btn.Padding = padding;
            btn.Width = _sidebarExpanded ? double.NaN : 48;
        }
    }
}
