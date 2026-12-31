using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

internal sealed class BootFlowValidator(WorkspaceViewModel workspace)
{
    internal static List<FlashFlowIssue> ValidateInput(IReadOnlyList<FlowStepEditorRow> rows)
    {
        List<FlashFlowIssue> issues = [];
        if (rows.Count == 0)
        {
            issues.Add(new(FlashFlowIssueKind.Error, 0, "流程中未配置节点。"));
        }

        issues.AddRange(rows.GroupBy(row => row.Id)
            .Where(group => group.Count() > 1)
            .Select(group => new FlashFlowIssue(FlashFlowIssueKind.Error, 0, $"流程节点 ID 重复：{group.Key}")));

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Name))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "名称不能为空。"));
            }

            var isDownload = FlashStepTypes.IsDownload(row.StepType);
            if (!isDownload && string.IsNullOrWhiteSpace(row.Service))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "服务不能为空。"));
            }

            if (!string.IsNullOrWhiteSpace(row.Service) && !HexUtil.TryParseByte(row.Service, out _))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "服务必须是单字节十六进制值。"));
            }

            if (!string.IsNullOrWhiteSpace(row.SubService) && !HexUtil.TryParseByte(row.SubService, out _))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "子服务必须是单字节十六进制值。"));
            }
        }

        return issues;
    }

    internal IReadOnlyList<FlashFlowIssue> ValidateAppFlow(
        BootConfig config, ProjectConfigEntry? project,
        out (SeedKeyAlgorithmRegistry Security, CrcAlgorithmRegistry Crc) algorithms)
    {
        var policyIssues = BuiltInFlowTemplateValidator.Validate(config).ToList();
        algorithms = (new(), new());
        // 在项目边界内解析本次用到的配置，未使用的失效 DLL 不应阻止其他流程。
        var entries = ProjectAlgorithm.List(project).ToList();
        foreach (var entry in entries.Where(item => !item.IsBuiltIn))
        {
            var step = config.Flow.FirstOrDefault(row => entry.Matches(row.SecurityAlgorithm, row.CrcAlgorithm));
            if (step is null)
            {
                continue;
            }

            try
            {
                if (entries.Count(entry.SameKey) > 1)
                {
                    throw new ArgumentException("同类算法名称重复，请在算法管理中处理。");
                }
                if (entry.IsCrc)
                {
                    algorithms.Crc.Register(entry.CreateCrc());
                }
                else
                {
                    algorithms.Security.Register(entry.CreateDll(workspace.ProjectConfigPath, out _));
                }
            }
            catch (Exception ex) when (ProjectAlgorithm.IsConfigError(ex))
            {
                policyIssues.Add(new(FlashFlowIssueKind.Error, step.Id,
                    $"项目「{project?.ProjectName}」的算法「{entry.Name}」无效：{ProjectAlgorithm.Describe(ex)}"));
            }
        }

        foreach (var issue in FlashFlowValidator.Validate(config, algorithms.Security, algorithms.Crc))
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
