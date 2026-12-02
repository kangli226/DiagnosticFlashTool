namespace DiagnosticFlashTool.Core.Firmware;

/// <summary>表示带装载地址的固件镜像。</summary>
/// <remarks>
/// 数据块之间可保留地址间隙。需要连续字节时可调用 <c>ToContiguousBytes</c>，默认以 <c>0xFF</c> 填充间隙。
/// </remarks>
public sealed class FirmwareImage
{
    public string FilePath { get; init; } = string.Empty;
    public FirmwareImageKind Kind { get; init; }
    public List<FirmwareBlock> Blocks { get; init; } = [];

    public int Length => Blocks.Sum(block => block.Data.Length);
    public uint StartAddress => Blocks.Count == 0 ? 0 : Blocks.Min(block => block.Address);

    public byte[] ToContiguousBytes(byte fill = 0xFF)
    {
        if (Blocks.Count == 0)
        {
            return [];
        }

        var start = Blocks.Min(block => block.Address);
        var end = Blocks.Max(block => block.Address + (uint)block.Data.Length);
        var data = Enumerable.Repeat(fill, checked((int)(end - start))).ToArray();

        foreach (var block in Blocks)
        {
            Buffer.BlockCopy(block.Data, 0, data, checked((int)(block.Address - start)), block.Data.Length);
        }

        return data;
    }
}

/// <summary>表示固件镜像中的一段连续数据。</summary>
/// <remarks>
/// 地址是该段的起始装载地址。地址不相邻的数据保留在独立块中，以便从各自地址下载。
/// </remarks>
public sealed record FirmwareBlock(uint Address, byte[] Data);

public enum FirmwareImageKind
{
    Driver,
    Application
}

/// <summary>汇集一次刷写所需的驱动和应用镜像。</summary>
/// <remarks>
/// <c>Applications</c> 非空时以该列表为准，否则使用 <c>Application</c> 提供的单个应用镜像。
/// </remarks>
public sealed class FirmwareSet
{
    public FirmwareImage? Driver { get; init; }
    public FirmwareImage? Application { get; init; }

    /// <summary>
    /// Optional ordered application images. The legacy Application property is
    /// kept for existing projects and is included when this collection is empty.
    /// </summary>
    public IReadOnlyList<FirmwareImage> Applications { get; init; } = [];

    public IReadOnlyList<FirmwareImage> GetApplicationImages()
    {
        if (Applications.Count > 0)
        {
            return Applications;
        }

        return Application is null ? [] : [Application];
    }
}
