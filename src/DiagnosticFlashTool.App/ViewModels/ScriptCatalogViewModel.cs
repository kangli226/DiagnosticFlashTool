using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using DiagnosticFlashTool.Core.Algorithms;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class ScriptCatalogViewModel : ObservableObject
{
    private const string All = "全部";
    private readonly WorkspaceViewModel _workspace;
    private AlgorithmListItem[] _catalog = [];
    private string _selectedGroup = All;
    private string _searchText = string.Empty;
    private string _feedback = string.Empty;
    private DiagnosticStatusKind _feedbackKind;
    private bool _isWorking;

    internal ScriptCatalogViewModel(WorkspaceViewModel workspace, RelayCommand? returnCommand = null)
    {
        _workspace = workspace;
        ReturnCommand = returnCommand;
        RescanCommand = workspace.CreateAsyncCommand(RescanAsync, CanOperate);
        OpenScriptRootCommand = workspace.CreateCommand(() => OpenDirectory(ScriptRootText), CanOperate);
        CopyScriptRootCommand = workspace.CreateCommand(() => Copy(ScriptRootText, "脚本根目录"), CanOperate);
        workspace.CommandsChanged += RefreshCommands;
        workspace.ConfigurationReplacing += CancelOperations;
        workspace.ConfigurationChanged += RefreshCatalog;
        workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(WorkspaceViewModel.ScriptRootText))
            {
                OnPropertyChanged(nameof(ScriptRootText));
                OnPropertyChanged(nameof(ScriptRootKind));
            }
        };
        RefreshCatalog();
    }

    public ObservableCollection<AlgorithmFilter> Filters { get; } =
        [new(All), new(AlgorithmConfigRow.Security), new(AlgorithmConfigRow.Crc)];
    public ObservableCollection<AlgorithmListItem> AlgorithmRows { get; } = [];
    public string ScriptRootText => _workspace.ScriptRootText;
    public DiagnosticStatusKind ScriptRootKind => Directory.Exists(ScriptRootText)
        ? DiagnosticStatusKind.Neutral : DiagnosticStatusKind.Warning;
    public RelayCommand? ReturnCommand { get; }
    public AsyncRelayCommand RescanCommand { get; }
    public RelayCommand OpenScriptRootCommand { get; }
    public RelayCommand CopyScriptRootCommand { get; }

    public string SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (SetProperty(ref _selectedGroup, value))
            {
                ApplyFilters();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilters();
            }
        }
    }

    public string EmptyText => !string.IsNullOrWhiteSpace(SearchText)
        ? "没有匹配的算法，请更换关键词或切换分类。"
        : "未发现该分类的算法，请检查脚本目录后重新扫描。";

    public string Feedback
    {
        get => _feedback;
        private set => SetProperty(ref _feedback, value);
    }

    public DiagnosticStatusKind FeedbackKind
    {
        get => _feedbackKind;
        private set => SetProperty(ref _feedbackKind, value);
    }

    private void RefreshCatalog()
    {
        // 同名关系取自完整目录，按文件名搜索时也要保留提示。
        var sharedNames = _workspace.AlgorithmRows
            .Where(row => row.Group == AlgorithmConfigRow.Security)
            .GroupBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Any(row => row.IsScript) && group.Any(row => !row.IsScript))
            .Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _catalog = _workspace.AlgorithmRows.Select(row => new AlgorithmListItem(
            row, row.Group == AlgorithmConfigRow.Security && sharedNames.Contains(row.Name),
            _workspace.CreateAsyncCommand(token => TestAsync(row, token), CanOperate),
            _workspace.CreateCommand(() => Copy(row.Name, "算法名称"), CanOperate),
            row.IsScript ? _workspace.CreateCommand(() => OpenDirectory(Path.GetDirectoryName(row.Source)!), CanOperate) : null
        )).ToArray();
        Feedback = string.Empty;
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var keyword = SearchText.Trim();
        var matches = _catalog.Where(item =>
            item.Row.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            item.Row.IsScript && Path.GetFileName(item.Row.Source).Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        foreach (var filter in Filters)
        {
            filter.Count = filter.Name == All ? matches.Length : matches.Count(item => item.Row.Group == filter.Name);
            filter.Kind = filter.Name == SelectedGroup ? null : DiagnosticStatusKind.Neutral;
        }

        AlgorithmRows.Clear();
        foreach (var item in matches)
        {
            if (SelectedGroup == All || item.Row.Group == SelectedGroup)
            {
                AlgorithmRows.Add(item);
            }
        }
        OnPropertyChanged(nameof(EmptyText));
    }

    private bool CanOperate() => _workspace.CanManageProjects && !_isWorking;

    private void RefreshCommands()
    {
        RescanCommand.RaiseCanExecuteChanged();
        OpenScriptRootCommand.RaiseCanExecuteChanged();
        CopyScriptRootCommand.RaiseCanExecuteChanged();
        foreach (var item in _catalog)
        {
            item.TestCommand.RaiseCanExecuteChanged();
            item.CopyNameCommand.RaiseCanExecuteChanged();
            item.OpenDirectoryCommand?.RaiseCanExecuteChanged();
        }
    }

    private void CancelOperations()
    {
        RescanCommand.Cancel();
        foreach (var item in _catalog)
        {
            item.TestCommand.Cancel();
        }
    }

    internal Task CloseAsync() => Task.WhenAll(_catalog.Select(item => item.TestCommand.CancelAndWaitAsync())
        .Append(RescanCommand.CancelAndWaitAsync()));

    private async Task RescanAsync(CancellationToken cancellationToken)
    {
        BeginOperation("正在扫描脚本目录…");
        try
        {
            await _workspace.RescanAlgorithmsAsync(cancellationToken);
            SetFeedback(_workspace.AlgorithmCatalogText, DiagnosticStatusKind.Success);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetFeedback("扫描失败，已保留原清单。请检查脚本目录和访问权限。", DiagnosticStatusKind.Error);
        }
        finally
        {
            OnPropertyChanged(nameof(ScriptRootKind));
            EndOperation(cancellationToken);
        }
    }

    private async Task TestAsync(AlgorithmConfigRow row, CancellationToken cancellationToken)
    {
        if (!row.IsScript)
        {
            var registered = new SeedKeyAlgorithmRegistry().IsRegistered(row.Name);
            SetFeedback(registered ? $"内置算法已注册　{row.Name}" : $"内置算法未注册　{row.Name}",
                registered ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Error);
            return;
        }

        BeginOperation("正在检查脚本文件…");
        try
        {
            // 目录发现不代表脚本已接入运行时。这里只检查文件，不加载或执行脚本。
            var hasContent = await Task.Run(() =>
            {
                using var stream = File.OpenRead(row.Source);
                return stream.ReadByte() >= 0;
            }, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            SetFeedback(hasContent ? $"脚本可读，未执行　{row.DisplaySource}" : $"脚本为空，请检查文件　{row.DisplaySource}",
                hasContent ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetFeedback($"无法读取脚本，请检查权限或重新扫描　{row.DisplaySource}", DiagnosticStatusKind.Error);
        }
        finally
        {
            EndOperation(cancellationToken);
        }
    }

    private void OpenDirectory(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                OnPropertyChanged(nameof(ScriptRootKind));
                SetFeedback("目录不存在或无法访问，请检查路径后重新扫描。", DiagnosticStatusKind.Error);
                return;
            }
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { directory }, UseShellExecute = true });
            Feedback = string.Empty;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException)
        {
            SetFeedback("无法打开目录，请检查路径和访问权限。", DiagnosticStatusKind.Error);
        }
    }

    private void Copy(string text, string label)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            SetFeedback($"已复制{label}", DiagnosticStatusKind.Success);
        }
        catch (ExternalException)
        {
            SetFeedback("无法写入剪贴板，请稍后重试。", DiagnosticStatusKind.Error);
        }
    }

    private void SetFeedback(string text, DiagnosticStatusKind kind)
    {
        FeedbackKind = kind;
        Feedback = text;
    }

    private void BeginOperation(string message)
    {
        _isWorking = true;
        SetFeedback(message, DiagnosticStatusKind.Running);
        RefreshCommands();
    }

    private void EndOperation(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            SetFeedback("操作已取消", DiagnosticStatusKind.Neutral);
        }
        _isWorking = false;
        RefreshCommands();
    }
}

public sealed class AlgorithmFilter(string name) : ObservableObject
{
    private int _count;
    private DiagnosticStatusKind? _kind;
    public string Name => name;
    public DiagnosticStatusKind? Kind
    {
        get => _kind;
        internal set => SetProperty(ref _kind, value);
    }

    public int Count
    {
        get => _count;
        internal set => SetProperty(ref _count, value);
    }
}

public sealed record AlgorithmListItem(AlgorithmConfigRow Row, bool HasSameName, AsyncRelayCommand TestCommand,
    RelayCommand CopyNameCommand, RelayCommand? OpenDirectoryCommand)
{
    public string NameHint => Row.IsScript ? "与内置算法同名，未启用" : "存在同名 Lua 脚本";
    public string TestHint => Row.IsScript ? "检查文件是否可读且非空，不执行 Lua 脚本" : "检查内置算法是否已注册";
}
