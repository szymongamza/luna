using Avalonia.Controls;
using Luna.Desktop.ViewModels;

namespace Luna.Desktop.Views;

public partial class DiffView : UserControl
{
    public DiffView()
    {
        InitializeComponent();
        FileTree.SelectionChanged += (_, _) =>
        {
            if (FileTree.SelectedItem is FileNode { File: { } file } && DataContext is MainWindowViewModel vm)
            {
                vm.CurrentFile = file;
                Folders.IsExpanded = false;
            }
        };
        Raw.Click += (_, _) =>
        {
            if (Raw.IsChecked == true) ShowText();
            else Editor.Text = "";
        };
        DiffLines.PropertyChanged += (_, args) =>
        {
            if (args.Property == ItemsControl.ItemsSourceProperty && Raw.IsChecked == true) ShowText();
        };
        Editor.TextArea.Caret.PositionChanged += (_, _) =>
        {
            var row = Editor.TextArea.Caret.Line - 1;
            if (Raw.IsChecked == true && DataContext is MainWindowViewModel vm &&
                vm.CurrentFile is { } file && row >= 0 && row < file.Lines.Length)
                vm.SelectedLine = file.Lines[row];
        };
    }

    private void ShowText()
    {
        if (DataContext is MainWindowViewModel vm)
            Editor.Text = string.Join("\n", vm.CurrentFile?.Lines.Select(line => line.Text) ?? []);
    }
}
