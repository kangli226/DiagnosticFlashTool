using System.Globalization;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.Core.Algorithms;

/// <summary>按项目参数计算固件 CRC。反转按每个输入字节和最终寄存器分别处理。</summary>
public sealed class ConfiguredCrcAlgorithm : ICrcAlgorithm
{
    private readonly uint _polynomial;
    private readonly uint _initial;
    private readonly uint _xorOut;
    private readonly uint _mask;
    private readonly bool _reflectInput;
    private readonly bool _reflectOutput;

    public ConfiguredCrcAlgorithm(ProjectCrcConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (string.IsNullOrWhiteSpace(config.AlgorithmName))
        {
            throw new ArgumentException("请填写 CRC 算法名称。");
        }
        Name = config.AlgorithmName.Trim();
        WidthBits = config.WidthBits;
        _mask = WidthBits switch
        {
            16 => ushort.MaxValue,
            32 => uint.MaxValue,
            _ => throw new ArgumentException("CRC 宽度必须是 16 或 32 位。")
        };
        _polynomial = Parse(config.Polynomial, "多项式");
        if ((_polynomial & 1) == 0)
        {
            throw new ArgumentException("请使用正向多项式，最低位必须为 1。");
        }
        _initial = Parse(config.InitialValue, "初始值");
        _xorOut = Parse(config.XorOut, "结果异或值");
        _reflectInput = config.ReflectInput;
        _reflectOutput = config.ReflectOutput;
    }

    public string Name { get; }
    public int WidthBits { get; }

    public uint Compute(ReadOnlySpan<byte> data)
    {
        var top = 1u << (WidthBits - 1);
        var crc = _initial;
        foreach (var value in data)
        {
            crc ^= (_reflectInput ? Reflect(value, 8) : value) << (WidthBits - 8);
            for (var bit = 0; bit < 8; bit++)
            {
                crc = ((crc << 1) ^ ((crc & top) == 0 ? 0 : _polynomial)) & _mask;
            }
        }
        return (_reflectOutput ? Reflect(crc, WidthBits) : crc) ^ _xorOut;
    }

    private uint Parse(string? input, string label)
    {
        var hex = input.AsSpan().Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            hex = hex[2..];
        }
        return uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            && value <= _mask ? value : throw new ArgumentException($"{label}必须是 {WidthBits} 位范围内的十六进制值。");
    }

    private static uint Reflect(uint value, int bits)
    {
        uint result = 0;
        for (var i = 0; i < bits; i++)
        {
            result = (result << 1) | (value & 1);
            value >>= 1;
        }
        return result;
    }
}
