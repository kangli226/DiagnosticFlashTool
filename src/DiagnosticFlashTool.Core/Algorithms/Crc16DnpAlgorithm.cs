namespace DiagnosticFlashTool.Core.Algorithms;

/// <summary>实现 CRC-16/DNP 校验。</summary>
/// <remarks>
/// 下载节点可通过配置值 <c>CRC16_DNP</c> 选择该算法。校验值的有效宽度为 16 位。
/// </remarks>
public sealed class Crc16DnpAlgorithm : ICrcAlgorithm
{
    public const string AlgorithmName = "CRC16_DNP";

    public string Name => AlgorithmName;

    public int WidthBits => 16;

    public uint Compute(ReadOnlySpan<byte> data)
    {
        ushort crc = 0x0000;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 0x0001) != 0
                    ? (crc >> 1) ^ 0xA6BC
                    : crc >> 1);
            }
        }

        return (ushort)~crc;
    }
}
