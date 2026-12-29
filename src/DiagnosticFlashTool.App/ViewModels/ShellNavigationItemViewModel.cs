using DiagnosticFlashTool.UI.Controls;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>表示 Shell 中一个可选的页面入口。</summary>
/// <remarks>
/// 项目入口带有对应的项目。导航被任务状态或未保存提示阻止时，可刷新选中状态以恢复绑定。
/// </remarks>
public sealed class ShellNavigationItemViewModel : ObservableObject
{
    private bool _isSelected;
    private bool _isVisible = true;

    internal ShellNavigationItemViewModel(
        string title, FluentIconKind icon, ShellPage page, int pageIndex, ProjectConfigEntry? project, RelayCommand navigate)
    {
        Title = title;
        Icon = icon;
        Page = page;
        PageIndex = pageIndex;
        Project = project;
        NavigateCommand = navigate;
        NavigateCommand.CanExecuteChanged += (_, _) => OnPropertyChanged(nameof(CanNavigate));
    }

    public string Title { get; }
    public FluentIconKind Icon { get; }
    public ShellPage Page { get; }
    public int PageIndex { get; }
    public ProjectConfigEntry? Project { get; }
    public RelayCommand NavigateCommand { get; }
    public bool CanNavigate => NavigateCommand.CanExecute(null);

    public bool IsSelected
    {
        get => _isSelected;
        internal set
        {
            _isSelected = value;
            // 导航被忙碌状态或未保存提示拦截时，也要恢复 RadioButton 的选择状态。
            OnPropertyChanged();
        }
    }

    public bool IsVisible
    {
        get => _isVisible;
        internal set => SetProperty(ref _isVisible, value);
    }
}

/// <summary>工具分组仅在当前角色有可访问的页面时显示。</summary>
public sealed class ShellNavigationGroupViewModel : ObservableObject
{
    private bool _isVisible;

    internal ShellNavigationGroupViewModel(string title, IReadOnlyList<ShellNavigationItemViewModel> pages)
    {
        Title = title;
        Pages = pages;
        RefreshVisibility();
    }

    public string Title { get; }
    public IReadOnlyList<ShellNavigationItemViewModel> Pages { get; }

    public bool IsVisible => _isVisible;

    internal void RefreshVisibility() => SetProperty(ref _isVisible, Pages.Any(page => page.IsVisible), nameof(IsVisible));
}

/// <summary>将一个项目的工作区页面组织为侧栏分组。</summary>
/// <remarks>
/// 分组单独保存展开状态，页面选择由各入口自身维护。
/// </remarks>
public sealed class ProjectNavigationGroupViewModel : ObservableObject
{
    private bool _isExpanded;

    internal ProjectNavigationGroupViewModel(ProjectConfigEntry project, IReadOnlyList<ShellNavigationItemViewModel> pages)
    {
        Project = project;
        Pages = pages;
        OpenCommand = Pages.First(page => page.Page == ShellPage.ProjectFirmwareFlash).NavigateCommand;
        foreach (var page in Pages)
        {
            page.IsVisible = false;
        }
    }

    public ProjectConfigEntry Project { get; }
    public IReadOnlyList<ShellNavigationItemViewModel> Pages { get; }
    public RelayCommand OpenCommand { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                foreach (var page in Pages)
                {
                    page.IsVisible = value;
                }
            }
        }
    }
}
