using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>检查通用工具的 BOOT 流程是否符合内置模板约束。</summary>
/// <remarks>
/// 显式指定模板 ID 后仍须校验固定字段。旧步骤缺少 ID 时可根据固定字段推断模板。
/// </remarks>
public static class BuiltInFlowTemplateValidator
{
    public static IReadOnlyList<FlashFlowIssue> Validate(BootConfig bootConfig)
    {
        ArgumentNullException.ThrowIfNull(bootConfig);

        var issues = new List<FlashFlowIssue>();
        foreach (var step in bootConfig.Flow)
        {
            ValidateStep(step, issues);
        }

        return issues;
    }

    private static void ValidateStep(FlashStepConfig step, List<FlashFlowIssue> issues)
    {
        var template = ResolveDeclaredTemplate(step, issues);
        if (template is not null
            && !BuiltInFlowStepTemplateCatalog.MatchesFixedFields(step, template))
        {
            issues.Add(Error(
                step,
                $"节点内容与模板“{template.Title}”不一致，请按该模板重新添加节点并删除原节点。"));
        }

        if (!string.IsNullOrWhiteSpace(step.AddressingMode)
            && !string.Equals(step.AddressingMode.Trim(), "physical", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(Error(step, "内置节点仅允许物理寻址（physical）。"));
        }

        if (!string.IsNullOrWhiteSpace(step.CrcAlgorithm) && !FlashStepTypes.IsDownload(step.StepType))
        {
            issues.Add(Error(step, "只有下载节点允许配置 crcAlgorithm。"));
        }

        if (template?.AlgorithmUsage != FlowStepTemplateAlgorithmUsage.Security)
        {
            if (!string.IsNullOrWhiteSpace(step.SecurityAlgorithm))
            {
                issues.Add(Error(step, "只有发送 Key 节点允许配置 securityAlgorithm。"));
            }

            if (step.AlgorithmParams.Count > 0)
            {
                issues.Add(Error(step, "只有发送 Key 节点允许配置 algorithmParams。"));
            }
        }

        if (template?.AlgorithmUsage == FlowStepTemplateAlgorithmUsage.CrcVerification)
        {
            var requiredVariable = $"{template.RequiredCrcPrefix}.crc";
            var references = RuntimeParameterExpander.GetReferencedVariables(step.Extend);
            if (!references.Contains(requiredVariable, StringComparer.OrdinalIgnoreCase))
            {
                issues.Add(Error(
                    step,
                    $"CRC 校验例程必须在扩展数据中包含 ${{{requiredVariable}:u16be}} 或 ${{{requiredVariable}:u32be}} 等显式占位符。"));
            }
        }
    }

    private static FlowStepTemplateDefinition? ResolveDeclaredTemplate(
        FlashStepConfig step,
        List<FlashFlowIssue> issues)
    {
        if (!string.IsNullOrWhiteSpace(step.TemplateId))
        {
            var declared = BuiltInFlowStepTemplateCatalog.FindById(step.TemplateId);
            if (declared is null)
            {
                issues.Add(Error(step, $"未知的节点模板 ID“{step.TemplateId}”，请按内置模板重新添加节点并删除原节点。"));
            }

            return declared;
        }

        var inferred = BuiltInFlowStepTemplateCatalog.FindMatchingTemplate(step);
        if (inferred is null)
        {
            issues.Add(Error(step, "节点不属于任何内置模板，当前不允许自定义 UDS 诊断协议。"));
        }

        return inferred;
    }

    private static FlashFlowIssue Error(FlashStepConfig step, string message) =>
        new(FlashFlowIssueKind.Error, step.Id, message);
}
