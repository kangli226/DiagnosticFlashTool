using System.IO;
using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Security;

namespace DiagnosticFlashTool.App.ViewModels;

internal sealed class BootFlowValidator(WorkspaceViewModel workspace)
{

    internal IReadOnlyList<FlashFlowIssue> ValidateAppFlow(
        BootConfig config, ProjectConfigEntry? project, out SeedKeyAlgorithmRegistry algorithms)
    {
        var policyIssues = BuiltInFlowTemplateValidator.Validate(config).ToList();
        // 同名算法可以来自不同项目的 DLL。本次校验和执行共用刚解析的注册表。
        algorithms = new SeedKeyAlgorithmRegistry();
        if (project?.SeedKeyDll is { } dllConfig)
        {
            try
            {
                algorithms.Register(DllSeedKeyAlgorithm.FromProjectConfig(dllConfig, workspace.ProjectConfigPath));
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException
                or FormatException or OverflowException)
            {
                var reason = ex is FileNotFoundException missing ? $"找不到文件 {missing.FileName}" : ex.Message;
                policyIssues.Add(new(FlashFlowIssueKind.Error, 0,
                    $"项目「{project.ProjectName}」的 Seed&Key DLL 配置无效：{reason}"));
            }
        }

        foreach (var issue in FlashFlowValidator.Validate(config, algorithms))
        {
            if (!IsCoveredByTemplatePolicy(issue, policyIssues))
            {
                policyIssues.Add(issue);
            }
        }

        return policyIssues;
    }

    private static bool IsCoveredByTemplatePolicy(
        FlashFlowIssue executionIssue,
        IReadOnlyList<FlashFlowIssue> policyIssues)
    {
        ReadOnlySpan<string> constraintNames = ["crcAlgorithm", "securityAlgorithm", "algorithmParams"];
        foreach (var constraintName in constraintNames)
        {
            if (executionIssue.Message.Contains(constraintName, StringComparison.OrdinalIgnoreCase)
                && policyIssues.Any(policyIssue =>
                    policyIssue.StepId == executionIssue.StepId
                    && policyIssue.Message.Contains(constraintName, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }
}
