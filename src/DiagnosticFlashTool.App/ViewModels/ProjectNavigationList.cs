using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

internal sealed class ProjectNavigationList
{
    private readonly WorkspaceViewModel _workspace;
    private readonly Func<ProjectConfigEntry, ProjectNavigationGroupViewModel> _createGroup;

    internal ProjectNavigationList(WorkspaceViewModel workspace,
        Func<ProjectConfigEntry, ProjectNavigationGroupViewModel> createGroup)
    {
        _workspace = workspace;
        _createGroup = createGroup;
        View = new ListCollectionView(Items);
    }

    internal ObservableCollection<ProjectNavigationGroupViewModel> Items { get; } = [];
    internal ICollectionView View { get; }

    internal void ApplyFilter(string value)
    {
        var filter = value.Trim();
        View.Filter = filter.Length == 0
            ? null
            : item => item is ProjectNavigationGroupViewModel group
                && group.Project.ProjectName?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true;
    }

    internal void SyncProjects()
    {
        foreach (var removed in Items.Where(item => !_workspace.Projects.Contains(item.Project)).ToList())
        {
            Items.Remove(removed);
        }
        for (var index = 0; index < _workspace.Projects.Count; index++)
        {
            var project = _workspace.Projects[index];
            var group = Items.FirstOrDefault(item => ReferenceEquals(item.Project, project));
            if (group is null)
            {
                group = _createGroup(project);
                Items.Insert(index, group);
            }
            else if (Items.IndexOf(group) != index)
            {
                Items.Move(Items.IndexOf(group), index);
            }
        }
    }

    internal void ExpandActiveProjectNavigation()
    {
        if (_workspace.IsProjectWorkspace && Items.FirstOrDefault(
                group => ReferenceEquals(group.Project, _workspace.SelectedProject)) is { } activeGroup)
        {
            activeGroup.IsExpanded = true;
        }
    }

    internal void SyncSelection()
    {
        foreach (var group in Items)
        {
            var selected = _workspace.IsProjectWorkspace && ReferenceEquals(group.Project, _workspace.SelectedProject);
            foreach (var page in group.Pages)
            {
                page.IsSelected = selected && page.Page == _workspace.Navigation.Page;
            }
        }
    }
}
