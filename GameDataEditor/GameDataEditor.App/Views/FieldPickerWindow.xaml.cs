using System.Windows;
using System.Windows.Controls;
using GameDataEditor.App.ViewModels;
using Wpf.Ui.Controls;

namespace GameDataEditor.App.Views;

public partial class FieldPickerWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;

    public string SelectedTableKey { get; private set; } = string.Empty;
    public IReadOnlyList<string> SelectedFields { get; private set; } = Array.Empty<string>();

    public FieldPickerWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;

        var tables = _viewModel.GetTableKeys();
        TableComboBox.ItemsSource = tables;
        if (tables.Count > 0)
            TableComboBox.SelectedIndex = 0;
        else
            HintText.Text = "请先导入 XML 文件，工具才能读取 goods / outfit / outfitstar 等表字段。";
    }

    private void TableComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SelectedTableKey = TableComboBox.SelectedItem as string ?? string.Empty;
        FieldsList.ItemsSource = _viewModel.GetHeadersForTable(SelectedTableKey);
        HintText.Text = string.IsNullOrWhiteSpace(SelectedTableKey) ? "请选择表。" : string.Empty;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        SelectedTableKey = TableComboBox.SelectedItem as string ?? string.Empty;
        SelectedFields = FieldsList.SelectedItems.Cast<string>().ToList();

        if (string.IsNullOrWhiteSpace(SelectedTableKey))
        {
            HintText.Text = "请先选择表。";
            return;
        }

        if (SelectedFields.Count == 0)
        {
            HintText.Text = "请至少选择一个字段。";
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
