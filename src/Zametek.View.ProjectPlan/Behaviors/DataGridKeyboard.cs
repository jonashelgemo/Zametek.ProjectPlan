using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Linq;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// The keys of a spreadsheet, for each DataGrid of the application. Typing on a cell starts its edit with what
    /// was typed, and Space toggles the check box of a cell. The DataGrid itself already has the arrows, Tab, Enter,
    /// F2 (edit) and Escape (cancel).
    /// </summary>
    public static class DataGridKeyboard
    {
        private static bool s_IsRegistered;

        public static void Register()
        {
            if (s_IsRegistered)
            {
                return;
            }
            s_IsRegistered = true;
            InputElement.TextInputEvent.AddClassHandler<DataGrid>(OnTextInput);
            InputElement.KeyDownEvent.AddClassHandler<DataGrid>(OnKeyDown);
        }

        // A key that arrives from an editor of a cell belongs to that editor.
        private static bool IsFromEditor(RoutedEventArgs e) =>
            e.Source is Visual source
            && (source is TextBox || source.FindAncestorOfType<TextBox>() is not null);

        private static void OnTextInput(DataGrid grid, TextInputEventArgs e)
        {
            if (e.Handled
                || string.IsNullOrEmpty(e.Text)
                || char.IsControl(e.Text[0])
                || IsFromEditor(e)
                || grid.IsReadOnly
                || grid.SelectedItem is null
                || grid.CurrentColumn is not DataGridColumn column
                || column.IsReadOnly
                || column is DataGridTemplateColumn { CellEditingTemplate: null })
            {
                return;
            }

            string text = e.Text;

            void Prepare(object? sender, DataGridPreparingCellForEditEventArgs args)
            {
                grid.PreparingCellForEdit -= Prepare;
                TextBox? box = args.EditingElement as TextBox
                    ?? args.EditingElement.GetLogicalDescendants().OfType<TextBox>().FirstOrDefault();
                if (box is null)
                {
                    return;
                }
                box.Text = text;
                // After the grid has given the editor the focus, which can select its text.
                Dispatcher.UIThread.Post(() =>
                {
                    box.Focus();
                    box.ClearSelection();
                    box.CaretIndex = text.Length;
                }, DispatcherPriority.Input);
            }

            grid.PreparingCellForEdit += Prepare;
            if (grid.BeginEdit(e))
            {
                e.Handled = true;
            }
            else
            {
                grid.PreparingCellForEdit -= Prepare;
            }
        }

        private static void OnKeyDown(DataGrid grid, KeyEventArgs e)
        {
            if (e.Handled
                || e.Key != Key.Space
                || e.KeyModifiers != KeyModifiers.None
                || IsFromEditor(e)
                || grid.SelectedItem is not object item
                || grid.CurrentColumn is not DataGridColumn column)
            {
                return;
            }

            Control? content = column.GetCellContent(item);
            CheckBox? box = content as CheckBox ?? content?.GetLogicalDescendants().OfType<CheckBox>().FirstOrDefault();
            if (box is { IsEffectivelyEnabled: true })
            {
                box.SetCurrentValue(ToggleButton.IsCheckedProperty, box.IsChecked != true);
                e.Handled = true;
            }
        }
    }
}
