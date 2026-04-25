using System.Windows;
using System.Windows.Controls;
using GameDataEditor.App.ViewModels;
using Wpf.Ui.Controls;

namespace GameDataEditor.App.Views;

public partial class OperationPickerWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;

    public string TableKey { get; private set; } = string.Empty;
    public IReadOnlyList<string> IdFields { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> LoopFields { get; private set; } = Array.Empty<string>();
    public string OperationType { get; private set; } = "Add";
    public string? PatchNameInputKey { get; private set; }

    public OperationPickerWindow(MainViewModel viewModel, string currentMode)
    {
        InitializeComponent();
        _viewModel = viewModel;

        OperationTypeList.SelectedIndex = string.Equals(currentMode, "Modify", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        var tables = _viewModel.GetTableKeys();
        TableList.ItemsSource = tables;
        if (tables.Count > 0)
            TableList.SelectedIndex = 0;
        else
            HintText.Text = "请先导入 XML 文件，工具才能读取表字段。";
    }

    private void TableList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var headers = _viewModel.GetHeadersForTable(TableList.SelectedItem as string ?? string.Empty).ToList();
        IdFieldsList.ItemsSource = headers;
        LoopFieldsList.ItemsSource = headers;

        IdFieldsList.SelectedItems.Clear();
        LoopFieldsList.SelectedItems.Clear();

        var idIndex = headers.FindIndex(h => string.Equals(h, "ID", StringComparison.OrdinalIgnoreCase));
        if (idIndex >= 0)
            IdFieldsList.SelectedIndex = idIndex;
        else if (headers.Count > 0)
            IdFieldsList.SelectedIndex = 0;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        TableKey = TableList.SelectedItem as string ?? string.Empty;
        IdFields = IdFieldsList.SelectedItems.Cast<string>().ToList();
        LoopFields = LoopFieldsList.SelectedItems.Cast<string>().ToList();
        OperationType = (OperationTypeList.SelectedItem as ListBoxItem)?.Content?.ToString() ?? "Add";
        PatchNameInputKey = string.IsNullOrWhiteSpace(PatchNameInputKeyTextBox.Text) ? null : PatchNameInputKeyTextBox.Text;

        if (string.IsNullOrWhiteSpace(TableKey))
        {
            HintText.Text = "请选择表。";
            return;
        }

        if (IdFields.Count == 0)
        {
            HintText.Text = "请至少选择一个 ID 字段。";
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
