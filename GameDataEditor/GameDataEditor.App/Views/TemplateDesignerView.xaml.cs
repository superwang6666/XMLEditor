using System.Windows;
using System.Windows.Controls;
using GameDataEditor.App.ViewModels;

namespace GameDataEditor.App.Views;

public partial class TemplateDesignerView : UserControl
{
    public TemplateDesignerView() => InitializeComponent();

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    private void PickDefaultFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(ViewModel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
            ViewModel.AddDefaultValueFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickLockedFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(ViewModel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
            ViewModel.AddLockedFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickExcelMappingFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(ViewModel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
            ViewModel.AddExcelMappingFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickIdRuleFields_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FieldPickerWindow(ViewModel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
            ViewModel.AddIdRuleFields(dialog.SelectedTableKey, dialog.SelectedFields);
    }

    private void PickRelation_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new RelationPickerWindow(ViewModel) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ViewModel.AddRelations(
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
        var dialog = new OperationPickerWindow(ViewModel, ViewModel.CurrentMode.ToString()) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            ViewModel.AddOperationFromFields(
                dialog.TableKey,
                dialog.IdFields,
                dialog.LoopFields,
                dialog.OperationType,
                dialog.PatchNameInputKey);
        }
    }
}
