using DiagnosticFlashTool.App.Utilities;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>当前项目的一个文件位置。移除只清空草稿中的路径。</summary>
public sealed class ProjectFlashConfigFile : ObservableObject
{
    private readonly Action _changed;
    private string _path = string.Empty;

    internal ProjectFlashConfigFile(ProjectFlashConfigViewModel editor, string label, Action changed, bool dll = false)
    {
        Label = label;
        _changed = changed;
        CanRemove = !dll;
        BrowseCommand = editor.Workspace.CreateCommand(() =>
        {
            var dialog = new OpenFileDialog
            {
                Title = $"选择{Label}",
                Filter = dll ? "Seed & Key DLL (*.dll)|*.dll" : "签名文件 (*.bin;*.sig)|*.bin;*.sig|所有文件 (*.*)|*.*",
                CheckFileExists = true
            };
            if (dialog.ShowDialog() == true)
            {
                FilePath = dialog.FileName;
            }
        }, () => editor.CanEdit);
        RemoveCommand = editor.Workspace.CreateCommand(() => FilePath = string.Empty,
            () => editor.CanEdit && CanRemove && HasFile);
    }

    public string Label { get; }
    public bool CanRemove { get; }
    public RelayCommand BrowseCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public string FilePath
    {
        get => _path;
        internal set
        {
            if (SetProperty(ref _path, value))
            {
                OnPropertyChanged(nameof(FileName));
                OnPropertyChanged(nameof(HasFile));
                OnPropertyChanged(nameof(BrowseText));
                RemoveCommand.RaiseCanExecuteChanged();
                _changed();
            }
        }
    }
    public bool HasFile => !string.IsNullOrWhiteSpace(FilePath);
    public string FileName => HasFile ? FilePathDisplayFormatter.GetFileName(FilePath) : "未配置";
    public string BrowseText => HasFile ? "更改文件…" : "选择文件…";
}
