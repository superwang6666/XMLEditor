using System.Windows;
using System.Windows.Controls;
using GameDataEditor.App.ViewModels;

namespace GameDataEditor.App.Views;

public partial class OperationPickerWindow : Window
{
    private readonly MainViewModel _viewModel;

    public string TableKey { get; private set; } = string.Empty;
    public string IdField { get; private set; } = string.Empty;
    public string? LoopField { get; private set; }
    public string OperationType { get; private set; } = "Add";
    public string? PatchNameInputKey { get; private set; }

    public OperationPickerWindow(MainViewModel viewModel, string currentMode)
    {
        InitializeComponent();
        _viewModel = viewModel;
        OperationTypeComboBox.Text = string.Equals(currentMode, "Modify", StringComparison.OrdinalIgnoreCase) ? "Modify" : "Add";

        var tables = _viewModel.GetTableKeys();
        TableComboBox.ItemsSource = tables;
        if (tables.Count > 0)
            TableComboBox.SelectedIndex = 0;
        else
            HintText.Text = "请先导入 XML 文件，工具才能读取表字段。";
    }

    private void TableComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var headers = _viewModel.GetHeadersForTable(TableComboBox.SelectedItem as string ?? string.Empty);
        IdFieldComboBox.ItemsSource = headers;
        LoopFieldComboBox.ItemsSource = headers;

        var idField = headers.FirstOrDefault(h => string.Equals(h, "ID", StringComparison.OrdinalIgnoreCase)) ?? headers.FirstOrDefault();
        IdFieldComboBox.Text = idField ?? string.Empty;
        LoopFieldComboBox.Text = string.Empty;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        TableKey = TableComboBox.SelectedItem as string ?? string.Empty;
        IdField = IdFieldComboBox.Text;
        LoopField = string.IsNullOrWhiteSpace(LoopFieldComboBox.Text) ? null : LoopFieldComboBox.Text;
        OperationType = OperationTypeComboBox.Text;
        PatchNameInputKey = string.IsNullOrWhiteSpace(PatchNameInputKeyTextBox.Text) ? null : PatchNameInputKeyTextBox.Text;

        if (string.IsNullOrWhiteSpace(TableKey))
        {
            HintText.Text = "请选择表。";
            return;
        }

        if (string.IsNullOrWhiteSpace(IdField))
        {
            HintText.Text = "请选择 ID 字段。";
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
