using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GameDataEditor.App.ViewModels;
using Wpf.Ui.Controls;

namespace GameDataEditor.App.Views;

public partial class RelationPickerWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;

    public string SourceTable { get; private set; } = string.Empty;
    public string SourceField { get; private set; } = string.Empty;
    public string TargetTable { get; private set; } = string.Empty;
    public IReadOnlyList<string> TargetFields { get; private set; } = Array.Empty<string>();
    public string RuleType { get; private set; } = "Formula";
    public string Expression { get; private set; } = string.Empty;
    public decimal Multiplier { get; private set; } = 1;

    public RelationPickerWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;

        var tables = _viewModel.GetTableKeys();
        SourceTableComboBox.ItemsSource = tables;
        TargetTableComboBox.ItemsSource = tables;
        if (tables.Count > 0)
        {
            SourceTableComboBox.SelectedIndex = 0;
            TargetTableComboBox.SelectedIndex = Math.Min(1, tables.Count - 1);
        }
        else
        {
            HintText.Text = "请先导入 XML 文件，工具才能读取表字段。";
        }
    }

    private void SourceTableComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SourceFieldsList.ItemsSource = _viewModel.GetHeadersForTable(SourceTableComboBox.SelectedItem as string ?? string.Empty);
    }

    private void TargetTableComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        TargetFieldsList.ItemsSource = _viewModel.GetHeadersForTable(TargetTableComboBox.SelectedItem as string ?? string.Empty);
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        SourceTable = SourceTableComboBox.SelectedItem as string ?? string.Empty;
        SourceField = SourceFieldsList.SelectedItem as string ?? string.Empty;
        TargetTable = TargetTableComboBox.SelectedItem as string ?? string.Empty;
        TargetFields = TargetFieldsList.SelectedItems.Cast<string>().ToList();
        RuleType = (RuleTypeComboBox.SelectedItem as ComboBoxItem)?.Content as string ?? RuleTypeComboBox.Text;
        Expression = ExpressionTextBox.Text.Trim();

        if (!decimal.TryParse(MultiplierTextBox.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var multiplier) &&
            !decimal.TryParse(MultiplierTextBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out multiplier))
        {
            HintText.Text = "倍率必须是数字。";
            return;
        }
        Multiplier = multiplier;

        if (string.IsNullOrWhiteSpace(SourceTable) || string.IsNullOrWhiteSpace(TargetTable))
        {
            HintText.Text = "请选择源表和目标表。";
            return;
        }

        if (string.IsNullOrWhiteSpace(SourceField))
        {
            HintText.Text = "请选择一个源字段。";
            return;
        }

        if (TargetFields.Count == 0)
        {
            HintText.Text = "请至少选择一个目标字段。";
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
