using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

public enum ShellPage
{
    ProjectFirmwareFlash,
    DeveloperOptions,
    SystemLog,
    ProjectConfig,
    FlowConfig,
    AlgorithmConfig,
    SystemSettings,
    ProjectFlashConfig
}

internal sealed record ShellNavigationState(ShellPage Page, bool IsProjectWorkspace, ProjectConfigEntry? Project);
