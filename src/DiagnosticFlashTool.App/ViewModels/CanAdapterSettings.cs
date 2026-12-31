using System.Collections.ObjectModel;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Infrastructure.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

internal sealed class CanAdapterSettings
{
    internal const string AutoBaudRateModeText = "自动搜索";
    private const string FixedBaudRateModeText = "指定波特率";
    internal const string ProjectBaudRateModeText = "跟随项目";

    // 工作区通过 SetProperty 更新字段并通知绑定，加载设置时直接恢复字段，避免逐项回写。
    internal string SelectedDeviceType = "Mock";
    internal string SelectedBaudRate = "500K";
    internal string SelectedBaudRateMode = AutoBaudRateModeText;
    internal string SelectedCanFdDataBaudRate = "2M";
    internal bool UseBitRateSwitch = true;
    internal CanDeviceInfo? DetectedCanDeviceInfo;
    internal string SelectedCanChannel = "0";

    internal ObservableCollection<string> DeviceTypes { get; } = ["Mock", "ZLGCAN"];
    internal ObservableCollection<string> BaudRates { get; } = ["250K", "500K", "1000K"];
    internal ObservableCollection<string> BaudRateModes { get; } = [AutoBaudRateModeText, FixedBaudRateModeText, ProjectBaudRateModeText];
    internal ObservableCollection<string> CanChannels { get; } = ["0", "1"];

    internal bool IsFixedBaudRate => SelectedBaudRateMode == FixedBaudRateModeText;

    // 保留旧配置或项目带入的非预置值，不向自动搜索的候选列表追加本机选项。
    internal IEnumerable<string> SettingsBaudRates => BaudRates.Contains(SelectedBaudRate)
        ? BaudRates : BaudRates.Append(SelectedBaudRate);

    internal string DetectedDeviceText => DetectedCanDeviceInfo is null
        ? "未识别"
        : string.IsNullOrWhiteSpace(DetectedCanDeviceInfo.SerialNumber)
            ? $"{DetectedCanDeviceInfo.Model} / {DetectedCanDeviceInfo.ChannelCount} 通道"
            : $"{DetectedCanDeviceInfo.Model} / S/N {DetectedCanDeviceInfo.SerialNumber} / {DetectedCanDeviceInfo.ChannelCount} 通道";

    internal string CanFdCapabilityText => DetectedCanDeviceInfo is null
        ? "检测设备后显示能力"
        : DetectedCanDeviceInfo.SupportsCanFd ? "支持 CAN FD" : "仅支持经典 CAN";

    internal void ApplyBaudRateMode(AppSettingsSnapshot settings)
    {
        SelectedBaudRateMode = string.IsNullOrWhiteSpace(settings.BaudRateSelectionMode)
            ? settings.AutoSearchBaudRate is false ? FixedBaudRateModeText : AutoBaudRateModeText
            : ToBaudRateModeText(BaudRateSelectionModeExtensions.Parse(settings.BaudRateSelectionMode));
    }

    internal void ApplyDeviceSettings(AppSettingsSnapshot settings)
    {
        SelectedDeviceType = NormalizeDeviceType(settings.SelectedDeviceType);
        if (!string.IsNullOrWhiteSpace(settings.SelectedBaudRate))
        {
            SelectedBaudRate = settings.SelectedBaudRate;
        }
        if (!string.IsNullOrWhiteSpace(settings.SelectedCanChannel))
        {
            SelectedCanChannel = settings.SelectedCanChannel;
        }
        if (!string.IsNullOrWhiteSpace(settings.CanFdDataBaudRate))
        {
            SelectedCanFdDataBaudRate = settings.CanFdDataBaudRate;
        }
        UseBitRateSwitch = settings.UseBitRateSwitch ?? true;
    }

    private static string NormalizeDeviceType(string? deviceType) =>
        string.Equals(deviceType?.Trim(), "ZLG USBCAN-2A (4)", StringComparison.OrdinalIgnoreCase)
            ? "ZLGCAN"
            : string.IsNullOrWhiteSpace(deviceType) ? "Mock" : deviceType.Trim();

    internal BaudRateSelectionMode GetBaudRateSelectionMode() => SelectedBaudRateMode switch
    {
        FixedBaudRateModeText => BaudRateSelectionMode.Fixed,
        ProjectBaudRateModeText => BaudRateSelectionMode.Project,
        _ => BaudRateSelectionMode.Auto
    };

    private static string ToBaudRateModeText(BaudRateSelectionMode mode) => mode switch
    {
        BaudRateSelectionMode.Fixed => FixedBaudRateModeText,
        BaudRateSelectionMode.Project => ProjectBaudRateModeText,
        _ => AutoBaudRateModeText
    };

    internal string ResetCanChannels(uint channelCount)
    {
        var count = Math.Clamp((int)channelCount, 1, 16);
        var selected = int.TryParse(SelectedCanChannel, out var parsed) ? parsed : 0;
        CanChannels.Clear();
        for (var channel = 0; channel < count; channel++)
        {
            CanChannels.Add(channel.ToString());
        }

        return Math.Clamp(selected, 0, count - 1).ToString();
    }
}
