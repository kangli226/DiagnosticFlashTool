using System.Globalization;
using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Util;
using DiagnosticFlashTool.SeedKey;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class AlgorithmEditorViewModel : ObservableObject
{
    private readonly AlgorithmItemViewModel? _original;
    private readonly bool _copy;

    internal AlgorithmEditorViewModel(AlgorithmItemViewModel? original, ProjectAlgorithm? copy, bool defaultCrc)
    {
        _original = original;
        _copy = copy is not null;
        var item = copy ?? original?.Entry;
        Name = item?.Name ?? "";
        TypeIndex = (item?.IsCrc ?? defaultCrc) ? 1 : 0;
        if (item?.Dll is { } dll)
        {
            DllPath = dll.DllPath ?? "";
            EntryPoint = dll.EntryPoint ?? "";
            CallingConvention = dll.CallingConvention?.Trim().ToLowerInvariant() ?? "";
            try
            {
                SecurityLevel = SeedKeyDllOptions.ParseSecurityLevel(dll.SecurityLevel).ToString("X2");
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                SecurityLevel = "";
            }
            Timeout = dll.TimeoutMs.ToString(CultureInfo.InvariantCulture);
            Variant = dll.Variant ?? "";
            Options = dll.Options ?? "";
            Remark = dll.Remark ?? "";
        }
        if (item?.Crc is { } crc)
        {
            WidthBits = crc.WidthBits;
            Polynomial = WithoutPrefix(crc.Polynomial);
            InitialValue = WithoutPrefix(crc.InitialValue);
            XorOut = WithoutPrefix(crc.XorOut);
            ReflectInput = crc.ReflectInput;
            ReflectOutput = crc.ReflectOutput;
            Remark = crc.Remark ?? "";
        }

        IsDirty = _copy;
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not (nameof(Sample) or nameof(Expected)))
            {
                IsDirty = true;
            }
        };
    }

    internal bool IsDirty { get; private set; }
    internal AlgorithmItemViewModel? Original => _original;
    public string Title => IsBuiltIn ? "查看内置算法" : _copy ? "复制算法" : _original is null ? "新增算法" : "编辑算法";
    public bool CanChangeType => _original is null && !_copy;
    public bool IsBuiltIn => _original?.Entry.IsBuiltIn == true;
    public bool Editable => !IsBuiltIn;
    public bool CanRename => Editable && (_original is null || _original.CanDelete);
    public bool IsCrc => TypeIndex == 1;
    public bool ShowDll => Editable && !IsCrc;
    public bool ShowCrc => Editable && IsCrc;
    public bool CanCheck => Editable || IsCrc;
    public string CheckLabel => IsCrc ? "计算验证" : "检查配置";
    public string Source => IsBuiltIn ? "内置" : IsCrc ? "自定义参数" : "外部 DLL";
    public string Help => IsBuiltIn
        ? Name switch
        {
            Crc16DnpAlgorithm.AlgorithmName => "CRC-16/DNP，16 位。可用于 Driver 或 App 下载校验。",
            Crc32Algorithm.AlgorithmName => "CRC-32/ISO-HDLC，32 位。可用于 Driver 或 App 下载校验。",
            _ => "内置安全算法，用于 0x27 发送 Key 节点。"
        }
        : IsCrc ? "下载节点按固件内容计算 CRC，后续校验节点引用结果。"
        : "只检查配置和 DLL 文件头，不执行供应商代码。";
    public string Impact => _original is null ? "" : _original.Impact;
    public bool ShowImpact => _original is { HasReferences: true } || _original is { Editable: true, CanDelete: false };
    public string AdvancedTitle => _original is { Platform.Length: > 0 } && DllPath == _original.Entry.Dll?.DllPath
        ? $"高级配置   ·   {_original.Platform}" : "高级配置";
    public string CloseLabel => IsBuiltIn ? "关闭" : "取消";
    public string[] Types { get; } = ["安全算法 · 0x27", "CRC 算法 · 下载校验"];
    public int[] Widths { get; } = [16, 32];
    public string[] Conventions { get; } = ["cdecl", "stdcall"];

    public int TypeIndex
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsCrc));
                OnPropertyChanged(nameof(ShowDll));
                OnPropertyChanged(nameof(ShowCrc));
                OnPropertyChanged(nameof(CheckLabel));
                OnPropertyChanged(nameof(Help));
                OnPropertyChanged(nameof(Source));
            }
        }
    }

    public string Name { get; set => SetProperty(ref field, value); } = "";
    public string DllPath
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(AdvancedTitle));
            }
        }
    } = "";
    public string EntryPoint { get; set => SetProperty(ref field, value); } = "GenerateKeyEx";
    public string CallingConvention { get; set => SetProperty(ref field, value); } = "cdecl";
    public string SecurityLevel { get; set => SetProperty(ref field, value); } = "01";
    public string Timeout { get; set => SetProperty(ref field, value); } = "10000";
    public string Variant { get; set => SetProperty(ref field, value); } = "";
    public string Options { get; set => SetProperty(ref field, value); } = "";
    public int WidthBits { get; set => SetProperty(ref field, value); } = 16;
    public string Polynomial { get; set => SetProperty(ref field, value); } = "1021";
    public string InitialValue { get; set => SetProperty(ref field, value); } = "FFFF";
    public string XorOut { get; set => SetProperty(ref field, value); } = "0000";
    public bool ReflectInput { get; set => SetProperty(ref field, value); }
    public bool ReflectOutput { get; set => SetProperty(ref field, value); }
    public string Remark { get; set => SetProperty(ref field, value); } = "";
    public string Sample { get; set => SetProperty(ref field, value); } = "31 32 33 34 35 36 37 38 39";
    public string Expected { get; set => SetProperty(ref field, value); } = "";

    internal ProjectAlgorithm Build()
    {
        if (IsBuiltIn)
        {
            return _original!.Entry;
        }
        var name = Name.Trim();
        if (name.Length == 0 || name.Any(char.IsControl))
        {
            throw new ArgumentException("请填写有效的算法名称。");
        }

        var remark = string.IsNullOrWhiteSpace(Remark) ? null : Remark.Trim();
        if (IsCrc)
        {
            var crc = new ProjectCrcConfig
            {
                AlgorithmName = name, WidthBits = WidthBits, Polynomial = WithoutPrefix(Polynomial),
                InitialValue = WithoutPrefix(InitialValue), XorOut = WithoutPrefix(XorOut),
                ReflectInput = ReflectInput, ReflectOutput = ReflectOutput, Remark = remark
            };
            return new(name, true, Crc: crc);
        }

        if (string.IsNullOrWhiteSpace(DllPath) || string.IsNullOrWhiteSpace(EntryPoint))
        {
            throw new ArgumentException("请填写 DLL 路径和接口名称。");
        }
        if (CallingConvention is not ("cdecl" or "stdcall"))
        {
            throw new ArgumentException("请选择调用约定。");
        }
        if (!uint.TryParse(WithoutPrefix(SecurityLevel), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var level))
        {
            throw new ArgumentException("安全等级必须是 32 位范围内的十六进制值。");
        }
        if (!int.TryParse(Timeout, out var timeout) || timeout <= 0)
        {
            throw new ArgumentException("调用超时必须是正整数，单位为毫秒。");
        }

        var dll = new ProjectSeedKeyDllConfig
        {
            AlgorithmName = name, DllPath = DllPath.Trim(), EntryPoint = EntryPoint.Trim(),
            CallingConvention = CallingConvention, SecurityLevel = $"0x{level:X2}", TimeoutMs = timeout,
            Variant = Variant, Options = Options, Remark = remark
        };
        return new(name, false, Dll: dll);
    }

    internal string VerifyCrc(ICrcAlgorithm crc)
    {
        byte[] bytes;
        try
        {
            bytes = HexUtil.ParseBytes(Sample);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            throw new ArgumentException("请输入十六进制样例数据，例如 31 32 33。", ex);
        }
        if (bytes.Length == 0)
        {
            throw new ArgumentException("请输入十六进制样例数据。");
        }
        var actual = crc.Compute(bytes);
        var result = "CRC = 0x" + actual.ToString(crc.WidthBits == 16 ? "X4" : "X8");
        if (string.IsNullOrWhiteSpace(Expected))
        {
            return result;
        }
        if (!uint.TryParse(WithoutPrefix(Expected), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var expected)
            || crc.WidthBits == 16 && expected > ushort.MaxValue)
        {
            throw new ArgumentException("预期值超出范围或格式无效。");
        }
        return actual == expected ? $"{result}，与预期一致。" : throw new ArgumentException($"{result}，与预期不符。");
    }

    private static string WithoutPrefix(string? text)
    {
        var value = text?.Trim() ?? "";
        return value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? value[2..] : value;
    }
}
