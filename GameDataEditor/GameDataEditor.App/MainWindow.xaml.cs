using System.Windows;
using System.Windows.Input;
using GameDataEditor.App.ViewModels;
using Wpf.Ui.Controls;

namespace GameDataEditor.App;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel = new();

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
}
