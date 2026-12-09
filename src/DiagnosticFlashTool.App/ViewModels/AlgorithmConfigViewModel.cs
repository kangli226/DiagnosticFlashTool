using System.Collections.ObjectModel;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class AlgorithmConfigViewModel : ObservableObject
{
    private readonly WorkspaceViewModel _workspace;

    internal AlgorithmConfigViewModel(WorkspaceViewModel workspace)
    {
        _workspace = workspace;
        _workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(WorkspaceViewModel.ScriptRootText) or nameof(WorkspaceViewModel.AlgorithmCatalogText))
            {
                OnPropertyChanged(args.PropertyName);
            }
        };
    }

    public ObservableCollection<AlgorithmConfigRow> AlgorithmRows => _workspace.AlgorithmRows;
    public string AlgorithmCatalogText => _workspace.AlgorithmCatalogText;
    public string ScriptRootText => _workspace.ScriptRootText;
}
